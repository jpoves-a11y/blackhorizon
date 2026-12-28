using System;

namespace BlackHorizon.Controls
{
    public enum WidgetId
    {
        None,
        Stick,
        Throttle,
        Rudder,
        /// <summary>Speed brake in the air, wheel brakes and speed brake on the ground.</summary>
        Brake,
        SpeedBrake,
        WheelBrake,
        Gear,
        Camera,
        Pause,
        Recentre,
    }

    public enum WidgetShape
    {
        Round,
        VerticalTrack,
        HorizontalTrack,
    }

    /// <summary>One on-screen control: where it is and what it currently shows. Drawn by the HUD module.</summary>
    public sealed class ControlWidget
    {
        public readonly WidgetId Id;
        public readonly WidgetShape Shape;

        /// <summary>Centre in points.</summary>
        public double X;
        public double Y;
        public double Width;
        public double Height;
        public bool Visible;
        public bool Pressed;
        /// <summary>The function behind the control is active, for example gear down.</summary>
        public bool Lit;
        /// <summary>Stick and rudder: -1..1. Throttle: 0..1.</summary>
        public double ValueX;
        public double ValueY;

        internal int Touch = -1;

        public ControlWidget(WidgetId id, WidgetShape shape, double width, double height)
        {
            Id = id;
            Shape = shape;
            Width = width;
            Height = height;
        }

        /// <summary>Distance from the control's edge, negative inside.</summary>
        internal double DistanceTo(double x, double y)
        {
            if (Shape == WidgetShape.Round)
            {
                double dx = x - X, dy = y - Y;
                return Math.Sqrt(dx * dx + dy * dy) - 0.5 * Width;
            }

            double ex = Math.Abs(x - X) - 0.5 * Width, ey = Math.Abs(y - Y) - 0.5 * Height;
            return Math.Max(ex, ey);
        }
    }
}
