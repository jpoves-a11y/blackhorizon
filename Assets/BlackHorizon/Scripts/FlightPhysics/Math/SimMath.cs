using System;

namespace BlackHorizon.FlightPhysics
{
    public static class SimMath
    {
        public const double Deg2Rad = Math.PI / 180.0;
        public const double Rad2Deg = 180.0 / Math.PI;
        public const double KnotsToMs = 0.514444444444;
        public const double MsToKnots = 1.0 / KnotsToMs;
        public const double FeetToMetres = 0.3048;
        public const double MetresToFeet = 1.0 / FeetToMetres;
        public const double PoundForceToNewton = 4.4482216152605;
        public const double StandardGravity = 9.80665;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public static double SmoothStep(double edge0, double edge1, double v)
        {
            double t = Clamp01((v - edge0) / (edge1 - edge0));
            return t * t * (3 - 2 * t);
        }

        public static double MoveTowards(double current, double target, double maxDelta)
        {
            double d = target - current;
            return Math.Abs(d) <= maxDelta ? target : current + Math.Sign(d) * maxDelta;
        }

        /// <summary>Frame-rate independent exponential approach. rate is in 1/s.</summary>
        public static double Damp(double current, double target, double rate, double dt)
            => target + (current - target) * Math.Exp(-rate * dt);

        /// <summary>Wraps to (-pi, pi].</summary>
        public static double WrapPi(double a)
        {
            a %= 2 * Math.PI;
            if (a > Math.PI) a -= 2 * Math.PI;
            else if (a <= -Math.PI) a += 2 * Math.PI;
            return a;
        }

        /// <summary>Wraps to [0, 360).</summary>
        public static double Wrap360(double degrees)
        {
            degrees %= 360.0;
            return degrees < 0 ? degrees + 360.0 : degrees;
        }

        /// <summary>
        /// Stick shaping: mostly cubic around centre for precision, linear at full deflection.
        /// expo 0 is linear, 1 is fully cubic.
        /// </summary>
        public static double Expo(double v, double expo) => v * (1 - expo) + v * v * v * expo;

        public static double DeadZone(double v, double zone)
        {
            double a = Math.Abs(v);
            return a <= zone ? 0 : Math.Sign(v) * (a - zone) / (1 - zone);
        }
    }
}
