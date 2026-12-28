using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Small xorshift generator. System.Random is avoided because its sequence is not
    /// guaranteed to match between .NET runtimes, which would make replays and tests diverge.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;
        private double _spare;
        private bool _hasSpare;

        public DeterministicRandom(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
            for (int i = 0; i < 4; i++)
            {
                NextULong();
            }
        }

        public ulong NextULong()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        public double Range(double lo, double hi) => lo + (hi - lo) * NextDouble();

        /// <summary>Standard normal deviate (Marsaglia polar method).</summary>
        public double NextGaussian()
        {
            if (_hasSpare)
            {
                _hasSpare = false;
                return _spare;
            }

            double u, v, s;
            do
            {
                u = 2 * NextDouble() - 1;
                v = 2 * NextDouble() - 1;
                s = u * u + v * v;
            }
            while (s >= 1 || s == 0);

            double m = Math.Sqrt(-2 * Math.Log(s) / s);
            _spare = v * m;
            _hasSpare = true;
            return u * m;
        }
    }
}
