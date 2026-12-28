using System;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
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

        public GuideStep Step { get; private set; } = GuideStep.Idle;
        public string Message { get; private set; } = "";
        public bool HasWaypoint { get; private set; }
        public Vec3d Waypoint { get; private set; }
        public string WaypointName { get; private set; } = "";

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
                WaypointName = "FINAL " + runway.name;
            }

            if (_shown < MinimumShow)
            {
                return;
            }

            GuideStep next = Next(t, position, runway);
            if (next != Step)
            {
                Enter(next, scheme);
                StepReached?.Invoke(next);
            }
        }

        /// <summary>Rewrites the current message after the player changed the control scheme.</summary>
        public void Refresh(ControlScheme scheme)
        {
            if (Step != GuideStep.Idle)
            {
                Message = Text(Step, scheme);
            }
        }

        private void Enter(GuideStep step, ControlScheme scheme)
        {
            Step = step;
            Message = Text(step, scheme);
            _shown = 0;
            _turned = 0;
            HasWaypoint = step == GuideStep.Lighthouse || step == GuideStep.ReturnToBase;
            if (step == GuideStep.Lighthouse)
            {
                Waypoint = new Vec3d(AirfieldLayout.Lighthouses[1, 1], AirfieldLayout.Lighthouses[1, 0], -165);
                WaypointName = "LIGHTHOUSE";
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

        private static string Text(GuideStep step, ControlScheme scheme)
        {
            switch (step)
            {
                case GuideStep.PushThrottle: return "Slide the throttle up";
                case GuideStep.Accelerate: return "Let it run";
                case GuideStep.Rotate:
                    return scheme == ControlScheme.TouchAssisted ? "Lifting off by itself"
                        : scheme == ControlScheme.Gyroscope ? "Tilt the top edge towards you"
                        : "Pull the stick down, gently";
                case GuideStep.RaiseGear: return "Tap the gear button to raise the wheels";
                case GuideStep.Steer:
                    return scheme == ControlScheme.TouchAssisted ? "Hold a finger where you want to fly"
                        : scheme == ControlScheme.Gyroscope ? "Tilt left and right to turn"
                        : "Bank with the stick, then pull";
                case GuideStep.Lighthouse: return "Fly past the lighthouse";
                case GuideStep.ReturnToBase: return "Turn back towards the runway";
                case GuideStep.SlowDown: return "Throttle back below 285 knots";
                case GuideStep.LowerGear: return "Lower the gear";
                case GuideStep.FinalApproach:
                    return scheme == ControlScheme.TouchAssisted ? "Hold your finger on the ring at the runway"
                        : "Put the flight path marker on the runway ring";
                case GuideStep.Brake: return "Throttle to idle and hold the brake";
                case GuideStep.Finished: return "";
                default: return "";
            }
        }
    }
}
