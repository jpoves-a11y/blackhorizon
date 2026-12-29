using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>What stands on the ground or swims that can be attacked. The names are used by the data and the texts.</summary>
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
        public double north;
        public double east;
        public double headingDeg;
        /// <summary>Radius of the circle a boat drives, metres. Zero for what stands still.</summary>
        public double circle;
    }

    /// <summary>A target during a flight.</summary>
    public struct GroundTarget
    {
        public TargetKind kind;
        /// <summary>The foot of it, north-east-down.</summary>
        public Vec3d position;
        public Vec3d velocity;
        /// <summary>Radians, clockwise from north.</summary>
        public double heading;
        public double radius;
        public double height;
        public double strength;
        public bool destroyed;

        public Vec3d Middle => position + new Vec3d(0, 0, -0.5 * height);
        /// <summary>Guns, launchers and boats shoot back.</summary>
        public bool Armed => kind == TargetKind.Gun || kind == TargetKind.Launcher || kind == TargetKind.Boat;
    }

    /// <summary>Something in the air that weapons can be aimed at and hit: the player's aircraft and, later, the others.</summary>
    public interface ICombatant
    {
        bool Alive { get; }
        Vec3d Position { get; }
        Vec3d Velocity { get; }
        Quatd Attitude { get; }
        AirframeDamage Damage { get; }
        /// <summary>Metres above the ground or the sea.</summary>
        double Height { get; }
        bool OnGround { get; }
        /// <summary>A hit takes a share of the strength of a part.</summary>
        void Take(AirframePart part, double share, CrashCause cause, in Vec3d at);
    }
}
