using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>A lighthouse, by which one finds the way.</summary>
    public struct MapLight
    {
        public double north;
        public double east;
        public bool burns;
    }

    /// <summary>Who and what the map shows besides land, sea, the base and the goal.</summary>
    public struct MapFrame
    {
        /// <summary>Nothing where nobody fights.</summary>
        public Battle battle;
        public CastSign[] cast;
        public int castCount;
        public MapLight[] lights;
    }

    /// <summary>
    /// The small round map in the corner. The player is in its middle and always flies up, so that whatever lies to the right on it is to the right
    /// outside as well. Blue is a friend and the way to go, red flies against the player, amber is a target on the ground or on the water. What
    /// matters and is too far away waits on the rim.
    /// </summary>
    public sealed class MiniMap
    {
        /// <summary>From the middle to the rim, metres.</summary>
        public const double Reach = 10000;
        /// <summary>The shore is looked up at places so far apart, metres, and runs straight in between.</summary>
        private const double Step = 500;
        /// <summary>So many of them in a line.</summary>
        private const int Side = (int)(2 * Reach / Step) + 2;
        /// <summary>Nothing is drawn closer to the middle than this, points: it would lie under the sign of the player.</summary>
        private const double Close = 9;
        /// <summary>The base has its sign from so many metres on.</summary>
        private const double HouseBeyond = 3000;
        /// <summary>What waits on the rim is this far inside it.</summary>
        private const double Margin = 5;

        private static readonly uint Sea = VectorCanvas.Rgba(0.03, 0.10, 0.17, 0.72);
        private static readonly uint Land = VectorCanvas.Rgba(0.60, 0.76, 0.58, 0.58);
        private static readonly uint Shore = VectorCanvas.Rgba(0.86, 0.94, 0.88, 0.62);
        private static readonly uint Lamp = VectorCanvas.Rgba(1.00, 0.90, 0.62, 1.00);

        private readonly Func<double, double, double> _shoreAt;
        /// <summary>What has been looked up. Each place keeps its seat while the map moves over the world, and knows which one it is.</summary>
        private readonly double[] _shore = new double[Side * Side];
        private readonly (int north, int east)[] _seat = new (int, int)[Side * Side];
        /// <summary>The pieces of the coast, drawn once all the land is there.</summary>
        private readonly double[] _coast = new double[4 * 2 * Side * Side];
        private int _pieces;

        private double _cx, _cy, _radius, _scale;
        private double _north, _east, _cos, _sin;
        private double _ink;

        /// <param name="shore">Metres inland of a place north and east of the base, below zero at sea.</param>
        public MiniMap(Func<double, double, double> shore)
        {
            _shoreAt = shore;
            Array.Fill(_seat, (int.MinValue, int.MinValue));
        }

        public void Draw(VectorCanvas canvas, in HudFrame f, in MapFrame m)
        {
            if (f.opacity <= 0.01 || f.free.mapRadius <= 0)
            {
                return;
            }

            canvas.ClearClip();
            _cx = f.free.mapX;
            _cy = f.free.mapY;
            _radius = f.free.mapRadius;
            _scale = _radius / Reach;
            _north = f.position.x;
            _east = f.position.y;
            _cos = Math.Cos(f.telemetry.heading);
            _sin = Math.Sin(f.telemetry.heading);
            _ink = f.opacity * f.Ink;

            canvas.Color = VectorCanvas.WithAlpha(Sea, f.opacity * f.clarity);
            canvas.FillCircle(_cx, _cy, _radius);
            DrawLand(canvas, f.opacity * f.clarity);
            DrawBase(canvas, f);
            for (int i = 0; m.lights != null && i < m.lights.Length; i++)
            {
                DrawLight(canvas, m.lights[i]);
            }

            DrawFoes(canvas, f, m.battle);
            for (int i = 0; i < m.castCount; i++)
            {
                DrawMember(canvas, m.cast[i]);
            }

            if (f.showWaypoint)
            {
                DrawGoal(canvas, f.waypoint);
            }

            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, f.opacity);
            Nose(canvas, _cx, _cy, 0, 1, 1.25);
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, 0.6 * _ink);
            canvas.Width = 1.3;
            canvas.Circle(_cx, _cy, _radius);
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, _ink);
            canvas.Text("N", _cx - _sin * (_radius - 6.5), _cy + _cos * (_radius - 6.5) - 3, 6, TextAlign.Centre);
            canvas.Width = 1.4;
        }

        // Cell by cell between four places each. Whole cells of land side by side become one piece; where the shore runs through one it is cut, and
        // whatever sticks out over the rim is drawn in to it.
        private void DrawLand(VectorCanvas canvas, double alpha)
        {
            int north0 = (int)Math.Floor((_north - Reach) / Step), east0 = (int)Math.Floor((_east - Reach) / Step);
            LookUp(north0, east0);
            _pieces = 0;
            canvas.Color = VectorCanvas.WithAlpha(Land, alpha);
            Span<double> shape = stackalloc double[8];
            for (int i = 0; i < Side - 1; i++)
            {
                int from = -1;
                for (int k = 0; k < Side; k++)
                {
                    if (k < Side - 1 && AllLandInside(north0 + i, east0 + k))
                    {
                        from = from < 0 ? k : from;
                        continue;
                    }

                    if (from >= 0)
                    {
                        Corner(north0 + i, east0 + from, shape, 0);
                        Corner(north0 + i, east0 + k, shape, 1);
                        Corner(north0 + i + 1, east0 + k, shape, 2);
                        Corner(north0 + i + 1, east0 + from, shape, 3);
                        canvas.Fill(shape);
                        from = -1;
                    }

                    if (k < Side - 1)
                    {
                        DrawCell(canvas, north0 + i, east0 + k);
                    }
                }
            }

            canvas.Color = VectorCanvas.WithAlpha(Shore, alpha);
            canvas.Width = 0.9;
            for (int i = 0; i < _pieces; i++)
            {
                canvas.Line(_coast[4 * i], _coast[4 * i + 1], _coast[4 * i + 2], _coast[4 * i + 3]);
            }
        }

        private void LookUp(int north0, int east0)
        {
            for (int i = north0; i < north0 + Side; i++)
            {
                for (int k = east0; k < east0 + Side; k++)
                {
                    int seat = Seat(i, k);
                    if (_seat[seat] != (i, k))
                    {
                        _seat[seat] = (i, k);
                        _shore[seat] = _shoreAt(i * Step, k * Step);
                    }
                }
            }
        }

        private static int Seat(int north, int east) => ((north % Side + Side) % Side) * Side + (east % Side + Side) % Side;

        private bool AllLandInside(int north, int east)
        {
            for (int i = 0; i < 4; i++)
            {
                int n = north + (i >> 1), e = east + (i & 1);
                if (_shore[Seat(n, e)] <= 0 || !Within(n * Step, e * Step))
                {
                    return false;
                }
            }

            return true;
        }

        private bool Within(double north, double east)
        {
            double n = north - _north, e = east - _east;
            return n * n + e * e < Reach * Reach;
        }

        private void Corner(int north, int east, Span<double> shape, int at)
        {
            OnScreen(north * Step, east * Step, out shape[2 * at], out shape[2 * at + 1]);
        }

        private void OnScreen(double north, double east, out double x, out double y)
        {
            double n = north - _north, e = east - _east;
            x = _cx + (e * _cos - n * _sin) * _scale;
            y = _cy + (n * _cos + e * _sin) * _scale;
        }

        private void DrawCell(VectorCanvas canvas, int north, int east)
        {
            // Around the cell. At most four corners and, where two of them lie opposite, four cuts.
            Span<double> value = stackalloc double[4], x = stackalloc double[4], y = stackalloc double[4], shape = stackalloc double[16], cuts = stackalloc double[8];
            int land = 0, inside = 0;
            for (int i = 0; i < 4; i++)
            {
                int n = north + (i >> 1), e = east + (i == 1 || i == 2 ? 1 : 0);
                value[i] = _shore[Seat(n, e)];
                OnScreen(n * Step, e * Step, out x[i], out y[i]);
                land += value[i] > 0 ? 1 : 0;
                inside += Within(n * Step, e * Step) ? 1 : 0;
            }

            if (land == 0 || inside == 0)
            {
                return;
            }

            int corners = 0, cut = 0;
            bool leaves = false;
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                if (value[i] > 0)
                {
                    shape[2 * corners] = x[i];
                    shape[2 * corners++ + 1] = y[i];
                }

                if (value[i] > 0 != value[next] > 0)
                {
                    double t = value[i] / (value[i] - value[next]);
                    leaves = cut == 0 ? value[i] > 0 : leaves;
                    shape[2 * corners] = cuts[2 * cut] = x[i] + (x[next] - x[i]) * t;
                    shape[2 * corners++ + 1] = cuts[2 * cut++ + 1] = y[i] + (y[next] - y[i]) * t;
                }
            }

            // The shore runs from where the way around leaves the land to where it comes back.
            for (int i = leaves ? 0 : 1; cut > 0 && i < cut + (leaves ? 0 : 1); i += 2)
            {
                Shoreline(cuts[2 * i], cuts[2 * i + 1], cuts[2 * ((i + 1) % cut)], cuts[2 * ((i + 1) % cut) + 1]);
            }

            for (int i = 0; inside < 4 && i < corners; i++)
            {
                double dx = shape[2 * i] - _cx, dy = shape[2 * i + 1] - _cy, away = Math.Sqrt(dx * dx + dy * dy);
                if (away > _radius)
                {
                    shape[2 * i] = _cx + dx * _radius / away;
                    shape[2 * i + 1] = _cy + dy * _radius / away;
                }
            }

            canvas.Fill(shape.Slice(0, 2 * corners));
        }

        // The part of it that lies on the map.
        private void Shoreline(double x0, double y0, double x1, double y1)
        {
            double px = x0 - _cx, py = y0 - _cy, dx = x1 - x0, dy = y1 - y0;
            double a = dx * dx + dy * dy, b = px * dx + py * dy, c = px * px + py * py - _radius * _radius, root = b * b - a * c;
            if (a < 1e-9 || root <= 0)
            {
                return;
            }

            root = Math.Sqrt(root);
            double from = Math.Max(0, (-b - root) / a), to = Math.Min(1, (-b + root) / a);
            if (from < to)
            {
                _coast[4 * _pieces] = x0 + dx * from;
                _coast[4 * _pieces + 1] = y0 + dy * from;
                _coast[4 * _pieces + 2] = x0 + dx * to;
                _coast[4 * _pieces++ + 3] = y0 + dy * to;
            }
        }

        // Where a thing stands on the map, and the way to it. False when it is too far away: then that is a place on the rim.
        private bool Find(in Vec3d place, out double x, out double y, out double ux, out double uy)
        {
            OnScreen(place.x, place.y, out x, out y);
            double dx = x - _cx, dy = y - _cy, away = Math.Sqrt(dx * dx + dy * dy);
            ux = away < 1e-6 ? 0 : dx / away;
            uy = away < 1e-6 ? 1 : dy / away;
            double shown = SimMath.Clamp(away, Close, _radius - Margin);
            x = _cx + ux * shown;
            y = _cy + uy * shown;
            return away <= _radius - Margin;
        }

        // An aircraft from above, seen from the same side as the world around it.
        private void Flyer(VectorCanvas canvas, double x, double y, double heading, double size)
        {
            double cos = Math.Cos(heading), sin = Math.Sin(heading);
            Nose(canvas, x, y, sin * _cos - cos * _sin, cos * _cos + sin * _sin, size);
        }

        private static void Nose(VectorCanvas canvas, double x, double y, double ux, double uy, double size)
        {
            double tip = 5 * size, back = -3.8 * size, notch = -1.8 * size, half = 3.7 * size;
            double noseX = x + ux * tip, noseY = y + uy * tip, notchX = x + ux * notch, notchY = y + uy * notch;
            canvas.FillTriangle(noseX, noseY, x + ux * back - uy * half, y + uy * back + ux * half, notchX, notchY);
            canvas.FillTriangle(noseX, noseY, notchX, notchY, x + ux * back + uy * half, y + uy * back - ux * half);
        }

        private void DrawBase(VectorCanvas canvas, in HudFrame f)
        {
            if (f.runway.valid)
            {
                Vec3d end = f.runway.threshold + f.runway.direction * f.runway.length;
                if (Within(f.runway.threshold.x, f.runway.threshold.y) && Within(end.x, end.y))
                {
                    OnScreen(f.runway.threshold.x, f.runway.threshold.y, out double x0, out double y0);
                    OnScreen(end.x, end.y, out double x1, out double y1);
                    canvas.Color = VectorCanvas.WithAlpha(HudPalette.Overlay, _ink);
                    canvas.Width = 2;
                    canvas.Line(x0, y0, x1, y1);
                }
            }

            // Close by the runway says enough. From everywhere else this is the way home, in a story as well.
            if (Vec3d.Distance(f.home, f.position) > HouseBeyond)
            {
                Find(f.home, out double x, out double y, out _, out _);
                EasyReadouts.House(canvas, x, y - 1, 0.8, VectorCanvas.WithAlpha(HudPalette.Accent, _ink));
            }
        }

        private void DrawLight(VectorCanvas canvas, in MapLight light)
        {
            if (!Within(light.north, light.east))
            {
                return;
            }

            OnScreen(light.north, light.east, out double x, out double y);
            if (light.burns)
            {
                canvas.Color = VectorCanvas.WithAlpha(Lamp, 0.3 * _ink);
                canvas.FillCircle(x, y, 3.6);
                canvas.Color = VectorCanvas.WithAlpha(Lamp, _ink);
                canvas.FillCircle(x, y, 1.6);
            }
            else
            {
                canvas.Color = VectorCanvas.WithAlpha(HudPalette.Muted, _ink);
                canvas.Width = 0.9;
                canvas.Circle(x, y, 1.9);
            }
        }

        private void DrawFoes(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            if (battle == null)
            {
                return;
            }

            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Caution, _ink);
            for (int i = 0; i < battle.Targets.Count; i++)
            {
                bool picked = i == battle.Aim.Target;
                if (!battle.Targets[i].destroyed && (Find(battle.Targets[i].position, out double x, out double y, out _, out _) || picked))
                {
                    canvas.FillRect(x - 1.9, y - 1.9, 3.8, 3.8);
                    if (picked)
                    {
                        canvas.Width = 1.2;
                        canvas.Circle(x, y, 4.6);
                    }
                }
            }

            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Danger, f.opacity);
            for (int i = 0; i < FighterSet.Most; i++)
            {
                ref readonly Fighter fighter = ref battle.Fighters[i];
                if (fighter.Flies)
                {
                    Find(fighter.position, out double x, out double y, out _, out _);
                    Flyer(canvas, x, y, fighter.heading, 0.95);
                }
            }

            if (battle.Danger.incoming && f.time * 5 % 1 < 0.6)
            {
                Find(battle.Danger.position, out double x, out double y, out _, out _);
                canvas.FillCircle(x, y, 2.6);
            }
        }

        private void DrawMember(VectorCanvas canvas, in CastSign s)
        {
            // Whoever fights and has a name is in the list of the fighters as well.
            if (s.foe && s.name != null || !Find(s.position, out double x, out double y, out _, out _) && !s.matters && !s.foe)
            {
                return;
            }

            canvas.Color = VectorCanvas.WithAlpha(s.foe ? HudPalette.Danger : HudPalette.Accent, _ink);
            if (s.ship)
            {
                canvas.FillCircle(x, y, 2.5);
            }
            else
            {
                Flyer(canvas, x, y, s.heading, 0.95);
            }
        }

        // The same diamond as out there, or an arrow on the rim.
        private void DrawGoal(VectorCanvas canvas, in Vec3d goal)
        {
            canvas.Color = VectorCanvas.WithAlpha(HudPalette.Accent, _ink);
            if (Find(goal, out double x, out double y, out double ux, out double uy))
            {
                const double R = 5;
                canvas.Width = 1.7;
                canvas.Path(stackalloc[] { x - R, y, x, y + R, x + R, y, x, y - R }, true);
                return;
            }

            double tip = _radius - 1.5, back = tip - 9;
            canvas.FillTriangle(_cx + ux * tip, _cy + uy * tip, _cx + ux * back - uy * 6, _cy + uy * back + ux * 6, _cx + ux * back + uy * 6, _cy + uy * back - ux * 6);
        }
    }
}
