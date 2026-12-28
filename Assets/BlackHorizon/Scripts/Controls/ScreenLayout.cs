using System;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// The visible screen in points (1 point is about 1/163 inch on every iPhone), origin bottom-left, y up.
    /// Insets describe the notch, rounded corners and home indicator.
    /// </summary>
    [Serializable]
    public struct ScreenLayout : IEquatable<ScreenLayout>
    {
        public double width;
        public double height;
        public double insetLeft;
        public double insetRight;
        public double insetTop;
        public double insetBottom;

        public double Aspect => width / Math.Max(1, height);
        public double Left => insetLeft;
        public double Right => width - insetRight;
        public double Top => height - insetTop;
        public double Bottom => insetBottom;
        public double CentreX => 0.5 * width;
        public double CentreY => 0.5 * height;

        public bool Equals(ScreenLayout o) => width == o.width && height == o.height && insetLeft == o.insetLeft
            && insetRight == o.insetRight && insetTop == o.insetTop && insetBottom == o.insetBottom;
        public override bool Equals(object obj) => obj is ScreenLayout o && Equals(o);
        public override int GetHashCode() => (width, height, insetLeft, insetRight, insetTop, insetBottom).GetHashCode();

        /// <summary>iPhone 15 in landscape, used when no real screen is available.</summary>
        public static ScreenLayout Phone => new ScreenLayout
        {
            width = 852, height = 393, insetLeft = 59, insetRight = 59, insetBottom = 21,
        };
    }
}
