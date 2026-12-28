using System;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;

namespace BlackHorizon.Gameplay
{
    public enum LandingGrade
    {
        Rough,
        Acceptable,
        Good,
        Superb,
    }

    /// <summary>What a landing was like. Distances in metres.</summary>
    [Serializable]
    public struct LandingReport
    {
        public LandingGrade grade;
        /// <summary>0..100</summary>
        public int score;
        public double sinkFpm;
        public double speedKnots;
        public double centrelineOffset;
        /// <summary>Touchdown point relative to the aiming point; positive is long.</summary>
        public double longitudinalError;
        public double rollout;
        public int bounces;
        public bool offRunway;
        public string runway;
    }

    /// <summary>
    /// Watches the wheels. A landing starts at touchdown and is complete when the aircraft has slowed to
    /// taxi speed; leaving the ground again for more than a bounce cancels it.
    /// </summary>
    public sealed class LandingJudge
    {
        private const double TaxiKnots = 25;
        private const double BounceSeconds = 4;

        private bool _touched;
        private double _airborne;
        private Vec3d _touchdownPoint;
        private LandingReport _report;

        /// <summary>True from the first touchdown until taxi speed.</summary>
        public bool RollingOut => _touched;

        public void Reset()
        {
            _touched = false;
            _airborne = 0;
        }

        public void Touchdown(in FlightEvent e, in FlightTelemetry t, in RunwayGuide runway)
        {
            double sink = e.severity * SimMath.MetresToFeet * 60;
            if (_touched)
            {
                _report.bounces++;
                _report.sinkFpm = Math.Max(_report.sinkFpm, sink);
                return;
            }

            Vec3d fromAim = e.position - runway.AimPoint;
            _touched = true;
            _touchdownPoint = e.position;
            _report = new LandingReport
            {
                sinkFpm = sink,
                speedKnots = t.calibratedKnots,
                longitudinalError = Vec3d.Dot(fromAim, runway.direction),
                centrelineOffset = Math.Abs(fromAim.x * runway.direction.y - fromAim.y * runway.direction.x),
                offRunway = t.surfaceBelow != SurfaceKind.Runway,
                runway = runway.name,
            };
        }

        /// <summary>Returns true once, when a landing is complete.</summary>
        public bool Update(in FlightTelemetry t, in Vec3d position, double dt, out LandingReport report)
        {
            report = default;
            if (!_touched)
            {
                return false;
            }

            _airborne = t.weightOnWheels ? 0 : _airborne + dt;
            if (_airborne > BounceSeconds)
            {
                Reset();
                return false;
            }

            _report.offRunway |= t.weightOnWheels && t.surfaceBelow != SurfaceKind.Runway && t.surfaceBelow != SurfaceKind.Taxiway;
            if (!t.weightOnWheels || t.groundSpeedKnots > TaxiKnots)
            {
                return false;
            }

            _touched = false;
            Vec3d run = position - _touchdownPoint;
            _report.rollout = Math.Sqrt(run.x * run.x + run.y * run.y);
            Grade(ref _report);
            report = _report;
            return true;
        }

        /// <summary>
        /// Sink rate matters most, then centreline, then the spot. Carrier-type arrivals and floaters both lose points.
        /// </summary>
        public static void Grade(ref LandingReport r)
        {
            double loss = 45 * SimMath.SmoothStep(220, 900, r.sinkFpm)
                + 22 * SimMath.SmoothStep(3, 18, r.centrelineOffset)
                + 20 * SimMath.SmoothStep(130, 700, Math.Abs(r.longitudinalError))
                + 7 * Math.Min(3, r.bounces);
            if (r.offRunway)
            {
                loss = Math.Max(loss, 55);
            }

            r.score = (int)Math.Round(SimMath.Clamp(100 - loss, 0, 100));
            r.grade = r.score >= 92 ? LandingGrade.Superb
                : r.score >= 76 ? LandingGrade.Good
                : r.score >= 52 ? LandingGrade.Acceptable
                : LandingGrade.Rough;
        }
    }
}
