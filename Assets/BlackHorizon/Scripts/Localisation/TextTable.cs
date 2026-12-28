using System;
using System.Collections.Generic;
using System.Globalization;

namespace BlackHorizon.Localisation
{
    /// <summary>What the player picked on the settings screen.</summary>
    public enum LanguageChoice
    {
        /// <summary>The language of the device.</summary>
        Automatic,
        English,
        Spanish,
    }

    /// <summary>One text in every language. A new language needs a field here and a line in <see cref="TextTable.In"/>.</summary>
    [Serializable]
    public struct TextEntry
    {
        public string key;
        public string en;
        public string es;
    }

    /// <summary>Content of Data/Text/texts.json.</summary>
    [Serializable]
    public sealed class TextFile
    {
        public TextEntry[] entries = Array.Empty<TextEntry>();
    }

    /// <summary>
    /// Every word the game shows, in one language. The flight display, the lesson and the menus of both front ends read from
    /// the same table, so nothing can be translated in one place and forgotten in another.
    /// </summary>
    public sealed class TextTable
    {
        public const string English = "en";
        public const string Spanish = "es";

        /// <summary>Returns the keys themselves. Seeing one on the screen means that no table was loaded.</summary>
        public static readonly TextTable None = new TextTable(new TextFile(), English);

        private readonly Dictionary<string, string> _texts;

        /// <summary>Two-letter code.</summary>
        public string Language { get; }
        /// <summary>Decimal and thousands separators.</summary>
        public NumberFormatInfo Numbers { get; }

        public TextTable(TextFile file, string language)
        {
            Language = language;
            Numbers = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            if (language == Spanish)
            {
                Numbers.NumberDecimalSeparator = ",";
                Numbers.NumberGroupSeparator = ".";
            }

            _texts = new Dictionary<string, string>(file.entries.Length, StringComparer.Ordinal);
            foreach (TextEntry entry in file.entries)
            {
                string text = In(entry, language);
                _texts[entry.key] = string.IsNullOrEmpty(text) ? entry.en : text;
            }
        }

        public string this[string key] => _texts.TryGetValue(key, out string text) ? text : key;

        /// <summary>Fills {0}, {1} … and writes numbers the way the language does.</summary>
        public string Format(string key, params object[] values) => string.Format(Numbers, this[key], values);

        /// <summary>
        /// Picks a language. <paramref name="device"/> is what the platform reports: "es-MX", "es", or a name such as "Spanish".
        /// </summary>
        public static string Choose(LanguageChoice choice, string device)
        {
            switch (choice)
            {
                case LanguageChoice.English: return English;
                case LanguageChoice.Spanish: return Spanish;
            }

            string d = (device ?? "").ToLowerInvariant();
            string code = d.Length > 2 && (d[2] == '-' || d[2] == '_') ? d.Substring(0, 2) : d;
            switch (code)
            {
                // Speakers of the other languages of Spain nearly always read Spanish as well.
                case "es": case "spanish":
                case "ca": case "catalan":
                case "gl": case "galician":
                case "eu": case "basque":
                    return Spanish;
                default:
                    return English;
            }
        }

        private static string In(in TextEntry entry, string language) => language == Spanish ? entry.es : entry.en;
    }
}
