using System;

namespace BlackHorizon.Combat
{
    /// <summary>When the next fighters come, and how many of them: the first one alone, then more, and a pause after each wave.</summary>
    public sealed class WaveClock
    {
        private readonly WaveConfig _config;
        private double _wait;

        /// <summary>How many waves have come in this flight.</summary>
        public int Number { get; private set; }

        public WaveClock(WaveConfig config)
        {
            _config = config;
            Reset();
        }

        public void Reset()
        {
            Number = 0;
            _wait = _config.firstSeconds;
        }

        /// <summary>A wave is over.</summary>
        /// <param name="longer">Times the usual pause.</param>
        public void Rest(double longer) => _wait = Math.Max(_wait, _config.pauseSeconds * longer);

        /// <summary>Nobody comes now, and not right after it either.</summary>
        public void Hold() => _wait = Math.Max(_wait, _config.firstSeconds);

        /// <param name="least">Never fewer than this, for the level of difficulty.</param>
        /// <param name="most">Never more than this at once.</param>
        /// <param name="room">So many places are free. A wave waits until there is one for each of it.</param>
        /// <returns>How many come in this frame. Nearly always none.</returns>
        public int Update(int least, int most, int room, double dt)
        {
            _wait = Math.Max(0, _wait - dt);
            int size = Math.Max(least, Math.Min(most, _config.sizes[Math.Min(Number, _config.sizes.Length - 1)]));
            if (_wait > 0 || size > room)
            {
                return 0;
            }

            Number++;
            return size;
        }
    }
}
