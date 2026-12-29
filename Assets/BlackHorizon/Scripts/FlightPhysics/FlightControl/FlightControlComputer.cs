using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>What the flight control computer can measure.</summary>
    public struct ControlSensors
    {
        public AeroState aero;
        /// <summary>Acceleration of the airframe in body axes including gravity, m/s^2.</summary>
        public Vec3d acceleration;
        public double roll;
        public double pitch;
        /// <summary>Flight path angle, radians.</summary>
        public double gamma;
        public double heading;
        public double groundSpeed;
        public double calibratedKnots;
        public double staticPressure;
        /// <summary>1 when the main gear carries weight.</summary>
        public bool weightOnWheels;
        public double gearPosition;
    }

    /// <summary>
    /// Fly-by-wire control laws.
    ///
    /// The airframe is statically close to neutral, so it cannot be flown surface by surface.
    /// Like current fighters, the stick asks for a response (load factor, roll rate, sideslip)
    /// and the computer inverts an on-board model of the aircraft to find the deflections that
    /// produce it, within alpha, load factor and actuator limits.
    ///
    /// Nothing here bypasses the physics. When dynamic pressure is too low for the surfaces to
    /// deliver the demand they saturate, and the aircraft mushes, drops a wing or departs.
    /// </summary>
    public sealed class FlightControlComputer
    {
        /// <summary>Dynamic pressure at which the configured bandwidths apply in full, Pa.</summary>
        private const double FullResponsePressure = 12000;
        /// <summary>
        /// Sideways acceleration on the wheels with a pedal all the way in, m/s^2. The aircraft stands on a narrow gear and
        /// falls over at three times as much.
        /// </summary>
        public const double SidewaysOnWheels = 2.2;
        /// <summary>Metres per second below which the pedals turn the nosewheel directly.</summary>
        private const double Taxiing = 4;
        /// <summary>The pedals never run further ahead of the nose than this, in radians.</summary>
        private const double MostLead = 0.1;

        private readonly FlightControlConfig _c;
        private readonly ActuatorConfig _act;
        private readonly GeometryConfig _geo;
        private readonly IAeroModel _aero;

        private double _loadFactorCommand = 1;
        private double _groundBlend = 1;
        private double _runwayHeading;
        private bool _runwayHeadingHeld;
        private double _leadingEdgeLag;

        public double AlphaCommand { get; private set; }
        public double LoadFactorCommand => _loadFactorCommand;
        public bool AlphaLimiting { get; private set; }
        /// <summary>1 while the ground law is in charge, 0 in flight.</summary>
        public double GroundBlend => _groundBlend;
        /// <summary>Yaw demand on the ground, -1 to 1, shared by the rudder and nosewheel steering.</summary>
        public double GroundYaw { get; private set; }

        public FlightControlComputer(AircraftConfig config, IAeroModel aero)
        {
            _c = config.control;
            _act = config.actuators;
            _geo = config.geometry;
            _aero = aero;
        }

        public void Reset(bool onGround, double loadFactor = 1)
        {
            _loadFactorCommand = loadFactor;
            _groundBlend = onGround ? 1 : 0;
            _runwayHeadingHeld = false;
            _leadingEdgeLag = 0;
            GroundYaw = 0;
        }

        public SurfacePositions Update(in ControlSensors s, in PilotInput input, in MassProperties mass,
            in SurfacePositions current, double engineMomentum, double thrustMoment, double dt)
        {
            _groundBlend = s.weightOnWheels
                ? SimMath.MoveTowards(_groundBlend, 1, dt * 4)
                : SimMath.MoveTowards(_groundBlend, 0, dt * 1.5);

            SurfacePositions air = AirLaw(s, input, mass, current, engineMomentum, thrustMoment, dt);
            GroundYaw = Steer(s, input, dt);
            SurfacePositions ground = GroundLaw(s, input);

            // With almost no airflow the inversion divides by nearly zero, so fade to direct control.
            double authority = SimMath.SmoothStep(300, 1200, s.aero.dynamicPressure);
            double groundWeight = Math.Max(_groundBlend, 1 - authority);

            SurfacePositions command = default;
            command.elevator = SimMath.Lerp(air.elevator, ground.elevator, groundWeight);
            command.aileron = SimMath.Lerp(air.aileron, ground.aileron, groundWeight);
            command.rudder = SimMath.Lerp(air.rudder, ground.rudder, groundWeight);
            command.leadingEdge = LeadingEdgeSchedule(s, dt);
            command.flap = s.gearPosition > 0.05 ? 1 - SimMath.SmoothStep(240, 370, s.calibratedKnots) : 0;
            command.gear = s.gearPosition;
            // The lower speed brake halves would hit the runway, so opening is restricted with the gear down.
            command.speedBrake = SimMath.Clamp01(input.speedBrake) * (s.weightOnWheels || s.gearPosition < 0.5 ? 1 : 0.72);
            return command;
        }

        private SurfacePositions AirLaw(in ControlSensors s, in PilotInput input, in MassProperties mass,
            in SurfacePositions current, double engineMomentum, double thrustMoment, double dt)
        {
            AeroState a = s.aero;
            double speed = Math.Max(a.airspeed, 30);
            double qbar = Math.Max(a.dynamicPressure, 150);
            double sa = Math.Sin(a.alpha), ca = Math.Cos(a.alpha);
            double beta = SimMath.Clamp(a.beta, -0.6, 0.6);
            double sb = Math.Sin(beta), cb = Math.Cos(beta), tb = sb / cb;

            // Surface moments grow with dynamic pressure, inertia does not. Asking for cruise-speed
            // response on approach would drive the surfaces from stop to stop, so the demanded
            // bandwidth follows the authority that exists.
            double response = Math.Sqrt(SimMath.Clamp(qbar / FullResponsePressure, 0.12, 1));

            // Pitch: stick to load factor, load factor to angle of attack.
            double gear = s.gearPosition;
            double maxLoad = SimMath.Lerp(_c.maxLoadFactor, _c.maxLoadFactorGearDown, gear);
            double minLoad = SimMath.Lerp(_c.minLoadFactor, _c.minLoadFactorGearDown, gear);
            double hold = SimMath.Lerp(1.0, FlightPathHoldLoadFactor(s), SimMath.Clamp01(input.turnCompensation));
            hold = SimMath.Clamp(hold, minLoad, maxLoad);
            double stick = SimMath.Clamp(input.pitch, -1, 1);
            double demand = stick >= 0 ? hold + stick * (maxLoad - hold) : hold + stick * (hold - minLoad);
            _loadFactorCommand = SimMath.Damp(_loadFactorCommand, demand, 9, dt);

            double normalForce = _loadFactorCommand * mass.mass * SimMath.StandardGravity / (qbar * _geo.wingArea);
            double wanted = _aero.SolveAlpha(normalForce, a, current);
            double alphaMax = SimMath.Lerp(_c.alphaLimitDeg, _c.alphaLimitGearDownDeg, gear) * SimMath.Deg2Rad;
            double alphaMin = _c.negativeAlphaLimitDeg * SimMath.Deg2Rad;
            AlphaLimiting = wanted > alphaMax;
            AlphaCommand = SimMath.Clamp(wanted, alphaMin, alphaMax);

            // Angle of attack to pitch rate, including the rate the flight path is already turning at.
            double pathRate = (ca * s.acceleration.z - sa * s.acceleration.x) / (speed * cb);
            double alphaError = AlphaCommand - a.alpha;
            // Never close on the target faster than the tail can stop. At low speed and high alpha this
            // airframe has little nose-down authority, and arriving too fast would overshoot into departure.
            double braking = 0.05 * qbar * _geo.wingArea * _geo.meanChord / mass.iyy;
            double closingLimit = Math.Sqrt(2 * braking * Math.Abs(alphaError));
            double alphaRate = SimMath.Clamp(_c.alphaBandwidth * response * alphaError, -closingLimit, closingLimit);
            double pitchRate = alphaRate - pathRate + tb * (a.p * ca + a.r * sa);
            double maxPitchRate = _c.maxPitchRateDeg * SimMath.Deg2Rad;
            pitchRate = SimMath.Clamp(pitchRate, -maxPitchRate, maxPitchRate);
            double pitchAcceleration = _c.pitchRateBandwidth * response * (pitchRate - a.q);

            // Roll and yaw are commanded about the velocity vector so that rolling at high alpha
            // does not swap angle of attack for sideslip.
            double rollRateStability = a.p * ca + a.r * sa;
            double yawRateStability = a.r * ca - a.p * sa;
            double rollCommand = SimMath.Clamp(input.roll, -1, 1) * MaxRollRate(s);
            // Stop a roll faster than it starts: release should feel like release.
            bool stopping = Math.Abs(rollCommand) < Math.Abs(rollRateStability);
            double rollAcceleration = _c.rollBandwidth * Math.Max(response, 0.55) * (stopping ? 1.5 : 1.0)
                * (rollCommand - rollRateStability);

            double betaCommand = -SimMath.Clamp(input.yaw, -1, 1) * _c.maxSideslipDeg * SimMath.Deg2Rad
                * (1 - 0.8 * SimMath.SmoothStep(250, 500, s.calibratedKnots));
            double lateral = (s.acceleration.y * cb - sb * (s.acceleration.x * ca + s.acceleration.z * sa)) / speed;
            double yawRate = lateral - _c.sideslipBandwidth * response * (betaCommand - a.beta);
            yawRate = SimMath.Clamp(yawRate, -0.8, 0.8);
            double yawAcceleration = _c.yawRateBandwidth * response * (yawRate - yawRateStability);

            double pDot = rollAcceleration * ca - yawAcceleration * sa;
            double rDot = rollAcceleration * sa + yawAcceleration * ca;

            // Moments needed for those accelerations: M = I w' + w x (I w + h).
            double hx = mass.ixx * a.p - mass.ixz * a.r + engineMomentum;
            double hy = mass.iyy * a.q;
            double hz = mass.izz * a.r - mass.ixz * a.p;
            double rollMoment = mass.ixx * pDot - mass.ixz * rDot + a.q * hz - a.r * hy;
            double pitchMoment = mass.iyy * pitchAcceleration + a.r * hx - a.p * hz - thrustMoment;
            double yawMoment = mass.izz * rDot - mass.ixz * pDot + a.p * hy - a.q * hx;

            double force = qbar * _geo.wingArea;
            SurfacePositions result = current;
            result.elevator = SolveElevator(a, current, pitchMoment / (force * _geo.meanChord));
            SolveLateral(a, current, rollMoment / (force * _geo.wingSpan), yawMoment / (force * _geo.wingSpan),
                out result.aileron, out result.rudder);
            return result;
        }

        private double SolveElevator(in AeroState a, in SurfacePositions current, double wantedCm)
        {
            const double Probe = 6.0;
            SurfacePositions trial = current;
            double limit = _act.elevatorLimit;
            double centre = SimMath.Clamp(current.elevator, -limit + Probe, limit - Probe);

            trial.elevator = centre - Probe;
            _aero.Evaluate(a, trial, out AeroCoefficients up);
            trial.elevator = centre + Probe;
            _aero.Evaluate(a, trial, out AeroCoefficients down);
            // Tail power collapses at extreme alpha; the floor keeps the demand finite so it saturates instead.
            double slope = Math.Min((down.cm - up.cm) / (2 * Probe), -0.0015);

            double elevator = current.elevator;
            for (int i = 0; i < 2; i++)
            {
                trial.elevator = elevator;
                _aero.Evaluate(a, trial, out AeroCoefficients c);
                elevator = SimMath.Clamp(elevator + (wantedCm - c.cm) / slope, -limit, limit);
            }

            return elevator;
        }

        private void SolveLateral(in AeroState a, in SurfacePositions current, double wantedCl, double wantedCn,
            out double aileron, out double rudder)
        {
            SurfacePositions neutral = current;
            neutral.aileron = 0;
            neutral.rudder = 0;
            _aero.Evaluate(a, neutral, out AeroCoefficients c);
            _aero.EvaluateLateralControlPower(a, out LateralControlPower k);

            double cl = wantedCl - c.cl;
            double cn = wantedCn - c.cn;
            double clA = Math.Min(k.clAileron, -0.0003);
            double cnR = Math.Min(k.cnRudder, -0.0002);
            double determinant = clA * cnR - k.clRudder * k.cnAileron;
            if (determinant < 6e-8)
            {
                determinant = 6e-8;
            }

            aileron = (cl * cnR - k.clRudder * cn) / determinant;
            rudder = (clA * cn - k.cnAileron * cl) / determinant;

            // If one surface saturates, re-solve the other so the remaining axis still behaves.
            double rudderLimited = SimMath.Clamp(rudder, -_act.rudderLimit, _act.rudderLimit);
            if (rudderLimited != rudder)
            {
                aileron = (cl - k.clRudder * rudderLimited) / clA;
            }

            double aileronLimited = SimMath.Clamp(aileron, -_act.aileronLimit, _act.aileronLimit);
            if (aileronLimited != aileron)
            {
                rudderLimited = SimMath.Clamp((cn - k.cnAileron * aileronLimited) / cnR, -_act.rudderLimit, _act.rudderLimit);
            }

            aileron = aileronLimited;
            rudder = rudderLimited;
        }

        private SurfacePositions GroundLaw(in ControlSensors s, in PilotInput input)
        {
            SurfacePositions r = default;

            // Rotation: direct stick to stabilator with rate damping, easing off before a tail strike.
            double pitchDeg = s.pitch * SimMath.Rad2Deg;
            double pull = SimMath.Clamp(input.pitch, -1, 1);
            if (pull > 0)
            {
                pull *= 1 - SimMath.SmoothStep(_c.tailStrikePitchDeg - 5, _c.tailStrikePitchDeg, pitchDeg);
            }

            double overshoot = Math.Max(0, pitchDeg - (_c.tailStrikePitchDeg - 1.5));
            r.elevator = -_act.elevatorLimit * pull + 0.55 * s.aero.q * SimMath.Rad2Deg + 4 * overshoot;
            r.aileron = -_act.aileronLimit * SimMath.Clamp(input.roll, -1, 1) * 0.6 + 0.3 * s.aero.p * SimMath.Rad2Deg;
            r.rudder = -_act.rudderLimit * GroundYaw;
            return r;
        }

        private double Steer(in ControlSensors s, in PilotInput input, double dt)
        {
            double pedal = SimMath.Clamp(input.yaw, -1, 1);
            if (!input.runwayAssist || !s.weightOnWheels || s.groundSpeed < Taxiing)
            {
                _runwayHeadingHeld = false;
                double damping = SimMath.SmoothStep(15, 40, s.groundSpeed) * 1.2 * s.aero.r;
                return SimMath.Clamp(pedal - damping, -1, 1);
            }

            if (!_runwayHeadingHeld)
            {
                _runwayHeadingHeld = true;
                _runwayHeading = s.heading;
            }

            // The pedals turn the heading that is kept, as fast as the wheels can take it.
            double rate = pedal * SidewaysOnWheels / s.groundSpeed;
            double error = SimMath.WrapPi(_runwayHeading - s.heading), next = error + rate * dt;
            if (Math.Abs(next) < Math.Max(MostLead, Math.Abs(error)))
            {
                error = next;
            }

            _runwayHeading = s.heading + error;
            return SimMath.Clamp(6.0 * error - 2.5 * (s.aero.r - rate), -1, 1);
        }

        private double MaxRollRate(in ControlSensors s)
        {
            double alphaDeg = Math.Abs(s.aero.alpha) * SimMath.Rad2Deg;
            double clean = _c.maxRollRateDeg * SimMath.Lerp(0.38, 1.0, SimMath.SmoothStep(2500, 14000, s.aero.dynamicPressure));
            double rate = SimMath.Lerp(clean, Math.Min(clean, _c.maxRollRateGearDownDeg), s.gearPosition);
            // Rolling hard at high alpha feeds inertia coupling, so the real aircraft limits it too.
            rate *= 1 - 0.72 * SimMath.SmoothStep(11, 25, alphaDeg);
            return rate * SimMath.Deg2Rad;
        }

        private static double FlightPathHoldLoadFactor(in ControlSensors s)
        {
            double cg = Math.Cos(s.gamma);
            double cr = Math.Cos(s.roll);
            // Up to about 65 degrees of bank, supply the extra lift that keeps the turn level.
            // Beyond that, fade to simply not pitching, so knife-edge and inverted flight feel neutral.
            double level = cg / Math.Max(cr, 0.35);
            double steep = SimMath.SmoothStep(65, 85, Math.Abs(s.roll) * SimMath.Rad2Deg);
            return SimMath.Lerp(level, cg * cr, steep);
        }

        // Manoeuvring leading-edge flap schedule published with NASA TP-1538.
        private double LeadingEdgeSchedule(in ControlSensors s, double dt)
        {
            if (s.weightOnWheels)
            {
                _leadingEdgeLag = 0;
                return -2;
            }

            double alphaDeg = s.aero.alpha * SimMath.Rad2Deg;
            _leadingEdgeLag += (alphaDeg - _leadingEdgeLag) * Math.Min(1, 7.25 * dt);
            double filtered = 2 * alphaDeg - _leadingEdgeLag;
            double compressibility = s.staticPressure > 0 ? 9.05 * s.aero.dynamicPressure / s.staticPressure : 0;
            return SimMath.Clamp(1.38 * filtered - compressibility + 1.45, 0, _act.leadingEdgeLimit);
        }
    }
}
