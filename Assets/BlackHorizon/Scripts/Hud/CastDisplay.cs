using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>One sign over somebody or something in a flight of the story.</summary>
    public struct CastSign
    {
        public Vec3d position;
        /// <summary>In the language of the player, or nothing.</summary>
        public string name;
        /// <summary>0..1, what is left of it, or less than 0 when nobody has to look after it.</summary>
        public double health;
        /// <summary>It has the sign of an opponent. What is not really there looks no different.</summary>
        public bool foe;
        /// <summary>An arrow says where it is when it is not in the picture.</summary>
        public bool matters;
        /// <summary>The way to it already has a sign with its name.</summary>
        public bool marked;
        /// <summary>Where it points, clockwise from north, radians. A ship has no nose that matters.</summary>
        public double heading;
        public bool ship;
    }

    /// <summary>
    /// Who is who in a flight of the story: the name over everybody who flies along, and a bar for whoever has to be looked after. Blue is
    /// a friend. An opponent with a name has it over the amber sign.
    /// </summary>
    public sealed class CastDisplay
    {
        private const double Letters = 9.5;
        private const double BarWidth = 38;
        private const double BarHeight = 3.4;
        /// <summary>From one line to the next.</summary>
        private const double Line = Letters + 4;
        /// <summary>Farther away than this a name is only one more thing in the picture, metres.</summary>
        private const double NamesWithin = 9000;

        /// <summary>Where names stand already: the middle of the line, and half its width.</summary>
        private readonly (double x, double y, double half)[] _written = new (double, double, double)[16];
        private int _count;

        public HudWords Words { get; set; } = HudWords.None;

        public void Draw(VectorCanvas canvas, in HudFrame f, CastSign[] signs, int count)
        {
            if (f.opacity <= 0.01)
            {
                return;
            }

            canvas.ClearClip();
            _count = 0;
            for (int i = 0; i < count; i++)
            {
                ref readonly CastSign s = ref signs[i];
                Draw(canvas, f, s);
            }

            canvas.Width = 1.4;
        }

        private void Draw(VectorCanvas canvas, in HudFrame f, in CastSign s)
        {
            uint color = VectorCanvas.WithAlpha(s.foe ? HudPalette.Caution : HudPalette.Accent, f.opacity * (s.foe || !s.matters ? f.Ink : 1));
            bool seen = f.view.ProjectPoint(s.position, out double x, out double y) && PlaceMark.Fits(f, x, y, 9);
            if (!seen)
            {
                if (s.matters && !s.marked)
                {
                    PlaceMark.Draw(canvas, Words, f, s.position, s.name, true, color);
                }

                return;
            }

            canvas.Color = color;
            double over = y + 12;
            if (s.foe)
            {
                // Whoever has a name is a real one, and the fight has drawn the wedge already.
                if (s.name == null)
                {
                    canvas.FillTriangle(x - 4.5, y + 14, x, y + 7, x + 4.5, y + 14);
                }

                over = y + 18;
            }

            if (s.health >= 0)
            {
                uint how = s.health > 0.6 ? HudPalette.Good : s.health > 0.3 ? HudPalette.Caution : HudPalette.Danger;
                Quantity.Bar(canvas, x - 0.5 * BarWidth, over, BarWidth, BarHeight, s.health, how, f.opacity);
                over += BarHeight + 5;
            }

            if (s.name != null && !s.marked && Vec3d.Distance(s.position, f.position) < NamesWithin)
            {
                canvas.Color = color;
                canvas.Width = 1.5;
                Write(canvas, f, s.name, x, over);
            }
        }

        // Those who fly side by side have their names one above the other, never one on top of the other.
        private void Write(VectorCanvas canvas, in HudFrame f, string name, double x, double y)
        {
            double half = 0.5 * StrokeFont.Measure(name, Letters) + 2;
            for (int line = 0; line < 3 && _count < _written.Length && (line == 0 || y + Letters < f.free.news); line++, y += Line)
            {
                double at = f.free.Aside(x, y + 0.5 * Letters, half, 0.5 * Letters + 2);
                if (Free(at, y, half))
                {
                    _written[_count++] = (at, y, half);
                    canvas.Text(name, at, y, Letters, TextAlign.Centre);
                    return;
                }
            }
        }

        private bool Free(double x, double y, double half)
        {
            for (int i = 0; i < _count; i++)
            {
                if (Math.Abs(x - _written[i].x) < half + _written[i].half && Math.Abs(y - _written[i].y) < Line)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
