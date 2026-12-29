using System;

namespace BlackHorizon.Combat
{
    /// <summary>How much of one weapon is left. What was used comes back by itself, one piece after the other.</summary>
    public sealed class WeaponStock
    {
        private readonly double _secondsForOne;
        private double _waited;

        public int Most { get; }
        public int Left { get; private set; }
        /// <summary>0..1, how much of the next piece has come back. 1 when nothing is missing.</summary>
        public double Refill => Left >= Most ? 1 : Math.Min(1, _waited / _secondsForOne);
        /// <summary>0..1, how full it is.</summary>
        public double Share => (double)Left / Most;

        public WeaponStock(int most, double secondsForOne)
        {
            Most = most;
            _secondsForOne = secondsForOne;
            Fill();
        }

        /// <summary>Everything is back at once.</summary>
        public void Fill()
        {
            Left = Most;
            _waited = 0;
        }

        /// <summary>Uses one. False when there is none.</summary>
        public bool Take()
        {
            if (Left <= 0)
            {
                return false;
            }

            Left--;
            return true;
        }

        public void Update(double dt)
        {
            _waited = Left < Most ? _waited + dt : 0;
            while (_waited >= _secondsForOne && Left < Most)
            {
                _waited -= _secondsForOne;
                Left++;
            }
        }
    }
}
