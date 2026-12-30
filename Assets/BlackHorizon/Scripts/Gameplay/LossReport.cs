using System.Text;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Localisation;

namespace BlackHorizon.Gameplay
{
    /// <summary>How a flight came to its end, and how to tell the player.</summary>
    public struct LossReport
    {
        /// <summary>What the accident began with. Nothing when it only came to rest where it cannot fly on.</summary>
        public CrashCause cause;
        /// <summary>What had come off by then, one bit per <see cref="AirframePart"/>.</summary>
        public uint parts;
        /// <summary>One blow took everything, so there is no point in counting parts.</summary>
        public bool shattered;
        /// <summary>Speed at that moment.</summary>
        public double knots;
        /// <summary>It slid to a stop instead of being wrecked at speed, on the ground or on the water.</summary>
        public bool resting;
        public bool afloat;
        /// <summary>It was still whole enough around the cockpit to climb out.</summary>
        public bool unharmed;
        /// <summary>Nobody had lowered the wheels.</summary>
        public bool wheelsUp;
        /// <summary>It had run out of speed and fell.</summary>
        public bool fell;
        /// <summary>What the player had shot down and destroyed in this flight.</summary>
        public int fighters;
        public int targets;

        public string Title(TextTable texts) => texts[unharmed ? "lost.titleUnharmed" : "lost.title"];

        /// <param name="everyday">Kilometres per hour instead of knots.</param>
        public string Text(TextTable texts, bool everyday = true)
        {
            var text = new StringBuilder();
            string key = cause == CrashCause.None && resting && wheelsUp ? "lost.wheelsUp" : Key(cause);
            if (key != null)
            {
                text.Append(texts.Format(key, Figures.Speed(texts, knots, everyday)));
            }

            if (fell)
            {
                text.Append(text.Length > 0 ? " " : "").Append(texts["lost.fell"]);
            }

            if (unharmed)
            {
                text.Append(text.Length > 0 ? " " : "").Append(texts[afloat ? "lost.ditched" : "lost.stranded"]);
            }

            string broken = shattered ? "" : Broken(texts);
            if (shattered || broken.Length > 0)
            {
                text.Append(text.Length > 0 ? " " : "").Append(shattered ? texts["lost.shattered"] : texts.Format("lost.broken", broken));
            }

            Count(text, texts, "lost.fighters", fighters);
            Count(text, texts, "lost.targets", targets);
            return text.ToString();
        }

        // Before the end the player also did well.
        private static void Count(StringBuilder text, TextTable texts, string key, int number)
        {
            if (number > 0)
            {
                text.Append(text.Length > 0 ? " " : "").Append(number == 1 ? texts[key + ".one"] : texts.Format(key, number.ToString(texts.Numbers)));
            }
        }

        private static string Key(CrashCause cause)
        {
            switch (cause)
            {
                case CrashCause.Terrain: return "lost.ground";
                case CrashCause.Water: return "lost.water";
                case CrashCause.StructuralFailure: return "lost.structure";
                case CrashCause.GearCollapse: return "lost.gear";
                case CrashCause.Tree: return "lost.tree";
                case CrashCause.Building: return "lost.building";
                case CrashCause.Mast: return "lost.mast";
                case CrashCause.Vehicle: return "lost.vehicle";
                case CrashCause.Aircraft: return "lost.aircraft";
                case CrashCause.Ship: return "lost.ship";
                case CrashCause.Missile: return "lost.missile";
                case CrashCause.Gunfire: return "lost.gunfire";
                case CrashCause.Fighter: return "lost.fighter";
                default: return null;
            }
        }

        // A wing takes its tip along, so that is not worth a word of its own.
        private string Broken(TextTable texts)
        {
            uint left = parts;
            left &= (left & AirframeDamage.Bit(AirframePart.LeftWing)) != 0 ? ~AirframeDamage.Bit(AirframePart.LeftTip) : uint.MaxValue;
            left &= (left & AirframeDamage.Bit(AirframePart.RightWing)) != 0 ? ~AirframeDamage.Bit(AirframePart.RightTip) : uint.MaxValue;
            var list = new StringBuilder();
            for (int i = 0; i < AirframeDamage.Structural; i++)
            {
                if ((left & 1u << i) != 0)
                {
                    list.Append(list.Length > 0 ? ", " : "").Append(texts["part." + (AirframePart)i]);
                }
            }

            return list.ToString();
        }
    }
}
