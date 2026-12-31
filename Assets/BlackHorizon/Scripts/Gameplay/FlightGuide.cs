using System;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    public enum GuideStep
    {
        Idle,
        PushThrottle,
        Accelerate,
        Rotate,
        RaiseGear,
        Steer,
        Lighthouse,
        Cannon,
        Missile,
        Flares,
        Bomb,
        ReturnToBase,
        SlowDown,
        LowerGear,
        FinalApproach,
        Brake,
        Finished,
    }

    /// <summary>
    /// Teaches the first flight one short instruction at a time. It watches what the player achieves, never
    /// what they press, so any way of getting there counts and steps already mastered are skipped.
    /// </summary>
    public sealed class FlightGuide
    {
        private const double MinimumShow = 1.4;
        private const double GateDistance = 7000;
        /// <summary>Knots at which the wheels can come out.</summary>
        private const double SlowEnough = 285;
        /// <summary>Metres ahead of the player at which the two fighters of the lesson stay, and from where its missile comes.</summary>
        private const double CannonAhead = 450;
        private const double MissileAhead = 900;
        private const double MissileFrom = 3000;
        /// <summary>Nobody has to repeat anything for ever. After so many seconds, or so many missiles or bombs, the lesson goes on.</summary>
        private const double FighterSeconds = 60;
        private const double BombSeconds = 150;
        private const int Tries = 2;
        /// <summary>A target that is nearer than this is hard to line up with, metres.</summary>
        private const double TooNear = 2200;
        /// <summary>This near to the depot it is time for the button of the bomb, metres.</summary>
        private const double HoldNear = 1800;

        private double _shown;
        private double _turned;
        private double _lastTrack;
        private ControlScheme _scheme;
        private bool _landsItself;
        private string _runway;
        private TextTable _texts = TextTable.None;
        private bool _everyday = true;
        // Of the lesson with the weapons: whom it has sent so far, and the counters of the fight when it began.
        private int _sent;
        private int _score;
        private int _count;
        private BombLesson _bomb;

        /// <summary>The lesson with the bomb says one thing at a time as well.</summary>
        private enum BombLesson
        {
            Fly,
            Hold,
            Aim,
        }

        /// <summary>The fight, for the lessons with the weapons. An aircraft without weapons does without them.</summary>
        internal Battle Battle { get; set; }

        public GuideStep Step { get; private set; } = GuideStep.Idle;
        /// <summary>A lesson is under way. The opponents leave the player alone until it is over.</summary>
        public bool Teaching => Step != GuideStep.Idle && Step != GuideStep.Finished;
        public string Message { get; private set; } = "";
        /// <summary>Goes up whenever the message was written anew, for screens that only want to hear about changes.</summary>
        public int Revision { get; private set; }
        public bool HasWaypoint { get; private set; }
        public Vec3d Waypoint { get; private set; }
        public string WaypointName { get; private set; } = "";
        /// <summary>The control the current instruction is about, if it is about one.</summary>
        public WidgetId Control { get; private set; }

        /// <summary>Changing the language rewrites the current message.</summary>
        public TextTable Texts
        {
            set
            {
                _texts = value;
                _runway = null;
                Write();
            }
        }

        /// <summary>Kilometres per hour instead of knots.</summary>
        public bool Everyday
        {
            set
            {
                if (_everyday != value)
                {
                    _everyday = value;
                    Write();
                }
            }
        }

        public event Action<GuideStep> StepReached;

        public void Start(StartPoint start, PilotControls controls)
        {
            Follow(controls);
            _turned = 0;
            GuideStep first;
            switch (start)
            {
                case StartPoint.Runway: first = GuideStep.PushThrottle; break;
                case StartPoint.Approach: first = GuideStep.FinalApproach; break;
                default: first = GuideStep.Lighthouse; break;
            }

            Enter(first, default);
        }

        public void Stop()
        {
            Step = GuideStep.Idle;
            Message = "";
            HasWaypoint = false;
            Control = WidgetId.None;
        }

        public void Update(in FlightTelemetry t, in Vec3d position, in RunwayGuide runway, PilotControls controls, double dt)
        {
            if (Step == GuideStep.Idle || Step == GuideStep.Finished)
            {
                return;
            }

            if (_scheme != controls.Settings.scheme || _landsItself != controls.LandsItself)
            {
                Refresh(controls);
            }

            _shown += dt;
            _turned += Math.Abs(SimMath.WrapPi(t.track - _lastTrack));
            _lastTrack = t.track;
            if (Step == GuideStep.ReturnToBase)
            {
                Waypoint = Runways.OnGlidePath(runway, GateDistance);
                if (_runway != runway.name)
                {
                    _runway = runway.name;
                    WaypointName = _texts.Format("hud.final", runway.name);
                }
            }

            if (Step == GuideStep.Bomb)
            {
                BombLesson now = Battle.Mark.Held ? BombLesson.Aim : Horizontal(Waypoint - position) < HoldNear ? BombLesson.Hold : BombLesson.Fly;
                if (now != _bomb)
                {
                    _bomb = now;
                    Write();
                }
            }

            Control = ControlFor(Step, t);
            if (_shown < MinimumShow)
            {
                return;
            }

            bool wheels = controls.GearDown || controls.GearWaiting;
            GuideStep next = Next(t, position, runway, wheels);
            if (next != Step)
            {
                if (Step == GuideStep.Cannon || Step == GuideStep.Missile)
                {
                    Battle.SendHome();
                }

                Enter(next, position);
                Control = ControlFor(next, t);
                StepReached?.Invoke(next);
            }
            else if (!wheels && !t.weightOnWheels)
            {
                Send(position);
            }
        }

        // Whoever the lesson is about, and one more when that one got away.
        private void Send(in Vec3d position)
        {
            switch (Step)
            {
                case GuideStep.Cannon when _sent == 0 || Battle.Fighters.Flying == 0:
                case GuideStep.Missile when _sent == 0 || Battle.Fighters.Flying == 0:
                    // They lead the way to where the bomb is wanted.
                    int depot = Depot(position);
                    double ahead = Step == GuideStep.Cannon ? CannonAhead : MissileAhead;
                    _sent += Battle.SendTame(ahead, depot >= 0 ? Battle.Targets[depot].position : (Vec3d?)null) ? 1 : 0;
                    break;
                case GuideStep.Flares when _sent < Tries && !Battle.Danger.incoming:
                    Battle.SendGentle(MissileFrom);
                    _sent++;
                    break;
            }
        }

        /// <summary>The nearest depot that still stands and leaves room to line up with it, or -1.</summary>
        private int Depot(in Vec3d position)
        {
            int best = -1;
            double least = double.MaxValue;
            for (int i = 0; i < Battle.Targets.Count; i++)
            {
                ref readonly GroundTarget t = ref Battle.Targets[i];
                double away = Horizontal(t.position - position);
                away += away < TooNear ? 100000 : 0;
                if (t.kind == TargetKind.Depot && !t.destroyed && away < least)
                {
                    least = away;
                    best = i;
                }
            }

            return best;
        }

        private WidgetId ControlFor(GuideStep step, in FlightTelemetry t)
        {
            bool advanced = _scheme == ControlScheme.Advanced;
            switch (step)
            {
                case GuideStep.PushThrottle: return WidgetId.Throttle;
                case GuideStep.Rotate:
                    return _scheme == ControlScheme.VirtualStick || advanced ? WidgetId.Stick : WidgetId.None;
                case GuideStep.Steer: return _scheme == ControlScheme.Gyroscope ? WidgetId.None : WidgetId.Stick;
                case GuideStep.RaiseGear:
                case GuideStep.LowerGear: return WidgetId.Gear;
                case GuideStep.Cannon: return WidgetId.Cannon;
                case GuideStep.Missile: return WidgetId.Missile;
                case GuideStep.Flares: return WidgetId.Flares;
                case GuideStep.Bomb: return _bomb == BombLesson.Fly ? WidgetId.None : WidgetId.Bomb;
                case GuideStep.SlowDown:
                    return t.throttle > 0.3 ? WidgetId.Throttle : advanced ? WidgetId.SpeedBrake : WidgetId.Brake;
                case GuideStep.Brake when _landsItself: return WidgetId.None;
                case GuideStep.Brake:
                    return t.throttle > 0.1 ? WidgetId.Throttle : advanced ? WidgetId.WheelBrake : WidgetId.Brake;
                default: return WidgetId.None;
            }
        }

        /// <summary>Rewrites the current message after the player changed the way the aircraft is flown.</summary>
        public void Refresh(PilotControls controls)
        {
            Follow(controls);
            Write();
        }

        private void Follow(PilotControls controls)
        {
            _scheme = controls.Settings.scheme;
            _landsItself = controls.LandsItself;
        }

        private void Write()
        {
            Message = Text(Step);
            Revision++;
            if (Step == GuideStep.Lighthouse || Step == GuideStep.Bomb)
            {
                WaypointName = _texts[Step == GuideStep.Bomb ? "hud.target.Depot" : "hud.lighthouse"];
            }
        }

        private void Enter(GuideStep step, in Vec3d position)
        {
            Step = step;
            _runway = null;
            _bomb = BombLesson.Fly;
            Write();
            _shown = 0;
            _turned = 0;
            _sent = 0;
            _score = Battle?.Score ?? 0;
            _count = Battle == null ? 0 : step == GuideStep.Bomb ? Battle.BombsLanded : Battle.MissilesFooled;
            HasWaypoint = step == GuideStep.Lighthouse || step == GuideStep.ReturnToBase;
            if (step == GuideStep.Lighthouse)
            {
                Waypoint = new Vec3d(AirfieldLayout.Lighthouses[1, 1], AirfieldLayout.Lighthouses[1, 0], -165);
            }
            else if (step == GuideStep.Bomb && Depot(position) is int depot && depot >= 0)
            {
                HasWaypoint = true;
                Waypoint = Battle.Targets[depot].Top;
            }
        }

        private GuideStep Next(in FlightTelemetry t, in Vec3d position, in RunwayGuide runway, bool wheels)
        {
            bool flying = !t.weightOnWheels;
            switch (Step)
            {
                case GuideStep.PushThrottle:
                    return flying ? GuideStep.RaiseGear : t.throttle > 0.7 ? GuideStep.Accelerate : Step;
                case GuideStep.Accelerate:
                    return flying ? GuideStep.RaiseGear : t.calibratedKnots > 135 ? GuideStep.Rotate : Step;
                case GuideStep.Rotate:
                    return flying && t.radarAltitudeFt > 60 ? GuideStep.RaiseGear : Step;
                case GuideStep.RaiseGear:
                    return !t.gearHandleDown ? GuideStep.Steer : Step;
                case GuideStep.Steer:
                    return _turned > 0.5 || _shown > 14 ? GuideStep.Lighthouse : Step;
                case GuideStep.Lighthouse:
                    return Horizontal(Waypoint - position) >= 900 ? Step : Battle != null ? GuideStep.Cannon : GuideStep.ReturnToBase;
                case GuideStep.Cannon:
                case GuideStep.Missile:
                    return Battle.Score == _score && _shown < FighterSeconds ? Step : Step + 1;
                case GuideStep.Flares:
                    return Battle.MissilesFooled == _count && (_sent < Tries || Battle.Danger.incoming) ? Step : GuideStep.Bomb;
                case GuideStep.Bomb:
                    return HasWaypoint && Battle.Score == _score && Battle.BombsLanded < _count + Tries && _shown < BombSeconds
                        ? Step : GuideStep.ReturnToBase;
                case GuideStep.ReturnToBase:
                    // The arcade scheme slows down by itself when the wheels are called for.
                    return !OnFinal(position, t, runway) ? Step
                        : _scheme == ControlScheme.Arcade ? GuideStep.LowerGear : GuideStep.SlowDown;
                case GuideStep.SlowDown:
                    return t.calibratedKnots < SlowEnough ? GuideStep.LowerGear : Step;
                case GuideStep.LowerGear:
                    return wheels ? GuideStep.FinalApproach : Step;
                case GuideStep.FinalApproach:
                    return !flying ? GuideStep.Brake : Missed(position, runway) ? GuideStep.ReturnToBase : Step;
                case GuideStep.Brake:
                    return t.groundSpeedKnots < 25 ? GuideStep.Finished : Step;
                default:
                    return Step;
            }
        }

        private static bool OnFinal(in Vec3d position, in FlightTelemetry t, in RunwayGuide runway)
        {
            Vec3d to = runway.threshold - position;
            double along = Vec3d.Dot(to, runway.direction);
            double across = Math.Abs(to.x * runway.direction.y - to.y * runway.direction.x);
            double heading = Math.Cos(t.track) * runway.direction.x + Math.Sin(t.track) * runway.direction.y;
            return along > 1500 && along < 12500 && across < 600 + along * 0.18 && heading > 0.75;
        }

        // Flown past the runway or far away from it. The way back begins where the approach begins.
        private static bool Missed(in Vec3d position, in RunwayGuide runway)
        {
            Vec3d to = runway.threshold - position;
            double along = Vec3d.Dot(to, runway.direction);
            double across = Math.Abs(to.x * runway.direction.y - to.y * runway.direction.x);
            return along < -runway.length || along > 15000 || across > 5000;
        }

        private static double Horizontal(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);

        private string Text(GuideStep step)
        {
            bool arcade = _scheme == ControlScheme.Arcade;
            string how = arcade ? ".arcade" : _scheme == ControlScheme.Gyroscope ? ".tilt" : ".stick";
            switch (step)
            {
                case GuideStep.PushThrottle: return _texts["guide.pushThrottle"];
                case GuideStep.Accelerate: return _texts["guide.accelerate"];
                case GuideStep.Rotate: return _texts["guide.rotate" + how];
                case GuideStep.RaiseGear: return _texts["guide.raiseGear"];
                case GuideStep.Steer: return _texts["guide.steer" + how];
                case GuideStep.Lighthouse: return _texts["guide.lighthouse"];
                case GuideStep.Cannon: return _texts["guide.cannon"];
                case GuideStep.Missile: return _texts["guide.missile"];
                case GuideStep.Flares: return _texts["guide.flares"];
                case GuideStep.Bomb: return _texts[_bomb == BombLesson.Fly ? "guide.bomb.fly" : _bomb == BombLesson.Hold ? "guide.bomb.hold" : "guide.bomb.aim"];
                case GuideStep.ReturnToBase: return _texts["guide.return"];
                case GuideStep.SlowDown: return _texts.Format("guide.slowDown", Figures.Speed(_texts, SlowEnough, _everyday));
                case GuideStep.LowerGear: return _texts[arcade ? "guide.lowerGear.arcade" : "guide.lowerGear"];
                case GuideStep.FinalApproach:
                    return _texts[_landsItself ? "guide.final.itself" : arcade ? "guide.final.arcade" : "guide.final.stick"];
                case GuideStep.Brake: return _texts[_landsItself ? "guide.brake.itself" : "guide.brake"];
                default: return "";
            }
        }
    }
}
