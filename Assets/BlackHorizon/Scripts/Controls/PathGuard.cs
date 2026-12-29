using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// What the assisted pilot refuses to do: fly into the ground ahead, climb until the speed is gone, or drop the
    /// aircraft onto the runway. Everything is expressed as the lowest and the highest path angle that is safe now.
    /// </summary>
    public sealed class PathGuard
    {
        private const double TerrainMargin = 35;
        private const double LowerGroundToo = double.NegativeInfinity;
        /// <summary>With the aircraft set up to land, only ground this far above it is in the way.</summary>
        private const double ObstacleHeight = 10;
        private const double ObstacleMargin = 20;
        /// <summary>Flare height at a normal approach speed; it grows with speed.</summary>
        private const double FlareHeight = 9;
        private const double FlareSpeed = 70;
        /// <summary>Bend that has to be possible in time, in radians.</summary>
        private const double Bend = 0.2;
        private const double Reaction = 0.5;
        private const double LevelOff = 6.2;
        /// <summary>Share of the load to spare that the end of a dive may take.</summary>
        private const double DiveShare = 0.6;
        /// <summary>Seconds ahead at which the ground is checked: dense nearby, far enough for a mountain wall.</summary>
        private static readonly double[] LookAhead = { 0.5, 1, 1.5, 2, 2.6, 3.3, 4.1, 5, 6.2, 7.6, 9.2, 11, 13.5 };

        private double _bendSeconds;

        /// <summary>Radians, positive climbing.</summary>
        public double Lowest { get; private set; }
        public double Highest { get; private set; }
        /// <summary>The lowest angle comes from the ground ahead, not from the way an approach is flown.</summary>
        public bool ForTerrain { get; private set; }

        /// <summary>
        /// From 0 in flight to 1 when set up to land: wheels down and slow. Wheels that were forgotten after the take-off are
        /// no wish to land.
        /// </summary>
        public static double Landing(in FlightTelemetry t, bool gearDown)
            => gearDown ? 1 - SimMath.SmoothStep(215, 255, t.calibratedKnots) : 0;

        /// <param name="turn">How far the path is about to turn, in radians. The ground is checked there as well.</param>
        /// <param name="spare">Load beyond level flight that the aircraft can pull now, in g.</param>
        public void Update(in RigidState state, in FlightTelemetry t, IGroundModel ground, double turn, double spare,
            in PilotInput input)
        {
            double landing = Landing(t, input.gearDown);
            Vec3d v = state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y), speed = Math.Max(v.Magnitude, 20);
            double pull = SimMath.StandardGravity * Math.Max(0.3, spare);
            // Under a second when clean and fast, several with the wheels out: they allow hardly any load.
            _bendSeconds = Bend * speed / pull;
            double below = Math.Max(0, state.Altitude - TerrainMargin - ground.Elevation(state.position.x, state.position.y));
            double lowest = Math.Max(-Math.Asin(Math.Min(1, below / (speed * (LevelOff + _bendSeconds)))),
                -Math.Acos(Math.Max(-1, 1 - DiveShare * below * pull / (speed * speed))));
            double obstacle = -1.5;
            if (horizontal > 40)
            {
                // A turn takes time: look no further round than the aircraft can get.
                double track = Math.Atan2(v.y, v.x);
                turn = SimMath.Clamp(turn, -0.7, 0.7);
                lowest = Math.Max(lowest, Math.Max(ClimbNeeded(state, ground, horizontal, track, 0, TerrainMargin, LowerGroundToo),
                    ClimbNeeded(state, ground, horizontal, track, turn, TerrainMargin, LowerGroundToo)));
                if (landing > 0)
                {
                    obstacle = Math.Max(ClimbNeeded(state, ground, horizontal, track, 0, ObstacleMargin, ObstacleHeight),
                        ClimbNeeded(state, ground, horizontal, track, turn, ObstacleMargin, ObstacleHeight));
                }
            }

            // Set up to land, the ground is where the player wants to go, unless it stands higher than the aircraft.
            double approach = SimMath.Lerp(lowest, -ApproachDescent(t, input.throttle), landing);
            Lowest = Math.Min(Math.Max(approach, obstacle), 1.15);
            ForTerrain = landing < 0.5 || obstacle > approach;

            // Climb no steeper than the speed can pay for.
            double climb = SimMath.Lerp(2, 90, SimMath.SmoothStep(130, 340, t.calibratedKnots));
            Highest = Math.Max(SimMath.Lerp(climb, 16, landing) * SimMath.Deg2Rad, Lowest);
        }

        // Rounds out the last metres so that heading for the runway ends in a landing and not in a hole.
        private static double ApproachDescent(in FlightTelemetry t, double throttle)
        {
            double height = t.radarAltitudeFt * SimMath.FeetToMetres;
            double start = FlareHeight * Math.Max(1, t.groundSpeedKnots * SimMath.KnotsToMs / FlareSpeed);
            bool flare = throttle < 0.6 && height < start;
            return (flare ? SimMath.Lerp(0.6, 2.7, SimMath.Clamp01(height / start)) : 8) * SimMath.Deg2Rad;
        }

        // Steepest climb angle that any point ahead asks for, out of those that stand high enough to count. The path cannot
        // bend at once, so the distance covered during the pull does not count. Ground lower than the aircraft counts only
        // as far ahead as levelling off takes.
        private double ClimbNeeded(in RigidState state, IGroundModel ground, double speed, double track, double turn,
            double margin, double high)
        {
            double steepest = -1.5;
            foreach (double seconds in LookAhead)
            {
                double heading = track + turn * Math.Min(1, seconds / 5);
                double distance = speed * seconds;
                double height = ground.Elevation(state.position.x + Math.Cos(heading) * distance,
                    state.position.y + Math.Sin(heading) * distance);
                double rise = height + margin - state.Altitude;
                if (rise < 0 && seconds > LevelOff + _bendSeconds || height - state.Altitude < high)
                {
                    continue;
                }

                double usable = speed * Math.Max(seconds - Reaction - _bendSeconds, 0.3 * seconds);
                steepest = Math.Max(steepest, Math.Atan2(rise, rise > 0 ? usable : distance));
            }

            return steepest;
        }
    }
}
