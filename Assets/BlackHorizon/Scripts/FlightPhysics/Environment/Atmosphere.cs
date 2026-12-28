using System;

namespace BlackHorizon.FlightPhysics
{
    public struct AtmosphereSample
    {
        /// <summary>kg/m^3</summary>
        public double density;
        /// <summary>Pa</summary>
        public double pressure;
        /// <summary>K</summary>
        public double temperature;
        /// <summary>m/s</summary>
        public double speedOfSound;
    }

    public interface IAtmosphere
    {
        void Sample(double altitudeMetres, out AtmosphereSample sample);
    }

    /// <summary>
    /// International Standard Atmosphere (ISO 2533) up to 32 km, with an optional temperature
    /// offset for hot and cold days.
    /// </summary>
    public sealed class StandardAtmosphere : IAtmosphere
    {
        public const double SeaLevelPressure = 101325.0;
        public const double SeaLevelTemperature = 288.15;
        public const double SeaLevelDensity = 1.225;
        public const double SeaLevelSpeedOfSound = 340.294;

        private const double GasConstant = 287.05287;
        private const double Gamma = 1.4;
        private const double Lapse = 0.0065;
        private const double TropopauseAltitude = 11000.0;
        private const double TropopauseTemperature = 216.65;
        private const double StratosphereLapseBase = 20000.0;
        private const double UpperLapse = 0.001;

        private static readonly double TropopausePressure =
            SeaLevelPressure * Math.Pow(TropopauseTemperature / SeaLevelTemperature, SimMath.StandardGravity / (GasConstant * Lapse));

        private static readonly double UpperBasePressure =
            TropopausePressure * Math.Exp(-SimMath.StandardGravity * (StratosphereLapseBase - TropopauseAltitude) / (GasConstant * TropopauseTemperature));

        public double TemperatureOffset { get; set; }

        public void Sample(double altitudeMetres, out AtmosphereSample s)
        {
            double h = SimMath.Clamp(altitudeMetres, -500.0, 32000.0);
            double t, p;
            if (h <= TropopauseAltitude)
            {
                t = SeaLevelTemperature - Lapse * h;
                p = SeaLevelPressure * Math.Pow(t / SeaLevelTemperature, SimMath.StandardGravity / (GasConstant * Lapse));
            }
            else if (h <= StratosphereLapseBase)
            {
                t = TropopauseTemperature;
                p = TropopausePressure * Math.Exp(-SimMath.StandardGravity * (h - TropopauseAltitude) / (GasConstant * t));
            }
            else
            {
                t = TropopauseTemperature + UpperLapse * (h - StratosphereLapseBase);
                p = UpperBasePressure * Math.Pow(t / TropopauseTemperature, -SimMath.StandardGravity / (GasConstant * UpperLapse));
            }

            t += TemperatureOffset;
            s.temperature = t;
            s.pressure = p;
            s.density = p / (GasConstant * t);
            s.speedOfSound = Math.Sqrt(Gamma * GasConstant * t);
        }

        /// <summary>
        /// Impact pressure measured by a pitot tube, using the Rayleigh supersonic pitot formula
        /// above Mach 1 because the tube then sits behind a normal shock.
        /// </summary>
        public static double ImpactPressure(double staticPressure, double mach)
        {
            if (mach <= 1.0)
            {
                return staticPressure * (Math.Pow(1 + 0.2 * mach * mach, 3.5) - 1);
            }

            double m2 = mach * mach;
            double ratio = 166.92158 * Math.Pow(mach, 7) / Math.Pow(7 * m2 - 1, 2.5);
            return staticPressure * (ratio - 1);
        }

        /// <summary>Calibrated airspeed in m/s: what the airspeed indicator shows.</summary>
        public static double CalibratedAirspeed(double impactPressure)
        {
            if (impactPressure <= 0)
            {
                return 0;
            }

            double sonicRatio = Math.Pow(1.2, 3.5) - 1;
            double ratio = impactPressure / SeaLevelPressure;
            double m = Math.Sqrt(5 * (Math.Pow(ratio + 1, 2.0 / 7.0) - 1));
            if (ratio > sonicRatio)
            {
                // Above sonic there is no closed form; the fixed point converges in a few iterations.
                for (int i = 0; i < 12; i++)
                {
                    m = 0.88128485 * Math.Sqrt((ratio + 1) * Math.Pow(1 - 1 / (7 * m * m), 2.5));
                }
            }

            return m * SeaLevelSpeedOfSound;
        }

        /// <summary>True airspeed that produces a given calibrated airspeed at altitude.</summary>
        public static double TrueFromCalibrated(double calibrated, in AtmosphereSample air)
        {
            double lo = 0, hi = 4.0;
            for (int i = 0; i < 48; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (CalibratedAirspeed(ImpactPressure(air.pressure, mid)) < calibrated)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return 0.5 * (lo + hi) * air.speedOfSound;
        }
    }
}
