using System;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>What answers the throttle: the engine, or the speed where the throttle stands for a speed.</summary>
    public struct ThrottleReading
    {
        /// <summary>0..50 up to military power, 100 with full afterburner.</summary>
        public double enginePower;
        public bool burning;
        /// <summary>Less than nothing where the throttle stands for power.</summary>
        public double wantedKnots;
        public double knots;
        /// <summary>Write the speed in km/h and only while the player moves the lever, and leave the marks beside it away.</summary>
        public bool easy;
    }

    /// <summary>Draws the on-screen controls with the same thin lines as the flight display.</summary>
    public sealed class TouchControlsView
    {
        private const double Idle = 0.70;
        private const double IdleStick = 0.80;
        private const double Held = 1.0;
        /// <summary>Height of the word on a button. A long one gets smaller, so that it stays inside.</summary>
        private const double CaptionHeight = 7.4;
        /// <summary>The ring around a button at rest, compared with the sign inside.</summary>
        private const double Rim = 0.55;

        public HudWords Words { get; set; } = HudWords.None;

        /// <param name="attention">The control the lesson is talking about; it gets a pulsing frame.</param>
        /// <param name="clarity">0..1, how solid a control is that nobody holds and that is not waiting to be pressed.</param>
        /// <param name="aiming">A bomb is aimed. The finger on its button sees how far away it would have to slide.</param>
        public void Draw(VectorCanvas canvas, TouchControls controls, in ThrottleReading reading, WidgetId attention, double time,
            double opacity, double clarity = 1, bool aiming = false)
        {
            canvas.ClearClip();
            clarity = controls.Editing ? 1 : clarity;
            // Indexed on purpose: enumerating an interface allocates.
            for (int i = 0; i < controls.Widgets.Count; i++)
            {
                ControlWidget w = controls.Widgets[i];
                if (!w.Visible)
                {
                    continue;
                }

                double ground = opacity * (w.Pressed ? 1 : clarity);
                double a = opacity * (w.Pressed || controls.Editing ? Held
                    : HudFrame.InkOf(clarity) * (w.Id == WidgetId.Stick ? IdleStick : Idle));
                canvas.Width = 1.4;
                switch (w.Id)
                {
                    case WidgetId.Stick: Stick(canvas, w, a); break;
                    case WidgetId.Throttle: Throttle(canvas, w, controls.Throttle, reading, ground); break;
                    case WidgetId.Rudder: Rudder(canvas, w, a); break;
                    case WidgetId.Cannon:
                    case WidgetId.Missile:
                    case WidgetId.Bomb:
                    case WidgetId.Flares: Weapon(canvas, w, a, ground, opacity, time); break;
                    default: Button(canvas, w, a, ground, opacity); break;
                }

                if (w.Id == WidgetId.Bomb && w.Pressed && aiming)
                {
                    WayOut(canvas, controls, w, opacity);
                }

                if (w.Id == attention && !w.Pressed && !controls.Editing)
                {
                    Attention(canvas, w, controls.Throttle, time, opacity);
                }
            }
        }

        private static void Attention(VectorCanvas c, ControlWidget w, ThrottleLever lever, double time, double opacity)
        {
            double pulse = 0.5 - 0.5 * Math.Cos(time * 5);
            c.Color = VectorCanvas.WithAlpha(HudPalette.Accent, opacity * (0.35 + 0.65 * pulse));
            c.Width = 2.4;
            double gap = 4 + 3 * pulse;
            if (w.Shape == WidgetShape.Round)
            {
                c.Circle(w.X, w.Y, w.Width / 2 + gap);
                return;
            }

            // The throttle is long. What the player has to take hold of is its handle.
            double y = w.Y + w.Height * 0.86 * (lever.Value - 0.5);
            c.Rect(w.X - 22 - gap, y - 9 - gap, 44 + 2 * gap, 18 + 2 * gap);
        }

        // A broken ring around the button, where no other button is: past it there is no bomb. It turns red while the finger comes nearer.
        private void WayOut(VectorCanvas c, TouchControls controls, ControlWidget bomb, double opacity)
        {
            const int Pieces = 16;
            const double Long = 0.24;
            double slide = controls.BombSlide, reach = controls.BombReach;
            c.Color = VectorCanvas.WithAlpha(slide > 0.35 ? HudPalette.Danger : HudPalette.Overlay, opacity * SimMath.Lerp(0.6, 1, slide));
            c.Width = 1.6 + 1.2 * slide;
            for (int i = 0; i < Pieces; i++)
            {
                double from = 2 * Math.PI * i / Pieces, middle = from + 0.5 * Long;
                if (!Covered(controls, bomb, bomb.X + reach * Math.Cos(middle), bomb.Y + reach * Math.Sin(middle)))
                {
                    c.Arc(bomb.X, bomb.Y, reach, from, from + Long);
                }
            }

            // Written on the side of the other thumb, where nothing else is.
            int side = controls.Find(WidgetId.Stick).X < bomb.X ? -1 : 1;
            c.Width = 1.4;
            c.Text(Words.Cancel, bomb.X + side * (reach + 7), bomb.Y - 4, 8.5, side < 0 ? TextAlign.Right : TextAlign.Left);
        }

        private static bool Covered(TouchControls controls, ControlWidget but, double x, double y)
        {
            for (int i = 0; i < controls.Widgets.Count; i++)
            {
                ControlWidget w = controls.Widgets[i];
                if (w != but && w.Visible && Math.Abs(x - w.X) < 0.5 * w.Width + 8 && Math.Abs(y - w.Y) < 0.5 * w.Height + 8)
                {
                    return true;
                }
            }

            return false;
        }

        private static uint Ink(double alpha) => VectorCanvas.WithAlpha(HudPalette.Overlay, alpha);

        private static void Stick(VectorCanvas c, ControlWidget w, double a)
        {
            double r = w.Width / 2;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, a);
            c.FillCircle(w.X, w.Y, r);
            c.Color = Ink(a * 0.75);
            c.Circle(w.X, w.Y, r);
            for (int i = 0; i < 4; i++)
            {
                // An arrowhead for each way the thumb can go. The one it goes towards lights up.
                double angle = i * Math.PI / 2, s = Math.Sin(angle), o = Math.Cos(angle);
                double towards = SimMath.Clamp01(1.4 * (w.ValueX * o + w.ValueY * s));
                double tip = r - 5, foot = r - 13;
                c.Color = Ink(a * SimMath.Lerp(0.65, 1, towards));
                c.FillTriangle(w.X + o * tip, w.Y + s * tip,
                    w.X + o * foot - s * 8, w.Y + s * foot + o * 8,
                    w.X + o * foot + s * 8, w.Y + s * foot - o * 8);
            }

            double kx = w.X + w.ValueX * r * 0.98, ky = w.Y + w.ValueY * r * 0.98, knob = r * 0.42;
            uint rim = w.Pressed ? VectorCanvas.WithAlpha(HudPalette.Accent, a) : Ink(a);
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, 1);
            c.FillCircle(kx, ky, knob);
            c.Color = VectorCanvas.WithAlpha(rim, 0.34 * a);
            c.FillCircle(kx, ky, knob);
            c.Color = rim;
            c.Width = 2;
            c.Circle(kx, ky, knob);
        }

        private void Throttle(VectorCanvas c, ControlWidget w, ThrottleLever lever, in ThrottleReading reading, double opacity)
        {
            double a = opacity * (w.Pressed ? 1.0 : 0.72);
            double x = w.X, half = w.Height * 0.43, bottom = w.Y - half, travel = 2 * half;
            double slot = 8;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, opacity);
            c.FillRect(x - slot, bottom, 2 * slot, travel);

            // What answers the lever comes up behind it: it lags, and seeing that teaches patience.
            double power = reading.enginePower;
            double answer = reading.wantedKnots >= 0 ? CruiseControl.Lever(reading.knots, lever.Gate)
                : power <= 50 ? power / 50 * lever.Gate : lever.Gate + (power - 50) / 50 * (1 - lever.Gate);
            c.Color = VectorCanvas.WithAlpha(reading.burning ? HudPalette.Caution : HudPalette.Accent, a * 0.55);
            c.FillRect(x - slot, bottom, 2 * slot, travel * SimMath.Clamp01(answer));

            c.Color = Ink(a * 0.7);
            c.Width = 1.2;
            c.Rect(x - slot, bottom, 2 * slot, travel);
            double gate = bottom + travel * lever.Gate;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Caution, a);
            c.Line(x - slot - 7, gate, x + slot + 7, gate);
            c.Color = Ink(a * 0.55);
            for (int i = 1; i < 4 && !reading.easy; i++)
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
                c.Text(Words.Turbo, x, ty, 10, TextAlign.Centre);
            }
            else if (!reading.easy || w.Pressed)
            {
                c.Color = Ink(a);
                double value = reading.wantedKnots < 0 ? lever.Value / lever.Gate * 100
                    : reading.easy ? Math.Round(reading.wantedKnots * SimMath.KnotsToMs * 0.36) * 10 : reading.wantedKnots;
                c.Number((int)Math.Round(value), x, ty, 11, TextAlign.Centre);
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

        private void Button(VectorCanvas c, ControlWidget w, double a, double ground, double opacity)
        {
            double r = w.Width / 2;
            bool strong = w.Pressed || w.Lit;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, ground);
            c.FillCircle(w.X, w.Y, r);
            if (w.Pressed)
            {
                c.Color = VectorCanvas.WithAlpha(HudPalette.Accent, opacity * 0.28);
                c.FillCircle(w.X, w.Y, r);
            }

            uint ink = strong ? VectorCanvas.WithAlpha(HudPalette.Accent, opacity) : Ink(a);
            c.Color = VectorCanvas.WithAlpha(ink, strong ? 1 : Rim);
            c.Width = strong ? 1.8 : 1.3;
            c.Circle(w.X, w.Y, r);
            c.Color = ink;
            c.Width = 1.5;
            string caption = Caption(w.Id);
            Icon(c, w.Id, w.X, w.Y + (caption != null ? r * 0.18 : 0), r / 27.0);
            if (caption != null)
            {
                c.Width = 1.05;
                c.Text(caption, w.X, w.Y - r * 0.64, CaptionHeight, TextAlign.Centre);
            }
        }

        /// <summary>How high the word on a button of this radius can be.</summary>
        public static double FitCaption(string word, double radius)
            => Math.Min(CaptionHeight, CaptionHeight * 1.52 * radius / Math.Max(1, StrokeFont.Measure(word, CaptionHeight)));

        // A weapon: how many are left at the top, and around it a ring that closes while more of them come back. When it would do
        // something now it turns green and beckons. That is all anybody has to learn about it.
        private void Weapon(VectorCanvas c, ControlWidget w, double a, double ground, double opacity, double time)
        {
            double r = w.Width / 2, s = r / 27.0;
            bool empty = w.Left == 0, ready = w.Lit && !empty;
            c.Color = VectorCanvas.WithAlpha(HudPalette.Panel, ready ? opacity : ground);
            c.FillCircle(w.X, w.Y, r);
            if (w.Pressed || ready)
            {
                c.Color = VectorCanvas.WithAlpha(w.Pressed ? empty ? HudPalette.Caution : HudPalette.Accent : HudPalette.Good, opacity * (w.Pressed ? 0.28 : 0.16));
                c.FillCircle(w.X, w.Y, r);
            }

            uint ink = ready ? VectorCanvas.WithAlpha(HudPalette.Good, opacity) : empty ? Ink(a * 0.6)
                : w.Pressed ? VectorCanvas.WithAlpha(HudPalette.Accent, opacity) : Ink(a);
            c.Color = VectorCanvas.WithAlpha(ink, ready || w.Pressed ? 1 : w.Refill < 1 ? 0.3 : Rim);
            c.Width = ready || w.Pressed ? 2.2 : 1.3;
            c.Circle(w.X, w.Y, r);
            if (ready && !w.Pressed)
            {
                double pulse = time * 1.6 % 1;
                c.Color = VectorCanvas.WithAlpha(HudPalette.Good, opacity * (1 - pulse) * 0.8);
                c.Circle(w.X, w.Y, r + 1 + 6 * pulse);
            }

            if (w.Refill > 0 && w.Refill < 1)
            {
                c.Color = VectorCanvas.WithAlpha(empty ? HudPalette.Caution : HudPalette.Accent, empty ? opacity : ground);
                c.Width = 2.4;
                c.Arc(w.X, w.Y, r, Math.PI * (0.5 - 2 * w.Refill), Math.PI * 0.5);
            }

            c.Color = ink;
            c.Width = 1.5;
            Icon(c, w.Id, w.X, w.Y + r * 0.04, s * 0.72);
            string caption = Caption(w.Id);
            c.Width = 1.05;
            c.Text(caption, w.X, w.Y - r * 0.58, FitCaption(caption, r), TextAlign.Centre);
            if (w.Left >= 0)
            {
                c.Color = empty ? VectorCanvas.WithAlpha(HudPalette.Caution, opacity) : ink;
                c.Width = 1.4;
                c.Number(w.Left, w.X, w.Y + r * 0.42, 0.34 * r, TextAlign.Centre);
            }
        }

        private string Caption(WidgetId id)
        {
            switch (id)
            {
                case WidgetId.Gear: return Words.GearButton;
                case WidgetId.Brake: return Words.BrakeButton;
                case WidgetId.WheelBrake: return Words.WheelButton;
                case WidgetId.SpeedBrake: return Words.SpeedBrakeButton;
                case WidgetId.Cannon: return Words.CannonButton;
                case WidgetId.Missile: return Words.MissileButton;
                case WidgetId.Bomb: return Words.BombButton;
                case WidgetId.Flares: return Words.FlaresButton;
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
                case WidgetId.Cannon:
                    for (int i = -1; i <= 1; i++)
                    {
                        double cx = x + 8 * s * i, low = y - (i == 0 ? 4 : 8) * s;
                        c.FillRect(cx - 1.7 * s, low, 3.4 * s, 7.5 * s);
                        c.FillTriangle(cx - 1.7 * s, low + 7.5 * s, cx + 1.7 * s, low + 7.5 * s, cx, low + 12 * s);
                    }

                    break;
                case WidgetId.Missile:
                    c.Line(x, y - 8 * s, x, y + 6 * s);
                    c.FillTriangle(x - 2.6 * s, y + 6 * s, x + 2.6 * s, y + 6 * s, x, y + 12 * s);
                    c.Line(x, y - 4 * s, x - 5.5 * s, y - 8.5 * s);
                    c.Line(x, y - 4 * s, x + 5.5 * s, y - 8.5 * s);
                    break;
                case WidgetId.Bomb:
                    c.Circle(x, y - 3 * s, 6 * s);
                    c.Line(x, y + 3 * s, x, y + 7 * s);
                    c.Line(x, y + 6 * s, x - 5 * s, y + 11 * s);
                    c.Line(x, y + 6 * s, x + 5 * s, y + 11 * s);
                    break;
                case WidgetId.Flares:
                    for (int i = -2; i <= 2; i++)
                    {
                        double angle = i * 0.52, o = Math.Sin(angle), n = -Math.Cos(angle), far = i % 2 == 0 ? 12 : 9;
                        c.Line(x + 4 * s * o, y + (8 + 4 * n) * s, x + far * s * o, y + (8 + far * n) * s);
                        c.FillCircle(x + (far + 3) * s * o, y + (8 + (far + 3) * n) * s, 1.6 * s);
                    }

                    break;
            }
        }
    }
}
