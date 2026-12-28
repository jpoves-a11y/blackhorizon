using System;

namespace BlackHorizon.FlightPhysics
{
    [Serializable]
    public sealed class WindSettings
    {
        /// <summary>Direction the wind blows from, degrees true, as reported by a control tower.</summary>
        public double directionFromDeg;
        /// <summary>Mean wind 10 m above the ground, in knots.</summary>
        public double surfaceSpeedKnots;
        /// <summary>Mean wind at 3 km and above, in knots.</summary>
        public double aloftSpeedKnots;
        /// <summary>Turbulence RMS near the ground, m/s. About 1 is light, 3 moderate, 5 severe.</summary>
        public double turbulenceRms;
    }

    /// <summary>
    /// Mean wind with a surface boundary layer plus continuous turbulence. Turbulence is
    /// white noise shaped by first-order filters whose length scales follow the low-altitude
    /// Dryden model in MIL-F-8785C, so gusts are short and choppy near the ground and long
    /// and rolling at height.
    /// </summary>
    public sealed class WindField
    {
        private readonly DeterministicRandom _random;
        private Vec3d _gust;

        public WindSettings Settings { get; set; }

        /// <summary>Turbulent component in body axes, m/s.</summary>
        public Vec3d Gust => _gust;

        public WindField(WindSettings settings, ulong seed)
        {
            Settings = settings ?? new WindSettings();
            _random = new DeterministicRandom(seed);
        }

        /// <summary>Mean wind velocity (the direction air moves towards) in NED, m/s.</summary>
        public Vec3d MeanWind(double heightAboveGround)
        {
            double h = Math.Max(heightAboveGround, 0.5);
            double surface = Settings.surfaceSpeedKnots * Math.Pow(Math.Min(h, 300.0) / 10.0, 1.0 / 7.0);
            double knots = h <= 300.0
                ? surface
                : SimMath.Lerp(surface, Settings.aloftSpeedKnots, SimMath.SmoothStep(300.0, 3000.0, h));
            double towards = (Settings.directionFromDeg + 180.0) * SimMath.Deg2Rad;
            double ms = knots * SimMath.KnotsToMs;
            return new Vec3d(Math.Cos(towards) * ms, Math.Sin(towards) * ms, 0);
        }

        /// <summary>Advances the gust filters. Call once per simulation step.</summary>
        public void Step(double heightAboveGround, double airspeed, double dt)
        {
            double rms = Settings.turbulenceRms;
            if (rms <= 0)
            {
                _gust = Vec3d.Zero;
                return;
            }

            double hFeet = SimMath.Clamp(heightAboveGround * SimMath.MetresToFeet, 10.0, 1000.0);
            double denominator = Math.Pow(0.177 + 0.000823 * hFeet, 1.2);
            double horizontalScale = hFeet / denominator * SimMath.FeetToMetres;
            double verticalScale = hFeet * SimMath.FeetToMetres;
            if (heightAboveGround > 300.0)
            {
                double t = SimMath.SmoothStep(300.0, 600.0, heightAboveGround);
                horizontalScale = SimMath.Lerp(horizontalScale, 533.0, t);
                verticalScale = SimMath.Lerp(verticalScale, 533.0, t);
            }

            // Convective turbulence fades out above the mixing layer.
            double altitudeFade = 1.0 - 0.75 * SimMath.SmoothStep(1500.0, 6000.0, heightAboveGround);
            double sigmaVertical = rms * altitudeFade;
            double sigmaHorizontal = sigmaVertical / Math.Pow(0.177 + 0.000823 * hFeet, 0.4);

            double v = Math.Max(airspeed, 15.0);
            _gust.x = Filter(_gust.x, sigmaHorizontal, horizontalScale / v, dt);
            _gust.y = Filter(_gust.y, sigmaHorizontal, horizontalScale / v, dt);
            _gust.z = Filter(_gust.z, sigmaVertical, verticalScale / v, dt);
        }

        // Exact discretisation of a first-order Gauss-Markov process, so RMS is independent of dt.
        private double Filter(double state, double sigma, double timeConstant, double dt)
        {
            double a = Math.Exp(-dt / Math.Max(timeConstant, 0.02));
            return a * state + sigma * Math.Sqrt(1 - a * a) * _random.NextGaussian();
        }
    }
}
