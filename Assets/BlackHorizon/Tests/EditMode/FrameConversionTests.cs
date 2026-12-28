using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class FrameConversionTests
    {
        private static readonly Quatd Attitude = Quatd.FromEuler(0.7, -0.3, 2.1);

        // Standard quaternion rotation, valid in any right- or left-handed frame.
        private static void Rotate(float qx, float qy, float qz, float qw, ref float x, ref float y, ref float z)
        {
            float tx = 2 * (qy * z - qz * y), ty = 2 * (qz * x - qx * z), tz = 2 * (qx * y - qy * x);
            float rx = x + qw * tx + (qy * tz - qz * ty);
            float ry = y + qw * ty + (qz * tx - qx * tz);
            float rz = z + qw * tz + (qx * ty - qy * tx);
            x = rx;
            y = ry;
            z = rz;
        }

        [TestCase(1, 0, 0)]
        [TestCase(0, 1, 0)]
        [TestCase(0, 0, 1)]
        [TestCase(0.3, -2.0, 1.4)]
        public void Rotating_then_converting_equals_converting_then_rotating(double bx, double by, double bz)
        {
            var body = new Vec3d(bx, by, bz);
            Vec3d world = Attitude.Rotate(body);

            FrameConversion.ToUnity(world, out float ex, out float ey, out float ez);
            FrameConversion.ToUnity(body, out float x, out float y, out float z);
            FrameConversion.ToUnity(Attitude, out float qx, out float qy, out float qz, out float qw);
            Rotate(qx, qy, qz, qw, ref x, ref y, ref z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { ex, ey, ez }).Within(1e-5f), "Unity");

            FrameConversion.ToRightHanded(world, out ex, out ey, out ez);
            FrameConversion.ToRightHanded(body, out x, out y, out z);
            FrameConversion.ToRightHanded(Attitude, out qx, out qy, out qz, out qw);
            Rotate(qx, qy, qz, qw, ref x, ref y, ref z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { ex, ey, ez }).Within(1e-5f), "right-handed");
        }

        [Test]
        public void North_up_and_east_land_on_the_expected_axes()
        {
            FrameConversion.ToUnity(new Vec3d(1, 0, 0), out float x, out float y, out float z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { 0f, 0f, 1f }), "north is Unity's forward");
            FrameConversion.ToUnity(new Vec3d(0, 0, -1), out x, out y, out z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { 0f, 1f, 0f }), "up");
            Vec3d back = FrameConversion.FromUnity(3, 5, 7);
            FrameConversion.ToUnity(back, out x, out y, out z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { 3f, 5f, 7f }));
        }
    }
}
