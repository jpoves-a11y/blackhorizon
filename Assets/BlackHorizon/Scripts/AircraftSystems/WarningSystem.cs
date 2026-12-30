using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.AircraftSystems
{
    [Flags]
    public enum Warning
    {
        None = 0,
        PullUp = 1 << 0,
        Stall = 1 << 1,
        EngineOut = 1 << 2,
        GearUp = 1 << 3,
        Overspeed = 1 << 4,
        GearOverspeed = 1 << 5,
        OverG = 1 << 6,
        FuelLow = 1 << 7,
        Bingo = 1 << 8,
        SinkRate = 1 << 9,
    }

    /// <summary>
    /// Decides which cautions the pilot sees and hears. Every caution has a separate on and off threshold
    /// or a minimum time, because a flickering warning is worse than none.
    /// </summary>
    public sealed class WarningSystem
    {
        private const double LowFuelFraction = 0.08;
        private const double BingoFraction = 0.22;
        /// <summary>In the arcade scheme the speed itself tells, in calibrated knots: below the first it is too low, and above the second it is enough again.</summary>
        private const double TooSlow = 150;
        private const double FastEnough = 165;

        private readonly AircraftConfig _config;
        private readonly double[] _held = new double[32];
        private double _airborneSeconds;

        public Warning Active { get; private set; }
        /// <summary>The one worth a voice message, by urgency.</summary>
        public Warning Primary { get; private set; }

        public WarningSystem(AircraftConfig config)
        {
            _config = config;
        }

        public void Reset()
        {
            Active = Primary = Warning.None;
            _airborneSeconds = 0;
            Array.Clear(_held, 0, _held.Length);
        }

        /// <param name="ground">Nothing while something else keeps the aircraft clear of the ground.</param>
        /// <param name="agile">It is flown in the arcade scheme, which pulls out of a dive in half the distance.</param>
        /// <param name="falling">It ran out of speed and falls.</param>
        public void Update(in RigidState state, in FlightTelemetry t, IGroundModel ground, bool agile, bool falling, double dt)
        {
            _airborneSeconds = t.weightOnWheels ? 0 : _airborneSeconds + dt;
            bool flying = _airborneSeconds > 2.5;
            double agl = t.radarAltitudeFt;
            double sinkFpm = -t.verticalSpeedFpm;
            LimitConfig limits = _config.limits;
            double alphaDeg = t.alpha * SimMath.Rad2Deg;
            double alphaLimit = SimMath.Lerp(_config.control.alphaLimitDeg, _config.control.alphaLimitGearDownDeg, t.gear);

            // Whoever has no speed left cannot pull up. One thing at a time.
            bool slow = falling || agile && !t.gearHandleDown && t.calibratedKnots < (Is(Warning.Stall) ? FastEnough : TooSlow);
            Set(Warning.PullUp, flying && !slow && ground != null && ImpactAhead(state, t, ground, agile), 0.12, slow ? 0 : 0.5, dt);
            Set(Warning.Stall, flying && (slow || alphaDeg > alphaLimit - (Is(Warning.Stall) ? 2.5 : 1.0)), 0.1, 0.4, dt);
            Set(Warning.EngineOut, !t.engineRunning, 0, 0, dt);
            // Low, slow and descending without wheels is a landing about to go wrong.
            Set(Warning.GearUp, flying && !t.gearHandleDown && agl < 900 && t.calibratedKnots < 185 && sinkFpm > 250
                && t.throttle < 0.6, 0.8, 1.0, dt);
            Set(Warning.SinkRate, flying && t.gearHandleDown && agl < 400 && sinkFpm > 1100 + agl * 1.6, 0.2, 0.6, dt);
            double margin = Is(Warning.Overspeed) ? 15 : 0;
            Set(Warning.Overspeed, t.calibratedKnots > limits.maxCalibratedKnots - margin
                || t.mach > limits.maxMach + 0.02 - margin * 0.001, 0.1, 0.5, dt);
            Set(Warning.GearOverspeed, t.gear > 0.02 && t.calibratedKnots > _config.gear.maxExtendSpeedKnots, 0.2, 0.5, dt);
            Set(Warning.OverG, t.loadFactor > _config.control.maxLoadFactor + 0.4, 0, 1.0, dt);
            Set(Warning.FuelLow, t.fuelFraction < LowFuelFraction, 1, 0, dt);
            Set(Warning.Bingo, t.fuelFraction < BingoFraction && t.fuelFraction >= LowFuelFraction, 1, 0, dt);
            Primary = Highest(Active);
        }

        public bool Is(Warning w) => (Active & w) != 0;

        // Flies the escape manoeuvre ahead of time: if the pilot pulls a moment from now, does the path still clear the
        // ground? In the arcade scheme that moment is longer, because nobody there watches out for it.
        private static bool ImpactAhead(in RigidState state, in FlightTelemetry t, IGroundModel ground, bool agile)
        {
            if (t.gearHandleDown && t.calibratedKnots < 210)
            {
                return false;
            }

            const double Step = 0.3, AgileTurn = 20 * SimMath.Deg2Rad;
            double reaction = agile ? 1.6 : 1.0, clearance = agile ? 8 : 12;
            Vec3d v = state.velocity;
            double speed = Math.Max(v.Magnitude, 40);
            double gamma = Math.Asin(SimMath.Clamp(-v.z / speed, -1, 1));
            double load = SimMath.Clamp(5.5 * SimMath.SmoothStep(120, 380, t.calibratedKnots), 1.4, 5.5);
            double turnRate = agile ? AgileTurn : (load - 1) * SimMath.StandardGravity / speed;
            double north = state.position.x, east = state.position.y, altitude = state.Altitude;
            double cosTrack = Math.Cos(t.track), sinTrack = Math.Sin(t.track);
            for (double time = Step; time < 7; time += Step)
            {
                if (time > reaction)
                {
                    gamma = Math.Min(gamma + turnRate * Step, 0.7);
                }

                double forward = speed * Math.Cos(gamma) * Step;
                north += forward * cosTrack;
                east += forward * sinTrack;
                altitude += speed * Math.Sin(gamma) * Step;
                if (altitude - ground.Elevation(north, east) < clearance)
                {
                    return true;
                }
            }

            return false;
        }

        private void Set(Warning w, bool condition, double onDelay, double minimumOn, double dt)
        {
            int index = Index(w);
            if (condition)
            {
                _held[index] = Is(w) ? minimumOn : _held[index] + dt;
                if (!Is(w) && _held[index] >= onDelay)
                {
                    Active |= w;
                    _held[index] = minimumOn;
                }
            }
            else if (Is(w))
            {
                _held[index] -= dt;
                if (_held[index] <= 0)
                {
                    Active &= ~w;
                    _held[index] = 0;
                }
            }
            else
            {
                _held[index] = 0;
            }
        }

        private static int Index(Warning w)
        {
            int bits = (int)w, i = 0;
            while ((bits >>= 1) != 0)
            {
                i++;
            }

            return i;
        }

        private static Warning Highest(Warning active)
        {
            // Enum values are declared in order of urgency, so the lowest set bit wins.
            int bits = (int)active;
            return (Warning)(bits & -bits);
        }
    }
}
