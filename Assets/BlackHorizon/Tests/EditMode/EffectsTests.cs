using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class EffectsTests
    {
        private const double Frame = 1.0 / 60;

        [Test]
        public void Puffs_stay_within_their_pool_and_are_sorted_from_far_to_near()
        {
            var field = new PuffField();
            var output = new PuffInstance[PuffField.Capacity];
            for (int i = 0; i < 1000; i++)
            {
                field.Emit((PuffKind)(i % 7), field.Scatter(100), field.Scatter(10));
                field.Update(new Vec3d(3, 0, 0), Frame);
            }

            int count = field.Write(output, Vec3d.Zero, new Vec3d(50, 0, 0));
            Assert.That(count, Is.InRange(50, PuffField.Capacity));
            float last = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                PuffInstance p = output[i];
                float distance = p.x * p.x + p.y * p.y + (p.z - 50) * (p.z - 50);
                Assert.That(distance, Is.LessThanOrEqualTo(last * 1.0001f));
                Assert.That(p.size, Is.GreaterThan(0));
                Assert.That(p.alpha, Is.InRange(0, 1));
                last = distance;
            }

            for (int i = 0; i < 60 * 15; i++)
            {
                field.Update(Vec3d.Zero, Frame);
            }

            Assert.That(field.Write(output, Vec3d.Zero, Vec3d.Zero), Is.Zero, "everything fades in the end");
        }

        [Test]
        public void Smoke_drifts_with_the_wind()
        {
            var field = new PuffField();
            field.Emit(PuffKind.Smoke, Vec3d.Zero, Vec3d.Zero);
            for (int i = 0; i < 120; i++)
            {
                field.Update(new Vec3d(8, 0, 0), Frame);
            }

            var output = new PuffInstance[PuffField.Capacity];
            field.Write(output, Vec3d.Zero, Vec3d.Zero);
            Assert.That(output[0].z, Is.InRange(5, 16), "blown north");
            Assert.That(output[0].y, Is.GreaterThan(4), "and rising");
        }

        [Test]
        public void A_trail_hangs_in_the_air_behind_the_wing_and_leaves_a_gap_when_it_stops()
        {
            var trail = new RibbonTrail(64, 5, 2, 0.1, 1);
            var output = new RibbonVertex[trail.MaxVertices];
            double north = 0;
            void Fly(double seconds, double strength)
            {
                for (double t = 0; t < seconds; t += Frame)
                {
                    north += 200 * Frame;
                    trail.Update(new Vec3d(north, 0, -100), strength, Vec3d.Zero, Frame);
                }
            }

            var camera = new Vec3d(0, -300, -100);
            Fly(1, 0);
            Assert.That(trail.Write(output, 0, Vec3d.Zero, camera), Is.Zero);
            Fly(0.5, 1);
            double firstEnd = north;
            Fly(0.4, 0);
            double secondStart = north;
            Fly(0.4, 1);
            int count = trail.Write(output, 0, Vec3d.Zero, camera);
            Assert.That(count, Is.InRange(20, trail.MaxVertices));
            for (int i = 0; i < count; i++)
            {
                RibbonVertex v = output[i];
                Assert.That(v.y, Is.EqualTo(100).Within(0.6));
                if (v.z > firstEnd + 8 && v.z < secondStart - 8)
                {
                    Assert.That(v.alpha, Is.Zero, "nothing in the gap");
                }
            }

            Assert.That(output[0].alpha, Is.GreaterThan(0.9), "strongest at the wing");
            Fly(4, 0);
            Assert.That(trail.Write(output, 0, Vec3d.Zero, camera), Is.Zero);
        }

        [Test]
        public void Effects_allocate_nothing_in_flight()
        {
            var director = new EffectsDirector();
            var strengths = new AirframeEffects();
            var puffs = new PuffInstance[PuffField.Capacity];
            var trails = new RibbonVertex[EffectsDirector.MaxTrailVertices];
            var counts = new int[3];
            var frame = new EffectsFrame { attitude = Quatd.Identity, velocity = new Vec3d(100, 0, 0), wetness = 1 };
            frame.telemetry.weightOnWheels = true;
            frame.telemetry.groundSpeedKnots = 120;
            director.Crash(Vec3d.Zero, new Vec3d(80, 0, 10), 0, false);
            void Step()
            {
                frame.position += frame.velocity * Frame;
                director.Update(frame, strengths, Frame);
                director.Puffs.Write(puffs, Vec3d.Zero, Vec3d.Zero);
                director.WriteTrails(trails, counts, Vec3d.Zero, Vec3d.Zero);
            }

            Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 120; i++)
            {
                Step();
            }

            long used = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(used, Is.Zero);
            Assert.That(director.Puffs.Count, Is.GreaterThan(30));
        }

        [Test]
        public void Drawing_stays_close_to_the_origin_however_far_the_aircraft_flies()
        {
            var origin = new RenderOrigin();
            int jumps = 0;
            for (double d = 0; d < 30000; d += 7)
            {
                var position = new Vec3d(d, -0.6 * d, -500);
                jumps += origin.Follow(position) ? 1 : 0;
                Assert.That(Math.Abs(position.x - origin.Value.x), Is.LessThanOrEqualTo(1024));
                Assert.That(Math.Abs(position.y - origin.Value.y), Is.LessThanOrEqualTo(1024));
                Assert.That(origin.Value.x % 512, Is.Zero);
            }

            Assert.That(jumps, Is.InRange(20, 60));
        }

        [Test]
        public void Every_lamp_is_described_and_the_path_indicators_face_the_approach()
        {
            LampInstance[] lamps = LampTable.Build(new CalderCoast());
            Assert.That(lamps.Length, Is.GreaterThan(400));
            Assert.That(lamps.All(l => l.radius > 0 && l.y > 5 && l.r + l.g + l.b > 1), Is.True);
            List<LampInstance> papi = lamps.Where(l => l.mode == (float)LampMode.PathIndicator).ToList();
            Assert.That(papi.Count, Is.EqualTo(8));
            foreach (LampInstance l in papi)
            {
                Assert.That(Math.Sin(l.heading) * l.x, Is.GreaterThan(0), "shines away from the runway centre");
                Assert.That(l.phase, Is.InRange(2.4, 3.6));
            }

            Assert.That(lamps.Count(l => l.mode == (float)LampMode.Rotating), Is.EqualTo(1 + AirfieldLayout.Lighthouses.GetLength(0)));
        }

        [Test]
        public void The_sea_is_a_closed_disc_facing_up()
        {
            OceanGrid.Build(out float[] p, out int[] indices);
            double area = 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i] * 3, b = indices[i + 1] * 3, c = indices[i + 2] * 3;
                double ux = p[b] - p[a], uz = p[b + 2] - p[a + 2], vx = p[c] - p[a], vz = p[c + 2] - p[a + 2];
                double up = uz * vx - ux * vz;
                Assert.That(up, Is.GreaterThan(0), $"triangle {i / 3}");
                area += up / 2;
            }

            double circle = Math.PI * OceanGrid.OuterRadius * OceanGrid.OuterRadius;
            Assert.That(area, Is.EqualTo(circle).Within(0.01 * circle), "no holes, no overlaps");
        }

        [Test]
        public void A_crash_leaves_a_burning_wreck_on_land_and_none_at_sea()
        {
            int Alive(bool water)
            {
                var director = new EffectsDirector();
                director.Crash(new Vec3d(0, 0, -30), new Vec3d(90, 0, 20), 30, water);
                var frame = new EffectsFrame { attitude = Quatd.Identity, crashed = true };
                for (int i = 0; i < 60 * 12; i++)
                {
                    director.Update(frame, new AirframeEffects(), Frame);
                }

                return director.Puffs.Write(new PuffInstance[PuffField.Capacity], Vec3d.Zero, Vec3d.Zero);
            }

            Assert.That(Alive(water: false), Is.GreaterThan(20));
            Assert.That(Alive(water: true), Is.Zero);
        }

        /// <summary>A graphics chip whose frame time is a fixed part plus a part that grows with the pixels, behind a 60 Hz display.</summary>
        private static double FrameTime(QualityGovernor g, double fixedMs, double pixelMs)
        {
            double work = fixedMs * (1 - 0.12 * g.Reduction) + pixelMs * g.Scale * g.Scale;
            return Math.Max(1000.0 / g.TargetFps, work);
        }

        [TestCase(3, 6, 1.0, 1.0, TestName = "Fast device keeps full resolution")]
        [TestCase(4, 20, 0.70, 0.84, TestName = "Slow device settles just below the limit")]
        [TestCase(12, 14, 0.6, 0.66, TestName = "Very slow device goes to the lowest resolution")]
        public void The_governor_finds_a_resolution_that_holds_the_frame_rate(double fixedMs, double pixelMs, double low, double high)
        {
            var governor = new QualityGovernor();
            governor.Configure(60, 0.6, 1);
            double time = 0;
            while (time < 90000)
            {
                double ms = FrameTime(governor, fixedMs, pixelMs);
                governor.Report(ms);
                time += ms;
            }

            int changes = 0, slow = 0, frames = 0;
            while (time < 150000)
            {
                double ms = FrameTime(governor, fixedMs, pixelMs);
                changes += governor.Report(ms) ? 1 : 0;
                slow += ms > 1000.0 / 60 * 1.1 ? 1 : 0;
                frames++;
                time += ms;
            }

            Assert.That(governor.Scale, Is.InRange(low, high));
            Assert.That(changes, Is.LessThanOrEqualTo(4), "the picture does not pump");
            Assert.That(slow / (double)frames, Is.LessThan(0.05));
        }

        [Test]
        public void Heat_lowers_the_resolution_before_the_system_slows_the_device_down()
        {
            var governor = new QualityGovernor();
            governor.Configure(60, 0.6, 1);
            for (int i = 0; i < 120; i++)
            {
                governor.Report(16.6, ThermalState.Serious);
            }

            Assert.That(governor.Scale, Is.EqualTo(0.8).Within(1e-9));
            for (int i = 0; i < 120; i++)
            {
                governor.Report(16.6, ThermalState.Critical);
            }

            Assert.That(governor.Scale, Is.EqualTo(0.6).Within(1e-9));
        }

        [Test]
        public void A_session_leaves_spray_on_a_wet_runway()
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Advanced }, new PilotLog());
            session.Model = TestData.LoadRig("kestrel");
            session.SetLayout(ScreenLayout.Phone);
            session.Begin(new FlightPlan { start = StartPoint.Runway, hour = 12, weather = WeatherKind.AfterRain });
            var pilot = new SyntheticPilot(session);
            pilot.FlyUntil(() => pilot.See.groundSpeedKnots > 110, 30, () => pilot.Throttle(1));
            var output = new PuffInstance[PuffField.Capacity];
            int count = session.Trails.Puffs.Write(output, session.Position, session.Position);
            Assert.That(count, Is.GreaterThan(10));
            Assert.That(output.Take(count).All(p => p.shade > 0.9f), Is.True, "water, not smoke");
            Assert.That(session.CloudDrift.Magnitude, Is.GreaterThan(50));
        }
    }
}
