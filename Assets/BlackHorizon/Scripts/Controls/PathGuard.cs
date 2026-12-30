using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// What the arcade pilot refuses to do: fly into the ground ahead, climb until the speed is gone, touch down short of the
    /// runway or drop the aircraft onto it. Everything is expressed as the lowest and the highest path angle that is safe now.
    /// </summary>
    public sealed class PathGuard
    {
        private const double TerrainMargin = 35;
        /// <summary>Close to the runway the way an approach is flown looks after the ground, and not the look ahead.</summary>
        private const double LeastMargin = 2;
        /// <summary>Flare height at a normal approach speed; it grows with speed.</summary>
        private const double FlareHeight = 9;
        private const double FlareSpeed = 70;
        /// <summary>
        /// Path angles on the way down to a runway, in degrees: at the steepest, where the flare begins, at the touchdown, and
        /// how much shallower it gets with every metre towards the flare.
        /// </summary>
        private const double SteepestApproach = 13;
        private const double FlareBegins = 2.7;
        private const double FlareEnds = 0.6;
        private const double RoundOut = 0.15;
        /// <summary>Degrees by which the joystick pushed all the way steepens the touchdown while nothing guards against the ground.</summary>
        private const double Slam = 6;
        /// <summary>Bend that has to be possible in time, in radians.</summary>
        private const double Bend = 0.25;
        private const double Reaction = 0.4;
        /// <summary>A descent takes at least this many seconds to the lowest height.</summary>
        private const double LevelOff = 4.5;
        /// <summary>Share of the height below that the end of a dive may take.</summary>
        private const double DiveShare = 0.6;
        /// <summary>Metres above the sea where every climb ends, and the seconds it takes to level off there.</summary>
        private const double Ceiling = 13700;
        private const double Topping = 4;
        /// <summary>The ground is checked along the present turn for this far round, in radians, and straight on from there.</summary>
        private const double AlongTurn = 2.4;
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

        /// <summary>Height above the highest ground within reach, metres.</summary>
        public static double HeightAround(in RigidState state, IGroundModel ground, double reach)
        {
            double highest = double.MinValue;
            for (int i = 0; i < 9; i++)
            {
                double north = state.position.x + (i / 3 - 1) * reach, east = state.position.y + (i % 3 - 1) * reach;
                highest = Math.Max(highest, ground.Elevation(north, east));
            }

            return state.Altitude - TerrainMargin - highest;
        }

        /// <summary>
        /// Whether a dive has to end now: with the nose going up from here the path only just clears the ground, there and for some
        /// seconds of level flight. What stands higher than the aircraft does now is up to the player.
        /// </summary>
        /// <param name="turning">How fast the path turns now, radians per second.</param>
        /// <param name="pull">How fast the nose goes up, radians per second.</param>
        public static bool LastMoment(in RigidState state, IGroundModel ground, double turning, double pull)
        {
            const double Step = 0.1, Along = 0.3, Ready = 0.25, Longest = 9;
            Vec3d v = state.velocity;
            double speed = Math.Max(v.Magnitude, 40), gamma = Math.Asin(SimMath.Clamp(-v.z / speed, -1, 1)), track = Math.Atan2(v.y, v.x);
            double north = state.position.x, east = state.position.y, altitude = state.Altitude, time = 0;
            for (; gamma < 0 && time < Longest; time += Step)
            {
                gamma += time > Ready ? Math.Max(pull, 0.05) * Step : 0;
                track += turning * Step;
                north += speed * Math.Cos(gamma) * Math.Cos(track) * Step;
                east += speed * Math.Cos(gamma) * Math.Sin(track) * Step;
                altitude += speed * Math.Sin(gamma) * Step;
                if (altitude - ground.Elevation(north, east) < TerrainMargin)
                {
                    return true;
                }
            }

            for (; time < Longest; time += Along)
            {
                north += speed * Math.Cos(track) * Along;
                east += speed * Math.Sin(track) * Along;
                double needed = ground.Elevation(north, east) + TerrainMargin;
                if (needed > altitude && needed < state.Altitude)
                {
                    return true;
                }
            }

            return false;
        }

        /// <param name="turning">How fast the path turns now, radians per second. The ground is checked along that turn as well.</param>
        /// <param name="pull">How hard the path can be bent upwards, m/s^2.</param>
        /// <param name="landing">0 in flight to 1 on the way to the runway.</param>
        /// <param name="guarded">False: nothing keeps the player from the ground but the way a landing is flown.</param>
        /// <param name="push">0..1, how hard the player pushes down.</param>
        public void Update(in RigidState state, in FlightTelemetry t, IGroundModel ground, in RunwayAhead runway, double turning,
            double pull, double landing, bool guarded, double push)
        {
            Vec3d v = state.velocity;
            double horizontal = Math.Sqrt(v.x * v.x + v.y * v.y), speed = Math.Max(v.Magnitude, 20);
            pull = Math.Max(3, 0.75 * pull);
            _bendSeconds = Bend * speed / pull;
            double below = Math.Max(0, state.Altitude - TerrainMargin - ground.Elevation(state.position.x, state.position.y));
            double lowest = guarded ? Math.Max(-Math.Asin(Math.Min(1, below / (speed * (LevelOff + _bendSeconds)))),
                -Math.Acos(Math.Max(-1, 1 - DiveShare * below * pull / (speed * speed)))) : -1.5;
            double obstacle = -1.5;
            if (horizontal > 40 && guarded)
            {
                double track = Math.Atan2(v.y, v.x);
                lowest = Math.Max(lowest, Math.Max(ClimbNeeded(state, ground, horizontal, track, 0, default),
                    ClimbNeeded(state, ground, horizontal, track, turning, default)));
                if (landing > 0)
                {
                    obstacle = Math.Max(ClimbNeeded(state, ground, horizontal, track, 0, runway),
                        ClimbNeeded(state, ground, horizontal, track, turning, runway));
                }
            }

            // Set up to land, the runway is where the player wants to go. Not the ground before it.
            double descent = landing > 0 ? ApproachDescent(state, t, runway) : 0;
            descent += guarded ? 0 : Slam * SimMath.Deg2Rad * SimMath.SmoothStep(0.55, 1, push);
            double approach = SimMath.Lerp(lowest, -descent, landing);
            Lowest = Math.Min(Math.Max(approach, obstacle), 1.15);
            ForTerrain = guarded && (landing < 0.5 || obstacle > approach);

            // Climb no steeper than the speed allows, and not out of the atmosphere.
            double climb = SimMath.Lerp(SimMath.Lerp(3, 90, SimMath.SmoothStep(125, 240, t.calibratedKnots)), 16, landing);
            double top = Math.Asin(SimMath.Clamp((Ceiling - state.Altitude) / (Topping * speed), -0.2, 1));
            Highest = Math.Max(Math.Min(climb * SimMath.Deg2Rad, top), Lowest);
        }

        // Rounds out the last metres so that heading for the runway ends in a landing and not in a hole.
        private static double ApproachDescent(in RigidState state, in FlightTelemetry t, in RunwayAhead runway)
        {
            double height = t.radarAltitudeFt * SimMath.FeetToMetres;
            double start = FlareHeight * Math.Max(1, t.groundSpeedKnots * SimMath.KnotsToMs / FlareSpeed);
            double steepest = (height < start ? SimMath.Lerp(FlareEnds, FlareBegins, SimMath.Clamp01(height / start))
                : Math.Min(SteepestApproach, FlareBegins + RoundOut * (height - start))) * SimMath.Deg2Rad;
            runway.Locate(state.position, out double along, out _);
            double before = along - runway.before + 60;
            return before > 1 ? Math.Min(steepest, Math.Atan(height / before)) : steepest;
        }

        /// <summary>Metres over the ground that coming down to a runway takes at least from this height, flare included.</summary>
        /// <param name="steepest">Radians, for the part before the rounding out.</param>
        public static double WayDown(double height, double steepest)
        {
            double begins = steepest * SimMath.Rad2Deg, bending = Math.Max(0, (begins - FlareBegins) / RoundOut);
            double inFlare = SimMath.Clamp(height, 0, FlareHeight), rounding = SimMath.Clamp(height - FlareHeight, 0, bending);
            double flare = (FlareBegins - FlareEnds) / FlareHeight;
            return (Math.Log(1 + flare * inFlare / FlareEnds) / flare + Math.Log(1 + RoundOut * rounding / FlareBegins) / RoundOut)
                * SimMath.Rad2Deg + Math.Max(0, height - FlareHeight - bending) / Math.Tan(steepest);
        }

        // Steepest climb angle that any point ahead asks for. The path cannot bend at once, so the distance covered during the
        // pull does not count. Ground lower than the aircraft counts only as far ahead as levelling off takes. On the way to
        // a runway the ground may come closer.
        private double ClimbNeeded(in RigidState state, IGroundModel ground, double speed, double track, double turning,
            in RunwayAhead runway)
        {
            double steepest = -1.5, north = Math.Cos(track), east = Math.Sin(track);
            foreach (double seconds in LookAhead)
            {
                double distance = speed * seconds, forward = distance, aside = 0;
                if (Math.Abs(turning) > 1e-3)
                {
                    double bent = Math.Min(seconds, AlongTurn / Math.Abs(turning)), angle = turning * bent, radius = speed / turning;
                    double on = speed * (seconds - bent);
                    forward = radius * Math.Sin(angle) + on * Math.Cos(angle);
                    aside = radius * (1 - Math.Cos(angle)) + on * Math.Sin(angle);
                }

                double x = state.position.x + north * forward - east * aside, y = state.position.y + east * forward + north * aside;
                double margin = TerrainMargin * runway.Clearance(x, y), rise = ground.Elevation(x, y) + margin - state.Altitude;
                if (rise < 0 && seconds > LevelOff + _bendSeconds || margin < LeastMargin)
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
