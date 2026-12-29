using System;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Localisation;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Speeds and heights in words, in the units that the flight display uses: km/h and metres with the simple one, knots and feet
    /// with the full one. See <see cref="Hud.DisplaySettings.Everyday"/>.
    /// </summary>
    public static class Figures
    {
        public static string Speed(TextTable texts, double knots, bool everyday) => everyday
            ? texts.Format("unit.kmh", (int)Math.Round(knots * SimMath.KnotsToMs * 0.36) * 10)
            : texts.Format("unit.knots", (int)Math.Round(knots));

        public static string Height(TextTable texts, double feet, bool everyday) => everyday
            ? texts.Format("unit.metres", Math.Round(feet * SimMath.FeetToMetres))
            : texts.Format("unit.feet", Math.Round(feet));

        /// <summary>How fast something comes down.</summary>
        public static string Sinking(TextTable texts, double feetPerMinute, bool everyday) => everyday
            ? texts.Format("unit.metresPerSecond", feetPerMinute * SimMath.FeetToMetres / 60)
            : texts.Format("unit.feetPerMinute", Math.Round(feetPerMinute));
    }
}
