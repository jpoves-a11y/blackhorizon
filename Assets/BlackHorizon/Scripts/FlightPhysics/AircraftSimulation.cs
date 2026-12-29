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
        /// <summary>Seconds between reports of one continuous scrape.</summary>
        private const double ScrapeInterval = 0.4;
        /// <summary>The strongest push the arcade scheme gets, m/s^2.</summary>
        private const double MostHelp = 95;
        /// <summary>Slower than this the path has no direction worth bending.</summary>
        private const double SlowestHelped = 35;
        /// <summary>The help builds up over this many seconds after lift-off.</summary>
        private const double HelpDelay = 0.4;
        /// <summary>How closely the nose follows a helped flight path, 1/s: the rates, and the angles to the airflow.</summary>
        private const double HelpedRates = 20;
        private const double HelpedAngles = 7;
        /// <summary>Metres above the ground where the nose has to be in line with the runway.</summary>
        private const double LinedUpHeight = 25;

        private readonly AircraftConfig _config;
        private readonly IAeroModel _aero;
        private readonly IAtmosphere _atmosphere;
        private readonly TurbofanEngine _engine;
        private readonly LandingGearSystem _gear;
        private readonly FlightControlComputer _computer;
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
        private double _sinceScrape;
        private bool _wasOnGround;
        private bool _overStressed;
        private bool _fuelReported;

        public AircraftConfig Config => _config;
        public IAeroModel Aero => _aero;
        public TurbofanEngine Engine => _engine;
        public LandingGearSystem Gear => _gear;
        public FlightControlComputer Computer => _computer;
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
            _sinceScrape = ScrapeInterval;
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
            double thrustMoment = _engine.Thrust * _config.engine.thrustLineOffset;
            SurfacePositions command = _computer.Update(sensors, input, mass, _surfaces,
                _config.engine.angularMomentum, thrustMoment, Dt);
            MoveSurfaces(command, Dt);

            bool hasFuel = InfiniteFuel || FuelKg > 0;
            if (!hasFuel && !_fuelReported)
            {
                _fuelReported = true;
                Raise(FlightEventKind.FuelExhausted, 0, null);
            }

            _engine.Step(input.throttle, altitude, flow.mach, hasFuel, Dt);
            if (!InfiniteFuel)
            {
                FuelKg = Math.Max(0, FuelKg - _engine.FuelFlow * Dt);
            }

            // Forces and moments about the centre of gravity, body axes.
            _aero.Evaluate(flow, _surfaces, out AeroCoefficients c);
            double qs = flow.dynamicPressure * _config.geometry.wingArea;
            Vec3d force = new Vec3d(c.cx * qs + _engine.Thrust, c.cy * qs, c.cz * qs);
            Vec3d moment = new Vec3d(
                c.cl * qs * _config.geometry.wingSpan,
                c.cm * qs * _config.geometry.meanChord + thrustMoment,
                c.cn * qs * _config.geometry.wingSpan);

            bool nearGround = agl < ContactHeight;
            GearForces contact = _gear.Step(_state, nearGround ? Ground : null, _computer.GroundYaw, input.brakeLeft,
                input.brakeRight, Dt);
            force += contact.force;
            moment += contact.moment;

            if (nearGround && !HullContacts(ref force, ref moment))
            {
                _specificForce = force / mass.mass;
                UpdateTelemetry(input, flow, wind, agl);
                return;
            }

            _specificForce = force / mass.mass;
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
            CheckStructure();
            UpdateTelemetry(input, flow, wind, agl);
        }

        // Adds what is missing between what air, engine and gravity do and what the arcade scheme asks for.
        private void Help(in PathHelp wanted, in AeroState flow, in Vec3d wind, double agl, ref Vec3d acceleration, ref Vec3d angular)
        {
            Vec3d v = _state.velocity;
            double speed = v.Magnitude;
            if (!wanted.active || _wasOnGround || speed < SlowestHelped)
            {
                _helpShare = 0;
                _push = Vec3d.Zero;
                return;
            }

            _helpShare = Math.Min(1, _helpShare + StepSize / HelpDelay);
            Vec3d missing = Vec3d.Cross(wanted.turning, v) + v * (wanted.acceleration / speed) - acceleration;
            _push = missing * (_helpShare * Math.Min(1, MostHelp / Math.Max(1e-6, missing.Magnitude)));
            acceleration += _push;

            // The nose turns with the path, keeps the angle of attack the flight control computer asks for and no sideslip. It
            // does not chase gusts, and just before a landing it points along the runway instead of into the wind.
            double landing = _gear.Position * (1 - SimMath.SmoothStep(LinedUpHeight, 4 * LinedUpHeight, agl));
            Vec3d air = _state.attitude.InverseRotate(v - wind * (1 - landing));
            double sa = Math.Sin(flow.alpha), ca = Math.Cos(flow.alpha);
            double straighten = HelpedAngles * Math.Atan2(air.y, Math.Max(SlowestHelped, air.x));
            Vec3d rates = _state.attitude.InverseRotate(wanted.turning) + new Vec3d(
                ca * wanted.rolling - sa * straighten,
                HelpedAngles * (_computer.AlphaCommand - flow.alpha),
                sa * wanted.rolling + ca * straighten);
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

        // Returns false when the contact destroyed the aircraft.
        private bool HullContacts(ref Vec3d force, ref Vec3d moment)
        {
            _sinceScrape += StepSize;
            foreach (ContactPointConfig point in _config.hullPoints)
            {
                Vec3d world = _state.position + _state.attitude.Rotate(point.position);
                Ground.Sample(world.x, world.y, out GroundSample g);
                double depth = g.elevation + world.z;
                if (depth <= 0)
                {
                    continue;
                }

                Vec3d velocity = _state.velocity
                    + _state.attitude.Rotate(Vec3d.Cross(_state.angularVelocity, point.position));
                double closing = -Vec3d.Dot(velocity, g.normal);
                double sliding = (velocity + g.normal * closing).Magnitude;
                bool soft = g.surface != SurfaceKind.Water && g.surface != SurfaceKind.Rock;
                if (closing > point.toleranceSpeed || !soft || (sliding > 25 && !SurfaceFriction.IsPaved(g.surface)))
                {
                    Crash(g.surface == SurfaceKind.Water ? CrashCause.Water
                        : _gear.Collapsed ? CrashCause.GearCollapse : CrashCause.Terrain, closing, point.name);
                    return false;
                }

                if (_sinceScrape >= ScrapeInterval)
                {
                    _sinceScrape = 0;
                    Raise(FlightEventKind.HullScrape, Math.Max(closing, 0), point.name);
                }

                double load = Math.Max(0, 900000 * depth + 60000 * closing);
                Vec3d slide = velocity + g.normal * closing;
                Vec3d friction = slide * (-0.35 * load / Math.Max(slide.Magnitude, 0.5));
                Vec3d body = _state.attitude.InverseRotate(g.normal * load + friction);
                force += body;
                moment += Vec3d.Cross(point.position, body);
            }

            return true;
        }

        private void HandleGroundTransitions(in GearForces contact)
        {
            if (contact.touchdownSpeed > _config.gear.ultimateSinkRate)
            {
                _gear.Collapse();
                Raise(FlightEventKind.GearCollapse, contact.touchdownSpeed, null);
            }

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

        private void CheckStructure()
        {
            double nz = Math.Abs(_specificForce.z) / SimMath.StandardGravity;
            double limit = _config.limits.structuralLoadFactor;
            if (nz <= limit || _wasOnGround)
            {
                return;
            }

            if (nz > limit * 1.5)
            {
                Crash(CrashCause.StructuralFailure, nz, null);
            }
            else if (!_overStressed)
            {
                _overStressed = true;
                Raise(FlightEventKind.OverStress, nz, null);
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
            t.thrust = _engine.Thrust;
            t.fuelFlowKgPerHour = _engine.FuelFlow * 3600;
            t.fuelKg = FuelKg;
            t.fuelFraction = _config.mass.fuelCapacityKg > 0 ? FuelKg / _config.mass.fuelCapacityKg : 0;
            t.engineRunning = _engine.Running;

            t.surfaces = _surfaces;
            t.gear = _gear.Position;
            t.gearHandleDown = input.gearDown;
            t.weightOnWheels = _wasOnGround;
            t.alphaLimiting = _computer.AlphaLimiting && !_wasOnGround;
            t.windNed = wind;

            double alphaDeg = Math.Abs(flow.alpha) * SimMath.Rad2Deg;
            double pressure = SimMath.SmoothStep(1500, 12000, flow.dynamicPressure);
            double separated = SimMath.SmoothStep(13, 25, alphaDeg) * SimMath.Lerp(0.35, 1, pressure);
            double transonic = 0.22 * SimMath.SmoothStep(0.90, 0.96, flow.mach) * (1 - SimMath.SmoothStep(1.02, 1.08, flow.mach)) * pressure;
            double brake = 0.25 * _surfaces.speedBrake * pressure;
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
