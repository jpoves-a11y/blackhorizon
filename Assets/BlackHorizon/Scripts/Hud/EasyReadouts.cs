using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// The readings for everybody. Speed, compass and height stand in one line at the top edge, in the units of every day, and the
    /// picture itself stays free. What can be left out until it matters is left out: load, angle, climb, fuel.
    /// </summary>
    internal static class EasyReadouts
    {
        /// <summary>Degrees of the compass on each side of the middle.</summary>
        private const double Span = 55;
        private const double LowMetres = 60;

        /// <summary>One line: how fast, which way, how high.</summary>
        public static void Draw(VectorCanvas canvas, HudWords words, in HudFrame f, double alpha)
        {
            FlightTelemetry t = f.telemetry;
            double s = f.free.size, x = f.layout.CentreX, y = f.free.readings, big = 16 * s, small = 8.5 * s, off = 78 * s;
            uint ink = VectorCanvas.WithAlpha(HudPalette.Overlay, alpha), quiet = VectorCanvas.WithAlpha(HudPalette.Overlay, 0.8 * alpha);
            canvas.Width = 1.7;
            canvas.Color = ink;
            // In steps of ten: the last digit of a running number only distracts.
            int speed = (int)Math.Round(t.calibratedKnots * SimMath.KnotsToMs * 0.36) * 10;
            Quantity.Whole(canvas, Math.Max(0, speed), words.SpeedUnit, x - off, y, big, small, TextAlign.Right);
            // Counted from what lies below: 0 on every runway, and over a mountain the air that is left. The higher, the coarser.
            double metres = t.radarAltitudeFt * SimMath.FeetToMetres;
            int step = metres < 100 ? 5 : metres < 1000 ? 10 : 50;
            canvas.Color = metres < LowMetres && !t.gearHandleDown ? VectorCanvas.WithAlpha(HudPalette.Caution, alpha) : ink;
            Quantity.Whole(canvas, (int)Math.Round(metres / step) * step, words.Metres, x + off, y, big, small, TextAlign.Left);
            canvas.Width = 1.05;
            canvas.Color = quiet;
            canvas.Text(words.Speed, x - off, y - 12.5 * s, 7 * s, TextAlign.Right);
            canvas.Text(words.Height, x + off, y - 12.5 * s, 7 * s);
            Compass(canvas, words, f, x, y, s, alpha);
        }

        private static void Compass(VectorCanvas canvas, HudWords words, in HudFrame f, double x, double y, double s, double alpha)
        {
            double heading = f.telemetry.heading * SimMath.Rad2Deg, perDegree = 60 * s / Span;
            for (int d = 0; d < 360; d += 15)
            {
                double away = Away(d, heading), px = x + away * perDegree;
                double fade = alpha * (1 - SimMath.SmoothStep(0.62 * Span, Span, Math.Abs(away)));
                if (fade <= 0)
                {
                    continue;
                }

                if (d % 90 == 0)
                {
                    canvas.Width = 1.5;
                    canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, fade);
                    canvas.Text(d == 0 ? words.North : d == 90 ? words.East : d == 180 ? words.South : words.West, px, y, 12 * s, TextAlign.Centre);
                }
                else
                {
                    canvas.Width = 1.2;
                    canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, 0.6 * fade);
                    canvas.Line(px, y + 4 * s, px, y + 8 * s);
                }
            }

            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, alpha);
            canvas.FillTriangle(x - 4 * s, y - 9 * s, x + 4 * s, y - 9 * s, x, y - 3.5 * s);
            if (f.showHome)
            {
                Vec3d to = f.home - f.position;
                double away = SimMath.Clamp(Away(Math.Atan2(to.y, to.x) * SimMath.Rad2Deg, heading), -Span, Span);
                House(canvas, x + away * perDegree, y - 18 * s, s, VectorCanvas.WithAlpha(HudPalette.Accent, alpha));
            }
        }

        private static double Away(double bearing, double heading) => SimMath.WrapPi((bearing - heading) * SimMath.Deg2Rad) * SimMath.Rad2Deg;

        /// <summary>The sign of the base, on the compass and on the map.</summary>
        internal static void House(VectorCanvas canvas, double x, double y, double s, uint color)
        {
            canvas.Color = color;
            canvas.FillRect(x - 3.4 * s, y - 4 * s, 6.8 * s, 5 * s);
            canvas.FillTriangle(x - 5.4 * s, y + 1 * s, x + 5.4 * s, y + 1 * s, x, y + 6 * s);
        }

        /// <summary>The horizon as two short lines beside the middle. Enough to see whether the wings are level.</summary>
        public static void Horizon(VectorCanvas canvas, in HudFrame f, double x, double y, double inner, double outer, double reach, uint color)
        {
            Vec3d ahead = f.cockpit || f.velocity.Magnitude < 30 ? f.view.Pose.Forward : f.velocity;
            double length = Math.Sqrt(ahead.x * ahead.x + ahead.y * ahead.y);
            if (length < 1e-4)
            {
                return;
            }

            var level = new Vec3d(ahead.x / length, ahead.y / length, 0);
            Vec3d beside = level + new Vec3d(-level.y, level.x, 0) * 0.01;
            if (!f.view.ProjectDirection(level, out double px, out double py) || !f.view.ProjectDirection(beside, out double qx, out double qy))
            {
                return;
            }

            double tx = qx - px, ty = qy - py, m = Math.Sqrt(tx * tx + ty * ty), away = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            if (m < 1e-9 || away > reach)
            {
                return;
            }

            tx /= m;
            ty /= m;
            canvas.Color = VectorCanvas.WithAlpha(color, 1 - SimMath.SmoothStep(0.7 * reach, reach, away));
            canvas.Line(px + tx * inner, py + ty * inner, px + tx * outer, py + ty * outer);
            canvas.Line(px - tx * inner, py - ty * inner, px - tx * outer, py - ty * outer);
        }
    }
}
