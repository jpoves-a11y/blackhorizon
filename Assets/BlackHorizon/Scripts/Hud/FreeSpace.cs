using System;
using System.Collections.Generic;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// What the buttons leave free. The readings stand in the middle of the top edge, the state of the aircraft and of the fight in
    /// the corner that has no button, messages stand between the controls for the two thumbs, and marks on the world keep out from under
    /// them.
    /// </summary>
    public struct FreeSpace
    {
        /// <summary>Half the width of the readings at full size, points.</summary>
        public const double Reach = 186;
        /// <summary>Smaller than this they would be hard to read, so they go below the buttons instead.</summary>
        private const double Smallest = 0.85;
        private const double Row = 58;
        private const double Inset = 12;
        /// <summary>What has just happened stands so far below the readings, and lower by this much while there is something to do in a flight of the story.</summary>
        private const double News = 44;
        private const double Wish = 50;
        private const double CornerWidth = 118;
        /// <summary>A message stands this share of the screen above the lower edge, and needs so many points of height and width.</summary>
        private const double MessageShare = 0.13;
        private const double MessageHeight = 105;
        private const double MessageWidth = 190;

        /// <summary>Baseline of the readings.</summary>
        public double readings;
        /// <summary>1 where there is room enough for them.</summary>
        public double size;
        /// <summary>Baseline of the news: what has just happened.</summary>
        public double news;
        /// <summary>The corner begins here and runs to the right (1) or to the left (-1).</summary>
        public double cornerX;
        public double cornerY;
        public int side;
        /// <summary>The controls for the thumbs end at this height.</summary>
        public double thumbs;
        /// <summary>Between these two, and from here upwards, there is room for a message.</summary>
        public double messageLeft;
        public double messageRight;
        public double messageBottom;
        private double _middle;
        private IReadOnlyList<ControlWidget> _widgets;

        public static FreeSpace Find(in ScreenLayout layout, IReadOnlyList<ControlWidget> widgets)
        {
            double all = Math.Min(layout.CentreX - layout.Left, layout.Right - layout.CentreX) - Inset, free = all, lowest = layout.Top, thumbs = layout.Bottom;
            bool left = true, right = true;
            // Indexed on purpose: enumerating an interface allocates.
            for (int i = 0; i < widgets.Count; i++)
            {
                ControlWidget w = widgets[i];
                double halfWidth = 0.5 * w.Width, halfHeight = 0.5 * w.Height;
                if (!w.Visible)
                {
                    continue;
                }

                if (w.Y + halfHeight < layout.Top - Row)
                {
                    // The lever stands at the very edge, where nothing else would go anyway.
                    thumbs = w.Id == WidgetId.Throttle ? thumbs : Math.Max(thumbs, w.Y + halfHeight);
                    continue;
                }

                free = Math.Min(free, Math.Abs(w.X - layout.CentreX) - halfWidth - Inset);
                lowest = Math.Min(lowest, w.Y - halfHeight);
                left &= w.X - halfWidth > layout.Left + CornerWidth;
                right &= w.X + halfWidth < layout.Right - CornerWidth;
            }

            bool beside = free >= Smallest * Reach;
            var space = new FreeSpace
            {
                readings = beside ? layout.Top - 27 : Math.Min(layout.Top - 27, lowest - 24),
                size = SimMath.Clamp((beside ? free : all) / Reach, 0.5, 1),
                side = left || !right ? 1 : -1,
                cornerY = (left || right ? layout.Top : lowest) - 26,
                thumbs = thumbs,
                _middle = layout.CentreX,
                _widgets = widgets,
            };
            space.news = space.readings - News;
            space.cornerX = space.side > 0 ? layout.Left + Inset : layout.Right - Inset;
            space.FindMessage(layout);
            return space;
        }

        /// <summary>Right below the readings: here begins what one has to do in a flight of the story.</summary>
        public double Wishes => readings - 25 * size;

        /// <summary>Makes room for it.</summary>
        public void Wishing() => news = readings - News - Wish;

        // Low between the thumbs, or above them when it is too narrow there.
        private void FindMessage(in ScreenLayout layout)
        {
            messageBottom = layout.Bottom + MessageShare * layout.height;
            FindGap(layout);
            if (messageRight - messageLeft < MessageWidth)
            {
                messageBottom = thumbs + Inset;
                FindGap(layout);
            }
        }

        // The widest gap between two controls, or between one of them and the edge.
        private void FindGap(in ScreenLayout layout)
        {
            messageLeft = messageRight = 0;
            for (int i = -1; i < _widgets.Count; i++)
            {
                if (i >= 0 && !BesideMessage(_widgets[i]))
                {
                    continue;
                }

                double from = i < 0 ? layout.Left : _widgets[i].X + 0.5 * _widgets[i].Width, to = layout.Right;
                for (int k = 0; k < _widgets.Count; k++)
                {
                    ControlWidget w = _widgets[k];
                    if (k != i && BesideMessage(w) && w.X + 0.5 * w.Width > from)
                    {
                        to = Math.Min(to, w.X - 0.5 * w.Width);
                    }
                }

                if (to - from > messageRight - messageLeft)
                {
                    messageLeft = from;
                    messageRight = to;
                }
            }
        }

        private bool BesideMessage(ControlWidget w)
            => w.Visible && w.Y + 0.5 * w.Height > messageBottom && w.Y - 0.5 * w.Height < messageBottom + MessageHeight;

        /// <summary>Whether a box around this place touches no control.</summary>
        public bool Clear(double x, double y, double halfWidth, double halfHeight) => InTheWay(x, y, halfWidth, halfHeight) == null;

        /// <summary>Where a box goes that should stand at x: there, or as far towards the middle as the controls want.</summary>
        public double Aside(double x, double y, double halfWidth, double halfHeight)
        {
            // Beside one button there may be the next.
            for (int i = 0; i < 4; i++)
            {
                ControlWidget w = InTheWay(x, y, halfWidth, halfHeight);
                if (w == null)
                {
                    break;
                }

                x = w.X + (w.X > _middle ? -1 : 1) * (0.5 * w.Width + halfWidth + 0.5);
            }

            return x;
        }

        private ControlWidget InTheWay(double x, double y, double halfWidth, double halfHeight)
        {
            for (int i = 0; _widgets != null && i < _widgets.Count; i++)
            {
                ControlWidget w = _widgets[i];
                if (w.Visible && Math.Abs(x - w.X) < 0.5 * w.Width + halfWidth && Math.Abs(y - w.Y) < 0.5 * w.Height + halfHeight)
                {
                    return w;
                }
            }

            return null;
        }
    }
}
