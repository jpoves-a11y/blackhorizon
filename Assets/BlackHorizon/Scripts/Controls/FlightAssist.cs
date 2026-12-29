using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>What the player asks of the assisted pilot in one frame.</summary>
    public struct AssistDemand
    {
        /// <summary>Joystick, -1..1: sideways turns, positive pull climbs.</summary>
        public double turn;
        public double pull;
        /// <summary>A finger points at the view.</summary>
        public bool pointing;
        /// <summary>The place it touched, as a direction in the world.</summary>
        public Vec3d place;
        /// <summary>Where it leads while it rests there.</summary>
        public Vec3d direction;

        public bool Stick => turn != 0 || pull != 0;
    }

    /// <summary>
    /// The pilot behind the assisted scheme. The player says where to go, with the joystick or by touching the place;
    /// this class moves the same stick a human would to make the flight path go there. It has no access to the
    /// physics beyond that stick, so an assisted aircraft can do nothing an unassisted one cannot.
    /// </summary>
    public sealed class FlightAssist
    {
        private const double G = SimMath.StandardGravity;
        private const double TurnGain = 1.15;
        private const double MaxAssistLoad = 6.5;
        private const double RotationPitch = 10 * SimMath.Deg2Rad;
        private const double ClimbOutGamma = 9 * SimMath.Deg2Rad;
        private const double ClimbOutHeightFt = 1500;
        /// <summary>A shorter touch is a tap and means "fly there". A longer one leads the aircraft while it lasts.</summary>
        private const double TapSeconds = 0.35;
        /// <summary>After letting go, the path is given this long to stop bending before it is held.</summary>
        private const double SettleSeconds = 0.3;
        private const double LevelBank = 4 * SimMath.Deg2Rad;
        private const double SteepestDive = -60 * SimMath.Deg2Rad;
        private const double LoopEntry = 55 * SimMath.Deg2Rad;
        private const double LoopKnots = 255;

        private readonly ControlConfigView _limits;
        private readonly PathGuard _guard = new PathGuard();
        private double _holdTrack;
        private double _holdGamma;
        private double _settling;
        private bool _rollingOut;
        private double _pointed;
        private Vec3d _place;
        private Vec3d _pointedAt;
        private bool _wasOnGround;
        private bool _climbingOut;
        private bool _looping;

        /// <summary>Unit vector the flight path is being steered towards, north-east-down.</summary>
        public Vec3d Target { get; private set; } = new Vec3d(1, 0, 0);
        /// <summary>True while terrain ahead is overriding the player.</summary>
        public bool AvoidingTerrain { get; private set; }
        /// <summary>True while the aircraft is on its way to where the player tapped.</summary>
        public bool Travelling { get; private set; }

        public FlightAssist(AircraftConfig config)
        {
            _limits = new ControlConfigView(config.control, config.mass.emptyKg);
        }

        public void Reset(in RigidState state, bool onGround)
        {
            _wasOnGround = onGround;
            _climbingOut = _looping = false;
            AvoidingTerrain = false;
            Hold(state, onGround);
        }

        /// <summary>Keeps flying the way the aircraft is going now, wings level.</summary>
        public void Hold(in RigidState state, bool onGround)
        {
            _pointed = _settling = 0;
            Travelling = false;
            _rollingOut = !onGround;
            Vec3d v = state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y);
            if (onGround || horizontal < 5)
            {
                state.attitude.ToEuler(out _, out _, out _holdTrack);
                _holdGamma = 0;
                return;
            }

            _holdTrack = Math.Atan2(v.y, v.x);
            _holdGamma = Settled(Math.Atan2(-v.z, horizontal), landing: false);
        }

        public void Update(in RigidState state, in FlightTelemetry t, IGroundModel ground, in AssistDemand demand,
            ref PilotInput input, double dt)
        {
            if (t.weightOnWheels)
            {
                Roll(state, t, demand, ref input);
                _wasOnGround = true;
                return;
            }

            if (_wasOnGround)
            {
                _wasOnGround = false;
                Hold(state, onGround: false);
                _climbingOut = input.throttle > 0.5;
            }

            double landing = PathGuard.Landing(t, input.gearDown);
            Listen(demand, t, landing > 0.5, dt);
            input.turnCompensation = 0;
            input.runwayAssist = false;
            input.yaw = 0;

            double track = HeldTrack(t), gamma = HeldGamma(t, landing > 0.5, dt);
            if (_pointed > 0)
            {
                track = Math.Atan2(_pointedAt.y, _pointedAt.x);
                gamma = Math.Asin(SimMath.Clamp(-_pointedAt.z, -1, 1));
            }

            // The joystick sets how tight the turn is, and the bank is whatever that takes.
            double sideways = demand.turn * Math.Tan(MaxBank(t, landing));
            double bank = Math.Atan(sideways);
            double ahead = demand.turn != 0
                ? 5 * G * sideways / Math.Max(40, state.velocity.Magnitude)
                : SimMath.WrapPi(track - t.track);
            _guard.Update(state, t, ground, ahead, SpareLoad(t), input);
            AvoidingTerrain = _guard.ForTerrain && demand.pull == 0 && _guard.Lowest > gamma + 0.02;
            gamma = SimMath.Clamp(gamma, _guard.Lowest, _guard.Highest);
            Target = Direction(track, gamma);

            double leaning = BankAcrossPath(state, t);
            if (Loops(demand, t, leaning, input.gearDown))
            {
                Loop(demand, t, ref input);
            }
            else if (demand.Stick && Math.Abs(leaning) < 1.75 && Math.Abs(t.gamma) < 1.25)
            {
                FlyByStick(demand, bank, track, gamma, leaning, landing, state, t, ref input);
            }
            else
            {
                FlyTowards(Target, state, t, ref input);
            }
        }

        // Turns touches and joystick into something to hold on to once the player lets go.
        private void Listen(in AssistDemand demand, in FlightTelemetry t, bool landing, double dt)
        {
            if (demand.Stick)
            {
                _pointed = 0;
                Travelling = false;
                _rollingOut |= demand.turn != 0;
                if (demand.pull != 0)
                {
                    _climbingOut = false;
                    _settling = SettleSeconds;
                }
            }
            else if (demand.pointing)
            {
                _climbingOut = Travelling = false;
                _pointed += Math.Max(dt, 1e-6);
                _place = demand.place.Normalized;
                _pointedAt = Vec3d.Lerp(_place, demand.direction, SimMath.SmoothStep(TapSeconds, 2 * TapSeconds, _pointed)).Normalized;
            }
            else if (_pointed > 0)
            {
                if (_pointed < TapSeconds)
                {
                    _holdTrack = Math.Atan2(_place.y, _place.x);
                    _holdGamma = Settled(Math.Asin(SimMath.Clamp(-_place.z, -1, 1)), landing);
                    _rollingOut = false;
                    _settling = 0;
                    Travelling = true;
                }
                else
                {
                    _rollingOut = true;
                    _settling = SettleSeconds;
                }

                _pointed = 0;
            }
            else if (Travelling)
            {
                Travelling = Math.Abs(SimMath.WrapPi(_holdTrack - t.track)) > 0.03 || Math.Abs(t.roll) > 0.1;
            }
        }

        // Letting go near level means level. On approach it must not break the descent the player just set up.
        private static double Settled(double gamma, bool landing) => landing ? SimMath.Clamp(gamma, -0.1, 0.35)
            : Math.Abs(gamma) < 3.5 * SimMath.Deg2Rad ? 0 : SimMath.Clamp(gamma, -0.35, 0.6);

        // Rolling level takes a moment in which the aircraft still turns. The course is the one it ends up on.
        private double HeldTrack(in FlightTelemetry t)
        {
            if (_rollingOut)
            {
                _holdTrack = t.track;
                _rollingOut = Math.Abs(t.roll) > LevelBank;
            }

            return _holdTrack;
        }

        private double HeldGamma(in FlightTelemetry t, bool landing, double dt)
        {
            if (_settling > 0)
            {
                _settling -= dt;
                _holdGamma = Settled(t.gamma, landing);
            }

            if (!_climbingOut)
            {
                return _holdGamma;
            }

            double remaining = ClimbOutHeightFt - t.radarAltitudeFt;
            if (remaining < 20)
            {
                _climbingOut = false;
                _holdGamma = 0;
            }

            return SimMath.Clamp(remaining * 0.0006, 0, 1) * ClimbOutGamma;
        }

        private static Vec3d Direction(double track, double gamma) => new Vec3d(
            Math.Cos(gamma) * Math.Cos(track), Math.Cos(gamma) * Math.Sin(track), -Math.Sin(gamma));

        /// <summary>Load beyond level flight that the assisted pilot asks for at this speed, in g.</summary>
        private double SpareLoad(in FlightTelemetry t) => Math.Min(_limits.MostLoad(t.gear) - 1,
            MaxAssistLoad * SimMath.SmoothStep(110, 380, t.calibratedKnots));

        private double MaxBank(in FlightTelemetry t, double landing) => SimMath.Lerp(
            Math.Min(76 * SimMath.Deg2Rad, Math.Atan(Math.Max(0.6, SpareLoad(t)))), 35 * SimMath.Deg2Rad, landing);

        // Angle between the wings' lift and the vertical plane of the flight path, positive leaning right.
        private static double BankAcrossPath(in RigidState state, in FlightTelemetry t)
        {
            Vec3d path = Direction(t.track, t.gamma);
            var right = new Vec3d(-Math.Sin(t.track), Math.Cos(t.track), 0);
            Vec3d lift = state.attitude.Rotate(new Vec3d(0, 0, -1));
            return Math.Atan2(Vec3d.Dot(lift, right), Vec3d.Dot(lift, Vec3d.Cross(right, path)));
        }

        /// <summary>
        /// The joystick: sideways sets the bank, up and down the load. An axis left in the middle keeps the path it has,
        /// so pushing sideways alone gives a level turn.
        /// </summary>
        private void FlyByStick(in AssistDemand demand, double bank, double track, double gamma, double leaning, double landing,
            in RigidState state, in FlightTelemetry t, ref PilotInput input)
        {
            // Load that one radian of path error asks for.
            double gain = TurnGain * Math.Max(40, state.velocity.Magnitude) / G;
            double most = SimMath.Lerp(Math.Max(1.6, 1 + SpareLoad(t)), 1.5, landing);
            double steady = Math.Cos(t.gamma);
            double lowest = steady + (Math.Max(_guard.Lowest, SteepestDive) - t.gamma) * gain;
            double highest = Math.Max(lowest, steady + (_guard.Highest - t.gamma) * gain);
            if (demand.turn == 0)
            {
                bank = SimMath.Clamp(Math.Atan(SimMath.WrapPi(track - t.track) * gain * steady), -0.5, 0.5);
            }

            // Lift that keeps the aircraft off the ground is not spent on turning.
            double room = Math.Acos(SimMath.Clamp(lowest / most, 0, 1));
            double error = SimMath.WrapPi(SimMath.Clamp(bank, -room, room) - leaning);

            double lean = Math.Max(Math.Cos(leaning), 0.25);
            double load = steady / lean;
            if (demand.pull > 0)
            {
                load += demand.pull * (most - 1);
            }
            else if (demand.pull < 0)
            {
                load += demand.pull * SimMath.Lerp(2, 0.5, landing);
            }
            else
            {
                load += (gamma - t.gamma) * gain / lean;
            }

            AvoidingTerrain |= _guard.ForTerrain && demand.pull < 0 && lowest / lean > load + 0.05;
            load = Math.Min(SimMath.Clamp(load, lowest / lean, highest / lean), most);
            Command(load, error, state, t, ref input);
        }

        // Beyond this the bank means nothing any more: up and over, with the joystick straight on the controls.
        private bool Loops(in AssistDemand demand, in FlightTelemetry t, double leaning, bool gearDown)
        {
            bool upright = Math.Abs(leaning) < 0.5 * Math.PI;
            if (!_looping)
            {
                _looping = !gearDown && upright && demand.pull > 0.35 && t.gamma > LoopEntry && t.calibratedKnots > LoopKnots;
                return _looping;
            }

            bool complete = upright && t.gamma > -1.05 && t.gamma < 0.7;
            bool tooLow = !upright && t.gamma > -0.8 && t.gamma < _guard.Lowest;
            if (demand.pull < 0.2 || gearDown || complete || tooLow)
            {
                // Out of it on the course it has now, forwards or back.
                _looping = _rollingOut = false;
                _holdTrack = t.track;
            }

            return _looping;
        }

        private void Loop(in AssistDemand demand, in FlightTelemetry t, ref PilotInput input)
        {
            double pull = t.gamma < _guard.Lowest ? 1 : demand.pull;
            input.roll = 0.5 * demand.turn;
            input.pitch = _limits.StickForLoad(1 + pull * Math.Max(0.6, SpareLoad(t)), t.gear);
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

            double turn = Math.Min(TurnGain * angle * speed, Math.Max(0.1, SpareLoad(t)) * G);
            Vec3d bend = across * turn;
            // Pushing hard is unpleasant and rolling inverted to dive is startling: keep the wings up.
            bend.z = Math.Min(bend.z, 0.75 * G);

            Vec3d lift = bend + new Vec3d(0, 0, -G);
            lift -= path * Vec3d.Dot(lift, path);
            lift = SpareTheGround(lift, path, speed, t);

            Vec3d up = state.attitude.Rotate(new Vec3d(0, 0, -1));
            up = (up - path * Vec3d.Dot(up, path)).Normalized;
            Vec3d right = Vec3d.Cross(path, up);
            double liftLoad = lift.Magnitude / G;
            double bankError = Math.Atan2(Vec3d.Dot(lift, right), Vec3d.Dot(lift, up))
                * SimMath.SmoothStep(0.08, 0.4, liftLoad);
            Command(liftLoad * Math.Max(0, Math.Cos(bankError)), bankError, state, t, ref input);
        }

        // Lift that keeps the aircraft off the ground is not spent on turning.
        private Vec3d SpareTheGround(in Vec3d lift, in Vec3d path, double speed, in FlightTelemetry t)
        {
            double lowest = Math.Cos(t.gamma) + (_guard.Lowest - t.gamma) * TurnGain * speed / G;
            var right = new Vec3d(-Math.Sin(t.track), Math.Cos(t.track), 0);
            Vec3d rise = Vec3d.Cross(right, path);
            double up = Vec3d.Dot(lift, rise) / G, most = 1 + Math.Max(0.1, SpareLoad(t));
            if (up >= lowest)
            {
                return lift;
            }

            up = Math.Min(lowest, most);
            double room = Math.Sqrt(Math.Max(0, most * most - up * up));
            return (rise * up + right * SimMath.Clamp(Vec3d.Dot(lift, right) / G, -room, room)) * G;
        }

        private void Command(double load, double bankError, in RigidState state, in FlightTelemetry t, ref PilotInput input)
        {
            // While the bank is far off, pulling would bend the path the wrong way.
            load = SimMath.Lerp(load, Math.Min(load, 1), SimMath.SmoothStep(0.6, 1.4, Math.Abs(bankError)));
            input.roll = SimMath.Clamp(0.62 * bankError - 0.10 * state.angularVelocity.x, -0.75, 0.75);
            input.pitch = _limits.StickForLoad(load, t.gear);
        }

        // On the wheels: steer, lift off when fast enough, lower the nose after landing.
        private void Roll(in RigidState state, in FlightTelemetry t, in AssistDemand demand, ref PilotInput input)
        {
            AvoidingTerrain = _looping = false;
            input.runwayAssist = true;
            input.turnCompensation = 0;
            input.roll = 0;
            input.pitch = 0;
            input.yaw = 0.8 * demand.turn;
            if (demand.pointing && t.groundSpeedKnots < 60)
            {
                double bearing = Math.Atan2(demand.direction.y, demand.direction.x);
                input.yaw = SimMath.Clamp(SimMath.WrapPi(bearing - t.heading) * 2.2, -1, 1);
            }

            double rotate = 138 * Math.Sqrt((_limits.EmptyMass + t.fuelKg) / 10360);
            double lift = SimMath.Clamp((RotationPitch - t.pitch) * 6, 0, 0.8);
            if (input.throttle > 0.5 && t.calibratedKnots > rotate)
            {
                input.pitch = lift;
            }
            else if (demand.pull > 0)
            {
                input.pitch = Math.Min(demand.pull, lift);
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

            public double MostLoad(double gear) => SimMath.Lerp(_c.maxLoadFactor, _c.maxLoadFactorGearDown, gear);

            public double StickForLoad(double load, double gear)
            {
                double max = MostLoad(gear);
                double min = SimMath.Lerp(_c.minLoadFactor, _c.minLoadFactorGearDown, gear);
                double stick = load >= 1 ? (load - 1) / (max - 1) : (load - 1) / (1 - min);
                return SimMath.Clamp(stick, -1, 1);
            }
        }
    }
}
