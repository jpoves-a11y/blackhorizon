using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Six-degree-of-freedom simulation of one aircraft at a fixed 240 Hz step.
    /// Deterministic: the same inputs, wind seed and ground always give the same flight.
    /// </summary>
    public sealed class AircraftSimulation
    {
        public const double StepSize = 1.0 / 240.0;
        private const int MaxStepsPerFrame = 24;
        /// <summary>Above this height nothing can touch the ground, so contacts are not looked for.</summary>
        private const double ContactHeight = 30;
        /// <summary>The strongest push the arcade scheme gets, m/s^2.</summary>
        private const double MostHelp = 95;
        /// <summary>The nose follows the path without delay from this speed on, m/s. The slower it is, the more it lags.</summary>
        private const double SlowestHelped = 35;
        /// <summary>In slow flight the nose turns no faster than this, rad/s, and follows the way over the ground: the wind would turn it about.</summary>
        private const double SlowNose = 1.3;
        private const double SlowFlight = 30;
        private const double FastFlight = 60;
        /// <summary>Nearly at a standstill the nose goes where the aircraft is about to fall. That counts like this many m/s downwards.</summary>
        private const double AboutToFall = 7;
        /// <summary>The help builds up over this many seconds after lift-off.</summary>
        private const double HelpDelay = 0.4;
        /// <summary>How closely the nose follows a helped flight path, 1/s: the rates, and the angles to the airflow.</summary>
        private const double HelpedRates = 20;
        private const double HelpedAngles = 7;
        /// <summary>Metres above the ground where the nose has to be in line with the runway.</summary>
        private const double LinedUpHeight = 25;
        /// <summary>The help lets go for this many seconds whenever the airframe touches something.</summary>
        private const double TouchPause = 0.35;
        /// <summary>The hardest a torn part can throw the rest about, m/s, and rad/s about the long axis and about the others.</summary>
        private const double MostJolt = 9;
        private const double MostRoll = 6;
        private const double MostTwist = 1.5;
        /// <summary>A tumbling wreck does not spin faster than this, rad/s.</summary>
        private const double MostSpin = 6.5;
        /// <summary>What a part that the air tears off does to the rest, as a multiple of its own momentum.</summary>
        private const double TornInFlight = 0.3;
        /// <summary>Strength that a wing full of holes still has.</summary>
        private const double WeakestWing = 0.3;
        /// <summary>The share of the help beyond physics that the wings feel.</summary>
        private const double HelpedLoad = 0.75;
        /// <summary>Afloat and slower than this, m/s, the flight is over.</summary>
        private const double DitchedSpeed = 13;
        private const double RestSeconds = 1.2;
        /// <summary>Share of the sink rate that a leg takes with it when it folds.</summary>
        private const double FoldingLeg = 0.2;

        private readonly AircraftConfig _config;
        private readonly IAeroModel _aero;
        private readonly IAtmosphere _atmosphere;
        private readonly TurbofanEngine _engine;
        private readonly LandingGearSystem _gear;
        private readonly FlightControlComputer _computer;
        private readonly AirframeDamage _damage;
        private readonly HullContacts _contacts;
        private readonly AirframePart[] _legs;
        private readonly Actuator _elevator;
        private readonly Actuator _aileron;
        private readonly Actuator _rudder;
        private readonly Actuator _leadingEdge;

        private RigidState _state;
        private RigidState _previous;
        private SurfacePositions _surfaces;
        private FlightTelemetry _telemetry;
        private Vec3d _specificForce;
        private Vec3d _push;
        private double _helpShare;
        private double _accumulator;
        private double _airborneSeconds;
        private double _restSeconds;
        private bool _wasOnGround;
        private bool _overStressed;
        private bool _fuelReported;

        public AircraftConfig Config => _config;
        public IAeroModel Aero => _aero;
        public TurbofanEngine Engine => _engine;
        public LandingGearSystem Gear => _gear;
        public FlightControlComputer Computer => _computer;
        public AirframeDamage Damage => _damage;
        /// <summary>What stands in the way besides the ground. Nothing: only the ground.</summary>
        public IObstacles Obstacles { get; set; }
        public WindField Wind { get; set; }
        public IGroundModel Ground { get; set; }
        public double FuelKg { get; private set; }
        public bool InfiniteFuel { get; set; }
        public bool Crashed { get; private set; }
        public RigidState State => _state;
        public ref readonly FlightTelemetry Telemetry => ref _telemetry;
        /// <summary>The push beyond physics in the last step, m/s^2 in world axes. Zero outside the arcade scheme.</summary>
        public Vec3d Push => _push;

        public event Action<FlightEvent> EventRaised;

        public AircraftSimulation(AircraftConfig config, IGroundModel ground, WindField wind, IAtmosphere atmosphere = null)
        {
            string problem = config.Validate();
            if (problem != null)
            {
                throw new ArgumentException($"Aircraft '{config.id}': {problem}");
            }

            _config = config;
            _aero = CreateAeroModel(config);
            _atmosphere = atmosphere ?? new StandardAtmosphere();
            _engine = new TurbofanEngine(config.engine);
            _gear = new LandingGearSystem(config.gear);
            _computer = new FlightControlComputer(config, _aero);
            _damage = new AirframeDamage(config);
            _contacts = new HullContacts(config, _damage, e => EventRaised?.Invoke(e));
            _legs = Array.ConvertAll(config.gear.struts, s => s.side < 0 ? AirframePart.LeftGear : s.side > 0 ? AirframePart.RightGear : AirframePart.NoseGear);
            ActuatorConfig a = config.actuators;
            _elevator = new Actuator(-a.elevatorLimit, a.elevatorLimit, a.elevatorRate, a.bandwidth);
            _aileron = new Actuator(-a.aileronLimit, a.aileronLimit, a.aileronRate, a.bandwidth);
            _rudder = new Actuator(-a.rudderLimit, a.rudderLimit, a.rudderRate, a.bandwidth);
            _leadingEdge = new Actuator(-2, a.leadingEdgeLimit, a.leadingEdgeRate, 7.25);
            Ground = ground ?? new FlatGround();
            Wind = wind ?? new WindField(new WindSettings(), 1);
            FuelKg = config.mass.fuelCapacityKg;
        }

        private static IAeroModel CreateAeroModel(AircraftConfig config)
        {
            switch (config.aeroModel)
            {
                case "tabulated": return new TabulatedAeroModel(config.aero, config.geometry);
                default: throw new ArgumentException($"Aircraft '{config.id}': unknown aero model '{config.aeroModel}'");
            }
        }

        public MassProperties Mass => MassProperties.From(_config.mass, FuelKg);

        /// <summary>Parks the aircraft on its wheels, already settled on the struts.</summary>
        public void ResetOnGround(double north, double east, double headingRadians, double fuelFraction)
        {
            FuelKg = _config.mass.fuelCapacityKg * SimMath.Clamp01(fuelFraction);
            Ground.Sample(north, east, out GroundSample g);

            StrutConfig[] struts = _config.gear.struts;
            double weight = Mass.mass * SimMath.StandardGravity;
            StaticSettlement(struts, weight, out double height, out double pitch);
            _state = new RigidState
            {
                position = new Vec3d(north, east, -(g.elevation + height)),
                attitude = Quatd.FromEuler(0, pitch, headingRadians),
            };
            FinishReset(onGround: true, throttle: 0, gearDown: true, loadFactor: 1);
        }

        /// <summary>Starts in steady flight. Surfaces, power and attitude are solved, not guessed.</summary>
        public void ResetInFlight(in Vec3d position, double headingRadians, double trueAirspeed, double gammaRadians,
            double fuelFraction, bool gearDown)
        {
            FuelKg = _config.mass.fuelCapacityKg * SimMath.Clamp01(fuelFraction);
            double agl = HeightAboveGround(position);
            TrimResult trim = TrimSolver.Solve(this, -position.z, trueAirspeed, gammaRadians, gearDown);
            Vec3d wind = Wind.MeanWind(agl);
            _state = new RigidState
            {
                position = position,
                velocity = new Vec3d(
                    Math.Cos(gammaRadians) * Math.Cos(headingRadians) * trueAirspeed,
                    Math.Cos(gammaRadians) * Math.Sin(headingRadians) * trueAirspeed,
                    -Math.Sin(gammaRadians) * trueAirspeed) + wind,
                attitude = Quatd.FromEuler(0, gammaRadians + trim.alpha, headingRadians),
            };
            FinishReset(onGround: false, throttle: trim.throttle, gearDown: gearDown, loadFactor: Math.Cos(gammaRadians));
            _surfaces = trim.surfaces;
            _elevator.Reset(trim.surfaces.elevator);
            _leadingEdge.Reset(trim.surfaces.leadingEdge);
            RefreshTelemetry(trim.throttle, gearDown);
        }

        /// <summary>Everything whole again, in place.</summary>
        public void Repair(double throttle)
        {
            _damage.Repair();
            _gear.Repair();
            _overStressed = false;
            if (!_engine.Running)
            {
                _engine.Reset(throttle, running: true);
            }
        }

        /// <summary>A blow that does not come from the ground or an obstacle.</summary>
        /// <param name="loss">Share of the strength of that part.</param>
        public void Hit(AirframePart part, double loss, CrashCause cause, in Vec3d at)
        {
            if (!Crashed)
            {
                _contacts.Strike(_state, part, loss, cause, 0, null, at, _state.velocity * -TornInFlight);
            }
        }

        private void FinishReset(bool onGround, double throttle, bool gearDown, double loadFactor)
        {
            _previous = _state;
            _surfaces = new SurfacePositions { gear = gearDown ? 1 : 0, leadingEdge = onGround ? -2 : 0 };
            _elevator.Reset(0);
            _aileron.Reset(0);
            _rudder.Reset(0);
            _leadingEdge.Reset(_surfaces.leadingEdge);
            _engine.Reset(throttle, running: true);
            _gear.Reset(gearDown);
            _computer.Reset(onGround, loadFactor);
            _specificForce = new Vec3d(0, 0, -SimMath.StandardGravity * loadFactor);
            _push = Vec3d.Zero;
            _helpShare = 0;
            _accumulator = 0;
            _airborneSeconds = 0;
            _restSeconds = 0;
            _damage.Repair();
            _contacts.Reset();
            _wasOnGround = onGround;
            _overStressed = false;
            _fuelReported = false;
            Crashed = false;
            _telemetry = default;
            RefreshTelemetry(throttle, gearDown);
        }

        private void RefreshTelemetry(double throttle, bool gearDown)
        {
            double agl = HeightAboveGround(_state.position);
            Vec3d wind = Wind.MeanWind(agl);
            _atmosphere.Sample(_state.Altitude, out AtmosphereSample air);
            AeroState flow = FlowState(_state.attitude.InverseRotate(_state.velocity - wind), air, agl);
            UpdateTelemetry(new PilotInput { throttle = throttle, gearDown = gearDown }, flow, wind, agl);
            _telemetry.time = 0;
        }

        /// <summary>Advances by a display frame, running as many fixed steps as fit.</summary>
        public void Advance(double frameSeconds, in PilotInput input)
        {
            _accumulator += Math.Max(0, frameSeconds);
            int steps = (int)(_accumulator / StepSize);
            if (steps > MaxStepsPerFrame)
            {
                // After a long hitch, drop time instead of spiralling into ever longer frames.
                steps = MaxStepsPerFrame;
                _accumulator = steps * StepSize;
            }

            for (int i = 0; i < steps; i++)
            {
                Step(input);
            }

            _accumulator -= steps * StepSize;
        }

        /// <summary>Pose blended between the last two steps, to keep motion smooth at any display rate.</summary>
        public void GetInterpolatedPose(out Vec3d position, out Quatd attitude)
        {
            double t = SimMath.Clamp01(_accumulator / StepSize);
            position = Vec3d.Lerp(_previous.position, _state.position, t);
            attitude = Quatd.Slerp(_previous.attitude, _state.attitude, t);
        }

        public void Step(in PilotInput input)
        {
            if (Crashed)
            {
                return;
            }

            const double Dt = StepSize;
            _previous = _state;

            double altitude = _state.Altitude;
            double agl = HeightAboveGround(_state.position);
            _atmosphere.Sample(altitude, out AtmosphereSample air);

            Vec3d wind = Wind.MeanWind(agl);
            Vec3d airVelocity = _state.attitude.InverseRotate(_state.velocity - wind) - Wind.Gust;
            AeroState flow = FlowState(airVelocity, air, agl);
            Wind.Step(agl, flow.airspeed, Dt);

            MassProperties mass = Mass;
            Vec3d gravity = _state.attitude.InverseRotate(new Vec3d(0, 0, SimMath.StandardGravity));
            ControlSensors sensors = Sensors(flow, air, gravity);

            _gear.StepExtension(input.gearDown, sensors.weightOnWheels, Dt);
            double thrustMoment = _engine.Thrust * _damage.Thrust * _config.engine.thrustLineOffset;
            if (_damage.Controllable)
            {
                SurfacePositions command = _computer.Update(sensors, input, mass, _surfaces,
                    _config.engine.angularMomentum, thrustMoment, Dt);
                MoveSurfaces(command, Dt);
            }

            bool hasFuel = InfiniteFuel || FuelKg > 0;
            if (!hasFuel && !_fuelReported)
            {
                _fuelReported = true;
                Raise(FlightEventKind.FuelExhausted, 0, null);
            }

            _engine.Step(input.throttle, altitude, flow.mach, hasFuel && _damage.Thrust > 0, Dt);
            if (!InfiniteFuel)
            {
                FuelKg = Math.Max(0, FuelKg - _engine.FuelFlow * Dt);
            }

            // Forces and moments about the centre of gravity, body axes.
            _aero.Evaluate(flow, _surfaces, out AeroCoefficients c);
            if (_damage.Any)
            {
                _damage.Disturb(ref c, flow, _surfaces, _aero);
            }

            double qs = flow.dynamicPressure * _config.geometry.wingArea;
            Vec3d force = new Vec3d(c.cx * qs + _engine.Thrust * _damage.Thrust, c.cy * qs, c.cz * qs);
            Vec3d moment = new Vec3d(
                c.cl * qs * _config.geometry.wingSpan,
                c.cm * qs * _config.geometry.meanChord + thrustMoment,
                c.cn * qs * _config.geometry.wingSpan);

            bool nearGround = agl < ContactHeight;
            GearForces contact = _gear.Step(_state, nearGround ? Ground : null, _computer.GroundYaw, input.brakeLeft,
                input.brakeRight, Dt);
            force += contact.force;
            moment += contact.moment;

            _contacts.Begin();
            if (nearGround)
            {
                _contacts.Ground(_state, mass, Ground, _gear.Collapsed, ref force, ref moment);
            }

            if (Obstacles != null && agl < Obstacles.Tallest + ContactHeight)
            {
                _contacts.Obstacles(_state, Obstacles, _gear.Position, ref force, ref moment);
            }

            _specificForce = force / mass.mass;
            if (_damage.Destroyed)
            {
                Crash(_contacts.Cause, _contacts.Severity, _contacts.Point);
                UpdateTelemetry(input, flow, wind, agl);
                return;
            }

            Vec3d acceleration = _state.attitude.Rotate(_specificForce);
            acceleration.z += SimMath.StandardGravity;
            Vec3d angular = mass.AngularAcceleration(_state.angularVelocity, moment, _config.engine.angularMomentum);
            Help(input.help, flow, wind, agl, ref acceleration, ref angular);

            // Semi-implicit Euler: velocity first, then position with the new velocity. It keeps the
            // oleo struts stable where explicit Euler would add energy.
            _state.velocity += acceleration * Dt;
            _state.position += _state.velocity * Dt;
            _state.angularVelocity += angular * Dt;
            _state.attitude = _state.attitude.Integrate(_state.angularVelocity, Dt);

            HandleGroundTransitions(contact);
            CheckLegs();
            CheckStructure();
            Jolt(mass);
            CheckRest();
            UpdateTelemetry(input, flow, wind, agl);
        }

        // Adds what is missing between what air, engine and gravity do and what the arcade scheme asks for.
        private void Help(in PathHelp wanted, in AeroState flow, in Vec3d wind, double agl, ref Vec3d acceleration, ref Vec3d angular)
        {
            Vec3d v = _state.velocity;
            double speed = v.Magnitude;
            if (!wanted.active || _wasOnGround || _contacts.SinceTouch < TouchPause || !_damage.Controllable)
            {
                _helpShare = 0;
                _push = Vec3d.Zero;
                return;
            }

            _helpShare = Math.Min(1, _helpShare + StepSize / HelpDelay);
            Vec3d along = wanted.falling || speed < 1 ? _state.attitude.Rotate(new Vec3d(1, 0, 0)) : v / speed;
            Vec3d missing = Vec3d.Cross(wanted.turning, v) + along * wanted.acceleration - acceleration;
            missing.z += wanted.falling ? SimMath.StandardGravity : 0;
            _push = missing * (_helpShare * Math.Min(1, MostHelp * _damage.Authority / Math.Max(1e-6, missing.Magnitude)));
            acceleration += _push;

            // The nose turns with the path, keeps the angle of attack the flight control computer asks for and no sideslip. It
            // does not chase gusts, and just before a landing it points along the runway instead of into the wind.
            double landing = _gear.Position * (1 - SimMath.SmoothStep(LinedUpHeight, 4 * LinedUpHeight, agl));
            double fast = SimMath.SmoothStep(SlowFlight, FastFlight, speed);
            Vec3d path = v - wind * (fast * (1 - landing));
            path.z += AboutToFall * (1 - SimMath.SmoothStep(AboutToFall, 3 * AboutToFall, speed));
            Vec3d air = _state.attitude.InverseRotate(path);
            double alpha = SimMath.Lerp(Math.Atan2(air.z, air.x), flow.alpha, fast);
            double sa = Math.Sin(alpha), ca = Math.Cos(alpha), most = SimMath.Lerp(SlowNose, 100, fast);
            double straighten = HelpedAngles * Math.Atan2(air.y, Math.Max(SlowestHelped, air.x));
            Vec3d rates = _state.attitude.InverseRotate(wanted.turning) + new Vec3d(
                ca * wanted.rolling - sa * straighten,
                SimMath.Clamp(HelpedAngles * (_computer.AlphaCommand - alpha), -most, most),
                SimMath.Clamp(sa * wanted.rolling + ca * straighten, -most, most));
            angular = Vec3d.Lerp(angular, (rates - _state.angularVelocity) * HelpedRates, _helpShare);
        }

        private AeroState FlowState(in Vec3d airVelocity, in AtmosphereSample air, double agl)
        {
            double speed = airVelocity.Magnitude;
            AeroState s;
            s.airspeed = speed;
            s.alpha = speed > 0.5 ? Math.Atan2(airVelocity.z, airVelocity.x) : 0;
            s.beta = speed > 0.5 ? Math.Asin(SimMath.Clamp(airVelocity.y / speed, -1, 1)) : 0;
            s.mach = speed / air.speedOfSound;
            s.dynamicPressure = 0.5 * air.density * speed * speed;
            s.p = _state.angularVelocity.x;
            s.q = _state.angularVelocity.y;
            s.r = _state.angularVelocity.z;
            s.cg = Mass.cg;
            s.wingHeight = Math.Max(0, agl);
            return s;
        }

        private ControlSensors Sensors(in AeroState flow, in AtmosphereSample air, in Vec3d gravity)
        {
            _state.attitude.ToEuler(out double roll, out double pitch, out double yaw);
            Vec3d v = _state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y);
            ControlSensors s;
            s.aero = flow;
            s.acceleration = _specificForce + gravity + _state.attitude.InverseRotate(_push);
            s.roll = roll;
            s.pitch = pitch;
            s.gamma = horizontal + Math.Abs(v.z) > 1 ? Math.Atan2(-v.z, horizontal) : 0;
            s.heading = yaw;
            s.groundSpeed = horizontal;
            s.calibratedKnots = StandardAtmosphere.CalibratedAirspeed(
                StandardAtmosphere.ImpactPressure(air.pressure, flow.mach)) * SimMath.MsToKnots;
            s.staticPressure = air.pressure;
            s.weightOnWheels = _wasOnGround;
            s.gearPosition = _gear.Position;
            return s;
        }

        private void MoveSurfaces(in SurfacePositions command, double dt)
        {
            _surfaces.elevator = _elevator.Step(command.elevator, dt);
            _surfaces.aileron = _aileron.Step(command.aileron, dt);
            _surfaces.rudder = _rudder.Step(command.rudder, dt);
            _surfaces.leadingEdge = _leadingEdge.Step(command.leadingEdge, dt);
            _surfaces.flap = SimMath.MoveTowards(_surfaces.flap, command.flap, dt / _config.actuators.flapSeconds);
            _surfaces.speedBrake = SimMath.MoveTowards(_surfaces.speedBrake, command.speedBrake, dt / _config.actuators.speedBrakeSeconds);
            _surfaces.gear = _gear.Position;
        }

        private void HandleGroundTransitions(in GearForces contact)
        {
            if (contact.mainOnGround)
            {
                if (!_wasOnGround && _airborneSeconds > 0.5)
                {
                    Raise(FlightEventKind.Touchdown, contact.touchdownSpeed, null);
                }

                _wasOnGround = true;
                _airborneSeconds = 0;
                return;
            }

            _airborneSeconds += StepSize;
            if (_wasOnGround && _airborneSeconds > 0.25)
            {
                _wasOnGround = false;
                Raise(FlightEventKind.Liftoff, 0, null);
            }
        }

        // Every leg takes its own blow: one that comes down too hard folds, and water tears off what is dragged through it.
        private void CheckLegs()
        {
            GearConfig gear = _config.gear;
            for (int i = 0; i < _legs.Length; i++)
            {
                StrutState strut = _gear.Struts[i];
                if (strut.broken)
                {
                    continue;
                }

                double loss = strut.touchdownSpeed > gear.ultimateSinkRate ? 1
                    : 0.8 * SimMath.Clamp01((strut.touchdownSpeed - gear.limitSinkRate) / (gear.ultimateSinkRate - gear.limitSinkRate));
                if (strut.wet)
                {
                    loss += _state.velocity.SqrMagnitude / 2000 * StepSize;
                }

                Vec3d at = _state.position + _state.attitude.Rotate(gear.struts[i].contact);
                _contacts.Strike(_state, _legs[i], loss, strut.wet ? CrashCause.Water : CrashCause.GearCollapse, strut.touchdownSpeed,
                    null, at, _state.velocity * -TornInFlight);
                if (!_damage.Has(_legs[i]))
                {
                    // Even a leg that folds has taken part of the blow.
                    _state.velocity.z *= strut.touchdownSpeed > gear.limitSinkRate ? 1 - FoldingLeg : 1;
                    _gear.Break(i);
                    Raise(FlightEventKind.GearCollapse, strut.touchdownSpeed, null);
                }
            }
        }

        // A wing breaks when it carries too much, and one with holes carries less.
        private void CheckStructure()
        {
            if (_wasOnGround || _contacts.SinceTouch < TouchPause || !_damage.Controllable)
            {
                return;
            }

            double lift = Math.Abs(_specificForce.z), felt = HelpedLoad * (_specificForce + _state.attitude.InverseRotate(_push)).Magnitude;
            double load = Math.Max(lift, felt) / SimMath.StandardGravity;
            double limit = _config.limits.structuralLoadFactor * SimMath.Lerp(WeakestWing, 1, _damage.WingStrength);
            if (load <= limit)
            {
                return;
            }

            if (!_overStressed)
            {
                _overStressed = true;
                Raise(FlightEventKind.OverStress, load, null);
            }

            double left = _damage.Health(AirframePart.LeftWing), right = _damage.Health(AirframePart.RightWing);
            AirframePart wing = left < right || (left == right && _state.angularVelocity.x > 0) ? AirframePart.LeftWing : AirframePart.RightWing;
            Vec3d at = _state.position + _state.attitude.Rotate(_damage.Config(wing).from);
            _contacts.Strike(_state, wing, load > limit * 1.5 ? 1 : 2 * (load / limit - 1) * StepSize, CrashCause.StructuralFailure, load,
                null, at, _state.velocity * -TornInFlight);
        }

        // Whatever was torn off in this step pulled at the rest.
        private void Jolt(in MassProperties mass)
        {
            if (_contacts.Impulse.SqrMagnitude > 0)
            {
                _state.velocity += Limited(_contacts.Impulse / mass.mass, MostJolt);
                Vec3d twist = mass.AngularAcceleration(Vec3d.Zero, _contacts.AngularImpulse, 0);
                double roll = SimMath.Clamp(twist.x, -MostRoll, MostRoll);
                twist.x = 0;
                _state.angularVelocity += Limited(twist, MostTwist) + new Vec3d(roll, 0, 0);
            }

            if (!_damage.Controllable)
            {
                _state.angularVelocity = Limited(_state.angularVelocity, MostSpin);
            }
        }

        private static Vec3d Limited(in Vec3d v, double most) => v * Math.Min(1, most / Math.Max(1e-9, v.Magnitude));

        // Without wheels, or on the water, the flight ends where the aircraft comes to rest.
        private void CheckRest()
        {
            double speed = _state.velocity.Magnitude;
            if (_contacts.InWater && speed < DitchedSpeed)
            {
                Crash(CrashCause.Ditched, speed, null);
                return;
            }

            _restSeconds = _contacts.Resting && speed < 1 ? _restSeconds + StepSize : 0;
            if (_restSeconds > RestSeconds)
            {
                Crash(CrashCause.Stranded, 0, null);
            }
        }

        private void Crash(CrashCause cause, double severity, string part)
        {
            Crashed = true;
            EventRaised?.Invoke(new FlightEvent
            {
                kind = FlightEventKind.Crash,
                cause = cause,
                severity = severity,
                part = part,
                position = _state.position,
            });
        }

        private void Raise(FlightEventKind kind, double severity, string part) => EventRaised?.Invoke(new FlightEvent
        {
            kind = kind,
            severity = severity,
            part = part,
            position = _state.position,
        });

        private double HeightAboveGround(in Vec3d position)
        {
            return -position.z - Ground.Elevation(position.x, position.y);
        }

        private void UpdateTelemetry(in PilotInput input, in AeroState flow, in Vec3d wind, double agl)
        {
            ref FlightTelemetry t = ref _telemetry;
            Vec3d v = _state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y);
            _state.attitude.ToEuler(out t.roll, out t.pitch, out t.heading);
            t.time += StepSize;
            t.gamma = horizontal + Math.Abs(v.z) > 1 ? Math.Atan2(-v.z, horizontal) : 0;
            t.track = horizontal > 1 ? Math.Atan2(v.y, v.x) : t.heading;
            t.alpha = flow.alpha;
            t.beta = flow.beta;
            t.loadFactor = -_specificForce.z / SimMath.StandardGravity;
            t.lateralG = _specificForce.y / SimMath.StandardGravity;
            t.axialG = _specificForce.x / SimMath.StandardGravity;
            if (!_wasOnGround)
            {
                t.maxLoadFactor = Math.Max(t.maxLoadFactor, t.loadFactor);
            }

            _atmosphere.Sample(_state.Altitude, out AtmosphereSample air);
            t.calibratedKnots = StandardAtmosphere.CalibratedAirspeed(
                StandardAtmosphere.ImpactPressure(air.pressure, flow.mach)) * SimMath.MsToKnots;
            t.trueKnots = flow.airspeed * SimMath.MsToKnots;
            t.groundSpeedKnots = horizontal * SimMath.MsToKnots;
            t.mach = flow.mach;
            t.dynamicPressure = flow.dynamicPressure;
            t.altitudeFt = _state.Altitude * SimMath.MetresToFeet;
            t.radarAltitudeFt = Math.Max(0, agl - _config.geometry.wingHeight) * SimMath.MetresToFeet;
            if (agl < ContactHeight)
            {
                Ground.Sample(_state.position.x, _state.position.y, out GroundSample below);
                t.surfaceBelow = below.surface;
            }

            t.verticalSpeedFpm = -v.z * SimMath.MetresToFeet * 60;

            t.throttle = input.throttle;
            t.enginePower = _engine.Power;
            t.rpm = _engine.Rpm;
            t.turbineTemperature = _engine.TurbineTemperature;
            t.afterburner = _engine.Afterburner;
            t.nozzle = _engine.Nozzle;
            t.thrust = _engine.Thrust * _damage.Thrust;
            t.fuelFlowKgPerHour = _engine.FuelFlow * 3600;
            t.fuelKg = FuelKg;
            t.fuelFraction = _config.mass.fuelCapacityKg > 0 ? FuelKg / _config.mass.fuelCapacityKg : 0;
            t.engineRunning = _engine.Running;

            t.surfaces = _surfaces;
            t.gear = _gear.Position;
            t.gearHandleDown = input.gearDown;
            t.weightOnWheels = _wasOnGround;
            t.onHull = _contacts.Resting;
            t.alphaLimiting = _computer.AlphaLimiting && !_wasOnGround;
            t.windNed = wind;

            double alphaDeg = Math.Abs(flow.alpha) * SimMath.Rad2Deg;
            double pressure = SimMath.SmoothStep(1500, 12000, flow.dynamicPressure);
            double separated = SimMath.SmoothStep(13, 25, alphaDeg) * SimMath.Lerp(0.35, 1, pressure);
            double transonic = 0.22 * SimMath.SmoothStep(0.90, 0.96, flow.mach) * (1 - SimMath.SmoothStep(1.02, 1.08, flow.mach)) * pressure;
            double brake = 0.4 * _surfaces.speedBrake * pressure;
            t.buffet = _wasOnGround ? 0 : SimMath.Clamp01(separated + transonic + brake);

            double skid = 0;
            foreach (StrutState strut in _gear.Struts)
            {
                skid = Math.Max(skid, strut.skid);
            }

            t.skid = skid;
        }

        // Two-point static equilibrium: nose strut against the average of the main struts.
        private static void StaticSettlement(StrutConfig[] struts, double weight, out double height, out double pitch)
        {
            StrutConfig nose = struts[0];
            double mainX = 0, mainZ = 0, mainK = 0;
            int mains = 0;
            for (int i = 1; i < struts.Length; i++)
            {
                mainX += struts[i].contact.x;
                mainZ += struts[i].contact.z;
                mainK += struts[i].spring;
                mains++;
            }

            mainX /= mains;
            mainZ /= mains;
            double wheelbase = nose.contact.x - mainX;
            double noseLoad = weight * -mainX / wheelbase;
            double mainLoad = weight - noseLoad;
            double noseHeight = nose.contact.z - noseLoad / nose.spring;
            double mainHeight = mainZ - mainLoad / mainK;
            pitch = Math.Atan2(noseHeight - mainHeight, wheelbase);
            height = mainHeight + (noseHeight - mainHeight) * (-mainX / wheelbase);
        }
    }
}
