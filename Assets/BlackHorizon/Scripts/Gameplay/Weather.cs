using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Gameplay
{
    public enum WeatherKind
    {
        Clear,
        Breezy,
        AfterRain,
    }

    /// <summary>One consistent set of conditions for physics, sky and effects.</summary>
    public readonly struct Weather
    {
        public readonly WindSettings Wind;
        public readonly double VisibilityKm;
        /// <summary>0..1. Moist air condenses earlier over the wings.</summary>
        public readonly double Humidity;
        public readonly double CloudCover;
        /// <summary>0..1 standing water on the runway: longer braking distance and reflections.</summary>
        public readonly double Wetness;

        private Weather(double from, double surface, double aloft, double turbulence, double visibility, double humidity,
            double clouds, double wetness)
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
            Wetness = wetness;
        }

        public static Weather For(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Breezy: return new Weather(235, 14, 34, 1.3, 38, 0.65, 0.55, 0);
                case WeatherKind.AfterRain: return new Weather(255, 17, 42, 1.9, 24, 1.0, 0.75, 0.85);
                default: return new Weather(280, 4, 16, 0.25, 55, 0.45, 0.32, 0);
            }
        }
    }
}
