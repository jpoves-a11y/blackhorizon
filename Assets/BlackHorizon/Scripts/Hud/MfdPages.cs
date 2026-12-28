using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// Cockpit display pages. Each page draws into a 100 by 100 square, origin bottom-left, and is
    /// rendered to a texture that the cockpit model shows on its screens.
    /// </summary>
    public sealed class MfdPages
    {
        public const double Size = 100;

        private static readonly uint Ink = VectorCanvas.Rgba(0.72, 0.95, 0.88, 1);
        private static readonly uint Dim = VectorCanvas.Rgba(0.40, 0.62, 0.62, 1);
        private static readonly uint Sky = VectorCanvas.Rgba(0.10, 0.27, 0.42, 1);
        private static readonly uint Earth = VectorCanvas.Rgba(0.26, 0.18, 0.11, 1);

        public HudWords Words { get; set; } = HudWords.None;

        private readonly double[] _polyX = new double[8];
        private readonly double[] _polyY = new double[8];

        /// <summary>Engine, fuel and configuration.</summary>
        public void Systems(VectorCanvas c, in FlightTelemetry t, double fuelCapacityKg)
        {
            Begin(c);
            Gauge(c, 27, 70, 17, SimMath.Clamp01(t.rpm / 110), "RPM", (int)Math.Round(t.rpm), t.rpm > 103);
            Gauge(c, 73, 70, 17, SimMath.Clamp01(t.turbineTemperature / 1050), Words.Temperature, (int)Math.Round(t.turbineTemperature / 10) * 10,
                t.turbineTemperature > 960);

            c.Color = Dim;
            c.Text(Words.Fuel, 6, 42, 4.4);
            c.Text(Words.Flow, 6, 33, 4.4);
            c.Text(Words.Nozzle, 6, 24, 4.4);
            c.Color = t.fuelFraction < 0.22 ? HudPalette.Caution : Ink;
            c.Number((int)Math.Round(t.fuelKg / 10) * 10, 56, 42, 4.8, TextAlign.Right);
            c.Color = Ink;
            c.Number((int)Math.Round(t.fuelFlowKgPerHour / 50) * 50, 56, 33, 4.8, TextAlign.Right);
            c.Number((int)Math.Round(t.nozzle * 100), 56, 24, 4.8, TextAlign.Right);

            c.Color = Dim;
            c.Rect(64, 22, 8, 26);
            c.Color = t.fuelFraction < 0.22 ? HudPalette.Caution : HudPalette.Accent;
            c.FillRect(65, 23, 6, 24 * SimMath.Clamp01(t.fuelKg / Math.Max(1, fuelCapacityKg)));

            // Three wheels, in their real arrangement.
            bool down = t.gear > 0.999, moving = t.gear > 0.001 && !down;
            uint gear = down ? HudPalette.Good : moving ? HudPalette.Caution : Dim;
            Wheel(c, 86, 43, gear, down);
            Wheel(c, 80.5, 31, gear, down);
            Wheel(c, 91.5, 31, gear, down);

            c.Color = Dim;
            c.Text(Words.Flaps, 6, 9, 4.2);
            c.Text(Words.SpeedBrakeShort, 50, 9, 4.2);
            Bar(c, 25, 9, 18, t.surfaces.flap);
            Bar(c, 78, 9, 18, t.surfaces.speedBrake);
        }

        /// <summary>Compass rose with the home runway and wind.</summary>
        public void Navigation(VectorCanvas c, in FlightTelemetry t, in Vec3d position, in RunwayGuide runway, double rangeKm)
        {
            Begin(c);
            const double Cx = 50, Cy = 44, R = 36;
            c.Color = Dim;
            c.Circle(Cx, Cy, R);
            c.Circle(Cx, Cy, R * 0.5);
            double heading = t.heading;
            for (int d = 0; d < 360; d += 10)
            {
                double a = d * SimMath.Deg2Rad - heading;
                double s = Math.Sin(a), o = Math.Cos(a);
                bool major = d % 30 == 0;
                c.Line(Cx + s * R, Cy + o * R, Cx + s * (R - (major ? 4 : 2)), Cy + o * (R - (major ? 4 : 2)));
                if (major)
                {
                    c.Color = Ink;
                    string label = d == 0 ? Words.North : d == 90 ? Words.East : d == 180 ? Words.South : d == 270 ? Words.West : null;
                    double lx = Cx + s * (R - 8.5), ly = Cy + o * (R - 8.5) - 2;
                    if (label != null)
                    {
                        c.Text(label, lx, ly, 4.6, TextAlign.Centre);
                    }
                    else
                    {
                        c.Number(d / 10, lx, ly, 3.6, TextAlign.Centre);
                    }

                    c.Color = Dim;
                }
            }

            double scale = R / (rangeKm * 1000);
            if (runway.valid)
            {
                Vec3d end = runway.threshold + runway.direction * runway.length;
                Plot(runway.threshold - position, heading, scale, out double x0, out double y0);
                Plot(end - position, heading, scale, out double x1, out double y1);
                double distance = Math.Sqrt(x0 * x0 + y0 * y0);
                if (distance < R)
                {
                    c.Color = HudPalette.Accent;
                    c.Width = 1.6;
                    c.Line(Cx + x0, Cy + y0, Cx + x1, Cy + y1);
                    c.Width = 0.5;
                    Vec3d far = runway.threshold - runway.direction * 9000 - position;
                    Plot(far, heading, scale, out double fx, out double fy);
                    ClipToCircle(x0, y0, ref fx, ref fy, R);
                    c.Dashed(Cx + x0, Cy + y0, Cx + fx, Cy + fy, 2.4, 1.8);
                    c.Width = 0.7;
                }
                else
                {
                    double s = x0 / distance, o = y0 / distance;
                    c.Color = HudPalette.Accent;
                    c.Line(Cx + s * (R + 1), Cy + o * (R + 1), Cx + s * (R + 6) - o * 2.5, Cy + o * (R + 6) + s * 2.5);
                    c.Line(Cx + s * (R + 1), Cy + o * (R + 1), Cx + s * (R + 6) + o * 2.5, Cy + o * (R + 6) - s * 2.5);
                }

                Vec3d to = runway.threshold - position;
                double range = Math.Sqrt(to.x * to.x + to.y * to.y);
                c.Color = Ink;
                c.Text(Words.Home, 4, 91, 4.4);
                c.Decimal(range / 1000, 40, 91, 4.8, TextAlign.Right);
                c.Color = Dim;
                c.Text("KM", 42, 91, 4);
            }

            // Own aircraft.
            c.Color = Ink;
            c.Width = 1.0;
            c.Line(Cx, Cy + 5, Cx, Cy - 5);
            c.Line(Cx - 5, Cy - 1, Cx, Cy + 1.5);
            c.Line(Cx + 5, Cy - 1, Cx, Cy + 1.5);
            c.Line(Cx - 2.5, Cy - 5, Cx + 2.5, Cy - 5);
            c.Width = 0.7;

            double wind = Math.Sqrt(t.windNed.x * t.windNed.x + t.windNed.y * t.windNed.y);
            if (wind > 0.5)
            {
                double from = Math.Atan2(-t.windNed.y, -t.windNed.x) - heading;
                double s = Math.Sin(from), o = Math.Cos(from);
                c.Color = HudPalette.Accent;
                c.Line(86 + s * 5, 91 + o * 5, 86 - s * 5, 91 - o * 5);
                c.Line(86 - s * 5, 91 - o * 5, 86 - s * 1.5 + o * 2.4, 91 - o * 1.5 - s * 2.4);
                c.Line(86 - s * 5, 91 - o * 5, 86 - s * 1.5 - o * 2.4, 91 - o * 1.5 + s * 2.4);
                c.Color = Ink;
                c.Number((int)Math.Round(wind * SimMath.MsToKnots), 76, 89, 4.8, TextAlign.Right);
            }
        }

        /// <summary>Standby attitude indicator.</summary>
        public void Attitude(VectorCanvas c, in FlightTelemetry t)
        {
            const double Scale = 1.25;
            Begin(c);
            // In a right bank the horizon climbs to the right. (nx, ny) points from earth to sky.
            double ox = Math.Cos(t.roll), oy = Math.Sin(t.roll);
            double nx = -oy, ny = ox;
            double shift = SimMath.Clamp(t.pitch * SimMath.Rad2Deg, -80, 80) * Scale;
            double hx = 50 - nx * shift, hy = 50 - ny * shift;
            c.Color = Sky;
            c.FillRect(0, 0, 100, 100);
            c.Color = Earth;
            FillBelow(c, hx, hy, nx, ny);
            c.Color = Ink;
            c.Width = 1.2;
            c.Line(hx - ox * 120, hy - oy * 120, hx + ox * 120, hy + oy * 120);
            c.Width = 0.8;
            for (int d = -80; d <= 80; d += 10)
            {
                double y = d * Scale;
                double x0 = hx + nx * y, y0 = hy + ny * y;
                double fromCentre = Math.Sqrt((x0 - 50) * (x0 - 50) + (y0 - 50) * (y0 - 50));
                if (d == 0 || fromCentre > 34)
                {
                    continue;
                }

                double half = d % 20 == 0 ? 13 : 8;
                c.Line(x0 - ox * half, y0 - oy * half, x0 + ox * half, y0 + oy * half);
            }

            c.Color = HudPalette.Caution;
            c.Width = 2.2;
            c.Line(26, 50, 42, 50);
            c.Line(58, 50, 74, 50);
            c.Line(42, 50, 42, 46);
            c.Line(58, 50, 58, 46);
            c.FillCircle(50, 50, 1.4);
            c.Color = Ink;
            c.Width = 1.2;
            c.Arc(50, 50, 43, Math.PI / 2 - 1.05, Math.PI / 2 + 1.05);
            c.Width = 2.0;
            c.Line(50 + nx * 42, 50 + ny * 42, 50 + nx * 36, 50 + ny * 36);
        }

        private static readonly double[] EdgeX = { 0, Size, Size, 0 };
        private static readonly double[] EdgeY = { 0, 0, Size, Size };

        private static void Begin(VectorCanvas c)
        {
            c.Clear();
            c.SetClip(EdgeX, EdgeY, 4);
            c.Width = 0.7;
            c.Color = Ink;
        }

        private static void Gauge(VectorCanvas c, double x, double y, double r, double fraction, string label, int value, bool hot)
        {
            const double Start = 1.25 * Math.PI, Sweep = -1.5 * Math.PI;
            c.Color = Dim;
            c.Arc(x, y, r, Start, Start + Sweep);
            c.Color = hot ? HudPalette.Caution : HudPalette.Accent;
            c.Width = 2.0;
            if (fraction > 0.01)
            {
                c.Arc(x, y, r - 1.6, Start, Start + Sweep * fraction);
            }

            c.Width = 0.7;
            c.Color = hot ? HudPalette.Caution : Ink;
            c.Number(value, x, y - 2.2, 6.2, TextAlign.Centre);
            c.Color = Dim;
            c.Text(label, x, y - 14.5, 4.2, TextAlign.Centre);
        }

        private static void Wheel(VectorCanvas c, double x, double y, uint color, bool filled)
        {
            c.Color = color;
            if (filled)
            {
                c.FillCircle(x, y, 3.4);
            }
            else
            {
                c.Circle(x, y, 3.2);
            }
        }

        private static void Bar(VectorCanvas c, double x, double y, double width, double fraction)
        {
            c.Color = Dim;
            c.Rect(x, y, width, 4);
            c.Color = Ink;
            c.FillRect(x + 0.6, y + 0.6, (width - 1.2) * SimMath.Clamp01(fraction), 2.8);
        }

        private static void Plot(in Vec3d offset, double heading, double scale, out double x, out double y)
        {
            double s = Math.Sin(heading), o = Math.Cos(heading);
            x = (offset.y * o - offset.x * s) * scale;
            y = (offset.x * o + offset.y * s) * scale;
        }

        private static void ClipToCircle(double x0, double y0, ref double x1, ref double y1, double r)
        {
            double dx = x1 - x0, dy = y1 - y0;
            double a = dx * dx + dy * dy, b = 2 * (x0 * dx + y0 * dy), k = x0 * x0 + y0 * y0 - r * r;
            double disc = b * b - 4 * a * k;
            if (a < 1e-9 || disc <= 0)
            {
                return;
            }

            double u = (-b + Math.Sqrt(disc)) / (2 * a);
            if (u < 1)
            {
                x1 = x0 + dx * u;
                y1 = y0 + dy * u;
            }
        }

        // Fills the part of the square on the earth side of the horizon.
        private void FillBelow(VectorCanvas c, double hx, double hy, double nx, double ny)
        {
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                double ax = i == 1 || i == 2 ? 100 : 0, ay = i >= 2 ? 100 : 0;
                int j = (i + 1) & 3;
                double bx = j == 1 || j == 2 ? 100 : 0, by = j >= 2 ? 100 : 0;
                double da = (ax - hx) * nx + (ay - hy) * ny, db = (bx - hx) * nx + (by - hy) * ny;
                if (da <= 0)
                {
                    _polyX[count] = ax;
                    _polyY[count++] = ay;
                }

                if (da < 0 != db < 0)
                {
                    double u = da / (da - db);
                    _polyX[count] = ax + (bx - ax) * u;
                    _polyY[count++] = ay + (by - ay) * u;
                }
            }

            for (int i = 1; i + 1 < count; i++)
            {
                c.FillTriangle(_polyX[0], _polyY[0], _polyX[i], _polyY[i], _polyX[i + 1], _polyY[i + 1]);
            }
        }
    }
}
