namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Conversions from the simulation's axes to those of a renderer. World: north-east-down to
    /// (east, up, north). Body: forward-right-down to (right, up, forward).
    /// The only place where axes and handedness are swapped.
    /// </summary>
    public static class FrameConversion
    {
        /// <summary>Left-handed, y up, z forward: Unity.</summary>
        public static void ToUnity(in Vec3d v, out float x, out float y, out float z)
        {
            x = (float)v.y;
            y = (float)-v.z;
            z = (float)v.x;
        }

        public static void ToUnity(in Quatd q, out float x, out float y, out float z, out float w)
        {
            x = (float)-q.y;
            y = (float)q.z;
            z = (float)-q.x;
            w = (float)q.w;
        }

        public static Vec3d FromUnity(double x, double y, double z) => new Vec3d(z, x, -y);

        /// <summary>Right-handed, y up, z backward: glTF viewers and most web renderers.</summary>
        public static void ToRightHanded(in Vec3d v, out float x, out float y, out float z)
        {
            x = (float)v.y;
            y = (float)-v.z;
            z = (float)-v.x;
        }

        public static void ToRightHanded(in Quatd q, out float x, out float y, out float z, out float w)
        {
            x = (float)q.y;
            y = (float)-q.z;
            z = (float)-q.x;
            w = (float)q.w;
        }
    }
}
