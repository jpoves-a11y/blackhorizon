using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace BlackHorizon.Tests
{
    public sealed class ViewTests
    {
        private const float Dashboard = 0.7f;

        /// <summary>
        /// Single precision rounds to a millimetre at 15 km. If a height like that gets into the matrices of the cockpit, its surfaces
        /// show through one another.
        /// </summary>
        [TestCase(0)]
        [TestCase(500)]
        [TestCase(15000)]
        public void Surfaces_in_the_cockpit_keep_their_order_at_any_height(double height)
        {
            View view = Look(height, out CameraPose pose);
            for (int i = 0; i < 400; i++)
            {
                var place = new Vec3d(Dashboard, -0.4 + 0.002 * i, 0.3 - 0.0007 * i);
                float front = Depth(view, pose, place), back = Depth(view, pose, place + new Vec3d(0.001, 0, 0));
                Assert.That(front, Is.GreaterThan(back), $"place {i}: the nearer surface has the greater depth");
            }
        }

        [Test]
        public void A_mirrored_view_sees_the_mirror_image()
        {
            View view = Look(300, out _), mirrored = new View();
            mirrored.SetMirrored(view, 28, 1024, 472);
            var place = new Vec3d(460, -1100, -75);
            Vector3 image = mirrored.FromEye(place), original = view.FromEye(new Vec3d(place.x, place.y, -2 * 28 - place.z));
            Assert.That((image - new Vector3(original.x, -original.y, original.z)).magnitude, Is.LessThan(1e-4f));
        }

        private static View Look(double height, out CameraPose pose)
        {
            pose = new CameraPose { position = new Vec3d(310.7, -911.3, -height), attitude = Quatd.FromEuler(0.4, 0.2, 1.1), fovDeg = 62 };
            var view = new View();
            view.Set(pose, new Vec3d(512, -1024, 0), 5, 2048, 944, 852f / 393);
            return view;
        }

        /// <param name="place">Metres ahead, right and down from the eye.</param>
        private static float Depth(View view, in CameraPose pose, in Vec3d place)
        {
            Vector3 v = view.FromEye(pose.position + pose.attitude.Rotate(place));
            Vector4 clip = view.CockpitProjection * new Vector4(v.x, v.y, v.z, 1);
            return clip.z / clip.w;
        }
    }
}
