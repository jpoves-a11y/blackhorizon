using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Gameplay
{
    /// <summary>Heat pressure as reported by the operating system.</summary>
    public enum ThermalState
    {
        Nominal,
        Fair,
        Serious,
        Critical,
    }

    /// <summary>
    /// Holds the frame rate by trading resolution first and optional effects second. A display that waits for its
    /// refresh hides how much time is left, so the governor probes upwards carefully and remembers what failed.
    /// </summary>
    public sealed class QualityGovernor
    {
        public const int MaxReduction = 3;
        private const double Window = 0.6;

        private double _targetMs = 1000.0 / 60;
        private double _minScale = 0.6;
        private double _maxScale = 1;
        private double _sum;
        private int _frames;
        private double _elapsed;
        private double _calm;
        private double _patience = 4;
        private double _failedScale = 10;

        /// <summary>Share of the full resolution on each axis.</summary>
        public double Scale { get; private set; } = 1;
        /// <summary>How many steps of optional effects are switched off, 0 to <see cref="MaxReduction"/>.</summary>
        public int Reduction { get; private set; }
        public double AverageMs { get; private set; }
        public int TargetFps { get; private set; } = 60;

        public void Configure(int targetFps, double minScale, double maxScale)
        {
            TargetFps = targetFps;
            _targetMs = 1000.0 / targetFps;
            _minScale = minScale;
            _maxScale = maxScale;
            Scale = maxScale;
            Reduction = 0;
            _failedScale = 10;
            _patience = 4;
            Restart();
        }

        /// <summary>Forgets the current measurement, for example after a loading pause.</summary>
        public void Restart()
        {
            _sum = _elapsed = _calm = 0;
            _frames = 0;
        }

        /// <summary>Reports one frame. Returns true when <see cref="Scale"/> or <see cref="Reduction"/> changed.</summary>
        public bool Report(double frameMs, ThermalState heat = ThermalState.Nominal)
        {
            // A single long frame is loading or a switch to another app, not a trend.
            if (frameMs > 250 || frameMs <= 0)
            {
                return false;
            }

            _sum += frameMs;
            _frames++;
            _elapsed += frameMs / 1000;
            if (_elapsed < Window)
            {
                return false;
            }

            AverageMs = _sum / _frames;
            double window = _elapsed;
            _sum = _elapsed = 0;
            _frames = 0;

            double ceiling = heat == ThermalState.Critical ? _minScale
                : heat == ThermalState.Serious ? Math.Max(_minScale, _maxScale * 0.8) : _maxScale;
            if (Scale > ceiling + 1e-6)
            {
                Scale = ceiling;
                _calm = 0;
                return true;
            }

            double load = AverageMs / _targetMs;
            if (load > 1.07)
            {
                _calm = 0;
                if (Scale > _minScale + 1e-6)
                {
                    _failedScale = Scale;
                    _patience = Math.Min(60, _patience * 1.6);
                    Scale = Math.Max(_minScale, Scale * SimMath.Clamp(1 / Math.Sqrt(load), 0.75, 0.95));
                    return true;
                }

                if (load > 1.15 && Reduction < MaxReduction)
                {
                    Reduction++;
                    return true;
                }

                return false;
            }

            _calm += window;
            if (_calm < _patience || load > 1.03)
            {
                return false;
            }

            _calm = 0;
            if (Reduction > 0 && _patience < 30)
            {
                Reduction--;
                _patience = Math.Min(60, _patience * 1.6);
                return true;
            }

            // Close to the last failure the steps get small, so the picture settles instead of pumping.
            double next = Math.Min(ceiling, Scale * 1.07);
            if (next >= _failedScale - 1e-6)
            {
                next = Math.Min(next, Scale + 0.25 * (_failedScale - Scale));
            }

            if (next - Scale < 0.01)
            {
                return false;
            }

            Scale = next;
            return true;
        }
    }
}
