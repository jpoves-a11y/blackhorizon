using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Unit quaternion rotating body-frame vectors into the world frame.
    /// The simulation works in the aerospace convention: world is north-east-down,
    /// body is forward-right-down, and Euler angles follow the yaw-pitch-roll sequence.
    /// </summary>
    [Serializable]
    public struct Quatd
    {
        public double w;
        public double x;
        public double y;
        public double z;

        public Quatd(double w, double x, double y, double z)
        {
            this.w = w;
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Quatd Identity => new Quatd(1, 0, 0, 0);

        public static Quatd FromEuler(double roll, double pitch, double yaw)
        {
            double cr = Math.Cos(roll * 0.5), sr = Math.Sin(roll * 0.5);
            double cp = Math.Cos(pitch * 0.5), sp = Math.Sin(pitch * 0.5);
            double cy = Math.Cos(yaw * 0.5), sy = Math.Sin(yaw * 0.5);
            return new Quatd(
                cr * cp * cy + sr * sp * sy,
                sr * cp * cy - cr * sp * sy,
                cr * sp * cy + sr * cp * sy,
                cr * cp * sy - sr * sp * cy);
        }

        public static Quatd FromAxisAngle(in Vec3d axis, double angle)
        {
            Vec3d n = axis.Normalized;
            double s = Math.Sin(angle * 0.5);
            return new Quatd(Math.Cos(angle * 0.5), n.x * s, n.y * s, n.z * s);
        }

        public void ToEuler(out double roll, out double pitch, out double yaw)
        {
            roll = Math.Atan2(2 * (w * x + y * z), 1 - 2 * (x * x + y * y));
            double sinPitch = 2 * (w * y - z * x);
            pitch = Math.Asin(sinPitch > 1 ? 1 : sinPitch < -1 ? -1 : sinPitch);
            yaw = Math.Atan2(2 * (w * z + x * y), 1 - 2 * (y * y + z * z));
        }

        public Quatd Conjugate => new Quatd(w, -x, -y, -z);

        public Quatd Normalized
        {
            get
            {
                double m = Math.Sqrt(w * w + x * x + y * y + z * z);
                return m > 1e-12 ? new Quatd(w / m, x / m, y / m, z / m) : Identity;
            }
        }

        /// <summary>Body to world.</summary>
        public Vec3d Rotate(in Vec3d v)
        {
            double tx = 2 * (y * v.z - z * v.y);
            double ty = 2 * (z * v.x - x * v.z);
            double tz = 2 * (x * v.y - y * v.x);
            return new Vec3d(
                v.x + w * tx + (y * tz - z * ty),
                v.y + w * ty + (z * tx - x * tz),
                v.z + w * tz + (x * ty - y * tx));
        }

        /// <summary>World to body.</summary>
        public Vec3d InverseRotate(in Vec3d v) => Conjugate.Rotate(v);

        /// <summary>Advances the attitude by a body-frame angular velocity held constant over dt.</summary>
        public Quatd Integrate(in Vec3d bodyRate, double dt)
        {
            double angle = bodyRate.Magnitude * dt;
            if (angle < 1e-12)
            {
                return this;
            }

            return (this * FromAxisAngle(bodyRate, angle)).Normalized;
        }

        public static Quatd Slerp(in Quatd a, in Quatd b, double t)
        {
            double dot = a.w * b.w + a.x * b.x + a.y * b.y + a.z * b.z;
            double sign = dot < 0 ? -1 : 1;
            dot *= sign;
            double wa, wb;
            if (dot > 0.9995)
            {
                wa = 1 - t;
                wb = t;
            }
            else
            {
                double theta = Math.Acos(dot);
                double s = Math.Sin(theta);
                wa = Math.Sin((1 - t) * theta) / s;
                wb = Math.Sin(t * theta) / s;
            }

            wb *= sign;
            return new Quatd(
                a.w * wa + b.w * wb,
                a.x * wa + b.x * wb,
                a.y * wa + b.y * wb,
                a.z * wa + b.z * wb).Normalized;
        }

        public static Quatd operator *(Quatd a, Quatd b) => new Quatd(
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z,
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w);

        public override string ToString() => $"({w:F5}; {x:F5}, {y:F5}, {z:F5})";
    }
}
