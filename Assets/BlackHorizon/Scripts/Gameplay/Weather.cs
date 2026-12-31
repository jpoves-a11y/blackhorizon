using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Gameplay
{
    public enum WeatherKind
    {
        Clear,
        Breezy,
        AfterRain,
        /// <summary>Only in the story: low clouds, a rough sea and little to see.</summary>
        Storm,
    }

    /// <summary>One consistent set of conditions for physics, sky and effects.</summary>
    public readonly struct Weather
    {
        public readonly WindSettings Wind;
        public readonly double VisibilityKm;
        /// <summary>0..1. Moist air condenses earlier over the wings.</summary>
        public readonly double Humidity;
        public readonly double CloudCover;
        /// <summary>Lower and upper edge of the cumulus layer, metres above the sea.</summary>
        public readonly double CloudBase;
        public readonly double CloudTop;
        /// <summary>0..1 standing water on the runway: longer braking distance and reflections.</summary>
        public readonly double Wetness;
        /// <summary>Steepness of the sea, about 0.3 on a calm day and 1.1 in a fresh wind.</summary>
        public readonly double Waves;
        /// <summary>0..1 share of the crests that break into foam.</summary>
        public readonly double WhiteCaps;

        private Weather(double from, double surface, double aloft, double turbulence, double visibility, double humidity,
            double clouds, double cloudBase, double cloudTop, double wetness)
        {
            Wind = new WindSettings
            {
                directionFromDeg = from,
                surfaceSpeedKnots = surface,
                aloftSpeedKnots = aloft,
                turbulenceRms = turbulence,
            };
            VisibilityKm = visibility;
            Humidity = humidity;
            CloudCover = clouds;
            CloudBase = cloudBase;
            CloudTop = cloudTop;
            Wetness = wetness;
            // The first white horses appear at about ten knots.
            Waves = 0.24 + 0.05 * surface;
            WhiteCaps = SimMath.SmoothStep(9, 26, surface);
        }

        public static Weather For(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Breezy: return new Weather(235, 14, 34, 1.3, 38, 0.65, 0.55, 1150, 2300, 0);
                case WeatherKind.AfterRain: return new Weather(255, 17, 42, 1.9, 24, 1.0, 0.75, 900, 2500, 0.85);
                case WeatherKind.Storm: return new Weather(230, 23, 46, 2.3, 8, 1.0, 0.97, 560, 2600, 1);
                default: return new Weather(280, 4, 16, 0.25, 55, 0.45, 0.32, 1500, 2400, 0);
            }
        }
    }
}
