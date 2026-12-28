namespace BlackHorizon.Game.Rendering
{
    // Order of the passes within the shaders that have more than one.

    internal static class SkyPass
    {
        public const int Plain = 0, WithClouds = 1;
    }

    internal static class WallsPass
    {
        public const int Props = 0, Cloth = 1;
    }

    internal static class AircraftPass
    {
        public const int Rigged = 0, Parked = 1;
    }

    internal static class GlassPass
    {
        public const int FarSide = 0, NearSide = 1;
    }

    internal static class VolumePass
    {
        public const int Exhaust = 0, WingVapour = 1, ExhaustInMirror = 2;
    }

    internal static class TrailPass
    {
        public const int Puffs = 0, Ribbons = 1;
    }

    internal static class LampPass
    {
        public const int Lamps = 0, InMirror = 1;
    }

    internal static class DepthPass
    {
        public const int Rigged = 0, Placed = 1, Trees = 2;
    }

    internal static class LinePass
    {
        public const int Overlay = 0, CockpitScreen = 1;
    }

    internal static class PicturePass
    {
        public const int ResolveDepth = 0, CloudsAndShafts = 1, Composition = 2, GlareDown = 3, GlareUp = 4, ToneAndColour = 5;
    }
}
