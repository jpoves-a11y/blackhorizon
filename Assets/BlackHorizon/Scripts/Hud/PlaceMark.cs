using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>Shows where a place is: a diamond on it, or an arrow at the edge of the display that points the shorter way round.</summary>
    internal static class PlaceMark
    {
        /// <param name="number">Written under the name with one decimal, for example how far away it is.</param>
        public static void Draw(VectorCanvas canvas, in HudFrame f, in Vec3d place, string name, double number, uint color)
        {
            Vec3d to = place - f.view.Pose.position;
            Vec3d local = f.view.Pose.attitude.InverseRotate(to);
            double limitX = f.layout.width * 0.34, limitY = f.layout.height * 0.33;
            double cx = f.layout.CentreX, cy = f.layout.CentreY;
            bool ahead = f.view.ProjectDirection(to, out double x, out double y);
            canvas.Color = color;
            canvas.Width = 1.5;
            if (ahead && Math.Abs(x - cx) < limitX && Math.Abs(y - cy) < limitY)
            {
                const double R = 7;
                canvas.Line(x - R, y, x, y + R);
                canvas.Line(x, y + R, x + R, y);
                canvas.Line(x + R, y, x, y - R);
                canvas.Line(x, y - R, x - R, y);
                canvas.Text(name, x, y + 14, 9, TextAlign.Centre);
                canvas.Decimal(number, x, y - 22, 9, TextAlign.Centre);
                return;
            }

            double dx = local.y, dy = -local.z;
            if (local.x < 0)
            {
                // Behind: turning is always sideways, never over the top.
                dy = 0;
                dx = dx == 0 ? 1 : dx;
            }

            double m = Math.Max(1e-6, Math.Sqrt(dx * dx / (limitX * limitX) + dy * dy / (limitY * limitY)));
            x = cx + dx / m;
            y = cy + dy / m;
            double length = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
            double ux = dx / length, uy = dy / length;
            for (int i = 0; i < 2; i++)
            {
                double ax = x - ux * 7 * i, ay = y - uy * 7 * i;
                canvas.Line(ax, ay, ax - ux * 7 - uy * 7, ay - uy * 7 + ux * 7);
                canvas.Line(ax, ay, ax - ux * 7 + uy * 7, ay - uy * 7 - ux * 7);
            }

            double side = ux > 0.3 ? -1 : ux < -0.3 ? 1 : 0;
            TextAlign align = side < 0 ? TextAlign.Right : side > 0 ? TextAlign.Left : TextAlign.Centre;
            canvas.Text(name, x + side * 24, y + 3, 9, align);
            canvas.Decimal(number, x + side * 24, y - 11, 9, align);
        }
    }
}
