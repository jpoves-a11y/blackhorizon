using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>What has just happened in the fight, in a word or two.</summary>
    public enum CombatNotice
    {
        None,
        Destroyed,
        AllDestroyed,
        Dodged,
        Fooled,
        NotReady,
        NoTarget,
        Empty,
        Hit,
        Loaded,
        FighterComing,
        FightersComing,
        FighterDown,
        /// <summary>A fighter dropped flares, and the missile of the player went for them.</summary>
        TheirFlares,
        SkyClear,
        /// <summary>The fighter behind the player flies past now.</summary>
        ShakenOff,
        /// <summary>Too close to the ground for a bomb.</summary>
        TooLow,
        /// <summary>No bomb after all.</summary>
        Cancelled,
    }

    /// <summary>What the display of the fight needs besides the fight itself.</summary>
    public struct CombatFrame
    {
        public Battle battle;
        public IGroundModel ground;
        /// <summary>In the air: circle, marks and warnings make sense.</summary>
        public bool flying;
        /// <summary>The view is down on the mark of the bomb, and the player pushes it about.</summary>
        public bool aiming;
        /// <summary>Say how that works.</summary>
        public bool explain;
        /// <summary>There is no joystick: tilting the phone pushes the mark.</summary>
        public bool tilt;
        /// <summary>Point to the nearest target when there is none ahead.</summary>
        public bool seek;
        public CombatNotice notice;
        /// <summary>0..1, fades out at the end.</summary>
        public double noticeStrength;
        public int points;
    }

    /// <summary>
    /// The symbols of the arcade fight, few and always with the same meaning: amber is a target, green says "now", red is danger.
    /// All of them lie on top of what they are about, in every view.
    /// </summary>
    public sealed class CombatDisplay
    {
        private const double BarWidth = 34;
        private const double BarHeight = 3;
        private const double AlertBar = 92;
        /// <summary>The mark of a bomb shows this close to a target, metres.</summary>
        private const double MarkNear = 1000;
        /// <summary>What aims at the player and is the picked target as well needs no second sign, metres.</summary>
        private const double SamePlace = 60;
        private const double SameSite = 260;
        /// <summary>The ring around the place of a bomb on its way is so much wider in the beginning, points.</summary>
        private const double Closing = 26;
        /// <summary>From the mark to a target that is worth an arrow, metres.</summary>
        private const double NextWithin = 9000;

        /// <summary>For what may be looked through, and for what must be seen.</summary>
        private double _alpha;
        private double _solid;

        public HudWords Words { get; set; } = HudWords.None;

        public void Draw(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            if (c.battle == null || f.opacity <= 0.01)
            {
                return;
            }

            _solid = f.opacity;
            _alpha = f.opacity * f.Ink;
            canvas.ClearClip();
            // One thing at a time: whoever has to dodge now needs neither the way to the next target nor the news.
            bool danger = c.flying && c.battle.Danger.Any;
            if (c.flying)
            {
                DrawOthers(canvas, f, c.battle, c.aiming ? c.battle.Mark.On : c.battle.Aim.Target);
                DrawFalling(canvas, f, c.battle);
                if (c.aiming)
                {
                    DrawSight(canvas, f, c, danger);
                }
                else
                {
                    DrawMark(canvas, f, c.battle);
                    DrawTarget(canvas, f, c, danger);
                }

                DrawDanger(canvas, f, c);
            }

            DrawScore(canvas, f, c.battle);
            if (!danger)
            {
                DrawNotice(canvas, f, c);
            }

            canvas.Width = 1.4;
        }

        private uint Glass(uint color, double strength = 1) => VectorCanvas.WithAlpha(color, _alpha * strength);

        private uint Solid(uint color, double strength = 1) => VectorCanvas.WithAlpha(color, _solid * strength);

        // A small wedge over every target in reach but the one that has a sign of its own.
        private void DrawOthers(VectorCanvas canvas, in HudFrame f, Battle battle, int but)
        {
            canvas.Color = Glass(HudPalette.Caution);
            for (int i = 0; i < battle.Foes.Count; i++)
            {
                if (i == but || !battle.Foes.Stands(i) || Vec3d.Distance(battle.Foes.Top(i), f.position) > 1.3 * battle.Config.aim.reach
                    || !f.view.ProjectPoint(battle.Foes.Top(i), out double x, out double y) || y < PlaceMark.Lowest(f))
                {
                    continue;
                }

                Wedge(canvas, f, x, y + 7);
            }
        }

        /// <summary>The sign for a target, with its tip at the place. Under a button it would be nothing but a stain.</summary>
        private static void Wedge(VectorCanvas canvas, in HudFrame f, double x, double y)
        {
            if (x > 5 && x < f.layout.width - 5 && y < f.layout.height - 7 && f.free.Clear(x, y + 3.5, 5, 4))
            {
                canvas.FillTriangle(x - 4.5, y + 7, x, y, x + 4.5, y + 7);
            }
        }

        private void DrawTarget(VectorCanvas canvas, in HudFrame f, in CombatFrame c, bool danger)
        {
            AimCircle aim = c.battle.Aim;
            FoeList foes = c.battle.Foes;
            if (aim.Target < 0)
            {
                if (c.seek && !danger && aim.Nearest >= 0)
                {
                    PlaceMark.Draw(canvas, Words, f, foes.Middle(aim.Nearest), null, true, Glass(HudPalette.Caution));
                }

                return;
            }

            Vec3d middle = foes.Middle(aim.Target);
            bool ready = aim.Full || aim.CannonReaches;
            uint color = Solid(ready ? HudPalette.Good : HudPalette.Caution);
            // Behind the buttons there is no room for its symbols: there an arrow says which way to turn.
            double half = SimMath.Clamp(0.6 * foes.Size(aim.Target) * f.view.Focal / Math.Max(1, aim.Distance), 11, 44), ring = half * 1.42 + 3;
            bool seen = f.view.ProjectPoint(middle, out double x, out double y) && PlaceMark.Fits(f, x, y, ring);
            if (!aim.Inside)
            {
                DrawCircle(canvas, f, c.battle.Config.aim.circleDeg);
            }

            if (!seen)
            {
                if (f.view.ProjectPoint(foes.Top(aim.Target), out double wx, out double wy) && wy > PlaceMark.Lowest(f))
                {
                    canvas.Color = color;
                    Wedge(canvas, f, wx, wy + 7);
                }

                if (!danger && c.battle.Mark.On != aim.Target)
                {
                    PlaceMark.Draw(canvas, Words, f, middle, null, true, color);
                }

                return;
            }

            canvas.Color = color;
            canvas.Width = 1.8;
            Corners(canvas, x, y, half, 0.5 * half);
            if (aim.Ring > 0)
            {
                canvas.Width = 2.6;
                canvas.Arc(x, y, ring, Math.PI * (0.5 - 2 * aim.Ring), Math.PI * 0.5);
            }

            int marked = c.battle.Mark.On;
            if (c.battle.Danger.incoming || marked >= 0 && Vec3d.Distance(foes.Middle(marked), middle) < SameSite)
            {
                // No words: a missile is on its way and matters more, or the mark of the bomb lies next to it and says all there is to say.
                return;
            }

            // Name and distance stand above it, except where the flight path marker is or the news under the readings.
            double word = ready ? 13 : 9;
            bool below = f.view.ProjectDirection(f.velocity, out double mx, out double my) && my > y && my < y + ring + 44 && Math.Abs(mx - x) < 60
                || y + ring + 20 + word > f.free.readings - 48;
            double nameY = below ? y - ring - 6 - word : y + ring + 20, distanceY = below ? nameY - 15 : y + ring + 6;
            canvas.Width = ready ? 1.8 : 1.3;
            string name = foes.InTheAir(aim.Target) ? Words.FighterTarget : Words.Target(foes.Ground[aim.Target].kind);
            PlaceMark.Label(canvas, f, ready ? Words.Fire : name, x, nameY, word);
            canvas.Width = 1.3;
            PlaceMark.Label(canvas, Words, f, aim.Distance, x, distanceY);
            double share = foes.Share(aim.Target);
            if (share < 0.995)
            {
                // Only once it has been hit: a full bar says nothing.
                Quantity.Bar(canvas, x - BarWidth / 2, below ? distanceY - 9 : nameY + word + 5, BarWidth, BarHeight, share, HudPalette.Caution, _solid);
            }
        }

        // Like the viewfinder of a camera: bring the target in here. It goes away as soon as the target is inside.
        private void DrawCircle(VectorCanvas canvas, in HudFrame f, double degrees)
        {
            if (!f.view.ProjectDirection(f.velocity, out double x, out double y))
            {
                return;
            }

            double r = Math.Tan(degrees * SimMath.Deg2Rad) * f.view.Focal;
            canvas.Width = 1.5;
            canvas.Color = Glass(HudPalette.Overlay, 0.6);
            // On a small phone the lower half would run into the buttons.
            double corner = 0.71 * r, half = 0.24 * r;
            int arcs = f.free.Clear(x - corner, y - corner, half, half) && f.free.Clear(x + corner, y - corner, half, half) ? 4 : 2;
            for (int i = 0; i < arcs; i++)
            {
                double middle = Math.PI * (0.25 + 0.5 * i);
                canvas.Arc(x, y, r, middle - 0.42, middle + 0.42);
            }
        }

        // Where the next bomb would land if the button were only tapped.
        private void DrawMark(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            BombMark mark = battle.Mark;
            bool on = mark.On >= 0;
            // Whoever has a target in the circle is busy with that one, and a bomb on its way has a sign of its own.
            if (!mark.Shown || !(on || !battle.Aim.Inside && !battle.BombFalls && battle.Targets.AnyWithin(mark.Place, MarkNear))
                || !f.view.ProjectPoint(mark.Place, out double x, out double y) || y < PlaceMark.Lowest(f))
            {
                return;
            }

            double r = on ? 14 + 1.6 * Math.Sin(f.time * 11) : 9;
            canvas.Color = on ? Solid(HudPalette.Good) : Glass(HudPalette.Overlay);
            canvas.Width = on ? 2.4 : 1.6;
            canvas.Circle(x, y, r);
            canvas.FillCircle(x, y, 2);
            if (on)
            {
                canvas.Width = 1.8;
                canvas.Text(Words.Drop, x, y - r - 18, 12, TextAlign.Centre);
            }
        }

        // Where the bombs on their way will land, and how soon: a ring that closes.
        private void DrawFalling(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            canvas.Color = Solid(HudPalette.Accent);
            for (int i = 0; i < battle.Drops.Length; i++)
            {
                ref readonly Drop d = ref battle.Drops[i];
                if (!d.Live || !f.view.ProjectPoint(d.to, out double x, out double y) || y < PlaceMark.Lowest(f))
                {
                    continue;
                }

                canvas.Width = 1.8;
                canvas.Circle(x, y, 5);
                canvas.Width = 1.4;
                canvas.Circle(x, y, 5 + Closing * Math.Max(0, 1 - d.clock / d.seconds));
            }
        }

        // Down on the mark. The circle lies on the ground and is as large as what the bomb hits; green says that something is in it.
        private void DrawSight(VectorCanvas canvas, in HudFrame f, in CombatFrame c, bool danger)
        {
            BombMark mark = c.battle.Mark;
            TargetSet targets = c.battle.Targets;
            bool on = mark.On >= 0;
            canvas.Color = Solid(on ? HudPalette.Good : HudPalette.Overlay);
            double radius = c.battle.Config.bomb.circle * (on ? 1 + 0.04 * Math.Sin(f.time * 11) : 1);
            bool whole = OnTheGround(canvas, f, c.ground, mark.Place, radius, out double x, out double wide, out double top, out double bottom);
            if (whole && on && !danger)
            {
                // Over the circle, or under it when there is no room below the readings.
                const double Big = 17, Small = 9, Gap = 9;
                double name = top + Gap + Big + Gap;
                bool above = name + Small < f.free.readings - 44;
                name = above ? name : bottom - Gap - Small;
                canvas.Width = 2;
                canvas.Text(Words.LetGo, x, above ? top + Gap : name - Gap - Big, Big, TextAlign.Centre);
                canvas.Width = 1.3;
                canvas.Text(Words.Target(targets[mark.On].kind), x, name, Small, TextAlign.Centre);
            }

            int next = on || danger ? -1 : Next(targets, f, mark.Place);
            if (next >= 0)
            {
                Vec3d there = targets[next].Middle;
                if (f.view.ProjectPoint(there, out double tx, out double ty) && PlaceMark.Fits(f, tx, ty, 7))
                {
                    PlaceMark.Draw(canvas, Words, f, there, Words.Target(targets[next].kind), true, Solid(HudPalette.Caution));
                }
                else if (whole)
                {
                    // Out of the picture: the arrow in the circle says which way to push it.
                    Vec3d up = f.view.Pose.attitude.Rotate(new Vec3d(1, 0, 0)), to = there - mark.Place;
                    double angle = Math.Atan2(to.x * up.x + to.y * up.y, to.y * up.x - to.x * up.y), ux = Math.Cos(angle), uy = Math.Sin(angle);
                    canvas.Color = Solid(HudPalette.Caution);
                    PlaceMark.Arrow(canvas, x + 0.9 * wide * ux, 0.5 * (top + bottom) + 0.45 * (top - bottom) * uy, ux, uy);
                }
            }

            if (c.explain)
            {
                DrawHint(canvas, f, c.tilt ? Words.TiltMark : Words.MoveMark, Words.ToDrop, on || danger);
            }
        }

        // Two lines between the thumbs. Where the controls push them up to the big words, those come first.
        private void DrawHint(VectorCanvas canvas, in HudFrame f, string first, string second, bool bigWords)
        {
            double middle = 0.5 * (f.free.messageLeft + f.free.messageRight), room = f.free.messageRight - f.free.messageLeft - 12, low = f.free.messageBottom + 4;
            double size = Math.Min(10, 10 * room / Math.Max(StrokeFont.Measure(first, 10), StrokeFont.Measure(second, 10)));
            if (bigWords && low + 3 * size > f.layout.CentreY)
            {
                return;
            }

            canvas.Width = 1.4;
            canvas.Color = Solid(HudPalette.Overlay);
            canvas.Text(first, middle, low + 1.9 * size, size, TextAlign.Centre);
            canvas.Text(second, middle, low, size, TextAlign.Centre);
        }

        /// <summary>The target that the player probably wants next: the one nearest to the mark among those that are not behind the aircraft, or -1.</summary>
        private static int Next(TargetSet targets, in HudFrame f, in Vec3d mark)
        {
            int best = -1;
            double least = NextWithin;
            for (int i = 0; i < targets.Count; i++)
            {
                double away = Vec3d.Distance(targets[i].position, mark);
                if (!targets[i].destroyed && away < least && Vec3d.Dot(targets[i].position - f.position, f.velocity) > 0)
                {
                    least = away;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>A circle that follows the ground, and a dot in its middle. False when a part of it is behind the view.</summary>
        /// <param name="wide">From the dot to the farther side of it, points.</param>
        private static bool OnTheGround(VectorCanvas canvas, in HudFrame f, IGroundModel ground, in Vec3d middle, double radius,
            out double x, out double wide, out double top, out double bottom)
        {
            const int Points = 32;
            Span<double> rim = stackalloc double[2 * Points];
            wide = 0;
            bottom = double.MaxValue;
            top = double.MinValue;
            if (!f.view.ProjectPoint(middle, out x, out double y))
            {
                return false;
            }

            for (int i = 0; i < Points; i++)
            {
                double a = i * 2 * Math.PI / Points, north = middle.x + radius * Math.Cos(a), east = middle.y + radius * Math.Sin(a);
                if (!f.view.ProjectPoint(new Vec3d(north, east, -ground.Elevation(north, east)), out rim[2 * i], out rim[2 * i + 1]))
                {
                    return false;
                }

                wide = Math.Max(wide, Math.Abs(rim[2 * i] - x));
                top = Math.Max(top, rim[2 * i + 1]);
                bottom = Math.Min(bottom, rim[2 * i + 1]);
            }

            uint color = canvas.Color;
            canvas.Color = VectorCanvas.WithAlpha(color, 0.13);
            for (int i = 0; i < Points; i++)
            {
                int k = (i + 1) % Points;
                canvas.FillTriangle(x, y, rim[2 * i], rim[2 * i + 1], rim[2 * k], rim[2 * k + 1]);
            }

            canvas.Color = color;
            canvas.Width = 2.4;
            canvas.Path(rim, true);
            canvas.FillCircle(x, y, 2);
            return true;
        }

        // Where it comes from, and in the middle one word: they aim at you, one is behind you, a missile is coming, turn now.
        private void DrawDanger(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            Danger d = c.battle.Danger;
            if (!d.Any)
            {
                return;
            }

            double x = f.layout.CentreX, y = f.layout.CentreY + f.layout.height * 0.235;
            uint color = Solid(d.incoming || d.hunted ? HudPalette.Danger : HudPalette.Caution);
            if (d.hunted && !d.incoming)
            {
                // What to do about it stands right below, and the bar says how much of it is done.
                PlaceMark.Draw(canvas, Words, f, d.hunter, null, false, color);
                canvas.Color = color;
                canvas.Width = 2;
                canvas.Text(Words.Behind, x, y, 17, TextAlign.Centre);
                Quantity.Bar(canvas, x - AlertBar / 2, y - 10, AlertBar, 4, d.shaken, HudPalette.Good, _solid);
                canvas.Color = Solid(HudPalette.Overlay);
                canvas.Width = 1.5;
                canvas.Text(c.aiming ? Words.LetGoTurn : Words.ShakeOff, x, y - 27, 11, TextAlign.Centre);
                return;
            }

            int picked = c.battle.Aim.Target;
            if (picked < 0 || Vec3d.Distance(d.position, c.battle.Foes.Middle(picked)) > SamePlace)
            {
                PlaceMark.Draw(canvas, Words, f, d.position, null, false, color);
            }

            canvas.Color = color;
            canvas.Width = 2.2;
            if (d.dodge)
            {
                if (f.time * 5 % 1 < 0.75)
                {
                    // With the thumb on the mark of the bomb the joystick turns nothing.
                    canvas.Text(c.aiming ? Words.LetGoTurn : Words.Turn, x, y, c.aiming ? 17 : 22, TextAlign.Centre);
                }

                Quantity.Bar(canvas, x - AlertBar / 2, y - 10, AlertBar, 4, d.dodged, HudPalette.Good, _solid);
            }
            else if (d.incoming)
            {
                canvas.Text(Words.Incoming, x, y, 18, TextAlign.Centre);
            }
            else
            {
                canvas.Width = 1.8;
                canvas.Text(Words.Warned, x, y, 13, TextAlign.Centre);
                Quantity.Bar(canvas, x - AlertBar / 2, y - 10, AlertBar, 4, d.warning, HudPalette.Caution, _solid);
            }
        }

        // In the corner: the sign that floats over the targets and how many are left of them, or of the fighters while there are any.
        // Points once there are any.
        private void DrawScore(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            double x = f.free.cornerX, y = f.free.cornerY;
            int side = f.free.side;
            TextAlign align = side > 0 ? TextAlign.Left : TextAlign.Right;
            canvas.Color = Glass(HudPalette.Caution);
            Wedge(canvas, f, x + side * 6, y + 2);
            canvas.Width = 1.5;
            canvas.Color = Glass(HudPalette.Overlay);
            int fighters = battle.Fighters.Flying;
            int left = fighters > 0 ? fighters : battle.Targets.Standing;
            string whom = fighters > 0 ? left == 1 ? Words.FighterTarget : Words.Fighters : left == 1 ? Words.LastTarget : Words.Targets;
            Quantity.Whole(canvas, left, whom, x + side * 17, y, 12, 7, align);
            if (battle.Score > 0)
            {
                canvas.Width = 1.2;
                canvas.Color = Glass(HudPalette.Muted);
                Quantity.Whole(canvas, battle.Score, Words.Points, x, y - 17, 8.5, 7, align);
            }
        }

        // What has just happened, under the readings, where it hides neither the aircraft nor the target.
        private void DrawNotice(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            if (c.notice == CombatNotice.None || c.noticeStrength <= 0 || f.TellsZone)
            {
                return;
            }

            double x = f.layout.CentreX, y = f.free.readings - 44;
            canvas.Width = 1.8;
            canvas.Color = Solid(Color(c.notice), c.noticeStrength);
            string text = Text(c.notice);
            if (c.points > 0)
            {
                Quantity.Labelled(canvas, text, c.points, x, y, 13);
            }
            else
            {
                canvas.Text(text, x, y, 13, TextAlign.Centre);
            }
        }

        private static uint Color(CombatNotice notice)
        {
            switch (notice)
            {
                case CombatNotice.Hit: return HudPalette.Danger;
                case CombatNotice.NotReady:
                case CombatNotice.NoTarget:
                case CombatNotice.FighterComing:
                case CombatNotice.FightersComing:
                case CombatNotice.TheirFlares:
                case CombatNotice.TooLow:
                case CombatNotice.Cancelled:
                case CombatNotice.Empty: return HudPalette.Caution;
                default: return HudPalette.Good;
            }
        }

        private string Text(CombatNotice notice)
        {
            switch (notice)
            {
                case CombatNotice.Destroyed: return Words.Destroyed;
                case CombatNotice.AllDestroyed: return Words.AllDestroyed;
                case CombatNotice.Dodged: return Words.Dodged;
                case CombatNotice.Fooled: return Words.Fooled;
                case CombatNotice.NotReady: return Words.NotReady;
                case CombatNotice.NoTarget: return Words.NoTarget;
                case CombatNotice.Empty: return Words.Empty;
                case CombatNotice.TooLow: return Words.TooLow;
                case CombatNotice.Cancelled: return Words.Cancelled;
                case CombatNotice.Hit: return Words.Hit;
                case CombatNotice.FighterComing: return Words.FighterComing;
                case CombatNotice.FightersComing: return Words.FightersComing;
                case CombatNotice.FighterDown: return Words.FighterDown;
                case CombatNotice.TheirFlares: return Words.TheirFlares;
                case CombatNotice.SkyClear: return Words.SkyClear;
                case CombatNotice.ShakenOff: return Words.ShakenOff;
                default: return Words.Loaded;
            }
        }

        private static void Corners(VectorCanvas canvas, double x, double y, double half, double arm)
        {
            Span<double> corner = stackalloc double[6];
            for (int i = 0; i < 4; i++)
            {
                double sx = (i & 1) == 0 ? -1 : 1, sy = i < 2 ? -1 : 1, cx = x + sx * half, cy = y + sy * half;
                corner[0] = cx - sx * arm;
                corner[1] = corner[3] = cy;
                corner[2] = corner[4] = cx;
                corner[5] = cy - sy * arm;
                canvas.Path(corner);
            }
        }
    }
}
