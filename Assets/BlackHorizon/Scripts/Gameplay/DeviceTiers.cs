using System;
using System.Globalization;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Picks a picture quality from the hardware name that iOS reports, such as "iPhone14,2". The table is the one in chapter 10 of
    /// the design document. The governor corrects a wrong guess while the player flies.
    /// </summary>
    public static class DeviceTiers
    {
        public static QualityTier For(string model)
        {
            if (!Read(model, "iPhone", out int family, out int member))
            {
                return QualityTier.High;
            }

            switch (family)
            {
                // The third iPhone SE has the chip of the iPhone 13, but the body and cooling of an iPhone 8.
                case 14: return member == 2 || member == 3 ? QualityTier.High : member == 6 ? QualityTier.Low : QualityTier.Medium;
                case 17: return member <= 2 ? QualityTier.Ultra : QualityTier.High;
                default:
                    return family <= 12 ? QualityTier.Low : family == 13 ? QualityTier.Medium : family == 15 ? QualityTier.High : QualityTier.Ultra;
            }
        }

        /// <summary>Frames per second when the player leaves the choice to the game.</summary>
        public static int FrameRate(QualityTier tier) => tier == QualityTier.Low ? 30 : 60;

        private static bool Read(string model, string prefix, out int family, out int member)
        {
            family = member = 0;
            int comma = model?.IndexOf(',') ?? -1;
            return comma > prefix.Length && model.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(model.Substring(prefix.Length, comma - prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out family)
                && int.TryParse(model.Substring(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out member);
        }
    }
}
