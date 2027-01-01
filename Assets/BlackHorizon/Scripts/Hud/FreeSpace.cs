using System;
using System.Collections.Generic;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>
    /// What the buttons leave free. The readings stand in the middle of the top edge, the map in the corner that has no button, with the state of
    /// the fight below it and that of the aircraft beside it, messages stand between the controls for the two thumbs, and marks on the world keep
    /// out from under all of them.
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
        /// <summary>The radius of the map: a share of the shorter side of the screen, but on no screen less or more than this, points.</summary>
        private const double MapShare = 0.125;
        private const double SmallestMap = 44;
        private const double LargestMap = 72;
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
        /// <summary>The middle of the round map, and how large it is.</summary>
        public double mapX;
        public double mapY;
        public double mapRadius;
        /// <summary>Below the map the state of the fight begins here and runs to the right (1) or to the left (-1).</summary>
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
            double map = SimMath.Clamp(MapShare * Math.Min(layout.width, layout.height), SmallestMap, LargestMap), corner = 2 * (Inset + map);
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
                left &= w.X - halfWidth > layout.Left + corner;
                right &= w.X + halfWidth < layout.Right - corner;
            }

            int side = left || !right ? 1 : -1;
            double mapX = side > 0 ? layout.Left + Inset + map : layout.Right - Inset - map, mapY = (left || right ? layout.Top : lowest) - Inset - map;
            free = Math.Min(free, Math.Abs(mapX - layout.CentreX) - map - Inset);
            lowest = Math.Min(lowest, mapY - map);
            bool beside = free >= Smallest * Reach;
            var space = new FreeSpace
            {
                readings = beside ? layout.Top - 27 : Math.Min(layout.Top - 27, lowest - 24),
                size = SimMath.Clamp((beside ? free : all) / Reach, 0.5, 1),
                side = side,
                mapX = mapX,
                mapY = mapY,
                mapRadius = map,
                cornerX = side > 0 ? layout.Left + Inset : layout.Right - Inset,
                thumbs = thumbs,
                _middle = layout.CentreX,
                _widgets = widgets,
            };
            space.news = space.readings - News;
            // Where the readings had to go below the buttons, they run through here as well.
            space.cornerY = Math.Min(mapY - map - 20, beside ? double.MaxValue : space.readings - 48);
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

        // The widest gap between two things, or between one of them and the edge.
        private void FindGap(in ScreenLayout layout)
        {
            messageLeft = messageRight = 0;
            for (int i = -1; i <= _widgets.Count; i++)
            {
                double from = layout.Left, to = layout.Right;
                if (i >= 0 && !BesideMessage(i, out _, out from))
                {
                    continue;
                }

                for (int k = 0; k <= _widgets.Count; k++)
                {
                    if (k != i && BesideMessage(k, out double left, out double right) && right > from)
                    {
                        to = Math.Min(to, left);
                    }
                }

                if (to - from > messageRight - messageLeft)
                {
                    messageLeft = from;
                    messageRight = to;
                }
            }
        }

        // Where a control, or behind the last of them the map, stands at the height of the message.
        private bool BesideMessage(int i, out double left, out double right)
        {
            ControlWidget w = i < _widgets.Count ? _widgets[i] : null;
            double x = w?.X ?? mapX, y = w?.Y ?? mapY, halfWidth = 0.5 * w?.Width ?? mapRadius, halfHeight = 0.5 * w?.Height ?? mapRadius;
            left = x - halfWidth;
            right = x + halfWidth;
            return (w == null || w.Visible) && y + halfHeight > messageBottom && y - halfHeight < messageBottom + MessageHeight;
        }

        /// <summary>Whether a box around this place touches no control, and not the map.</summary>
        public bool Clear(double x, double y, double halfWidth, double halfHeight) => !InTheWay(x, y, halfWidth, halfHeight, out _, out _);

        /// <summary>Where a box goes that should stand at x: there, or as far towards the middle as the controls want.</summary>
        public double Aside(double x, double y, double halfWidth, double halfHeight)
        {
            // Beside one button there may be the next.
            for (int i = 0; i < 4 && InTheWay(x, y, halfWidth, halfHeight, out double at, out double half); i++)
            {
                x = at + (at > _middle ? -1 : 1) * (half + halfWidth + 0.5);
            }

            return x;
        }

        // The first thing that such a box would touch: its middle, and half its width.
        private bool InTheWay(double x, double y, double halfWidth, double halfHeight, out double at, out double half)
        {
            for (int i = 0; _widgets != null && i < _widgets.Count; i++)
            {
                ControlWidget w = _widgets[i];
                if (w.Visible && Math.Abs(x - w.X) < 0.5 * w.Width + halfWidth && Math.Abs(y - w.Y) < 0.5 * w.Height + halfHeight)
                {
                    at = w.X;
                    half = 0.5 * w.Width;
                    return true;
                }
            }

            at = mapX;
            half = mapRadius;
            return mapRadius > 0 && Math.Abs(x - mapX) < mapRadius + halfWidth && Math.Abs(y - mapY) < mapRadius + halfHeight;
        }
    }
}
