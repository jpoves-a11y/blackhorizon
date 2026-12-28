using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Double-precision vector used by the simulation. Position error in single precision
    /// reaches several millimetres 40 km from the origin, which is enough to make landing
    /// gear struts jitter, so the simulation never stores state in floats.
    /// </summary>
    [Serializable]
    public struct Vec3d : IEquatable<Vec3d>
    {
        public double x;
        public double y;
        public double z;

        public Vec3d(double x, double y, double z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vec3d Zero => new Vec3d(0, 0, 0);

        public double SqrMagnitude => x * x + y * y + z * z;
        public double Magnitude => Math.Sqrt(x * x + y * y + z * z);

        public Vec3d Normalized
        {
            get
            {
                double m = Magnitude;
                return m > 1e-12 ? new Vec3d(x / m, y / m, z / m) : Zero;
            }
        }

        public static double Dot(in Vec3d a, in Vec3d b) => a.x * b.x + a.y * b.y + a.z * b.z;

        /// <summary>Algebraic cross product. Handedness follows whichever frame the inputs are in.</summary>
        public static Vec3d Cross(in Vec3d a, in Vec3d b) => new Vec3d(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);

        public static Vec3d Lerp(in Vec3d a, in Vec3d b, double t) => new Vec3d(
            a.x + (b.x - a.x) * t,
            a.y + (b.y - a.y) * t,
            a.z + (b.z - a.z) * t);

        public static double Distance(in Vec3d a, in Vec3d b) => (a - b).Magnitude;

        public static Vec3d operator +(Vec3d a, Vec3d b) => new Vec3d(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3d operator -(Vec3d a, Vec3d b) => new Vec3d(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3d operator -(Vec3d a) => new Vec3d(-a.x, -a.y, -a.z);
        public static Vec3d operator *(Vec3d a, double s) => new Vec3d(a.x * s, a.y * s, a.z * s);
        public static Vec3d operator *(double s, Vec3d a) => new Vec3d(a.x * s, a.y * s, a.z * s);
        public static Vec3d operator /(Vec3d a, double s) => new Vec3d(a.x / s, a.y / s, a.z / s);

        public bool IsFinite => !(double.IsNaN(x) || double.IsInfinity(x)
                               || double.IsNaN(y) || double.IsInfinity(y)
                               || double.IsNaN(z) || double.IsInfinity(z));

        public bool Equals(Vec3d other) => x == other.x && y == other.y && z == other.z;
        public override bool Equals(object obj) => obj is Vec3d other && Equals(other);
        public override int GetHashCode() => (x, y, z).GetHashCode();
        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4})";
    }
}
