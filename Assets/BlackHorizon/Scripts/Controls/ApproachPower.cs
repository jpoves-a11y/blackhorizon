using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// Brings the aircraft to approach speed and holds it there while the gear is down, then closes the
    /// throttle in the flare. It moves the same lever the player sees, and any touch of the lever takes over.
    /// </summary>
    public sealed class ApproachPower
    {
        /// <summary>Above this lever position the player wants to climb away.</summary>
        private const double MaxEngageLever = 0.62;
        private const double FlareHeight = 8;
        /// <summary>Seconds after lift-off before it may engage, so that it never interferes with a take-off.</summary>
        private const double AirborneDelay = 3;

        private readonly double _targetAlphaDeg;
        private readonly double _maxEngageKnots;
        private double _alphaDeg;
        private double _airborneSeconds;
        private bool _braking;

        public bool Active { get; private set; }
        /// <summary>0..1, extra drag while there is speed to lose.</summary>
        public double SpeedBrake => Active && _braking ? 1 : 0;

        public ApproachPower(AircraftConfig aircraft)
        {
            // Slightly faster than the book approach, for margin in gusts and turns.
            _targetAlphaDeg = aircraft.limits.approachAlphaDeg - 1.5;
            _maxEngageKnots = aircraft.gear.maxExtendSpeedKnots + 20;
        }

        public void Reset()
        {
            Active = _braking = false;
            _airborneSeconds = 0;
        }

        public void Update(ThrottleLever lever, in FlightTelemetry t, bool enabled, bool leverHeld, double dt)
        {
            _airborneSeconds = t.weightOnWheels ? 0 : _airborneSeconds + dt;
            double alpha = t.alpha * SimMath.Rad2Deg;
            _alphaDeg = Active ? SimMath.Damp(_alphaDeg, alpha, 2.0, dt) : alpha;

            bool possible = enabled && !leverHeld && t.gearHandleDown && !t.weightOnWheels && t.engineRunning
                && _airborneSeconds > AirborneDelay && t.calibratedKnots < _maxEngageKnots;
            Active = possible && (Active || lever.Value <= MaxEngageLever);
            if (!Active)
            {
                _braking = false;
                return;
            }

            double height = t.radarAltitudeFt * SimMath.FeetToMetres;
            if (height < FlareHeight)
            {
                _braking = false;
                lever.Set(Math.Max(0, lever.Value - 0.28 * dt));
                return;
            }

            _braking = t.calibratedKnots > (_braking ? 165 : 185);
            double slow = _alphaDeg - _targetAlphaDeg;
            double accelerating = t.axialG - Math.Sin(t.pitch);
            // Slowing down is what we want while fast, so only an approach speed is defended against it.
            double damping = _braking ? 0 : 0.7;
            double rate = SimMath.Clamp(slow * 0.05 - accelerating * damping, -0.35, 0.5);
            lever.Set(SimMath.Clamp(lever.Value + rate * dt, 0, lever.Gate));
        }
    }
}
