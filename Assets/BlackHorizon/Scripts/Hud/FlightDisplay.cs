using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// Navigation and landing symbology, easy or complete. Symbols that describe the outside world (horizon, ladder, flight
    /// path, runway) are projected through the active camera, so they lie on top of the real thing both
    /// from the cockpit and from outside.
    /// </summary>
    public sealed class FlightDisplay
    {
        /// <summary>From this share of the tanks on the easy display shows a gauge.</summary>
        private const double LittleFuel = 0.35;
        /// <summary>Seconds for which a call about the fuel stays in the picture. It goes on for minutes, and the gauge is there as well.</summary>
        private const double FuelCall = 7;

        private readonly double[] _clipX = new double[8];
        private readonly double[] _clipY = new double[8];

        public HudWords Words { get; set; } = HudWords.None;

        private uint _color;
        private double _cx;
        private double _cy;
        /// <summary>Half extents of the area that holds the readouts.</summary>
        private double _halfWidth;
        private double _halfHeight;
        private double _text;
        /// <summary>For everything that may be looked through, and for what must be seen.</summary>
        private double _alpha;
        private double _solid;
        private double _fuelSince = -1;

        public void Draw(VectorCanvas canvas, in HudFrame f)
        {
            if (f.opacity <= 0.01)
            {
                return;
            }

            _solid = f.opacity;
            _alpha = f.opacity * f.Ink;
            _color = VectorCanvas.WithAlpha(f.cockpit ? HudPalette.Projected : HudPalette.Overlay, _alpha);
            canvas.Color = _color;
            canvas.Width = f.cockpit ? 1.25 : 1.4;
            canvas.ClearClip();
            bool visible = true;
            if (f.cockpit)
            {
                visible = PlaceOnGlass(canvas, f);
            }
            else
            {
                PlaceOnScreen(f);
            }

            if (visible && !f.down)
            {
                DrawOutside(canvas, f);
                canvas.ClearClip();
            }

            if (!f.full)
            {
                EasyReadouts.Draw(canvas, Words, f, _alpha);
                Again(canvas);
            }
            else if (!f.cockpit)
            {
                DrawStatus(canvas, f);
            }

            if (f.down && f.full)
            {
                DrawSpeed(canvas, f);
                DrawAltitude(canvas, f);
            }
            else if (!f.down)
            {
                DrawWaypoint(canvas, f);
                DrawTarget(canvas, f);
            }

            DrawCorner(canvas, f);
            DrawWarnings(canvas, f);
        }

        // Everything that lies on the world, or in the cockpit on the glass.
        private void DrawOutside(VectorCanvas canvas, in HudFrame f)
        {
            if (f.full)
            {
                DrawLadder(canvas, f);
            }
            else
            {
                double outer = f.cockpit ? _halfWidth * 0.8 : 104;
                EasyReadouts.Horizon(canvas, f, _cx, _cy, 0.46 * outer, outer, _halfHeight, VectorCanvas.WithAlpha(_color, 0.6));
                canvas.Color = _color;
            }

            DrawRunway(canvas, f);
            DrawFlightPath(canvas, f);
            if (f.full)
            {
                DrawHeading(canvas, f);
                DrawSpeed(canvas, f);
                DrawAltitude(canvas, f);
            }
        }

        private void Again(VectorCanvas canvas)
        {
            canvas.Width = 1.4;
            canvas.Color = _color;
        }

        private void PlaceOnScreen(in HudFrame f)
        {
            _cx = f.layout.CentreX;
            _cy = f.layout.CentreY + f.layout.height * 0.03;
            _halfWidth = Math.Min(f.layout.width * 0.235, 215);
            _halfHeight = f.layout.height * 0.37;
            _text = 15;
        }

        // Projects the combiner glass and uses it both as a clip region and as the layout area.
        private bool PlaceOnGlass(VectorCanvas canvas, in HudFrame f)
        {
            if (f.combiner == null || f.combiner.Length < 3)
            {
                PlaceOnScreen(f);
                return true;
            }

            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            int n = Math.Min(f.combiner.Length, _clipX.Length);
            for (int i = 0; i < n; i++)
            {
                Vec3d world = f.position + f.attitude.Rotate(f.combiner[i]);
                if (!f.view.ProjectPoint(world, out double x, out double y))
                {
                    return false;
                }

                _clipX[i] = x;
                _clipY[i] = y;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }

            if (maxX < 0 || minX > f.view.Width || maxY < 0 || minY > f.view.Height)
            {
                return false;
            }

            canvas.SetClip(_clipX, _clipY, n);
            _cx = 0.5 * (minX + maxX);
            _cy = 0.5 * (minY + maxY);
            _halfHeight = 0.5 * (maxY - minY) - 6;
            _text = SimMath.Clamp(_halfHeight * 0.155, 8.5, 14);
            // The glass narrows downwards: the columns have to fit where their lowest line stands.
            _halfWidth = Math.Min(HalfWidthAt(n, _cy + _text), HalfWidthAt(n, _cy - _text * 4.2)) - 7;
            return true;
        }

        // Distance from the middle of the glass to its nearer side at one height.
        private double HalfWidthAt(int n, double y)
        {
            double left = double.MinValue, right = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double y0 = _clipY[i], y1 = _clipY[j];
                if (y0 > y == y1 > y)
                {
                    continue;
                }

                double x = _clipX[i] + (_clipX[j] - _clipX[i]) * (y - y0) / (y1 - y0);
                if (x < _cx)
                {
                    left = Math.Max(left, x);
                }
                else
                {
                    right = Math.Min(right, x);
                }
            }

            double half = Math.Min(_cx - left, right - _cx);
            return half < 1e6 ? half : _halfHeight;
        }

        private void DrawLadder(VectorCanvas canvas, in HudFrame f)
        {
            Vec3d forward = f.view.Pose.Forward;
            double horizontal = Math.Sqrt(forward.x * forward.x + forward.y * forward.y);
            Vec3d level = horizontal > 1e-4
                ? new Vec3d(forward.x / horizontal, forward.y / horizontal, 0)
                : new Vec3d(1, 0, 0);
            if (!f.cockpit && f.velocity.Magnitude > 30)
            {
                double speed = Math.Sqrt(f.velocity.x * f.velocity.x + f.velocity.y * f.velocity.y);
                level = speed > 1 ? new Vec3d(f.velocity.x / speed, f.velocity.y / speed, 0) : level;
            }

            var right = new Vec3d(-level.y, level.x, 0);
            double reach = f.cockpit ? _halfHeight * 1.05 : _halfHeight * 0.86;
            double inner = f.cockpit ? 13 : 34;
            double outer = f.cockpit ? _halfWidth * 0.38 : 88;
            uint faded = VectorCanvas.WithAlpha(_color, f.cockpit ? 1.0 : 0.62);

            for (int degrees = -85; degrees <= 85; degrees += 5)
            {
                double p = degrees * SimMath.Deg2Rad;
                Vec3d centre = level * Math.Cos(p) + new Vec3d(0, 0, -Math.Sin(p));
                if (!f.view.ProjectDirection(centre, out double x, out double y)
                    || !f.view.ProjectDirection(centre + right * 0.01, out double rx, out double ry))
                {
                    continue;
                }

                double fromCentre = Math.Sqrt((x - _cx) * (x - _cx) + (y - _cy) * (y - _cy));
                if (fromCentre > reach)
                {
                    continue;
                }

                double tx = rx - x, ty = ry - y;
                double m = Math.Sqrt(tx * tx + ty * ty);
                if (m < 1e-9)
                {
                    continue;
                }

                tx /= m;
                ty /= m;
                double fade = 1 - SimMath.SmoothStep(reach * 0.72, reach, fromCentre);
                if (degrees == 0)
                {
                    canvas.Color = VectorCanvas.WithAlpha(_color, fade);
                    double far = f.cockpit ? _halfWidth * 1.4 : _halfWidth * 0.74;
                    canvas.Line(x + tx * inner, y + ty * inner, x + tx * far, y + ty * far);
                    canvas.Line(x - tx * inner, y - ty * inner, x - tx * far, y - ty * far);
                    continue;
                }

                canvas.Color = VectorCanvas.WithAlpha(faded, fade);
                Rung(canvas, degrees, x, y, tx, ty, inner, outer);
            }

            canvas.Color = _color;
        }

        private void Rung(VectorCanvas canvas, int degrees, double x, double y, double tx, double ty, double inner, double outer)
        {
            // End ticks point at the horizon.
            double tick = degrees > 0 ? -5 : 5;
            double nx = -ty, ny = tx;
            for (int side = -1; side <= 1; side += 2)
            {
                double x0 = x + tx * inner * side, y0 = y + ty * inner * side;
                double x1 = x + tx * outer * side, y1 = y + ty * outer * side;
                if (degrees > 0)
                {
                    canvas.Line(x0, y0, x1, y1);
                }
                else
                {
                    canvas.Dashed(x0, y0, x1, y1, 7, 4.5);
                }

                canvas.Line(x1, y1, x1 + nx * tick, y1 + ny * tick);
                double height = _text * 0.62;
                double labelX = x1 + tx * side * 5 - nx * height * 0.5;
                double labelY = y1 + ty * side * 5 - ny * height * 0.5;
                canvas.RotatedText(LadderLabel(degrees), labelX, labelY, height, ty, tx, side > 0 ? TextAlign.Left : TextAlign.Right);
            }
        }

        private static readonly string[] LadderLabels = BuildLadderLabels();

        private static string[] BuildLadderLabels()
        {
            var labels = new string[18];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = (i * 5).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return labels;
        }

        private static string LadderLabel(int degrees) => LadderLabels[Math.Abs(degrees) / 5];

        private void DrawFlightPath(VectorCanvas canvas, in HudFrame f)
        {
            if (f.full && f.cockpit && f.view.ProjectDirection(f.attitude.Rotate(new Vec3d(1, 0, 0)), out double nx, out double ny))
            {
                canvas.Line(nx - 7, ny, nx - 2.5, ny);
                canvas.Line(nx + 2.5, ny, nx + 7, ny);
                canvas.Line(nx, ny - 5, nx, ny - 2);
            }

            if (f.telemetry.trueKnots < 40)
            {
                return;
            }

            if (!f.view.ProjectDirection(f.velocity, out double x, out double y))
            {
                return;
            }

            // Pin the marker to the edge instead of losing it, and cross it out while it is not conformal.
            double limitX = f.cockpit ? _halfWidth - 6 : _halfWidth * 0.95, limitY = f.cockpit ? _halfHeight - 6 : _halfHeight;
            double px = SimMath.Clamp(x, _cx - limitX, _cx + limitX), py = SimMath.Clamp(y, _cy - limitY, _cy + limitY);
            bool pinned = Math.Abs(px - x) > 0.5 || Math.Abs(py - y) > 0.5;
            double r = f.cockpit ? 4.4 : 6;
            canvas.Circle(px, py, r);
            canvas.Line(px - r, py, px - r * 2.5, py);
            canvas.Line(px + r, py, px + r * 2.5, py);
            canvas.Line(px, py + r, px, py + r * 2.0);
            if (pinned)
            {
                canvas.Line(px - r, py - r, px + r, py + r);
                canvas.Line(px - r, py + r, px + r, py - r);
            }

            FlightTelemetry t = f.telemetry;
            if (!f.full || t.weightOnWheels || !(f.cockpit || t.gearHandleDown))
            {
                return;
            }

            // Caret: how steeply the present thrust could climb without losing speed, relative to the path.
            double spare = SimMath.Clamp(t.axialG - Math.Sin(t.pitch), -0.3, 0.3);
            double cy = py + Math.Asin(spare) * f.view.Focal;
            double cx = px - r * 2.5 - 5;
            canvas.Line(cx - 5, cy + 4, cx, cy);
            canvas.Line(cx - 5, cy - 4, cx, cy);
            if (t.gearHandleDown)
            {
                ApproachBracket(canvas, t, px, py, r, f.view.Focal);
            }
        }

        // Bracket centred on the approach angle of attack: marker above centre means too fast.
        private static void ApproachBracket(VectorCanvas canvas, in FlightTelemetry t, double px, double py, double r, double focal)
        {
            double off = (t.alpha * SimMath.Rad2Deg - 12.0) * SimMath.Deg2Rad * focal;
            double half = 2.0 * SimMath.Deg2Rad * focal;
            double bx = px - r * 2.5 - 13, by = py + off;
            canvas.Line(bx, by - half, bx, by + half);
            canvas.Line(bx, by + half, bx + 5, by + half);
            canvas.Line(bx, by - half, bx + 5, by - half);
            canvas.Line(bx, by, bx + 3, by);
        }

        private void DrawRunway(VectorCanvas canvas, in HudFrame f)
        {
            if (!f.showApproach || !f.runway.valid)
            {
                return;
            }

            RunwayGuide r = f.runway;
            Vec3d side = new Vec3d(-r.direction.y, r.direction.x, 0) * (r.width * 0.5);
            Vec3d end = r.threshold + r.direction * r.length;
            canvas.Color = VectorCanvas.WithAlpha(_color, 0.7);
            Edge(canvas, f, r.threshold - side, end - side);
            Edge(canvas, f, r.threshold + side, end + side);
            Edge(canvas, f, r.threshold - side, r.threshold + side);
            Edge(canvas, f, end - side, end + side);
            canvas.Color = _color;

            if (f.telemetry.weightOnWheels || !f.view.ProjectPoint(r.AimPoint, out double x, out double y))
            {
                return;
            }

            // Fly the marker into this ring.
            if (f.full)
            {
                canvas.Circle(x, y, 10);
            }
            else
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Good, _solid);
                canvas.Width = 2.2;
                canvas.Circle(x, y, 13 + 1.5 * Math.Sin(f.time * 5));
                Again(canvas);
            }

            Vec3d toAim = r.AimPoint - f.position;
            double along = Vec3d.Dot(toAim, r.direction);
            if (along < 200)
            {
                return;
            }

            if (f.full && !f.cockpit)
            {
                double angle = Math.Atan2(r.AimPoint.z - f.position.z, along) * SimMath.Rad2Deg;
                GlideScale(canvas, SimMath.Clamp(angle - r.glidePathDeg, -2, 2));
            }
        }

        // One dot is half a degree. deviation is in degrees, positive when above the glide path.
        private void GlideScale(VectorCanvas canvas, double deviation)
        {
            const double h = 34;
            double x = _cx + _halfWidth + 15;
            canvas.Color = VectorCanvas.WithAlpha(_color, 0.7);
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0)
                {
                    canvas.Line(x - 5, _cy, x + 5, _cy);
                }
                else
                {
                    canvas.Circle(x, _cy + i * h * 0.5, 1.7);
                }
            }

            // The pointer shows where the glide path is: below centre when the aircraft is high.
            double y = _cy - deviation * h * 0.5;
            canvas.Color = Math.Abs(deviation) > 1.2 ? VectorCanvas.WithAlpha(HudPalette.Caution, _alpha) : _color;
            canvas.Line(x - 6, y, x, y + 4);
            canvas.Line(x, y + 4, x + 6, y);
            canvas.Line(x + 6, y, x, y - 4);
            canvas.Line(x, y - 4, x - 6, y);
            canvas.Color = _color;
        }

        // Clips against the camera plane so that lines passing beside the aircraft do not flip.
        private static void Edge(VectorCanvas canvas, in HudFrame f, in Vec3d a, in Vec3d b)
        {
            Vec3d forward = f.view.Pose.Forward;
            double da = Vec3d.Dot(a - f.view.Pose.position, forward), db = Vec3d.Dot(b - f.view.Pose.position, forward);
            const double Near = 4;
            if (da < Near && db < Near)
            {
                return;
            }

            Vec3d p = a, q = b;
            if (da < Near)
            {
                p = Vec3d.Lerp(a, b, (Near - da) / (db - da));
            }
            else if (db < Near)
            {
                q = Vec3d.Lerp(b, a, (Near - db) / (da - db));
            }

            if (f.view.ProjectPoint(p, out double x0, out double y0) && f.view.ProjectPoint(q, out double x1, out double y1))
            {
                canvas.Line(x0, y0, x1, y1);
            }
        }

        private void DrawHeading(VectorCanvas canvas, in HudFrame f)
        {
            double y = _cy + _halfHeight - (f.cockpit ? 2 : 0);
            double half = f.cockpit ? _halfWidth * 0.46 : 84;
            double perDegree = half / 22;
            double heading = SimMath.Wrap360(f.telemetry.heading * SimMath.Rad2Deg);
            double small = _text * 0.62;
            double baseline = y - _text;
            // Leave room for the three-digit readout in the middle.
            double clear = (_text * 1.17 + small * 0.95) / perDegree;
            int first = (int)Math.Ceiling((heading - 22) / 5) * 5;
            for (int d = first; d <= heading + 22; d += 5)
            {
                double x = _cx + (d - heading) * perDegree;
                bool major = d % 10 == 0;
                canvas.Color = VectorCanvas.WithAlpha(_color, 1 - SimMath.SmoothStep(15, 22, Math.Abs(d - heading)));
                canvas.Line(x, baseline, x, baseline + (major ? 5 : 3));
                if (major && Math.Abs(d - heading) > clear)
                {
                    int label = (int)SimMath.Wrap360(d) / 10;
                    canvas.Number(label, x, baseline + 8, small, TextAlign.Centre, 2);
                }
            }

            canvas.Color = _color;
            canvas.Number((int)Math.Round(heading) % 360, _cx, baseline + 7.5, _text * 0.84, TextAlign.Centre, 3);
            canvas.Line(_cx - 4, baseline - 7, _cx, baseline - 1.5);
            canvas.Line(_cx + 4, baseline - 7, _cx, baseline - 1.5);
        }

        private void DrawSpeed(VectorCanvas canvas, in HudFrame f)
        {
            FlightTelemetry t = f.telemetry;
            double x = _cx - _halfWidth;
            double width = _text * 3.6;
            Readout(canvas, x, _cy, width, (int)Math.Round(t.calibratedKnots), f.cockpit);
            Tape(canvas, x + width + 4, _cy, t.calibratedKnots, 10, 1, f.cockpit);

            double small = _text * 0.66, line = small * 1.75;
            double y = _cy - _text * 1.35 - small;
            if (t.mach > 0.4)
            {
                canvas.Text("M", x + 2, y, small);
                canvas.Decimal(t.mach, x + width, y, small, TextAlign.Right, 2);
                y -= line;
            }

            canvas.Color = t.loadFactor > 7.5 ? VectorCanvas.WithAlpha(HudPalette.Caution, _alpha) : _color;
            canvas.Text("G", x + 2, y, small);
            canvas.Decimal(t.loadFactor, x + width, y, small, TextAlign.Right);
            y -= line;
            canvas.Color = t.alphaLimiting ? VectorCanvas.WithAlpha(HudPalette.Caution, _alpha) : _color;
            canvas.Text("A", x + 2, y, small);
            canvas.Decimal(t.trueKnots > 40 ? t.alpha * SimMath.Rad2Deg : 0, x + width, y, small, TextAlign.Right);
            canvas.Color = _color;
        }

        private void DrawAltitude(VectorCanvas canvas, in HudFrame f)
        {
            FlightTelemetry t = f.telemetry;
            double width = _text * 4.4;
            double x = _cx + _halfWidth - width;
            Readout(canvas, x, _cy, width, (int)Math.Round(t.altitudeFt / 10) * 10, f.cockpit);
            Tape(canvas, x - 4, _cy, t.altitudeFt / 10, 10, -1, f.cockpit);

            double small = _text * 0.66, line = small * 1.75;
            double y = _cy - _text * 1.35 - small;
            int climb = (int)Math.Round(t.verticalSpeedFpm / 50) * 50;
            canvas.Text("V", x + 2, y, small);
            canvas.Number(climb, x + width, y, small, TextAlign.Right);
            y -= line;
            if (t.radarAltitudeFt < 2500)
            {
                canvas.Color = t.radarAltitudeFt < 200 && !t.gearHandleDown ? VectorCanvas.WithAlpha(HudPalette.Caution, _alpha) : _color;
                canvas.Text("R", x + 2, y, small);
                canvas.Number((int)Math.Round(Math.Max(0, t.radarAltitudeFt)), x + width, y, small, TextAlign.Right);
                canvas.Color = _color;
            }
        }

        private void Readout(VectorCanvas canvas, double x, double centreY, double width, int value, bool cockpit)
        {
            double h = _text * 1.55;
            if (!cockpit)
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Panel, _alpha);
                canvas.FillRect(x, centreY - h / 2, width, h);
            }

            canvas.Color = VectorCanvas.WithAlpha(_color, 0.75);
            canvas.Rect(x, centreY - h / 2, width, h);
            canvas.Color = _color;
            canvas.Number(value, x + width - _text * 0.35, centreY - _text / 2, _text, TextAlign.Right);
        }

        // Moving scale next to a readout: gives rate of change at a glance.
        private void Tape(VectorCanvas canvas, double x, double centreY, double value, double step, int side, bool cockpit)
        {
            double reach = _halfHeight * (cockpit ? 0.60 : 0.40);
            double perUnit = reach / 45;
            int first = (int)Math.Ceiling((value - 45) / step);
            for (int i = first; i * step <= value + 45; i++)
            {
                double y = centreY + (i * step - value) * perUnit;
                bool major = i % 5 == 0;
                canvas.Color = VectorCanvas.WithAlpha(_color, 0.8 * (1 - SimMath.SmoothStep(25, 45, Math.Abs(i * step - value))));
                canvas.Line(x, y, x + side * (major ? 8 : 4), y);
            }

            canvas.Color = _color;
        }

        private void DrawStatus(VectorCanvas canvas, in HudFrame f)
        {
            const double Gap = 14;
            FlightTelemetry t = f.telemetry;
            double small = 9;
            double y = f.layout.Bottom + 12;
            double x = _cx;
            canvas.Width = 1.2;
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Muted, _alpha);
            canvas.Text(Words.Fuel, x - 96, y, small);
            canvas.Color = t.fuelFraction < 0.22 ? VectorCanvas.WithAlpha(HudPalette.Caution, _alpha) : _color;
            canvas.Number((int)Math.Round(t.fuelKg / 10) * 10, x - 24, y, small, TextAlign.Right);
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Muted, _alpha);
            canvas.Text("KG", x - 19, y, small);

            double gx = x + 24;
            if (t.gear > 0.01 || t.gearHandleDown)
            {
                bool moving = t.gear < 0.999;
                canvas.Color = VectorCanvas.WithAlpha(moving ? HudPalette.Caution : HudPalette.Good, _alpha);
                canvas.Text(Words.Gear, gx, y, small);
                gx += StrokeFont.Measure(Words.Gear, small) + Gap;
            }

            if (f.wheelBrakes)
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Caution, _alpha);
                canvas.Text(Words.Brakes, gx, y, small);
                gx += StrokeFont.Measure(Words.Brakes, small) + Gap;
            }
            else if (t.surfaces.speedBrake > 0.05)
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Caution, _alpha);
                canvas.Text(Words.SpeedBrake, gx, y, small);
                gx += StrokeFont.Measure(Words.SpeedBrake, small) + Gap;
            }

            if (f.approachPower)
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Accent, _alpha);
                canvas.Text(Words.AutoPower, gx, y, small);
            }

            canvas.Width = 1.4;
            canvas.Color = _color;
        }

        private void DrawWaypoint(VectorCanvas canvas, in HudFrame f)
        {
            if (f.showWaypoint)
            {
                PlaceMark.Draw(canvas, Words, f, f.waypoint, f.waypointName, true, VectorCanvas.WithAlpha(HudPalette.Accent, _solid));
                Again(canvas);
            }
        }

        // Where the arcade scheme takes the aircraft to keep it clear of the ground.
        private void DrawTarget(VectorCanvas canvas, in HudFrame f)
        {
            if (!f.showTarget || !f.view.ProjectDirection(f.target, out double x, out double y))
            {
                return;
            }

            canvas.Color = VectorCanvas.WithAlpha(f.avoidingTerrain ? HudPalette.Danger : HudPalette.Accent, _solid);
            canvas.Circle(x, y, 13);
            canvas.Line(x - 19, y, x - 13, y);
            canvas.Line(x + 13, y, x + 19, y);
            canvas.Line(x, y + 13, x, y + 19);
            canvas.Line(x, y - 13, x, y - 19);
            canvas.Color = _color;
        }

        // The state of the aircraft in the corner of the screen, under what the fight writes there. Nothing while all is well.
        private void DrawCorner(VectorCanvas canvas, in HudFrame f)
        {
            // Where the readings had to go below the buttons, they run through here as well.
            double y = Math.Min(f.free.cornerY - 56, f.free.readings < f.free.cornerY - 10 ? f.free.readings - 48 : double.MaxValue);
            if (f.damage != null && f.damage.Any)
            {
                DamagePicture.Draw(canvas, f.damage, f.free.cornerX + f.free.side * 22, y, _solid, f.time * 2 % 1.0 < 0.65);
                y -= 50;
            }

            FlightTelemetry t = f.telemetry;
            if (!f.full && f.showFuel && t.fuelFraction < LittleFuel)
            {
                const double Wide = 52;
                double left = f.free.side > 0 ? f.free.cornerX : f.free.cornerX - Wide;
                Quantity.Bar(canvas, left, y, Wide, 4, t.fuelFraction / LittleFuel, HudPalette.Caution, _solid);
                canvas.Width = 1.1;
                canvas.Text(Words.FuelLeft, f.free.cornerX, y + 9, 7, f.free.side > 0 ? TextAlign.Left : TextAlign.Right);
            }

            Again(canvas);
        }

        private void DrawWarnings(VectorCanvas canvas, in HudFrame f)
        {
            Warning w = f.warnings;
            const Warning Fuel = Warning.FuelLow | Warning.Bingo;
            _fuelSince = (w & Fuel) == 0 || _fuelSince > f.time ? -1 : _fuelSince < 0 ? f.time : _fuelSince;
            w = _fuelSince >= 0 && f.time - _fuelSince > FuelCall ? w & ~Fuel : w;
            // They are declared in order of urgency. The easy display says one thing at a time.
            w = f.full ? w : (Warning)((int)w & -(int)w);
            if ((w & Warning.PullUp) == 0 && f.TellsZone)
            {
                DrawZone(canvas, f, f.notice - HudNotice.LeftWing);
            }

            if (w == Warning.None)
            {
                if (f.notice != HudNotice.None && !f.TellsZone)
                {
                    bool good = f.notice == HudNotice.Repaired;
                    canvas.Width = 1.9;
                    canvas.Color = VectorCanvas.WithAlpha(good ? HudPalette.Good : HudPalette.Danger, _solid);
                    canvas.Text(good ? Words.Repaired : Words.Damaged, f.layout.CentreX, f.layout.CentreY + f.layout.height * 0.155, 15, TextAlign.Centre);
                    canvas.Width = 1.4;
                }

                return;
            }

            double cx = f.layout.CentreX, cy = f.layout.CentreY;
            bool blink = f.time * 3.2 % 1.0 < 0.62;
            double y = cy + f.layout.height * 0.155;
            if ((w & Warning.PullUp) != 0)
            {
                if (blink)
                {
                    canvas.Width = 2.6;
                    canvas.Color = HudPalette.Danger;
                    canvas.Line(cx - 58, cy - 34, cx - 18, cy);
                    canvas.Line(cx - 58, cy + 34, cx - 18, cy);
                    canvas.Line(cx + 58, cy - 34, cx + 18, cy);
                    canvas.Line(cx + 58, cy + 34, cx + 18, cy);
                    canvas.Text(Words.PullUp, cx, y, 20, TextAlign.Centre);
                }

                canvas.Width = 1.4;
                return;
            }

            canvas.Width = 1.9;
            Message(canvas, w, Warning.Stall, f.braking ? Words.BrakeOff : Words.Stall, HudPalette.Danger, blink, cx, ref y);
            Message(canvas, w, Warning.EngineOut, Words.EngineOut, HudPalette.Danger, blink, cx, ref y);
            Message(canvas, w, Warning.GearUp, Words.GearUp, HudPalette.Danger, blink, cx, ref y);
            Message(canvas, w, Warning.SinkRate, Words.SinkRate, HudPalette.Danger, blink, cx, ref y);
            Message(canvas, w, Warning.Overspeed, Words.Overspeed, HudPalette.Caution, true, cx, ref y);
            Message(canvas, w, Warning.GearOverspeed, Words.GearSpeed, HudPalette.Caution, true, cx, ref y);
            Message(canvas, w, Warning.OverG, Words.OverG, HudPalette.Caution, true, cx, ref y);
            Message(canvas, w, Warning.FuelLow, Words.FuelLow, HudPalette.Caution, blink, cx, ref y);
            Message(canvas, w, Warning.Bingo, Words.Bingo, HudPalette.Caution, true, cx, ref y);
            canvas.Width = 1.4;
        }

        // What is damaged and what that does, under the readings, where a moment ago it said that something has hit.
        private void DrawZone(VectorCanvas canvas, in HudFrame f, int zone)
        {
            double x = f.layout.CentreX, y = f.free.readings - 44;
            canvas.Width = 1.8;
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Danger, _solid);
            canvas.Text(Words.Zones[zone], x, y, 13, TextAlign.Centre);
            canvas.Width = 1.4;
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, _solid);
            canvas.Text(Words.ZoneNotes[zone], x, y - 17, 9.5, TextAlign.Centre);
        }

        private static void Message(VectorCanvas canvas, Warning active, Warning which, string text, uint color, bool visible,
            double cx, ref double y)
        {
            if ((active & which) == 0)
            {
                return;
            }

            if (visible)
            {
                canvas.Color = color;
                canvas.Text(text, cx, y, 15, TextAlign.Centre);
            }

            y -= 24;
        }
    }
}
