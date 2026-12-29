using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>What stands on the ground or swims that can be attacked. The names are used by the data, the models and the texts.</summary>
    public enum TargetKind
    {
        Radar,
        Launcher,
        Gun,
        Depot,
        Boat,
    }

    /// <summary>Where one of them is put at the start of a flight.</summary>
    public struct TargetSite
    {
        public TargetKind kind;
        /// <summary>Metres. For a boat the middle of the circle it drives.</summary>
        public double north;
        public double east;
        public double headingDeg;
        /// <summary>Radius of the circle a boat drives, metres. Zero for what stands still.</summary>
        public double circle;

        public TargetSite(TargetKind kind, double east, double north, double headingDeg, double circle = 0)
        {
            this.kind = kind;
            this.north = north;
            this.east = east;
            this.headingDeg = headingDeg;
            this.circle = circle;
        }
    }

    /// <summary>A target during a flight.</summary>
    public struct GroundTarget
    {
        public TargetKind kind;
        /// <summary>The foot of it, north-east-down.</summary>
        public Vec3d position;
        /// <summary>Radians, clockwise from north.</summary>
        public double heading;
        public double height;
        /// <summary>What is left of its health, and what it began with.</summary>
        public double health;
        public double whole;
        public bool destroyed;
        /// <summary>Seconds since it was destroyed.</summary>
        public double since;

        public Vec3d Middle => position + new Vec3d(0, 0, -0.5 * height);
        public Vec3d Top => position + new Vec3d(0, 0, -height);
        /// <summary>1 whole to 0 destroyed.</summary>
        public double Share => destroyed ? 0 : health / whole;
    }

    /// <summary>Where the targets of the region stand: on the two islands without a village, and on the water around them.</summary>
    public static class TargetSites
    {
        public static readonly TargetSite[] CalderCoast =
        {
            // The larger island: radar, launcher and gun on its plateau, stores on either shore.
            new TargetSite(TargetKind.Radar, -11405, -5115, 20),
            new TargetSite(TargetKind.Launcher, -11140, -4990, 40),
            new TargetSite(TargetKind.Gun, -11235, -5265, 200),
            new TargetSite(TargetKind.Depot, -10850, -3505, 75),
            new TargetSite(TargetKind.Gun, -11035, -3410, 330),
            new TargetSite(TargetKind.Depot, -11380, -5890, 100),
            // The smaller one.
            new TargetSite(TargetKind.Radar, -6555, -9435, 350),
            new TargetSite(TargetKind.Launcher, -6495, -9605, 10),
            new TargetSite(TargetKind.Gun, -6315, -9705, 60),
            new TargetSite(TargetKind.Depot, -5940, -10140, 130),
            // Patrol boats: one in view of whoever begins over the islands, one between the two, one before the larger one.
            new TargetSite(TargetKind.Boat, -17300, -1400, 0, 350),
            new TargetSite(TargetKind.Boat, -8900, -7100, 120, 650),
            new TargetSite(TargetKind.Boat, -13300, -3200, 240, 600),
        };
    }
}
