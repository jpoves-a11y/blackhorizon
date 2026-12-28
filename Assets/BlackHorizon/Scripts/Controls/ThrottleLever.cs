using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// Throttle quadrant with a gate at military power. The lever stops at the gate and only passes
    /// it after a deliberate extra push, so the afterburner is never lit by accident.
    /// </summary>
    public sealed class ThrottleLever
    {
        private const double GateUpPoints = 26;
        private const double GateDownPoints = 12;

        private readonly double _gate;
        private double _resistance;

        public double Value { get; private set; }
        public double Gate => _gate;
        public bool InAfterburner => Value > _gate + 1e-6;
        /// <summary>Raised when the lever hits the gate and when it breaks through: true for through.</summary>
        public event Action<bool> GateFelt;

        public ThrottleLever(double gate)
        {
            _gate = gate;
        }

        public void Set(double value)
        {
            Value = SimMath.Clamp01(value);
            _resistance = 0;
        }

        /// <summary>Moves the lever by finger travel. trackLength is the travel from idle to full, in points.</summary>
        public void Drag(double points, double trackLength)
        {
            double delta = points / Math.Max(1, trackLength);
            bool atGate = Math.Abs(Value - _gate) < 1e-9;
            if (atGate)
            {
                _resistance += points;
                if (_resistance > GateUpPoints)
                {
                    Value = Math.Min(1, _gate + 0.02);
                    _resistance = 0;
                    GateFelt?.Invoke(true);
                }
                else if (_resistance < -GateDownPoints)
                {
                    Value = _gate - 0.01;
                    _resistance = 0;
                }

                return;
            }

            double next = SimMath.Clamp01(Value + delta);
            if ((Value - _gate) * (next - _gate) <= 0)
            {
                next = _gate;
                _resistance = 0;
                GateFelt?.Invoke(false);
            }

            Value = next;
        }

        /// <summary>Lets go of any force built up against the gate.</summary>
        public void Release() => _resistance = 0;
    }
}
