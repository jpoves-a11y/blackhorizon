using BlackHorizon.Controls;
using BlackHorizon.Game.Performance;
using UnityEngine;
using Screen = UnityEngine.Device.Screen;

namespace BlackHorizon.Game.Controls
{
    /// <summary>
    /// The screen in points, the unit of everything a thumb touches: one point has the same size on every iPhone, whatever its
    /// resolution. Knows the notch, the rounded corners and the home indicator as insets.
    /// </summary>
    internal sealed class ScreenPoints
    {
        private Vector2Int _pixels;
        private Rect _safe;

        public float PixelsPerPoint { get; private set; } = 1;
        public ScreenLayout Layout { get; private set; }
        public Vector2 Size => new Vector2((float)Layout.width, (float)Layout.height);

        /// <summary>Reads the screen again. True when it changed, for example because the phone was turned around.</summary>
        public bool Refresh()
        {
            var pixels = new Vector2Int(Screen.width, Screen.height);
            Rect safe = Screen.safeArea;
            if (pixels == _pixels && safe == _safe)
            {
                return false;
            }

            _pixels = pixels;
            _safe = safe;
            float scale = PixelsPerPoint = Device.PixelsPerPoint;
            Layout = new ScreenLayout
            {
                width = pixels.x / scale,
                height = pixels.y / scale,
                insetLeft = safe.xMin / scale,
                insetRight = (pixels.x - safe.xMax) / scale,
                insetBottom = safe.yMin / scale,
                insetTop = (pixels.y - safe.yMax) / scale,
            };
            return true;
        }
    }
}
