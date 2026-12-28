using System;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>The two landing directions of the home runway and the choice between them.</summary>
    public sealed class Runways
    {
        private const double GlidePath = 3;
        private const double AimDistance = 300;

        public static readonly RunwayGuide East = Guide("09", -1);
        public static readonly RunwayGuide West = Guide("27", 1);

        private bool _east;

        public RunwayGuide Active => _east ? East : West;

        private static RunwayGuide Guide(string name, int side) => new RunwayGuide
        {
            valid = true,
            name = name,
            threshold = new Vec3d(0, side * AirfieldLayout.RunwayHalf, -AirfieldLayout.Elevation),
            direction = new Vec3d(0, -side, 0),
            length = AirfieldLayout.RunwayLength,
            width = AirfieldLayout.RunwayWidth,
            glidePathDeg = GlidePath,
            aimDistance = AimDistance,
        };

        public void Use(in RunwayGuide runway) => _east = runway.name == East.name;

        /// <summary>The direction with a headwind, or the preferred one in light winds.</summary>
        public static RunwayGuide IntoWind(WindSettings wind, in RunwayGuide preferred)
        {
            double towards = (wind.directionFromDeg + 180) * SimMath.Deg2Rad;
            double eastward = Math.Sin(towards) * wind.surfaceSpeedKnots;
            return eastward > 7 ? West : eastward < -7 ? East : preferred;
        }

        /// <summary>
        /// Follows the player: whichever end they are lined up with, or closer to being lined up with.
        /// Needs a clear difference to change its mind.
        /// </summary>
        public void Follow(in Vec3d position, double track)
        {
            var heading = new Vec3d(Math.Cos(track), Math.Sin(track), 0);
            double difference = Score(East, position, heading) - Score(West, position, heading);
            if (_east ? difference < -0.5 : difference > 0.5)
            {
                _east = !_east;
            }
        }

        private static double Score(in RunwayGuide r, in Vec3d position, in Vec3d heading)
        {
            double before = Vec3d.Dot(r.threshold - position, r.direction);
            return 0.6 * Vec3d.Dot(heading, r.direction) + SimMath.Clamp(before / 4000, -1, 1);
        }

        /// <summary>A point on the glide path at a distance before the threshold.</summary>
        public static Vec3d OnGlidePath(in RunwayGuide r, double distance)
        {
            Vec3d p = r.AimPoint - r.direction * (distance + r.aimDistance);
            p.z -= (distance + r.aimDistance) * Math.Tan(r.glidePathDeg * SimMath.Deg2Rad);
            return p;
        }
    }
}
