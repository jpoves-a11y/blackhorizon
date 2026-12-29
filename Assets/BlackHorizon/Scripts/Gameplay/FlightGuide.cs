using System;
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

        private double _shown;
        private double _turned;
        private double _lastTrack;
        private ControlScheme _scheme;
        private string _runway;
        private TextTable _texts = TextTable.None;

        public GuideStep Step { get; private set; } = GuideStep.Idle;
        public string Message { get; private set; } = "";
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
                Refresh(_scheme);
            }
        }

        public event Action<GuideStep> StepReached;

        public void Start(StartPoint start, ControlScheme scheme)
        {
            _turned = 0;
            GuideStep first;
            switch (start)
            {
                case StartPoint.Runway: first = GuideStep.PushThrottle; break;
                case StartPoint.Approach: first = GuideStep.FinalApproach; break;
                default: first = GuideStep.Lighthouse; break;
            }

            Enter(first, scheme);
        }

        public void Stop()
        {
            Step = GuideStep.Idle;
            Message = "";
            HasWaypoint = false;
            Control = WidgetId.None;
        }

        public void Update(in FlightTelemetry t, in Vec3d position, in RunwayGuide runway, ControlScheme scheme, double dt)
        {
            if (Step == GuideStep.Idle || Step == GuideStep.Finished)
            {
                return;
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

            Control = ControlFor(Step, scheme, t);
            if (_shown < MinimumShow)
            {
                return;
            }

            GuideStep next = Next(t, position, runway);
            if (next != Step)
            {
                Enter(next, scheme);
                Control = ControlFor(next, scheme, t);
                StepReached?.Invoke(next);
            }
        }

        private static WidgetId ControlFor(GuideStep step, ControlScheme scheme, in FlightTelemetry t)
        {
            bool advanced = scheme == ControlScheme.Advanced;
            switch (step)
            {
                case GuideStep.PushThrottle: return WidgetId.Throttle;
                case GuideStep.Rotate:
                    return scheme == ControlScheme.VirtualStick || advanced ? WidgetId.Stick : WidgetId.None;
                case GuideStep.Steer: return scheme == ControlScheme.Gyroscope ? WidgetId.None : WidgetId.Stick;
                case GuideStep.RaiseGear:
                case GuideStep.LowerGear: return WidgetId.Gear;
                case GuideStep.SlowDown:
                    return t.throttle > 0.3 ? WidgetId.Throttle : advanced ? WidgetId.SpeedBrake : WidgetId.Brake;
                case GuideStep.Brake:
                    return t.throttle > 0.1 ? WidgetId.Throttle : advanced ? WidgetId.WheelBrake : WidgetId.Brake;
                default: return WidgetId.None;
            }
        }

        /// <summary>Rewrites the current message after the player changed the control scheme.</summary>
        public void Refresh(ControlScheme scheme)
        {
            _scheme = scheme;
            Message = Text(Step, scheme);
            if (Step == GuideStep.Lighthouse)
            {
                WaypointName = _texts["hud.lighthouse"];
            }
        }

        private void Enter(GuideStep step, ControlScheme scheme)
        {
            Step = step;
            _runway = null;
            Refresh(scheme);
            _shown = 0;
            _turned = 0;
            HasWaypoint = step == GuideStep.Lighthouse || step == GuideStep.ReturnToBase;
            if (step == GuideStep.Lighthouse)
            {
                Waypoint = new Vec3d(AirfieldLayout.Lighthouses[1, 1], AirfieldLayout.Lighthouses[1, 0], -165);
            }
        }

        private GuideStep Next(in FlightTelemetry t, in Vec3d position, in RunwayGuide runway)
        {
            bool flying = !t.weightOnWheels;
            switch (Step)
            {
                case GuideStep.PushThrottle:
                    return t.throttle > 0.7 ? GuideStep.Accelerate : Step;
                case GuideStep.Accelerate:
                    return flying ? GuideStep.RaiseGear : t.calibratedKnots > 135 ? GuideStep.Rotate : Step;
                case GuideStep.Rotate:
                    return flying && t.radarAltitudeFt > 60 ? GuideStep.RaiseGear : Step;
                case GuideStep.RaiseGear:
                    return !t.gearHandleDown ? GuideStep.Steer : Step;
                case GuideStep.Steer:
                    return _turned > 0.5 || _shown > 14 ? GuideStep.Lighthouse : Step;
                case GuideStep.Lighthouse:
                    return Horizontal(Waypoint - position) < 900 ? GuideStep.ReturnToBase : Step;
                case GuideStep.ReturnToBase:
                    return OnFinal(position, t, runway) ? GuideStep.SlowDown : Step;
                case GuideStep.SlowDown:
                    return t.calibratedKnots < 285 ? GuideStep.LowerGear : Step;
                case GuideStep.LowerGear:
                    return t.gearHandleDown ? GuideStep.FinalApproach : Step;
                case GuideStep.FinalApproach:
                    return t.weightOnWheels ? GuideStep.Brake : Step;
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

        private static double Horizontal(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);

        private string Text(GuideStep step, ControlScheme scheme)
        {
            string how = scheme == ControlScheme.TouchAssisted ? ".assisted" : scheme == ControlScheme.Gyroscope ? ".tilt" : ".stick";
            switch (step)
            {
                case GuideStep.PushThrottle: return _texts["guide.pushThrottle"];
                case GuideStep.Accelerate: return _texts["guide.accelerate"];
                case GuideStep.Rotate: return _texts["guide.rotate" + how];
                case GuideStep.RaiseGear: return _texts["guide.raiseGear"];
                case GuideStep.Steer: return _texts["guide.steer" + how];
                case GuideStep.Lighthouse: return _texts["guide.lighthouse"];
                case GuideStep.ReturnToBase: return _texts["guide.return"];
                case GuideStep.SlowDown: return _texts["guide.slowDown"];
                case GuideStep.LowerGear: return _texts["guide.lowerGear"];
                case GuideStep.FinalApproach: return _texts[scheme == ControlScheme.TouchAssisted ? "guide.final.assisted" : "guide.final.stick"];
                case GuideStep.Brake: return _texts["guide.brake"];
                default: return "";
            }
        }
    }
}
