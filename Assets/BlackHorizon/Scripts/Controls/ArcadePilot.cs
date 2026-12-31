using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>What the player asks of the arcade scheme in one frame.</summary>
    public struct ArcadeDemand
    {
        /// <summary>-1..1, positive to the right. How far out says how tight.</summary>
        public double turn;
        /// <summary>-1..1, positive raises the nose. How far out says how fast.</summary>
        public double climb;
        /// <summary>The player's setting for how quick the aircraft turns, 1 is normal.</summary>
        public double agility;
        /// <summary>Change of speed along the path, m/s^2.</summary>
        public double acceleration;
        /// <summary>The player holds the brake.</summary>
        public bool braking;
        /// <summary>Nobody is there to steer: it levels off, wherever it was pointed before.</summary>
        public bool level;
        /// <summary>The player wants a turn to go on as well when the joystick is let go.</summary>
        public bool keepsTurning;

        public bool Steering => turn != 0 || climb != 0;

        /// <summary>
        /// Reads a joystick. Half of the art is what it leaves out: a thumb never moves exactly sideways, so the lesser
        /// direction only counts when it is meant, and the rim is all the way in every direction. Up and down has to be meant
        /// more clearly, because the nose stays where a careless turn has left it.
        /// </summary>
        /// <param name="landing">0 in flight to 1 on the way to the runway, where small corrections in both directions count.</param>
        public static ArcadeDemand From(double right, double pull, ControlSettings settings, double landing)
        {
            double wedge = 0.25 * (1 - landing), upDown = 0.42 * (1 - landing);
            double travel = Math.Min(1, Math.Sqrt(right * right + pull * pull));
            double longer = Math.Max(Math.Abs(right), Math.Abs(pull));
            double x = longer > 1e-6 ? right * travel / longer : 0, y = longer > 1e-6 ? pull * travel / longer : 0;
            // The answer is a rate and not a twitch, so half of the usual softness around the middle is enough.
            double zone = settings.stickDeadZone, curve = 0.5 * settings.stickCurve;
            return new ArcadeDemand
            {
                turn = SimMath.Expo(SimMath.DeadZone(x, zone + wedge * Math.Abs(y)), curve),
                climb = SimMath.Expo(SimMath.DeadZone(y, zone + upDown * Math.Abs(x)), curve),
                agility = settings.stickSensitivity,
                keepsTurning = settings.keepTurning,
            };
        }
    }

    /// <summary>
    /// The pilot behind the arcade scheme. The joystick moves where the aircraft points: sideways it turns, up and down it raises
    /// and lowers the nose. Let go, the aircraft flies on the way it points, up, down or level, and only its wings come level.
    /// This class flies it there with the same controls a pilot has, and asks the simulation for the <see cref="PathHelp"/>
    /// that wings and engine cannot give, so that a turn is quick at any speed and costs neither height nor speed. Only an
    /// aircraft that is too slow to fly falls, and flies again once it is fast enough.
    /// </summary>
    public sealed class ArcadePilot
    {
        private const double G = SimMath.StandardGravity;
        /// <summary>Full joystick turns the flight path this fast.</summary>
        private const double TurnRate = 30 * SimMath.Deg2Rad;
        private const double PullRate = 26 * SimMath.Deg2Rad;
        private const double PushRate = 22 * SimMath.Deg2Rad;
        /// <summary>Nothing bends the path harder than this, m/s^2, so the fastest flight still turns wider.</summary>
        private const double MostBend = 12 * G;
        private const double MostBank = 78 * SimMath.Deg2Rad;
        private const double Steepest = 60 * SimMath.Deg2Rad;
        private const double SteepestDive = 45 * SimMath.Deg2Rad;
        /// <summary>How briskly the nose goes to the angle it is to keep, 1/s, and how long it still moves once the joystick is let go, seconds.</summary>
        private const double Keeping = 3;
        private const double Coasting = 0.15;
        /// <summary>Let go within this of level, the aircraft flies level. Nobody meets it exactly. On the way to a runway a little counts.</summary>
        private const double NearlyLevel = 2.5 * SimMath.Deg2Rad;
        /// <summary>
        /// A turn that goes on by itself: how fast the joystick makes it tighter or wider, 1/s, how little is none, the seconds for
        /// which the wings catch when they come level, and those within which letting go means straight on.
        /// </summary>
        private const double LeaningRate = 2.4;
        private const double NoLean = 0.1;
        private const double Catching = 0.35;
        private const double Forgiving = 0.7;
        /// <summary>Set up to land, the joystick works in a small range around the approach, or moves the nose this slowly.</summary>
        private const double LandingBank = 40 * SimMath.Deg2Rad;
        private const double LandingPitch = 9 * SimMath.Deg2Rad;
        private const double LandingRate = 8 * SimMath.Deg2Rad;
        /// <summary>
        /// A dive that nobody pushes ends at the last moment, with this share of what the nose can do. For so many seconds after that the
        /// aircraft also keeps clear of the hills ahead, or it would have been saved for the next slope. Whoever moves the nose takes over.
        /// </summary>
        private const double PullOut = 0.8;
        private const double Breather = 12;
        /// <summary>How fast the wings lean over, radians per second, and how briskly they settle.</summary>
        private const double RollRate = 240 * SimMath.Deg2Rad;
        private const double Rolling = 7;
        /// <summary>Share of the turn that does not wait for the wings to lean over.</summary>
        private const double AtOnce = 0.3;

        private const double RotationPitch = 10 * SimMath.Deg2Rad;
        private const double ClimbOutGamma = 9 * SimMath.Deg2Rad;
        private const double ClimbOutHeightFt = 1500;
        /// <summary>Held all the way back for this long, the joystick takes the aircraft over the top.</summary>
        private const double LoopAfter = 3;
        private const double LoopEntry = 50 * SimMath.Deg2Rad;
        private const double LoopKnots = 185;
        /// <summary>
        /// Slower than this, in calibrated knots at a normal weight, the wings no longer carry the whole aircraft and it sinks. Once
        /// it hardly moves, m/s, or goes down steeply it falls, until it is fast enough to fly again.
        /// </summary>
        private const double StallKnots = 105;
        private const double NormalMass = 10360;
        private const double Standstill = 5;
        /// <summary>With the wheels out and slower than this, m/s, it has only bounced or rolled over an edge. Nothing helps it then.</summary>
        private const double Bouncing = 35;
        private const double FallBegins = 35 * SimMath.Deg2Rad;
        private const double FliesAgain = 140;
        /// <summary>How fast the joystick turns a falling aircraft about, radians per second, and how briskly it does.</summary>
        private const double FallingTurn = 75 * SimMath.Deg2Rad;
        private const double FallingRoll = 100 * SimMath.Deg2Rad;
        /// <summary>What the wings pull beyond level flight, in g. The help beyond physics does the rest.</summary>
        private const double MostLoad = 4.6;
        /// <summary>Wings and tail are kept off the ground below this height, metres: always with the guard, a little without.</summary>
        private const double GuardedRoom = 45;
        private const double TipRoom = 2.2;
        /// <summary>
        /// With a useless tail: how fast the nose sinks while nobody holds it up, radians per second, and how far below level. And how far
        /// an aircraft without a fin wanders about its path, radians. Below this height, metres, it steadies, or nobody could land it.
        /// </summary>
        private const double Sinking = 1.5 * SimMath.Deg2Rad;
        private const double Sunk = 12 * SimMath.Deg2Rad;
        private const double Wandering = 5 * SimMath.Deg2Rad;
        private const double Steadier = 60;

        private readonly ControlConfigView _limits;
        private readonly PathGuard _guard = new PathGuard();
        private double _thumb;
        private double _turning;
        private double _rising;
        private double _course;
        /// <summary>The angle at which the aircraft flies on while nobody moves the nose, radians, positive climbing.</summary>
        private double _steep;
        /// <summary>The joystick was moving the nose a moment ago.</summary>
        private bool _moving;
        /// <summary>The aircraft is too slow, or too high, for the angle that it is asked for.</summary>
        private bool _short;
        /// <summary>What is left of the breather after a dive that nobody pushed, seconds.</summary>
        private double _breather;
        private bool _wasDescending;
        /// <summary>-1..1, the turn that goes on by itself, and the seconds since it came to none on the way to the other side.</summary>
        private double _lean;
        private double _sinceNone;
        private bool _wasOnGround;
        private bool _takingOff;
        private bool _climbingOut;
        private double _pulled;
        private bool _looping;
        private double _time;

        /// <summary>Unit vector the flight path is being steered towards, north-east-down.</summary>
        public Vec3d Target { get; private set; } = new Vec3d(1, 0, 0);
        /// <summary>True while terrain ahead is overriding the player.</summary>
        public bool AvoidingTerrain { get; private set; }
        /// <summary>-1..1, how tight the aircraft turns now, for a view that looks where it is going.</summary>
        public double Turning => _thumb;
        /// <summary>It ran out of speed and falls, until it is fast enough again.</summary>
        public bool Falling { get; private set; }

        public ArcadePilot(AircraftConfig config)
        {
            _limits = new ControlConfigView(config.control, config.mass.emptyKg);
        }

        public void Reset(in RigidState state, bool onGround)
        {
            _wasOnGround = _takingOff = onGround;
            _climbingOut = _looping = Falling = false;
            Hold(state, onGround);
        }

        /// <summary>Starts afresh from the way the aircraft is going now.</summary>
        public void Hold(in RigidState state, bool onGround)
        {
            _thumb = _turning = _rising = _pulled = _steep = _lean = _breather = 0;
            _sinceNone = Forgiving;
            AvoidingTerrain = _looping = _moving = _short = _wasDescending = false;
            Vec3d v = state.velocity;
            if (onGround || Math.Abs(v.x) + Math.Abs(v.y) < 5)
            {
                state.attitude.ToEuler(out _, out _, out _course);
                return;
            }

            _course = Math.Atan2(v.y, v.x);
            _steep = Settled(Math.Atan2(-v.z, Math.Sqrt(v.x * v.x + v.y * v.y)), 0);
        }

        // An angle at which the aircraft may stay.
        private static double Settled(double gamma, double landing)
            => Math.Abs(gamma) < NearlyLevel * (1 - landing) ? 0 : SimMath.Clamp(gamma, -SteepestDive, Steepest);

        /// <param name="landing">Knows the way to the runway. It flies while the player does not.</param>
        /// <param name="guarded">Keeps the aircraft clear of the ground, whatever the joystick says.</param>
        public void Update(in ControlFrame f, LandingHelp landing, in ArcadeDemand demand, bool guarded, ref PilotInput input, double dt)
        {
            RigidState state = f.state;
            FlightTelemetry t = f.telemetry;
            IGroundModel ground = f.ground;
            if (t.weightOnWheels)
            {
                Roll(state, t, f.runway, demand, ref input);
                _wasOnGround = true;
                Falling = false;
                return;
            }

            if (_wasOnGround)
            {
                Hold(state, onGround: false);
                _steep = 0;
                _climbingOut = _takingOff || input.throttle > 0.5;
                _wasOnGround = _takingOff = false;
            }

            input.turnCompensation = 0;
            input.runwayAssist = false;
            input.yaw = 0;
            double carried = t.calibratedKnots / StallKnots;
            carried *= carried * NormalMass / (_limits.EmptyMass + t.fuelKg);
            Falling = Falls(state, t, carried, demand, !guarded && !input.gearDown);
            if (Falling)
            {
                Fall(demand, state, t, ref input, dt);
                return;
            }

            if (Math.Abs(t.gamma) < 1.47 && t.groundSpeedKnots > Standstill)
            {
                // Straight up or down the course means nothing; the last one stays.
                _course = t.track;
            }

            double speed = Math.Max(40, state.velocity.Magnitude), height = t.radarAltitudeFt * SimMath.FeetToMetres;
            double quick = SimMath.SmoothStep(40, 105, speed), room = SimMath.SmoothStep(3, GuardedRoom, height);
            room = guarded ? room : SimMath.Lerp(SimMath.SmoothStep(0.5, TipRoom, height), room, landing.Share);
            double pull = Math.Min(PullRate * quick, MostBend / speed), push = Math.Min(PushRate * quick, MostBend / speed);

            // A damaged aircraft answers less, turns to that side by itself, does not fly quite straight and lets its nose sink.
            _time += dt;
            AirframeDamage damage = f.damage;
            double able = damage?.Authority ?? 1, drift = 0, sway = 0, droop = 0;
            if (damage != null && damage.Any)
            {
                drift = damage.Pull + damage.Wander * 0.5 * Math.Sin(1.9 * _time);
                sway = damage.Wander * Wandering * Math.Sin(2.7 * _time + 1) * SimMath.SmoothStep(0, Steadier, height);
                droop = damage.Droop;
            }

            // Sideways: the joystick sets the turn, and the wings lean over as a turn like that wants to look.
            double tightest = Math.Min(TurnRate * quick * demand.agility, MostBend / speed) * SimMath.Lerp(0.25, 1, room);
            double most = Math.Min(SimMath.Lerp(MostBank, LandingBank, landing.Share), Math.Atan(speed * tightest / G));
            double aside = Aside(demand, demand.keepsTurning && !demand.level && !landing.Descending, dt);
            _thumb = SimMath.Damp(_thumb, SimMath.Clamp(aside * able + drift, -1, 1), aside == 0 ? 14 : 9, dt);
            double leaning = BankAcrossPath(state, t), bank, turn;
            if (landing.Active)
            {
                turn = landing.Turn(t.track, tightest);
                bank = Math.Atan(speed * turn / G);
            }
            else
            {
                bank = Math.Sign(_thumb) * Math.Pow(Math.Abs(_thumb), 0.8) * most;
                double leant = Math.Abs(bank) > 0.01 ? SimMath.Clamp01(leaning / bank) : 0;
                turn = _thumb * tightest * SimMath.Lerp(AtOnce, 1, leant);
            }

            bank = SimMath.Clamp(bank, -SimMath.Lerp(0.14, 1.5, room), SimMath.Lerp(0.14, 1.5, room));
            _turning = SimMath.Damp(_turning, turn, 14, dt);

            // Up and down: the joystick moves the nose.
            Point(demand, t, landing, able * pull, push, able);
            _steep = Math.Max(_steep - Sinking * droop * dt, Math.Min(_steep, -Sunk * droop));
            _breather = demand.climb != 0 ? 0 : Math.Max(0, _breather - (AvoidingTerrain ? 0 : dt));
            _guard.Update(state, t, ground, f.runway, _turning, pull * speed, landing.Share, guarded || landing.Active || _breather > 0,
                Math.Max(0, -demand.climb));
            if (demand.climb >= 0 && !landing.Descending)
            {
                // Without somebody who pushes, no dive ends in the ground.
                bool ends = !guarded && landing.Share < 0.5 && _steep < 0 && PathGuard.LastMoment(state, ground, _turning, PullOut * pull);
                _steep = ends ? 0 : Math.Max(_steep, Math.Min(_guard.Lowest, 0));
                _breather = ends ? Breather : _breather;
            }

            double wanted = _steep + (landing.Active ? 0 : sway), gamma = SimMath.Clamp(wanted, _guard.Lowest, _guard.Highest);
            AvoidingTerrain = _guard.ForTerrain && _guard.Lowest > wanted + 0.02;
            Target = Direction(_course, gamma);

            _pulled = demand.climb > 0.9 && Math.Abs(aside) < 0.3 ? _pulled + dt : 0;
            if (Loops(demand, state, t, ground, leaning, speed / pull, input.gearDown))
            {
                Loop(demand, state, t, speed, pull, ref input);
                return;
            }

            // Wings that carry less than the aircraft weighs let it sink, however far back the joystick is.
            bool sinks = carried < 1 && !guarded;
            double sinking = sinks ? (carried - Math.Cos(t.gamma)) * G / Math.Max(3, state.velocity.Magnitude) : pull;
            _rising = SimMath.Damp(_rising, Math.Min(sinking, SimMath.Clamp(Keeping * (gamma - t.gamma), -push, pull)), 9, dt);
            _short = sinks || wanted > _guard.Highest;
            var right = new Vec3d(-Math.Sin(_course), Math.Cos(_course), 0);

            // The wings carry the aircraft at the bank they have, and as much of the manoeuvre as they can.
            double lift = Math.Cos(t.gamma) + speed * _rising / G, lean = Math.Cos(leaning);
            double load = lift * (lean > 0 ? lean / Math.Max(lean * lean, 0.04) : Math.Max(lean, -0.6));
            Fly(new Vec3d(0, 0, _turning) + right * _rising, load, Rolling * SimMath.WrapPi(bank - leaning), demand, t, ref input);
            input.help.active = !input.gearDown || state.velocity.Magnitude > Bouncing;
        }

        private bool Falls(in RigidState state, in FlightTelemetry t, double carried, in ArcadeDemand demand, bool may)
            => Falling ? t.calibratedKnots < FliesAgain || demand.braking
                : may && (state.velocity.Magnitude < Standstill || carried < 0.8 && t.gamma < -FallBegins);

        // Its weight takes it down, nose first. All the joystick does is turn it about, which is how the player picks the way out.
        private void Fall(in ArcadeDemand demand, in RigidState state, in FlightTelemetry t, ref PilotInput input, double dt)
        {
            _thumb = SimMath.Damp(_thumb, demand.turn, 6, dt);
            _course = SimMath.WrapPi(_course + _thumb * FallingTurn * dt);
            // Whatever it was doing before, it flies on level.
            _rising = _turning = _pulled = _steep = _lean = _breather = 0;
            _looping = _climbingOut = AvoidingTerrain = _moving = _short = false;
            Target = Direction(_course, -1.2);
            Fly(new Vec3d(0, 0, _thumb * FallingTurn), 0, SimMath.Clamp(-Rolling * BankAcrossPath(state, t), -FallingRoll, FallingRoll), demand, t, ref input);
            input.help.falling = true;
        }

        private void Fly(in Vec3d turning, double load, double rolling, in ArcadeDemand demand, in FlightTelemetry t, ref PilotInput input)
        {
            rolling = SimMath.Clamp(rolling, -RollRate, RollRate);
            input.pitch = _limits.StickForLoad(SimMath.Clamp(load, -0.3, 1 + SpareLoad(t)), t.gear);
            input.roll = rolling / _limits.RollRate;
            input.help = new PathHelp
            {
                active = true,
                turning = turning,
                rolling = rolling,
                acceleration = demand.acceleration,
            };
        }

        // The angle at which to fly. The joystick moves it up and down as fast as the nose can follow, and where it is let go it stays.
        private void Point(in ArcadeDemand demand, in FlightTelemetry t, LandingHelp landing, double pull, double push, double able)
        {
            _climbingOut &= demand.climb == 0;
            if (landing.Descending)
            {
                // Somebody knows the way down, and the joystick works around that.
                _steep = landing.Slope + demand.climb * (demand.climb > 0 ? able : 1)
                    * SimMath.Lerp(demand.climb > 0 ? Steepest : SteepestDive, LandingPitch, landing.Share);
            }
            else if (demand.level)
            {
                _steep = 0;
            }
            else if (_climbingOut)
            {
                // After lift-off it climbs away by itself, until it is clear of everything or the player takes over.
                double remaining = ClimbOutHeightFt - t.radarAltitudeFt;
                _climbingOut = remaining > 20;
                _steep = _climbingOut ? SimMath.Clamp(remaining * 0.0006, 0, 1) * ClimbOutGamma : 0;
            }
            else if (demand.climb != 0)
            {
                double rate = demand.climb * SimMath.Lerp(demand.climb > 0 ? pull : push, LandingRate, landing.Share);
                double next = t.gamma + rate / Keeping;
                // What it is too slow for is still what the player wants.
                _steep = SimMath.Clamp(_short && rate > 0 ? Math.Max(_steep, next) : next, -SteepestDive, Steepest);
            }
            else if (_moving && !(_short && _steep > t.gamma))
            {
                _steep = Settled(t.gamma + Coasting * _rising, landing.Share);
            }
            else if (_wasDescending)
            {
                // The way down to the runway ends here, and so does the descent.
                _steep = Math.Max(_steep, 0);
            }

            _moving = demand.climb != 0;
            _wasDescending = landing.Descending;
        }

        // How far the joystick is out to one side. For whoever wants a turn to go on, it makes the turn tighter or wider instead, and
        // what there is when it is let go stays. On the way to the other side the wings catch when they are level.
        private double Aside(in ArcadeDemand demand, bool goesOn, double dt)
        {
            _sinceNone += dt;
            if (!goesOn)
            {
                _lean = 0;
                return demand.turn;
            }

            if (demand.turn == 0)
            {
                return _lean = _sinceNone < Forgiving || Math.Abs(_lean) < NoLean ? 0 : _lean;
            }

            if (_sinceNone < Catching)
            {
                return 0;
            }

            double next = SimMath.Clamp(_lean + demand.turn * LeaningRate * dt, -1, 1);
            if (next * _lean < 0)
            {
                _sinceNone = next = 0;
            }

            return _lean = next;
        }

        private static Vec3d Direction(double track, double gamma) => new Vec3d(
            Math.Cos(gamma) * Math.Cos(track), Math.Cos(gamma) * Math.Sin(track), -Math.Sin(gamma));

        /// <summary>Load beyond level flight that the wings are asked for at this speed, in g.</summary>
        private double SpareLoad(in FlightTelemetry t) => Math.Min(_limits.MostLoad(t.gear) - 1,
            MostLoad * SimMath.SmoothStep(110, 380, t.calibratedKnots));

        // Angle between the wings' lift and the vertical plane of the flight path, positive leaning right.
        private double BankAcrossPath(in RigidState state, in FlightTelemetry t)
        {
            Vec3d path = Direction(_course, t.gamma);
            var right = new Vec3d(-Math.Sin(_course), Math.Cos(_course), 0);
            Vec3d lift = state.attitude.Rotate(new Vec3d(0, 0, -1));
            return Math.Atan2(Vec3d.Dot(lift, right), Vec3d.Dot(lift, Vec3d.Cross(right, path)));
        }

        // The joystick held all the way back goes on over the top, once it is clear that a climb is not what is wanted.
        private bool Loops(in ArcadeDemand demand, in RigidState state, in FlightTelemetry t, IGroundModel ground, double leaning,
            double radius, bool gearDown)
        {
            bool upright = Math.Abs(leaning) < 0.5 * Math.PI;
            if (!_looping)
            {
                _looping = _pulled > LoopAfter && !gearDown && upright && t.gamma > LoopEntry && t.calibratedKnots > LoopKnots;
                return _looping;
            }

            bool complete = upright && t.gamma > -1.05 && t.gamma < 0.7;
            // On its back the rest of the loop costs this much height.
            double needed = radius * (1 + Math.Cos(t.gamma));
            bool tooLow = !upright && t.gamma < 0.5 && PathGuard.HeightAround(state, ground, radius) < 1.15 * needed;
            _looping = demand.climb > 0.5 && !gearDown && !complete && !tooLow;
            return _looping;
        }

        // Round in the plane the wings are in.
        private void Loop(in ArcadeDemand demand, in RigidState state, in FlightTelemetry t, double speed, double pull,
            ref PilotInput input)
        {
            Vec3d path = state.velocity / speed, wing = state.attitude.Rotate(new Vec3d(0, 1, 0));
            double upwards = -state.attitude.Rotate(new Vec3d(0, 0, -1)).z;
            // Let go, it flies on from here the way it points. On its back the pull leads down.
            _rising = pull * Math.Sign(upwards);
            _steep = Settled(t.gamma, 0);
            _turning = _thumb = _lean = 0;
            _moving = _short = false;
            Fly((wing - path * Vec3d.Dot(wing, path)).Normalized * pull, speed * pull / G + upwards, demand.turn, demand, t, ref input);
        }

        // On the wheels: steer, lift off when fast enough, lower the nose after landing.
        private void Roll(in RigidState state, in FlightTelemetry t, in RunwayAhead runway, in ArcadeDemand demand, ref PilotInput input)
        {
            input.runwayAssist = true;
            input.turnCompensation = 0;
            input.roll = 0;
            input.pitch = 0;
            input.yaw = demand.turn;
            // During a take-off and after a landing the joystick chooses the place between the edges of the runway. Only an
            // aircraft that taxies can be steered off it.
            double speed = t.groundSpeedKnots * SimMath.KnotsToMs;
            double held = demand.turn == 0 || input.throttle > 0.5 ? 1 : SimMath.SmoothStep(12, 22, speed);
            double? straight = runway.Along(state.position, t.heading, demand.turn);
            if (straight.HasValue)
            {
                double rate = SimMath.WrapPi(straight.Value - t.heading);
                double pedal = SimMath.Clamp(rate * speed / FlightControlComputer.SidewaysOnWheels, -1, 1);
                input.yaw = SimMath.Lerp(demand.turn, pedal, held);
            }

            // Whoever started slowly takes off, sooner with more power. After a landing only more power lifts it off again.
            _takingOff |= speed < 30;
            double rotate = 138 * Math.Sqrt((_limits.EmptyMass + t.fuelKg) / 10360) + (input.throttle > 0.5 ? 0 : 8);
            double lift = SimMath.Clamp((RotationPitch - t.pitch) * 6, 0, 0.8);
            if ((_takingOff || input.throttle > 0.5) && t.calibratedKnots > rotate)
            {
                input.pitch = lift;
            }
            else if (demand.climb > 0)
            {
                input.pitch = Math.Min(demand.climb, lift);
            }

            Hold(state, onGround: true);
            Target = Direction(_course, 0);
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

            public double RollRate => _c.maxRollRateDeg * SimMath.Deg2Rad;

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
