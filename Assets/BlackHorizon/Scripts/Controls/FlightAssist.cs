using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// The pilot behind the touch-assisted scheme. The player says where to go; this class moves the
    /// same stick a human would to make the flight path point there. It has no access to the physics
    /// beyond that stick, so an assisted aircraft can do nothing an unassisted one cannot.
    /// </summary>
    public sealed class FlightAssist
    {
        private const double G = SimMath.StandardGravity;
        private const double TurnGain = 1.15;
        private const double MaxAssistLoad = 6.5;
        /// <summary>Flare height at a normal approach speed; it grows with speed.</summary>
        private const double FlareHeight = 9;
        private const double FlareSpeed = 70;
        private const double RotationPitch = 10 * SimMath.Deg2Rad;
        private const double ClimbOutGamma = 9 * SimMath.Deg2Rad;
        private const double ClimbOutHeightFt = 1500;
        private const double TerrainMargin = 35;
        /// <summary>Seconds ahead at which the ground is checked: dense nearby, far enough for a mountain wall.</summary>
        private static readonly double[] LookAhead = { 0.5, 1, 1.5, 2, 2.6, 3.3, 4.1, 5, 6.2, 7.6, 9.2, 11, 13.5 };

        private readonly ControlConfigView _limits;
        private double _holdTrack;
        private double _holdGamma;
        private bool _wasPointing;
        private bool _wasOnGround;
        private bool _climbingOut;

        /// <summary>Unit vector the flight path is being steered towards, north-east-down.</summary>
        public Vec3d Target { get; private set; } = new Vec3d(1, 0, 0);
        /// <summary>True while terrain ahead is overriding the player.</summary>
        public bool AvoidingTerrain { get; private set; }
        public bool Flaring { get; private set; }

        public FlightAssist(AircraftConfig config)
        {
            _limits = new ControlConfigView(config.control, config.mass.emptyKg);
        }

        public void Reset(in RigidState state, bool onGround)
        {
            _wasPointing = false;
            _wasOnGround = onGround;
            _climbingOut = false;
            AvoidingTerrain = Flaring = false;
            Hold(state, onGround);
        }

        /// <summary>Keeps flying the way the aircraft is going now.</summary>
        public void Hold(in RigidState state, bool onGround)
        {
            Vec3d v = state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y);
            if (onGround || horizontal < 5)
            {
                state.attitude.ToEuler(out _, out _, out _holdTrack);
                _holdGamma = 0;
                return;
            }

            _holdTrack = Math.Atan2(v.y, v.x);
            double gamma = Math.Atan2(-v.z, horizontal);
            // Letting go near level means level.
            _holdGamma = Math.Abs(gamma) < 3.5 * SimMath.Deg2Rad ? 0 : SimMath.Clamp(gamma, -0.35, 0.6);
        }

        public void Update(in RigidState state, in FlightTelemetry t, IGroundModel ground, bool pointing,
            in Vec3d direction, ref PilotInput input, double dt)
        {
            if (t.weightOnWheels)
            {
                Roll(state, t, pointing, direction, ref input);
                _wasOnGround = true;
                _wasPointing = pointing;
                return;
            }

            if (_wasOnGround)
            {
                _wasOnGround = false;
                Hold(state, onGround: false);
                _climbingOut = input.throttle > 0.5;
            }

            if (pointing)
            {
                _climbingOut = false;
            }
            else if (_wasPointing)
            {
                Hold(state, onGround: false);
                if (input.gearDown)
                {
                    // On approach, letting go must not break the descent the player just set up.
                    _holdGamma = SimMath.Clamp(t.gamma, -0.1, 0.35);
                }
            }

            _wasPointing = pointing;
            Vec3d wanted = pointing ? direction.Normalized : HeldDirection(t, dt);
            if (pointing && input.gearDown)
            {
                wanted = LimitDescent(wanted, 8 * SimMath.Deg2Rad);
            }

            wanted = Flare(wanted, t, input);
            wanted = ClearTerrain(wanted, state, t, ground, input.gearDown);
            Target = wanted;
            FlyTowards(wanted, state, t, ref input);
        }

        private Vec3d HeldDirection(in FlightTelemetry t, double dt)
        {
            double gamma = _holdGamma;
            if (_climbingOut)
            {
                double remaining = ClimbOutHeightFt - t.radarAltitudeFt;
                gamma = SimMath.Clamp(remaining * 0.0006, 0, 1) * ClimbOutGamma;
                if (remaining < 20)
                {
                    _climbingOut = false;
                    _holdGamma = 0;
                }
            }

            return Direction(_holdTrack, gamma);
        }

        private static Vec3d Direction(double track, double gamma) => new Vec3d(
            Math.Cos(gamma) * Math.Cos(track), Math.Cos(gamma) * Math.Sin(track), -Math.Sin(gamma));

        private static Vec3d LimitDescent(in Vec3d d, double steepest)
        {
            double limit = Math.Sin(steepest);
            if (d.z <= limit)
            {
                return d;
            }

            double horizontal = Math.Max(1e-6, Math.Sqrt(d.x * d.x + d.y * d.y));
            double scale = Math.Cos(steepest) / horizontal;
            return new Vec3d(d.x * scale, d.y * scale, limit);
        }

        // Rounds out the last metres so that pointing at the runway ends in a landing and not in a hole.
        private Vec3d Flare(in Vec3d wanted, in FlightTelemetry t, in PilotInput input)
        {
            double height = t.radarAltitudeFt * SimMath.FeetToMetres;
            double start = FlareHeight * Math.Max(1, t.groundSpeedKnots * SimMath.KnotsToMs / FlareSpeed);
            Flaring = input.gearDown && input.throttle < 0.6 && height < start && wanted.z > 0;
            if (!Flaring)
            {
                return wanted;
            }

            double gamma = SimMath.Lerp(0.6, 2.7, SimMath.Clamp01(height / start)) * SimMath.Deg2Rad;
            return LimitDescent(wanted, gamma);
        }

        // Looks at the ground ahead, both where the aircraft is going and where the player wants to go, and raises
        // the target as far as needed to pass over it.
        private Vec3d ClearTerrain(in Vec3d wanted, in RigidState state, in FlightTelemetry t, IGroundModel ground, bool gearDown)
        {
            AvoidingTerrain = false;
            Vec3d v = state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y);
            if (gearDown || horizontal < 40)
            {
                return wanted;
            }

            double track = Math.Atan2(v.y, v.x);
            double wantedTrack = Math.Atan2(wanted.y, wanted.x);
            // A turn takes time: look no further round than the aircraft can get.
            double turn = SimMath.Clamp(SimMath.WrapPi(wantedTrack - track), -0.7, 0.7);
            double needed = Math.Max(ClimbNeeded(state, ground, horizontal, track, 0),
                ClimbNeeded(state, ground, horizontal, track, turn));
            double wantedGamma = Math.Asin(SimMath.Clamp(-wanted.z, -1, 1));
            if (needed <= wantedGamma)
            {
                return wanted;
            }

            AvoidingTerrain = needed > wantedGamma + 0.02;
            return Direction(wantedTrack, Math.Min(needed, 1.15));
        }

        // Steepest climb angle that any point ahead asks for. The path cannot bend at once, so the distance
        // covered during the pull does not count.
        private static double ClimbNeeded(in RigidState state, IGroundModel ground, double speed, double track, double turn)
        {
            const double PullSeconds = 1.3;
            double steepest = -1.5;
            foreach (double seconds in LookAhead)
            {
                double heading = track + turn * Math.Min(1, seconds / 5);
                double distance = speed * seconds;
                double height = ground.Elevation(state.position.x + Math.Cos(heading) * distance,
                    state.position.y + Math.Sin(heading) * distance);
                double rise = height + TerrainMargin - state.Altitude;
                double usable = speed * Math.Max(seconds - PullSeconds, 0.3 * seconds);
                steepest = Math.Max(steepest, Math.Atan2(rise, rise > 0 ? usable : distance));
            }

            return steepest;
        }

        /// <summary>
        /// Finds the lift vector that bends the flight path onto the target, banks to put lift there and
        /// pulls the matching load. Coordinated turns, wings-level recoveries and shallow corrections all
        /// come out of the same few lines.
        /// </summary>
        private void FlyTowards(in Vec3d wanted, in RigidState state, in FlightTelemetry t, ref PilotInput input)
        {
            Vec3d velocity = state.velocity;
            double speed = Math.Max(velocity.Magnitude, 40);
            Vec3d path = velocity / speed;

            double cos = SimMath.Clamp(Vec3d.Dot(path, wanted), -1, 1);
            double angle = Math.Acos(cos);
            Vec3d across = wanted - path * cos;
            across = across.Magnitude > 1e-6 ? across.Normalized : Vec3d.Zero;

            double available = Math.Max(1.1, MaxAssistLoad * SimMath.SmoothStep(110, 380, t.calibratedKnots) + 1);
            double turn = Math.Min(TurnGain * angle * speed, (available - 1) * G);
            Vec3d bend = across * turn;
            // Pushing hard is unpleasant and rolling inverted to dive is startling: keep the wings up.
            bend.z = Math.Min(bend.z, 0.75 * G);

            Vec3d lift = bend + new Vec3d(0, 0, -G);
            lift -= path * Vec3d.Dot(lift, path);

            Vec3d up = state.attitude.Rotate(new Vec3d(0, 0, -1));
            up = (up - path * Vec3d.Dot(up, path)).Normalized;
            Vec3d right = Vec3d.Cross(path, up);
            double liftLoad = lift.Magnitude / G;
            double bankError = Math.Atan2(Vec3d.Dot(lift, right), Vec3d.Dot(lift, up))
                * SimMath.SmoothStep(0.08, 0.4, liftLoad);

            double load = liftLoad * Math.Max(0, Math.Cos(bankError));
            // While the bank is far off, pulling would bend the path the wrong way.
            load = SimMath.Lerp(load, Math.Min(load, 1), SimMath.SmoothStep(0.6, 1.4, Math.Abs(bankError)));

            input.turnCompensation = 0;
            input.runwayAssist = false;
            input.yaw = 0;
            input.roll = SimMath.Clamp(0.62 * bankError - 0.10 * state.angularVelocity.x, -0.75, 0.75);
            input.pitch = _limits.StickForLoad(load, t.gear);
        }

        // On the wheels: steer towards the finger, lift off when fast enough, lower the nose after landing.
        private void Roll(in RigidState state, in FlightTelemetry t, bool pointing, in Vec3d direction, ref PilotInput input)
        {
            AvoidingTerrain = Flaring = false;
            input.runwayAssist = true;
            input.turnCompensation = 0;
            input.roll = 0;
            input.yaw = 0;
            input.pitch = 0;
            if (pointing && t.groundSpeedKnots < 60)
            {
                double bearing = Math.Atan2(direction.y, direction.x);
                input.yaw = SimMath.Clamp(SimMath.WrapPi(bearing - t.heading) * 2.2, -1, 1);
            }

            double rotate = 138 * Math.Sqrt((_limits.EmptyMass + t.fuelKg) / 10360);
            bool takingOff = input.throttle > 0.5;
            if (takingOff && t.calibratedKnots > rotate)
            {
                input.pitch = SimMath.Clamp((RotationPitch - t.pitch) * 6, 0, 0.8);
            }

            Hold(state, onGround: true);
            Target = Direction(_holdTrack, 0);
        }

        /// <summary>Converts a load factor into the stick position the flight control computer expects.</summary>
        private readonly struct ControlConfigView
        {
            private readonly FlightControlConfig _c;
            public readonly double EmptyMass;

            public ControlConfigView(FlightControlConfig c, double emptyMass)
            {
                _c = c;
                EmptyMass = emptyMass;
            }

            public double StickForLoad(double load, double gear)
            {
                double max = SimMath.Lerp(_c.maxLoadFactor, _c.maxLoadFactorGearDown, gear);
                double min = SimMath.Lerp(_c.minLoadFactor, _c.minLoadFactorGearDown, gear);
                double stick = load >= 1 ? (load - 1) / (max - 1) : (load - 1) / (1 - min);
                return SimMath.Clamp(stick, -1, 1);
            }
        }
    }
}
