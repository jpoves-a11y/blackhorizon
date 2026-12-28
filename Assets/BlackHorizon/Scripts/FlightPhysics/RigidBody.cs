namespace BlackHorizon.FlightPhysics
{
    /// <summary>Kinematic state. World axes are north-east-down in metres, body axes forward-right-down.</summary>
    public struct RigidState
    {
        public Vec3d position;
        public Vec3d velocity;
        public Quatd attitude;
        public Vec3d angularVelocity;

        public double Altitude => -position.z;
    }

    public struct MassProperties
    {
        public double mass;
        public double ixx;
        public double iyy;
        public double izz;
        public double ixz;
        /// <summary>Centre of gravity as a fraction of mean chord.</summary>
        public double cg;

        public static MassProperties From(MassConfig c, double fuelKg)
        {
            double share = c.fuelCapacityKg > 0 ? SimMath.Clamp01(fuelKg / c.fuelCapacityKg) : 0;
            MassProperties m;
            m.mass = c.emptyKg + fuelKg;
            m.ixx = c.ixx + c.fuelIxx * share;
            m.iyy = c.iyy + c.fuelIyy * share;
            m.izz = c.izz + c.fuelIzz * share;
            m.ixz = c.ixz;
            m.cg = SimMath.Lerp(c.cgEmpty, c.cgFull, share);
            return m;
        }

        /// <summary>
        /// Euler's equations for an airframe symmetric about its x-z plane, including the
        /// gyroscopic momentum of the engine spool along body x.
        /// </summary>
        public Vec3d AngularAcceleration(in Vec3d w, in Vec3d moment, double engineMomentum)
        {
            double hx = ixx * w.x - ixz * w.z + engineMomentum;
            double hy = iyy * w.y;
            double hz = izz * w.z - ixz * w.x;
            double l = moment.x - (w.y * hz - w.z * hy);
            double m = moment.y - (w.z * hx - w.x * hz);
            double n = moment.z - (w.x * hy - w.y * hx);
            double determinant = ixx * izz - ixz * ixz;
            return new Vec3d(
                (izz * l + ixz * n) / determinant,
                m / iyy,
                (ixz * l + ixx * n) / determinant);
        }
    }
}
