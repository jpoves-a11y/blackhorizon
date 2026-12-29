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
    }

    /// <summary>What the display of the fight needs besides the fight itself.</summary>
    public struct CombatFrame
    {
        public Battle battle;
        /// <summary>In the air: circle, marks and warnings make sense.</summary>
        public bool flying;
        /// <summary>Show where a bomb would land.</summary>
        public bool mark;
        /// <summary>Point to the nearest target when there is none ahead.</summary>
        public bool seek;
        public CombatNotice notice;
        /// <summary>0..1, fades out at the end.</summary>
        public double noticeStrength;
        public int points;
    }

    /// <summary>
    /// The symbols of the arcade fight: circle, target with its ring and health, mark of the bomb, warnings and score. All of them lie
    /// on top of what they are about, in every view.
    /// </summary>
    public sealed class CombatDisplay
    {
        private const double MetresPerMile = 1852;
        private const double BarWidth = 36;
        private const double BarHeight = 3.4;

        private double _alpha;

        public HudWords Words { get; set; } = HudWords.None;

        public void Draw(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            if (c.battle == null || f.opacity <= 0.01)
            {
                return;
            }

            _alpha = f.opacity;
            canvas.ClearClip();
            if (c.flying)
            {
                DrawOthers(canvas, f, c.battle);
                DrawMark(canvas, f, c);
                DrawTarget(canvas, f, c);
                DrawDanger(canvas, f, c.battle.Danger);
            }

            DrawScore(canvas, f, c.battle);
            DrawNotice(canvas, f, c);
            canvas.Width = 1.4;
        }

        private uint Ink(uint color, double strength = 1) => VectorCanvas.WithAlpha(color, _alpha * strength);

        // A small wedge over every target in reach that is not the picked one.
        private void DrawOthers(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            canvas.Color = Ink(HudPalette.Caution, 0.75);
            for (int i = 0; i < battle.Targets.Count; i++)
            {
                ref readonly GroundTarget t = ref battle.Targets[i];
                if (i == battle.Aim.Target || t.destroyed || Vec3d.Distance(t.position, f.position) > 1.3 * battle.Config.aim.reach
                    || !f.view.ProjectPoint(t.Top, out double x, out double y))
                {
                    continue;
                }

                canvas.FillTriangle(x - 4.5, y + 14, x, y + 7, x + 4.5, y + 14);
            }
        }

        private void DrawTarget(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            AimCircle aim = c.battle.Aim;
            if (aim.Target < 0)
            {
                if (c.seek && aim.Nearest >= 0)
                {
                    ref readonly GroundTarget nearest = ref c.battle.Targets[aim.Nearest];
                    PlaceMark.Draw(canvas, f, nearest.Middle, Words.Target(nearest.kind), Miles(nearest.position, f), Ink(HudPalette.Caution, 0.85));
                }

                return;
            }

            DrawCircle(canvas, f, c.battle);
            ref readonly GroundTarget t = ref c.battle.Targets[aim.Target];
            string name = Words.Target(t.kind);
            uint color = aim.Full ? HudPalette.Danger : HudPalette.Caution;
            bool seen = f.view.ProjectPoint(t.Middle, out double x, out double y)
                && x > f.layout.Left && x < f.layout.Right && y > f.layout.Bottom && y < f.layout.Top;
            if (!seen)
            {
                PlaceMark.Draw(canvas, f, t.Middle, name, Miles(t.position, f), Ink(color));
                return;
            }

            double size = Math.Max(c.battle.Targets.Config(aim.Target).length, t.height);
            double half = SimMath.Clamp(0.6 * size * f.view.Focal / Math.Max(1, aim.Distance), 10, 44), ring = half * 1.42 + 4;
            canvas.Color = Ink(color);
            canvas.Width = 1.7;
            Corners(canvas, x, y, half);
            if (aim.Ring > 0)
            {
                canvas.Width = aim.Full ? 2.6 : 2.2;
                canvas.Arc(x, y, ring, Math.PI * (0.5 - 2 * aim.Ring), Math.PI * 0.5);
            }

            canvas.Width = 1.4;
            if (aim.Full)
            {
                canvas.Text(Words.Locked, x, y + ring + 6, 12, TextAlign.Centre);
            }
            else
            {
                canvas.Text(name, x, y + ring + 6, 9, TextAlign.Centre);
            }

            double under = y - ring - 7;
            Bar(canvas, x, under - BarHeight, t.Share, t.Share > 0.5 ? HudPalette.Caution : HudPalette.Danger);
            canvas.Color = Ink(color);
            canvas.Decimal(Miles(t.position, f), x, under - BarHeight - 14, 9, TextAlign.Centre);
        }

        // Where the cannon and the missiles look. Four ticks appear while the cannon would hit.
        private void DrawCircle(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            if (!f.view.ProjectDirection(f.velocity, out double x, out double y))
            {
                return;
            }

            AimCircle aim = battle.Aim;
            double r = Math.Tan(battle.Config.aim.circleDeg * SimMath.Deg2Rad) * f.view.Focal;
            canvas.Width = 1.3;
            canvas.Color = Ink(aim.Inside ? HudPalette.Caution : HudPalette.Overlay, aim.Inside ? 0.7 : 0.35);
            canvas.Circle(x, y, r);
            if (!aim.CannonReaches)
            {
                return;
            }

            canvas.Width = 2.4;
            canvas.Color = Ink(HudPalette.Danger);
            for (int i = 0; i < 4; i++)
            {
                double dx = i == 0 ? 1 : i == 1 ? -1 : 0, dy = i == 2 ? 1 : i == 3 ? -1 : 0;
                canvas.Line(x + dx * (r - 10), y + dy * (r - 10), x + dx * (r + 3), y + dy * (r + 3));
            }
        }

        private void DrawMark(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            AimCircle aim = c.battle.Aim;
            if (!c.mark || !aim.HasMark || !f.view.ProjectPoint(aim.Mark, out double x, out double y))
            {
                return;
            }

            bool on = aim.MarkOn >= 0;
            double r = on ? 14 + 1.6 * Math.Sin(f.time * 11) : 9;
            uint color = on ? Ink(HudPalette.Danger) : Ink(HudPalette.Overlay, 0.7);
            if (f.view.ProjectDirection(f.velocity, out double px, out double py))
            {
                // From the flight path marker down to it, so that one sees which way it moves.
                double dx = x - px, dy = y - py, length = Math.Sqrt(dx * dx + dy * dy);
                if (length > 24 + r)
                {
                    canvas.Color = VectorCanvas.WithAlpha(color, 0.5);
                    canvas.Width = 1.1;
                    canvas.Dashed(px + dx * 16 / length, py + dy * 16 / length, x - dx * r / length, y - dy * r / length, 6, 6);
                }
            }

            canvas.Color = color;
            canvas.Width = on ? 2.2 : 1.4;
            canvas.Circle(x, y, r);
            canvas.FillCircle(x, y, 1.8);
            if (on)
            {
                canvas.Text(Words.Drop, x, y - r - 17, 11, TextAlign.Centre);
            }
        }

        // First a warning with a bar that fills, then the missile with its seconds, then the moment to turn.
        private void DrawDanger(VectorCanvas canvas, in HudFrame f, in Danger d)
        {
            if (!d.incoming && d.warning <= 0)
            {
                return;
            }

            double x = f.layout.CentreX, y = f.layout.CentreY + f.layout.height * 0.235;
            uint color = Ink(d.incoming ? HudPalette.Danger : HudPalette.Caution);
            PlaceMark.Draw(canvas, f, d.position, d.incoming ? Words.Incoming : Words.LauncherTarget,
                d.incoming ? d.secondsLeft : Miles(d.position, f), color);
            canvas.Color = color;
            canvas.Width = 2;
            if (d.dodge)
            {
                if (f.time * 5 % 1 < 0.7)
                {
                    canvas.Text(Words.Turn, x, y, 22, TextAlign.Centre);
                }

                Bar(canvas, x, y - 9, d.dodged, HudPalette.Good, 96);
            }
            else if (d.incoming)
            {
                canvas.Text(Words.Incoming, x, y, 17, TextAlign.Centre);
            }
            else
            {
                canvas.Text(Words.Warned, x, y, 14, TextAlign.Centre);
                Bar(canvas, x, y - 9, d.warning, HudPalette.Caution, 96);
            }
        }

        private void DrawScore(VectorCanvas canvas, in HudFrame f, Battle battle)
        {
            const double Size = 9;
            double x = f.layout.CentreX, y = f.layout.Top - 14;
            canvas.Width = 1.2;
            canvas.Color = Ink(HudPalette.Muted);
            canvas.Text(Words.Targets, x - 28, y, Size, TextAlign.Right);
            canvas.Text(Words.Points, x + 12, y, Size);
            canvas.Color = Ink(HudPalette.Overlay);
            canvas.Number(battle.Targets.Standing, x - 8, y, Size, TextAlign.Right);
            canvas.Number(battle.Score, x + 18 + StrokeFont.Measure(Words.Points, Size), y, Size);
        }

        private void DrawNotice(VectorCanvas canvas, in HudFrame f, in CombatFrame c)
        {
            if (c.notice == CombatNotice.None || c.noticeStrength <= 0)
            {
                return;
            }

            double x = f.layout.CentreX, y = f.layout.CentreY - f.layout.height * 0.265;
            canvas.Width = 1.9;
            canvas.Color = Ink(Color(c.notice), c.noticeStrength);
            canvas.Text(Text(c.notice), x, y, 14, TextAlign.Centre);
            if (c.points > 0)
            {
                canvas.Color = Ink(HudPalette.Overlay, c.noticeStrength);
                canvas.Number(c.points, x, y - 18, 12, TextAlign.Centre);
            }
        }

        private static uint Color(CombatNotice notice)
        {
            switch (notice)
            {
                case CombatNotice.Hit: return HudPalette.Danger;
                case CombatNotice.NotReady:
                case CombatNotice.NoTarget:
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
                case CombatNotice.Hit: return Words.Hit;
                default: return Words.Loaded;
            }
        }

        private void Bar(VectorCanvas canvas, double x, double y, double share, uint color, double width = BarWidth)
        {
            canvas.Color = Ink(HudPalette.Panel, 1.6);
            canvas.FillRect(x - width / 2 - 1, y - 1, width + 2, BarHeight + 2);
            canvas.Color = Ink(color, 0.3);
            canvas.FillRect(x - width / 2, y, width, BarHeight);
            canvas.Color = Ink(color);
            canvas.FillRect(x - width / 2, y, width * SimMath.Clamp01(share), BarHeight);
        }

        private static void Corners(VectorCanvas canvas, double x, double y, double half)
        {
            double arm = half * 0.5;
            for (int i = 0; i < 4; i++)
            {
                double sx = (i & 1) == 0 ? -1 : 1, sy = i < 2 ? -1 : 1, cx = x + sx * half, cy = y + sy * half;
                canvas.Line(cx, cy, cx - sx * arm, cy);
                canvas.Line(cx, cy, cx, cy - sy * arm);
            }
        }

        private static double Miles(in Vec3d place, in HudFrame f) => Vec3d.Distance(place, f.position) / MetresPerMile;
    }
}
