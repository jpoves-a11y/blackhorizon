using System;

namespace BlackHorizon.Audio
{
    /// <summary>
    /// Keeps the sum of all sounds below full scale. A peak lowers the volume at once; afterwards it returns within about a quarter
    /// of a second, so a crash next to a roaring engine gets louder without cracking.
    /// </summary>
    public sealed class PeakLimiter
    {
        public const float Ceiling = 0.96f;
        private const double ReleaseSeconds = 0.25;

        private float _gain = 1;

        /// <summary>Limits a block of interleaved samples in place.</summary>
        public void Process(float[] samples, int channels, int sampleRate)
        {
            float release = (float)(1 - Math.Exp(-1 / (ReleaseSeconds * sampleRate)));
            for (int i = 0; i + channels <= samples.Length; i += channels)
            {
                float peak = 0;
                for (int c = 0; c < channels; c++)
                {
                    peak = Math.Max(peak, Math.Abs(samples[i + c]));
                }

                _gain += (1 - _gain) * release;
                if (peak * _gain > Ceiling)
                {
                    _gain = Ceiling / peak;
                }

                for (int c = 0; c < channels; c++)
                {
                    samples[i + c] *= _gain;
                }
            }
        }
    }
}
