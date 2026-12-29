using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    public enum HudDetail
    {
        /// <summary>Only what the player needs, in units of every day.</summary>
        Simple,
        /// <summary>Everything a pilot would look for: pitch ladder, moving scales, load, angle of attack. Knots and feet.</summary>
        Full,
    }

    /// <summary>How much the flight display shows and how strongly. Saved as part of the settings file.</summary>
    [Serializable]
    public sealed class DisplaySettings
    {
        public const double MostTransparent = 0.7;
        private const double Standard = 0.3;

        public HudDetail detail = HudDetail.Simple;
        /// <summary>
        /// 0 is solid. It counts for everything that lies over the picture except warnings, and what the player holds or should press now.
        /// </summary>
        public double transparency = Standard;

        /// <summary>Kilometres per hour and metres instead of knots and feet, wherever the game writes a figure.</summary>
        public bool Everyday => detail == HudDetail.Simple;

        /// <summary>Repairs values from an old or damaged settings file.</summary>
        public void Sanitise()
        {
            if (!Enum.IsDefined(typeof(HudDetail), detail))
            {
                detail = HudDetail.Simple;
            }

            transparency = double.IsNaN(transparency) ? Standard : SimMath.Clamp(transparency, 0, MostTransparent);
        }
    }
}
