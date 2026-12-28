namespace BlackHorizon.FlightPhysics
{
    public enum SurfaceKind
    {
        Runway,
        Taxiway,
        Grass,
        Sand,
        Rock,
        Water,
    }

    public struct GroundSample
    {
        /// <summary>Surface height above mean sea level, metres.</summary>
        public double elevation;
        /// <summary>Unit normal in NED; (0, 0, -1) on level ground.</summary>
        public Vec3d normal;
        public SurfaceKind surface;
        /// <summary>0 dry, 1 standing water.</summary>
        public double wetness;
    }

    /// <summary>What the simulation needs to know about the terrain, and nothing more.</summary>
    public interface IGroundModel
    {
        void Sample(double north, double east, out GroundSample sample);

        /// <summary>Height of the surface only: several times cheaper than a full sample.</summary>
        double Elevation(double north, double east);
    }

    /// <summary>Infinite flat runway, used by tests and as a safe default.</summary>
    public sealed class FlatGround : IGroundModel
    {
        public double Height { get; set; }
        public SurfaceKind Surface { get; set; } = SurfaceKind.Runway;
        public double Wetness { get; set; }

        public double Elevation(double north, double east) => Height;

        public void Sample(double north, double east, out GroundSample sample)
        {
            sample.elevation = Height;
            sample.normal = new Vec3d(0, 0, -1);
            sample.surface = Surface;
            sample.wetness = Wetness;
        }
    }

    public static class SurfaceFriction
    {
        /// <summary>Peak tyre-road friction for a rolling, braked wheel.</summary>
        public static double Peak(SurfaceKind kind, double wetness)
        {
            double dry, wet;
            switch (kind)
            {
                case SurfaceKind.Runway: dry = 0.80; wet = 0.50; break;
                case SurfaceKind.Taxiway: dry = 0.75; wet = 0.45; break;
                case SurfaceKind.Grass: dry = 0.45; wet = 0.22; break;
                case SurfaceKind.Sand: dry = 0.40; wet = 0.35; break;
                case SurfaceKind.Rock: dry = 0.65; wet = 0.45; break;
                default: dry = 0.10; wet = 0.10; break;
            }

            return SimMath.Lerp(dry, wet, SimMath.Clamp01(wetness));
        }

        public static double RollingResistance(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Runway: return 0.018;
                case SurfaceKind.Taxiway: return 0.020;
                case SurfaceKind.Grass: return 0.085;
                case SurfaceKind.Sand: return 0.22;
                case SurfaceKind.Rock: return 0.12;
                default: return 0.6;
            }
        }

        public static bool IsPaved(SurfaceKind kind) => kind == SurfaceKind.Runway || kind == SurfaceKind.Taxiway;
    }
}
