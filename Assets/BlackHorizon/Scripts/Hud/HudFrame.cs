using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Hud
{
    /// <summary>The runway the approach symbols refer to.</summary>
    public struct RunwayGuide
    {
        public bool valid;
        /// <summary>Middle of the landing threshold, at ground level.</summary>
        public Vec3d threshold;
        /// <summary>Unit vector along the landing direction, horizontal.</summary>
        public Vec3d direction;
        public double length;
        public double width;
        public double glidePathDeg;
        /// <summary>Distance from the threshold to the aiming point.</summary>
        public double aimDistance;
        public string name;

        public Vec3d AimPoint => threshold + direction * aimDistance;
    }

    /// <summary>A short message about something that has just happened.</summary>
    public enum HudNotice
    {
        None,
        Damaged,
        Repaired,
    }

    /// <summary>Everything the flight display shows in one frame.</summary>
    public struct HudFrame
    {
        public FlightTelemetry telemetry;
        public Vec3d position;
        public Quatd attitude;
        public Vec3d velocity;
        public CameraView view;
        public ScreenLayout layout;
        /// <summary>True inside the cockpit: symbols are green and clipped to the combiner glass.</summary>
        public bool cockpit;
        /// <summary>Corners of the glass in aircraft axes, counter-clockwise as the pilot sees them.</summary>
        public Vec3d[] combiner;
        public Warning warnings;
        public HudNotice notice;
        /// <summary>What the aircraft has lost, or nothing.</summary>
        public AirframeDamage damage;
        public RunwayGuide runway;
        public bool showApproach;
        /// <summary>Where the arcade scheme is steering, while it overrides the player to clear the ground.</summary>
        public bool showTarget;
        public Vec3d target;
        /// <summary>A place to fly to, marked even when it is outside the picture.</summary>
        public bool showWaypoint;
        public Vec3d waypoint;
        public string waypointName;
        public bool wheelBrakes;
        public bool approachPower;
        public bool avoidingTerrain;
        public double time;
        public double opacity;
    }

    public static class HudPalette
    {
        public static readonly uint Projected = VectorCanvas.Rgba(0.42, 1.00, 0.62, 0.95);
        public static readonly uint Overlay = VectorCanvas.Rgba(0.90, 0.97, 1.00, 0.94);
        public static readonly uint Muted = VectorCanvas.Rgba(0.80, 0.90, 0.96, 0.60);
        public static readonly uint Accent = VectorCanvas.Rgba(0.38, 0.84, 0.96, 0.96);
        public static readonly uint Caution = VectorCanvas.Rgba(1.00, 0.74, 0.25, 0.98);
        public static readonly uint Danger = VectorCanvas.Rgba(1.00, 0.33, 0.27, 1.00);
        public static readonly uint Good = VectorCanvas.Rgba(0.45, 0.95, 0.60, 0.96);
        public static readonly uint Panel = VectorCanvas.Rgba(0.03, 0.06, 0.09, 0.34);
    }
}
