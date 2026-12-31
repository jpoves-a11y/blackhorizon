using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>Shows where a place is: a diamond on it, or an arrow at the edge of the display that points the shorter way round.</summary>
    internal static class PlaceMark
    {
        /// <summary>In the cockpit the picture ends here above the panel, as a share of the height, counted from the middle.</summary>
        private const double Panel = 0.13;
        private const double Letters = 9;
        /// <summary>What has just happened stands so far below the readings.</summary>
        private const double News = 47;
        /// <summary>From the tip of an arrow to the end of what is written beside it.</summary>
        private const double ArrowWidth = 72;

        /// <summary>Below this height there is no picture: the panel of the cockpit, or the edge of the screen.</summary>
        public static double Lowest(in HudFrame f) => f.cockpit ? f.layout.CentreY - Panel * f.layout.height : f.layout.Bottom;

        /// <summary>Whether something of this size can be marked at a place of the screen: not under a thumb, a reading or the panel.</summary>
        public static bool Fits(in HudFrame f, double x, double y, double radius)
            => Math.Abs(x - f.layout.CentreX) < 0.42 * f.layout.width && y < f.free.readings - 46 && y > Lowest(f) + 14
                && f.free.Clear(x, y, radius, radius);

        /// <summary>A line of text that belongs to a mark: centred on it, or a little beside, so that it ends before the buttons.</summary>
        public static void Label(VectorCanvas canvas, in HudFrame f, string text, double x, double y, double size)
            => canvas.Text(text, f.free.Aside(x, y + 0.5 * size, 0.5 * StrokeFont.Measure(text, size) + 2, 0.5 * size + 2), y, size, TextAlign.Centre);

        /// <summary>The same for a distance.</summary>
        public static void Label(VectorCanvas canvas, HudWords words, in HudFrame f, double metres, double x, double y)
            => Quantity.Distance(canvas, words, metres, !f.full, f.free.Aside(x, y + 0.5 * Letters, 0.5 * Quantity.WidestDistance, 0.5 * Letters + 2), y, Letters,
                TextAlign.Centre);

        /// <param name="name">Written beside it, or nothing.</param>
        /// <param name="distance">Says how far away it is as well.</param>
        public static void Draw(VectorCanvas canvas, HudWords words, in HudFrame f, in Vec3d place, string name, bool distance, uint color)
        {
            Vec3d to = place - f.view.Pose.position;
            Vec3d local = f.view.Pose.attitude.InverseRotate(to);
            double cx = f.layout.CentreX, cy = f.layout.CentreY, metres = Vec3d.Distance(place, f.position);
            bool ahead = f.view.ProjectDirection(to, out double x, out double y);
            canvas.Color = color;
            const double R = 7;
            if (ahead && Fits(f, x, y, R))
            {
                canvas.Width = 1.8;
                canvas.Path(stackalloc[] { x - R, y, x, y + R, x + R, y, x, y - R }, true);
                canvas.Width = 1.4;
                if (name != null)
                {
                    // Over it, or below everything else where the news stand.
                    Label(canvas, f, name, x, y + 13 + Letters < f.free.readings - News ? y + 13 : distance ? y - 34 : y - 21, Letters);
                }

                if (distance)
                {
                    Label(canvas, words, f, metres, x, y - 21);
                }

                return;
            }

            double dx = local.y, dy = -local.z;
            if (local.x < 0)
            {
                // Behind: turning is always sideways, never over the top.
                dy = 0;
                dx = dx == 0 ? 1 : dx;
            }

            double limitX = Math.Max(f.layout.width * 0.24, Math.Min(f.layout.width * 0.42, 150)), limitY = f.layout.height * 0.30;
            double m = Math.Max(1e-6, Math.Sqrt(dx * dx / (limitX * limitX) + dy * dy / (limitY * limitY)));
            double length = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy)), ux = dx / length, uy = dy / length;
            x = cx + dx / m;
            // Down at the mark of a bomb two lines of text stand at the lower edge.
            y = Math.Max(cy + dy / m, f.down ? f.free.messageBottom + 48 : Lowest(f) + 8);
            double side = ux > 0.3 ? -1 : ux < -0.3 ? 1 : 0;
            // The arrow and its words move together, out from under the thumbs.
            bool said = name != null || distance;
            double half = said ? 0.5 * ArrowWidth + 2 : 11, high = said ? 14 : 11, middleY = said ? y : y - uy * 9;
            double middle = x + (said ? side * 0.5 * ArrowWidth : -ux * 9), moved = f.free.Aside(middle, middleY, half, high);
            if (f.free.Clear(moved, middleY, half, high))
            {
                x += moved - middle;
            }
            else
            {
                y = f.free.thumbs + 24;
            }

            Arrow(canvas, x, y, ux, uy);
            canvas.Width = 1.4;
            TextAlign align = side < 0 ? TextAlign.Right : side > 0 ? TextAlign.Left : TextAlign.Centre;
            // Beside the arrow, or on the inner side of one that points up or down.
            double textX = x + side * 23, textY = side == 0 ? y - Math.Sign(uy) * 28 : y;
            if (name != null)
            {
                canvas.Text(name, textX, distance ? textY + 2.5 : textY - 4.5, Letters, align);
            }

            if (distance)
            {
                Quantity.Distance(canvas, words, metres, !f.full, textX, name != null ? textY - 11.5 : textY - 4.5, Letters, align);
            }
        }

        /// <summary>With its tip at the place. Longer than wide and with a notch, so that nobody has to guess which corner is the tip.</summary>
        public static void Arrow(VectorCanvas canvas, double x, double y, double ux, double uy)
        {
            const double Long = 18, Half = 8, Notch = 13;
            double backX = x - ux * Long, backY = y - uy * Long, notchX = x - ux * Notch, notchY = y - uy * Notch;
            canvas.FillTriangle(x, y, backX - uy * Half, backY + ux * Half, notchX, notchY);
            canvas.FillTriangle(x, y, notchX, notchY, backX + uy * Half, backY - ux * Half);
        }
    }
}
