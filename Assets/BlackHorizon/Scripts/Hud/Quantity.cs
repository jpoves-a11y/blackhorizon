using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>Numbers with their unit behind them, drawn without creating strings.</summary>
    internal static class Quantity
    {
        private const double MetresPerMile = 1852;
        /// <summary>Between a number and its unit, as a share of the height of the number.</summary>
        private const double Gap = 0.45;
        /// <summary>No distance at 9 points is wider than this.</summary>
        public const double WidestDistance = 48;

        public static void Whole(VectorCanvas canvas, int value, string unit, double x, double y, double size, double unitSize, TextAlign align)
        {
            double number = StrokeFont.MeasureNumber(value, size);
            x -= Before(number + Gap * size + StrokeFont.Measure(unit, unitSize), align);
            canvas.Number(value, x, y, size);
            canvas.Text(unit, x + number + Gap * size, y, unitSize);
        }

        /// <summary>A word and "+300" behind it, centred together.</summary>
        public static void Labelled(VectorCanvas canvas, string label, int points, double x, double y, double size)
        {
            double word = StrokeFont.Measure(label, size) + 0.9 * size, plus = StrokeFont.Measure("+ ", size);
            x -= 0.5 * (word + plus + StrokeFont.MeasureNumber(points, size));
            canvas.Text(label, x, y, size);
            canvas.Text("+", x + word, y, size);
            canvas.Number(points, x + word + plus, y, size);
        }

        /// <summary>"350 m", "3.4 km", "12 km". Without the units of every day, nautical miles as a bare number.</summary>
        public static void Distance(VectorCanvas canvas, HudWords words, double metres, bool everyday, double x, double y, double size,
            TextAlign align)
        {
            if (!everyday)
            {
                canvas.Decimal(metres / MetresPerMile, x, y, size, align);
            }
            else if (metres < 1000)
            {
                Whole(canvas, (int)Math.Round(metres / 50) * 50, words.Metres, x, y, size, size, align);
            }
            else if (metres > 9950)
            {
                Whole(canvas, (int)Math.Round(metres / 1000), words.Kilometres, x, y, size, size, align);
            }
            else
            {
                double number = StrokeFont.MeasureDecimal(metres / 1000, size);
                x -= Before(number + Gap * size + StrokeFont.Measure(words.Kilometres, size), align);
                canvas.Decimal(metres / 1000, x, y, size, TextAlign.Left, 1, words.Point);
                canvas.Text(words.Kilometres, x + number + Gap * size, y, size);
            }
        }

        private static double Before(double width, TextAlign align) => align == TextAlign.Left ? 0 : align == TextAlign.Centre ? 0.5 * width : width;

        /// <summary>A bar with a dark ground, for health and for whatever fills up.</summary>
        public static void Bar(VectorCanvas canvas, double x, double y, double width, double height, double share, uint color, double alpha)
        {
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Panel, 1.6 * alpha);
            canvas.FillRect(x - 1, y - 1, width + 2, height + 2);
            canvas.Color = VectorCanvas.WithAlpha(color, 0.3 * alpha);
            canvas.FillRect(x, y, width, height);
            canvas.Color = VectorCanvas.WithAlpha(color, alpha);
            canvas.FillRect(x, y, width * SimMath.Clamp01(share), height);
        }
    }
}
