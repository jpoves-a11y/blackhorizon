using System;

namespace BlackHorizon.FlightPhysics
{
    public enum ObstacleKind
    {
        Tree,
        Building,
        Mast,
        Vehicle,
        Aircraft,
        Ship,
    }

    public enum ObstacleTouch
    {
        None,
        /// <summary>Twigs and leaves: it slows down and scratches.</summary>
        Leaves,
        Firm,
    }

    /// <summary>Something that stands on the ground, as collisions see it: an upright cylinder with or without a crown, or a box.</summary>
    public struct Obstacle
    {
        public ObstacleKind kind;
        /// <summary>Its middle, metres in the world, and its lowest and highest point above the sea.</summary>
        public double north;
        public double east;
        public double bottom;
        public double top;
        /// <summary>Of a round one. Zero for a box.</summary>
        public double radius;
        /// <summary>Of a box: half its size along the heading and across it.</summary>
        public double halfLength;
        public double halfWidth;
        public double cos;
        public double sin;
        /// <summary>Widest radius of the crown of a tree, and where it begins.</summary>
        public double crown;
        public double crownBottom;
        /// <summary>The crown narrows evenly to the top. Otherwise it is a ball.</summary>
        public bool pointed;

        /// <summary>Radius of a circle around everything.</summary>
        public double Reach => crown > 0 ? crown : radius > 0 ? radius : Math.Sqrt(halfLength * halfLength + halfWidth * halfWidth);

        /// <summary>
        /// Whether a bar from a to b, this wide and this high on either side of its middle line, touches it, where, and which way is out.
        /// </summary>
        public ObstacleTouch Meets(in Vec3d a, in Vec3d b, double halfWidth, double halfHeight, out Vec3d at, out Vec3d outwards)
            => radius > 0 ? MeetsRound(a, b, halfWidth, halfHeight, out at, out outwards) : MeetsBox(a, b, halfWidth, halfHeight, out at, out outwards);

        private ObstacleTouch MeetsRound(in Vec3d a, in Vec3d b, double halfWidth, double halfHeight, out Vec3d at, out Vec3d outwards)
        {
            double dx = b.x - a.x, dy = b.y - a.y, length = dx * dx + dy * dy;
            double t = length > 1e-6 ? SimMath.Clamp01(((north - a.x) * dx + (east - a.y) * dy) / length) : 0.5;
            at = Vec3d.Lerp(a, b, t);
            double ax = at.x - north, ay = at.y - east, distance = Math.Sqrt(ax * ax + ay * ay), height = -at.z;
            outwards = distance > 1e-3 ? new Vec3d(ax / distance, ay / distance, 0) : new Vec3d(0, 0, -1);
            if (height + halfHeight < bottom || height - halfHeight > top)
            {
                return ObstacleTouch.None;
            }

            if (crown <= 0)
            {
                return distance < radius + halfWidth ? ObstacleTouch.Firm : ObstacleTouch.None;
            }

            // A trunk gets thinner towards the top, and its last part gives way.
            double up = SimMath.Clamp01((height - bottom) / (top - bottom));
            if (up < 0.75 && distance < radius * (1 - 0.8 * up) + halfWidth)
            {
                return ObstacleTouch.Firm;
            }

            double u = (height - crownBottom) / Math.Max(0.1, top - crownBottom);
            if (u < 0 || u > 1)
            {
                return ObstacleTouch.None;
            }

            double wide = crown * (pointed ? 1 - u : Math.Sqrt(Math.Max(0, 1 - (2 * u - 1) * (2 * u - 1))));
            return distance < wide + 0.3 * halfWidth ? ObstacleTouch.Leaves : ObstacleTouch.None;
        }

        private ObstacleTouch MeetsBox(in Vec3d a, in Vec3d b, double halfWidth, double halfHeight, out Vec3d at, out Vec3d outwards)
        {
            outwards = default;
            at = a;
            int samples = 2 + (int)(Vec3d.Distance(a, b) / 0.8);
            for (int i = 0; i < samples; i++)
            {
                Vec3d p = Vec3d.Lerp(a, b, (double)i / (samples - 1));
                double over = top - (-p.z - halfHeight), under = -p.z + halfHeight - bottom;
                double dn = p.x - north, de = p.y - east;
                double along = dn * cos + de * sin, across = -dn * sin + de * cos;
                double inAlong = halfLength + halfWidth - Math.Abs(along), inAcross = this.halfWidth + halfWidth - Math.Abs(across);
                if (over <= 0 || under <= 0 || inAlong <= 0 || inAcross <= 0)
                {
                    continue;
                }

                // Out by the nearest side.
                at = p;
                double least = Math.Min(Math.Min(over, under), Math.Min(inAlong, inAcross));
                double s = Math.Sign(least == inAlong ? along : across);
                outwards = least == over ? new Vec3d(0, 0, -1) : least == under ? new Vec3d(0, 0, 1)
                    : least == inAlong ? new Vec3d(s * cos, s * sin, 0) : new Vec3d(-s * sin, s * cos, 0);
                return ObstacleTouch.Firm;
            }

            return ObstacleTouch.None;
        }
    }

    /// <summary>A reused list of obstacles around one place.</summary>
    public sealed class ObstacleList
    {
        private readonly Obstacle[] _items = new Obstacle[160];

        public int Count { get; private set; }
        public ref readonly Obstacle this[int index] => ref _items[index];

        public void Clear() => Count = 0;

        public void Add(in Obstacle item)
        {
            if (Count < _items.Length)
            {
                _items[Count++] = item;
            }
        }
    }

    /// <summary>What stands in the way of an aircraft besides the ground.</summary>
    public interface IObstacles
    {
        /// <summary>Nothing is higher above the ground than this, metres.</summary>
        double Tallest { get; }

        /// <summary>Adds everything that reaches into a circle on the map.</summary>
        void Gather(double north, double east, double reach, ObstacleList into);
    }
}
