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
        /// <summary>From here on the damage to one zone, in the order of <see cref="AirframeZone"/>: what it is, and what it does.</summary>
        LeftWing,
        RightWing,
        Engine,
        Tail,
        Rudder,
        Nose,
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
        public FreeSpace free;
        /// <summary>The complete set of symbols, in knots and feet, instead of the easy readings.</summary>
        public bool full;
        /// <summary>True inside the cockpit: symbols are green and clipped to the combiner glass.</summary>
        public bool cockpit;
        /// <summary>The view is down on the fence for the bombs, or on a bomb that lands. What stands for the world ahead of the aircraft has no place in it.</summary>
        public bool down;
        /// <summary>Corners of the glass in aircraft axes, counter-clockwise as the pilot sees them.</summary>
        public Vec3d[] combiner;
        public Warning warnings;
        /// <summary>The player holds the brake. Too slow, that is the first thing to stop.</summary>
        public bool braking;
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
        /// <summary>The base, marked on the compass.</summary>
        public bool showHome;
        public Vec3d home;
        /// <summary>The fuel can run out. In the arcade scheme it cannot.</summary>
        public bool showFuel;
        public bool wheelBrakes;
        public bool approachPower;
        public bool avoidingTerrain;
        public double time;
        /// <summary>0..1, fades the whole display in and out.</summary>
        public double opacity;
        /// <summary>0..1, how solid everything is that is no warning.</summary>
        public double clarity;

        /// <summary>The notice is about one zone of the aircraft. It stands where the fight has its news.</summary>
        public bool TellsZone => notice >= HudNotice.LeftWing;

        /// <summary>The same for thin lines and letters. They stay a little stronger, otherwise nobody could read them.</summary>
        public double Ink => InkOf(clarity);

        public static double InkOf(double clarity) => 0.5 + 0.5 * clarity;
    }

    /// <summary>One meaning for each colour: amber is a target or a caution, green is "now", red is danger, blue is the player's hand.</summary>
    public static class HudPalette
    {
        public static readonly uint Projected = VectorCanvas.Rgba(0.42, 1.00, 0.62, 0.95);
        public static readonly uint Overlay = VectorCanvas.Rgba(0.90, 0.97, 1.00, 0.94);
        public static readonly uint Muted = VectorCanvas.Rgba(0.80, 0.90, 0.96, 0.60);
        public static readonly uint Accent = VectorCanvas.Rgba(0.38, 0.84, 0.96, 0.96);
        public static readonly uint Caution = VectorCanvas.Rgba(1.00, 0.74, 0.25, 0.98);
        public static readonly uint Danger = VectorCanvas.Rgba(1.00, 0.33, 0.27, 1.00);
        /// <summary>Good news, and "now": what is green can be used at this moment.</summary>
        public static readonly uint Good = VectorCanvas.Rgba(0.45, 0.95, 0.60, 0.96);
        public static readonly uint Panel = VectorCanvas.Rgba(0.03, 0.06, 0.09, 0.34);
    }
}
