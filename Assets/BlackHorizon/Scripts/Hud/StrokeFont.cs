using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    public enum TextAlign
    {
        Left,
        Centre,
        Right,
    }

    /// <summary>
    /// Single-stroke capital alphabet drawn for this project on a 4 by 6 grid, with the accents of Spanish above it.
    /// Each glyph is a list of polylines; each pair of digits is one grid point.
    /// </summary>
    public static class StrokeFont
    {
        private const double Advance = 5.6 / 6.0;
        private const double NarrowAdvance = 2.0 / 6.0;
        /// <summary>Digits in the longest polyline of the alphabet.</summary>
        private const int LongestLine = 40;

        private static readonly Dictionary<char, byte[][]> Glyphs = Build();

        /// <summary>False for a character this font cannot draw.</summary>
        public static bool Draws(char c) => c == ' ' || Glyphs.ContainsKey(char.ToUpperInvariant(c));

        public static double Measure(string text, double height)
        {
            double w = 0;
            foreach (char c in text)
            {
                w += AdvanceOf(c);
            }

            return Math.Max(0, w * height - 1.6 / 6.0 * height);
        }

        /// <summary>Draws text with its baseline at y.</summary>
        public static void Text(this VectorCanvas canvas, string text, double x, double y, double height,
            TextAlign align = TextAlign.Left)
        {
            if (align != TextAlign.Left)
            {
                x -= Measure(text, height) * (align == TextAlign.Centre ? 0.5 : 1.0);
            }

            double unit = height / 6.0;
            foreach (char raw in text)
            {
                char c = char.ToUpperInvariant(raw);
                if (Glyphs.TryGetValue(c, out byte[][] lines))
                {
                    DrawGlyph(canvas, lines, x, y, unit, 0, 1);
                }

                x += AdvanceOf(raw) * height;
            }
        }

        /// <summary>Draws text rotated about its anchor. Used by the pitch ladder.</summary>
        public static void RotatedText(this VectorCanvas canvas, string text, double x, double y, double height,
            double sin, double cos, TextAlign align)
        {
            double along = align == TextAlign.Left ? 0 : -Measure(text, height) * (align == TextAlign.Centre ? 0.5 : 1.0);
            double unit = height / 6.0;
            foreach (char raw in text)
            {
                if (Glyphs.TryGetValue(char.ToUpperInvariant(raw), out byte[][] lines))
                {
                    DrawGlyph(canvas, lines, x + along * cos, y + along * sin, unit, sin, cos);
                }

                along += AdvanceOf(raw) * height;
            }
        }

        /// <summary>How wide <see cref="Number"/> draws a value.</summary>
        public static double MeasureNumber(int value, double height, int minimumDigits = 1)
        {
            int count = 1;
            for (long v = Math.Abs((long)value) / 10; v > 0; v /= 10)
            {
                count++;
            }

            return (Math.Max(count, minimumDigits) + (value < 0 ? 1 : 0)) * Advance * height - 1.6 / 6.0 * height;
        }

        /// <summary>How wide <see cref="Decimal"/> draws a value.</summary>
        public static double MeasureDecimal(double value, double height, int places = 1)
        {
            int total = Smallest(value, places);
            return MeasureNumber(total / Scale(places), height) + (NarrowAdvance + (places + (value < 0 && total > 0 ? 1 : 0)) * Advance) * height;
        }

        private static int Scale(int places) => places == 2 ? 100 : 10;

        // The value in units of its last decimal place, without a sign.
        private static int Smallest(double value, int places) => (int)Math.Round(Math.Abs(value) * Scale(places));

        /// <summary>Whole numbers without creating a string every frame.</summary>
        public static void Number(this VectorCanvas canvas, int value, double x, double y, double height,
            TextAlign align = TextAlign.Left, int minimumDigits = 1)
        {
            Span<char> digits = stackalloc char[12];
            int count = 0;
            long v = Math.Abs((long)value);
            do
            {
                digits[count++] = (char)('0' + v % 10);
                v /= 10;
            }
            while (v > 0 || count < minimumDigits);

            if (value < 0)
            {
                digits[count++] = '-';
            }

            if (align != TextAlign.Left)
            {
                x -= MeasureNumber(value, height, minimumDigits) * (align == TextAlign.Centre ? 0.5 : 1.0);
            }

            double unit = height / 6.0;
            for (int i = count - 1; i >= 0; i--)
            {
                DrawGlyph(canvas, Glyphs[digits[i]], x, y, unit, 0, 1);
                x += Advance * height;
            }
        }

        /// <summary>One decimal place, again without garbage.</summary>
        /// <param name="point">What stands between the whole and the decimal places in the player's language.</param>
        public static void Decimal(this VectorCanvas canvas, double value, double x, double y, double height,
            TextAlign align = TextAlign.Left, int places = 1, char point = '.')
        {
            int total = Smallest(value, places), whole = total / Scale(places), fraction = total % Scale(places);
            if (align != TextAlign.Left)
            {
                x -= MeasureDecimal(value, height, places) * (align == TextAlign.Centre ? 0.5 : 1.0);
            }

            double unit = height / 6.0;
            if (value < 0 && total > 0)
            {
                DrawGlyph(canvas, Glyphs['-'], x, y, unit, 0, 1);
                x += Advance * height;
            }

            canvas.Number(whole, x, y, height);
            x += MeasureNumber(whole, height) + 1.6 / 6.0 * height;
            DrawGlyph(canvas, Glyphs[point], x, y, unit, 0, 1);
            x += NarrowAdvance * height;
            canvas.Number(fraction, x, y, height, TextAlign.Left, places);
        }

        private static double AdvanceOf(char c)
        {
            switch (c)
            {
                case ' ':
                    return 3.6 / 6.0;
                case '.':
                case ',':
                case ':':
                case '\'':
                case '!':
                case '\u00A1':
                case 'I':
                case 'i':
                case '\u00CD':
                case '\u00ED':
                    return NarrowAdvance;
                default:
                    return Advance;
            }
        }

        private static void DrawGlyph(VectorCanvas canvas, byte[][] lines, double x, double y, double unit, double sin, double cos)
        {
            Span<double> points = stackalloc double[LongestLine];
            foreach (byte[] line in lines)
            {
                for (int i = 0; i < line.Length; i += 2)
                {
                    double gx = line[i] * unit, gy = line[i + 1] * unit;
                    points[i] = x + gx * cos - gy * sin;
                    points[i + 1] = y + gx * sin + gy * cos;
                }

                canvas.Path(points.Slice(0, line.Length));
            }
        }

        private static Dictionary<char, byte[][]> Build()
        {
            var source = new Dictionary<char, string>
            {
                ['0'] = "103041453616050110",
                ['1'] = "152620 1030",
                ['2'] = "05163645440040",
                ['3'] = "05163645443313 334241301001",
                ['4'] = "30360242",
                ['5'] = "460603334241301001",
                ['6'] = "453616050110304142331302",
                ['7'] = "06464510",
                ['8'] = "13040516364544331302011030414233",
                ['9'] = "011030414536160504133344",
                ['A'] = "000416364440 0242",
                ['B'] = "00063645443303 3342413000",
                ['C'] = "4536160501103041",
                ['D'] = "00062644422000",
                ['E'] = "46060040 0333",
                ['F'] = "460600 0333",
                ['G'] = "45361605011030414323",
                ['H'] = "0006 4046 0343",
                ['I'] = "0006",
                ['J'] = "4641301001",
                ['K'] = "0006 4602 1340",
                ['L'] = "060040",
                ['M'] = "0006234640",
                ['N'] = "00064046",
                ['O'] = "103041453616050110",
                ['P'] = "00063645443303",
                ['Q'] = "103041453616050110 2240",
                ['R'] = "00063645443303 2340",
                ['S'] = "453616050413334241301001",
                ['T'] = "0646 2620",
                ['U'] = "060110304146",
                ['V'] = "062046",
                ['W'] = "0610233046",
                ['X'] = "0046 0640",
                ['Y'] = "062346 2320",
                ['Z'] = "06460040",
                ['-'] = "0343",
                ['+'] = "0343 2125",
                ['.'] = "0001",
                [','] = "1100",
                [':'] = "0102 0405",
                ['/'] = "0046",
                ['%'] = "0046 0506 4041",
                ['('] = "26151120",
                [')'] = "06151100",
                ['<'] = "350331",
                ['>'] = "053301",
                ['='] = "0242 0444",
                ['\''] = "0604",
                ['!'] = "0603 0000",
                ['?'] = "051636454422 2120",
                ['\u00A1'] = "0003 0606",
                ['\u00BF'] = "413010010224 2526",
                ['*'] = "0541 0145 2125",
                ['^'] = "042644",
                ['\u00B0'] = "1405162514",
                ['_'] = "0040",
            };
            foreach (string pair in new[] { "A\u00C1", "E\u00C9", "O\u00D3", "U\u00DA" })
            {
                source[pair[1]] = source[pair[0]] + " 1728";
            }

            source['\u00CD'] = source['I'] + " 0718";
            source['\u00D1'] = source['N'] + " 07183748";
            source['\u00DC'] = source['U'] + " 1718 3738";

            var glyphs = new Dictionary<char, byte[][]>();
            foreach (KeyValuePair<char, string> pair in source)
            {
                string[] parts = pair.Value.Split(' ');
                var lines = new List<byte[]>();
                foreach (string part in parts)
                {
                    var line = new byte[part.Length];
                    for (int i = 0; i < part.Length; i++)
                    {
                        line[i] = (byte)(part[i] - '0');
                    }

                    lines.Add(line);
                }

                glyphs[pair.Key] = lines.ToArray();
            }

            return glyphs;
        }
    }
}
