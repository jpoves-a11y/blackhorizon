using System;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class RigidBodyTests
    {
        [Test]
        public void Euler_RoundTripsThroughQuaternion()
        {
            foreach (double roll in new[] { -2.5, -0.4, 0, 1.2, 3.0 })
            foreach (double pitch in new[] { -1.4, -0.3, 0, 0.7, 1.4 })
            foreach (double yaw in new[] { -3.0, -1.0, 0, 2.0 })
            {
                Quatd.FromEuler(roll, pitch, yaw).ToEuler(out double r, out double p, out double y);
                Assert.That(r, Is.EqualTo(roll).Within(1e-9));
                Assert.That(p, Is.EqualTo(pitch).Within(1e-9));
                Assert.That(y, Is.EqualTo(yaw).Within(1e-9));
            }
        }

        [Test]
        public void Attitude_FollowsAerospaceSignConventions()
        {
            Vec3d nose = new Vec3d(1, 0, 0), rightWing = new Vec3d(0, 1, 0);
            Assert.That(Quatd.FromEuler(0, 0.3, 0).Rotate(nose).z, Is.LessThan(0), "pitching up lifts the nose (down is positive)");
            Assert.That(Quatd.FromEuler(0.3, 0, 0).Rotate(rightWing).z, Is.GreaterThan(0), "rolling right drops the right wing");
            Assert.That(Quatd.FromEuler(0, 0, Math.PI / 2).Rotate(nose).y, Is.EqualTo(1).Within(1e-12), "heading 090 points east");
        }

        [Test]
        public void TorqueFreeTumble_ConservesAngularMomentumAndEnergy()
        {
            var m = new MassProperties { mass = 9300, ixx = 12875, iyy = 75674, izz = 85552, ixz = 1331 };
            Vec3d w = new Vec3d(2.0, 0.4, -0.3);
            Quatd q = Quatd.FromEuler(0.2, 0.1, 0.5);
            Vec3d h0 = q.Rotate(Momentum(m, w));
            double e0 = Vec3d.Dot(w, Momentum(m, w));
            const double Dt = 1.0 / 2000;
            for (int i = 0; i < 20000; i++)
            {
                Vec3d k1 = m.AngularAcceleration(w, Vec3d.Zero, 0);
                Vec3d mid = w + k1 * (Dt / 2);
                w += m.AngularAcceleration(mid, Vec3d.Zero, 0) * Dt;
                q = q.Integrate(mid, Dt);
            }

            Vec3d h1 = q.Rotate(Momentum(m, w));
            Assert.That((h1 - h0).Magnitude / h0.Magnitude, Is.LessThan(2e-3));
            Assert.That(Vec3d.Dot(w, Momentum(m, w)) / e0, Is.EqualTo(1).Within(1e-4));
        }

        private static Vec3d Momentum(in MassProperties m, in Vec3d w) => new Vec3d(
            m.ixx * w.x - m.ixz * w.z, m.iyy * w.y, m.izz * w.z - m.ixz * w.x);
    }
}
