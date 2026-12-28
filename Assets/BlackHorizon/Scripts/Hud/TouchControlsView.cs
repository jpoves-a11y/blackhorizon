using System;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>Draws the on-screen controls with the same thin lines as the flight display.</summary>
    public sealed class TouchControlsView
    {
        private const double Idle = 0.50;
        private const double Held = 1.0;

        public void Draw(VectorCanvas canvas, TouchControls controls, double enginePower, bool afterburner, double opacity)
        {
            canvas.ClearClip();
            // Indexed on purpose: enumerating an interface allocates.
            for (int i = 0; i < controls.Widgets.Count; i++)
            {
                ControlWidget w = controls.Widgets[i];
                if (!w.Visible)
                {
                    continue;
                }

                double a = opacity * (w.Pressed || controls.Editing ? Held : Idle);
                canvas.Width = 1.4;
                switch (w.Id)
                {
                    case WidgetId.Stick: Stick(canvas, w, a); break;
                    case WidgetId.Throttle: Throttle(canvas, w, controls.Throttle, enginePower, afterburner, opacity); break;
                    case WidgetId.Rudder: Rudder(canvas, w, a); break;
                    default: Button(canvas, w, a, opacity); break;
                }
            }
        }

        private static uint Ink(double alpha) => VectorCanvas.WithAlpha(HudPalette.Overlay, alpha);

        private static void Stick(VectorCanvas c, ControlWidget w, double a)
        {
            double r = w.Width / 2;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, a);
            c.FillCircle(w.X, w.Y, r);
            c.Color = Ink(a * 0.65);
            c.Circle(w.X, w.Y, r);
            for (int i = 0; i < 4; i++)
            {
                double angle = i * Math.PI / 2, s = Math.Sin(angle), o = Math.Cos(angle);
                c.Line(w.X + o * (r - 9), w.Y + s * (r - 9), w.X + o * (r - 3), w.Y + s * (r - 3));
            }

            double kx = w.X + w.ValueX * r * 0.98, ky = w.Y + w.ValueY * r * 0.98;
            c.Color = Ink(a * 0.35);
            c.FillCircle(kx, ky, r * 0.36);
            c.Color = w.Pressed ? VectorCanvas.WithAlpha(HudPalette.Accent, a) : Ink(a);
            c.Width = 1.8;
            c.Circle(kx, ky, r * 0.36);
        }

        private static void Throttle(VectorCanvas c, ControlWidget w, ThrottleLever lever, double power, bool afterburner, double opacity)
        {
            double a = opacity * (w.Pressed ? 1.0 : 0.72);
            double x = w.X, half = w.Height * 0.43, bottom = w.Y - half, travel = 2 * half;
            double slot = 8;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, opacity);
            c.FillRect(x - slot, bottom, 2 * slot, travel);

            // Engine response behind the lever: it lags, and seeing that teaches patience.
            double engine = power <= 50 ? power / 50 * lever.Gate : lever.Gate + (power - 50) / 50 * (1 - lever.Gate);
            c.Color = VectorCanvas.WithAlpha(afterburner ? HudPalette.Caution : HudPalette.Accent, a * 0.55);
            c.FillRect(x - slot, bottom, 2 * slot, travel * SimMath.Clamp01(engine));

            c.Color = Ink(a * 0.7);
            c.Width = 1.2;
            c.Rect(x - slot, bottom, 2 * slot, travel);
            double gate = bottom + travel * lever.Gate;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Caution, a);
            c.Line(x - slot - 7, gate, x + slot + 7, gate);
            c.Color = Ink(a * 0.55);
            for (int i = 1; i < 4; i++)
            {
                double y = bottom + travel * lever.Gate * i / 4;
                c.Line(x - slot - 5, y, x - slot, y);
                c.Line(x + slot, y, x + slot + 5, y);
            }

            double ky = bottom + travel * lever.Value;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, 1);
            c.FillRect(x - 22, ky - 9, 44, 18);
            c.Color = lever.InAfterburner ? VectorCanvas.WithAlpha(HudPalette.Caution, a) : Ink(a);
            c.Width = 1.8;
            c.Rect(x - 22, ky - 9, 44, 18);
            c.Width = 1.3;
            c.Line(x - 11, ky, x + 11, ky);

            c.Width = 1.3;
            double ty = w.Y + half + 9;
            if (lever.InAfterburner)
            {
                c.Color = VectorCanvas.WithAlpha(HudPalette.Caution, a);
                c.Text("AB", x, ty, 11, TextAlign.Centre);
            }
            else
            {
                c.Color = Ink(a);
                c.Number((int)Math.Round(lever.Value / lever.Gate * 100), x, ty, 11, TextAlign.Centre);
            }
        }

        private static void Rudder(VectorCanvas c, ControlWidget w, double a)
        {
            double half = w.Width * 0.42;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, a);
            c.FillRect(w.X - half, w.Y - 6, 2 * half, 12);
            c.Color = Ink(a * 0.7);
            c.Rect(w.X - half, w.Y - 6, 2 * half, 12);
            c.Line(w.X, w.Y - 10, w.X, w.Y + 10);
            double kx = w.X + half * w.ValueX;
            c.Color = Ink(a);
            c.Width = 1.8;
            c.Rect(kx - 9, w.Y - 15, 18, 30);
        }

        private static void Button(VectorCanvas c, ControlWidget w, double a, double opacity)
        {
            double r = w.Width / 2;
            bool strong = w.Pressed || w.Lit;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, opacity);
            c.FillCircle(w.X, w.Y, r);
            if (w.Pressed)
            {
                c.Color = VectorCanvas.WithAlpha(HudPalette.Accent, opacity * 0.28);
                c.FillCircle(w.X, w.Y, r);
            }

            uint ink = strong ? VectorCanvas.WithAlpha(HudPalette.Accent, opacity) : Ink(Math.Max(a, opacity * 0.62));
            c.Color = ink;
            c.Width = strong ? 1.8 : 1.3;
            c.Circle(w.X, w.Y, r);
            c.Width = 1.5;
            Icon(c, w.Id, w.X, w.Y + Caption(w.Id, r), r / 27.0);
            string caption = CaptionText(w.Id);
            if (caption != null)
            {
                c.Width = 1.05;
                c.Text(caption, w.X, w.Y - r * 0.64, 7.4, TextAlign.Centre);
            }
        }

        private static double Caption(WidgetId id, double r) => CaptionText(id) != null ? r * 0.18 : 0;

        private static string CaptionText(WidgetId id)
        {
            switch (id)
            {
                case WidgetId.Gear: return "GEAR";
                case WidgetId.Brake: return "BRAKE";
                case WidgetId.WheelBrake: return "WHEEL";
                case WidgetId.SpeedBrake: return "SPEED";
                default: return null;
            }
        }

        private static void Icon(VectorCanvas c, WidgetId id, double x, double y, double s)
        {
            switch (id)
            {
                case WidgetId.Gear:
                    c.Circle(x, y - 3 * s, 5.5 * s);
                    c.Line(x, y - 3 * s, x, y + 11 * s);
                    c.Line(x - 8 * s, y + 11 * s, x + 8 * s, y + 11 * s);
                    break;
                case WidgetId.Brake:
                case WidgetId.WheelBrake:
                    c.Circle(x, y + 2 * s, 7 * s);
                    c.Arc(x, y + 2 * s, 11.5 * s, -0.8, 0.8);
                    c.Arc(x, y + 2 * s, 11.5 * s, Math.PI - 0.8, Math.PI + 0.8);
                    c.Line(x, y + 6 * s, x, y + 1 * s);
                    c.Line(x, y - 1.4 * s, x, y - 2 * s);
                    break;
                case WidgetId.SpeedBrake:
                    c.Line(x - 11 * s, y + 2 * s, x + 2 * s, y + 2 * s);
                    c.Line(x + 2 * s, y + 2 * s, x + 11 * s, y + 9 * s);
                    c.Line(x + 2 * s, y + 2 * s, x + 11 * s, y - 5 * s);
                    break;
                case WidgetId.Camera:
                    c.Rect(x - 10 * s, y - 6.5 * s, 20 * s, 13 * s);
                    c.Circle(x, y, 3.8 * s);
                    c.Line(x - 4 * s, y + 6.5 * s, x - 2.5 * s, y + 9 * s);
                    c.Line(x - 2.5 * s, y + 9 * s, x + 2.5 * s, y + 9 * s);
                    c.Line(x + 2.5 * s, y + 9 * s, x + 4 * s, y + 6.5 * s);
                    break;
                case WidgetId.Pause:
                    c.Width = 2.6;
                    c.Line(x - 4 * s, y - 7 * s, x - 4 * s, y + 7 * s);
                    c.Line(x + 4 * s, y - 7 * s, x + 4 * s, y + 7 * s);
                    break;
                case WidgetId.Recentre:
                    c.Circle(x, y, 6 * s);
                    for (int i = 0; i < 4; i++)
                    {
                        double angle = i * Math.PI / 2, o = Math.Cos(angle), n = Math.Sin(angle);
                        c.Line(x + 6 * s * o, y + 6 * s * n, x + 11 * s * o, y + 11 * s * n);
                    }

                    break;
            }
        }
    }
}
