using BlackHorizon.Gameplay;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// What each quality step costs. The player's choice picks a row; when frames take too long,
    /// <see cref="QualityGovernor.Reduction"/> moves further down the list.
    /// </summary>
    public sealed class RenderLevel
    {
        /// <summary>Resolution of the scene per screen point at full scale. Instruments and text are always drawn at the screen's own resolution.</summary>
        public float PixelsPerPoint { get; private set; }
        public int Samples { get; private set; }
        /// <summary>Resolution of the mirror image, as a share of the scene's. 0: water and wet runways reflect only the sky.</summary>
        public float Reflection { get; private set; }
        public int MirrorCloudSteps { get; private set; }
        /// <summary>Resolution of clouds and light shafts, as a share of the scene's.</summary>
        public float Volume { get; private set; }
        public int CloudSteps { get; private set; }
        public int ShaftSteps { get; private set; }
        public int ShadowSize { get; private set; }
        /// <summary>How far trees are drawn one by one, metres. Beyond that the ground is painted as forest.</summary>
        public float TreeRange { get; private set; }
        public double TerrainDetail { get; private set; }

        public static readonly RenderLevel Ultra = new RenderLevel
        {
            PixelsPerPoint = 2.4f, Samples = 4, Reflection = 0.5f, MirrorCloudSteps = 14, Volume = 0.5f, CloudSteps = 40, ShaftSteps = 14, ShadowSize = 2048, TreeRange = 2300, TerrainDetail = 1.7,
        };

        public static readonly RenderLevel High = new RenderLevel
        {
            PixelsPerPoint = 2, Samples = 4, Reflection = 0.4f, MirrorCloudSteps = 8, Volume = 0.4f, CloudSteps = 28, ShaftSteps = 10, ShadowSize = 2048, TreeRange = 1800, TerrainDetail = 1.5,
        };

        public static readonly RenderLevel Medium = new RenderLevel
        {
            PixelsPerPoint = 1.8f, Samples = 2, Reflection = 0.33f, MirrorCloudSteps = 0, Volume = 0.33f, CloudSteps = 20, ShaftSteps = 8, ShadowSize = 1024, TreeRange = 1300, TerrainDetail = 1.3,
        };

        public static readonly RenderLevel Low = new RenderLevel
        {
            PixelsPerPoint = 1.5f, Samples = 1, Reflection = 0, MirrorCloudSteps = 0, Volume = 0.25f, CloudSteps = 14, ShaftSteps = 6, ShadowSize = 1024, TreeRange = 900, TerrainDetail = 1.1,
        };

        private static readonly RenderLevel[] Ladder = { Ultra, High, Medium, Low };

        /// <param name="tier">Must be a real tier, not <see cref="QualityTier.Automatic"/>.</param>
        public static RenderLevel For(QualityTier tier, int reduction)
        {
            int step = QualityTier.Ultra - tier + reduction;
            return Ladder[step < Ladder.Length ? step : Ladder.Length - 1];
        }
    }
}
