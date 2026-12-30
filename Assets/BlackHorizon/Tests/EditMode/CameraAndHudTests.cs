using System;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class CameraAndHudTests
    {
        private static CameraView View(Quatd attitude, double fov = 50) => new CameraView(
            new CameraPose { position = new Vec3d(10, 20, -30), attitude = attitude, fovDeg = fov }, 852, 393);

        [TestCase(426, 196.5)]
        [TestCase(12, 380)]
        [TestCase(840, 5)]
        public void Screen_point_to_ray_and_back(double x, double y)
        {
            CameraView view = View(Quatd.FromEuler(0.4, 0.2, -1.1));
            Assert.That(view.ProjectDirection(view.Ray(x, y), out double px, out double py), Is.True);
            Assert.That(px, Is.EqualTo(x).Within(1e-6));
            Assert.That(py, Is.EqualTo(y).Within(1e-6));
        }

        [Test]
        public void Right_and_up_appear_right_and_up_on_screen()
        {
            CameraView view = View(Quatd.Identity);
            view.ProjectDirection(new Vec3d(1, 0.1, -0.05), out double x, out double y);
            Assert.That(x, Is.GreaterThan(426));
            Assert.That(y, Is.GreaterThan(196.5));
            Assert.That(view.ProjectDirection(new Vec3d(-1, 0, 0), out _, out _), Is.False, "behind the camera");
            // The top edge of the picture is half the vertical field of view away.
            double edge = Math.Tan(25 * SimMath.Deg2Rad);
            view.ProjectDirection(new Vec3d(1, 0, -edge), out _, out y);
            Assert.That(y, Is.EqualTo(393).Within(1e-6));
        }

        [Test]
        public void Every_camera_stays_finite_and_above_ground_through_a_loop([Values] CameraMode mode)
        {
            var director = new CameraDirector();
            director.SetMode(mode);
            var ground = new FlatGround { Height = 100 };
            for (int i = 0; i < 600; i++)
            {
                double pitch = i * 2 * Math.PI / 600;
                Quatd attitude = Quatd.FromAxisAngle(new Vec3d(0, 1, 0), pitch);
                var subject = new CameraSubject
                {
                    position = new Vec3d(i * 3, 0, -103),
                    attitude = attitude,
                    velocity = attitude.Rotate(new Vec3d(180, 0, 0)),
                    loadFactor = 5, axialG = -1, shake = 1,
                    pilotEye = new Vec3d(3.95, 0, -1.18),
                    mark = new Vec3d(i * 3 + 700, 40, -100),
                    ground = ground,
                };
                director.Look(3, -2, i % 200 < 100);
                director.Update(subject, 1 / 60.0);
                CameraPose p = director.Pose;
                Assert.That(p.position.IsFinite && !double.IsNaN(p.attitude.w), Is.True);
                Assert.That(p.fovDeg, Is.InRange(4, 80));
                if (mode != CameraMode.Cockpit)
                {
                    Assert.That(-p.position.z, Is.GreaterThan(100.2));
                }
            }
        }

        [Test]
        public void The_menu_view_can_place_the_aircraft_beside_the_menu()
        {
            var director = new CameraDirector();
            director.SetMode(CameraMode.Orbit);
            director.Orbit.Aside = 0.2;
            var subject = new CameraSubject
            {
                position = new Vec3d(0, 0, -30), attitude = Quatd.Identity, ground = new FlatGround { Height = 28 },
            };
            for (int i = 0; i < 40; i++)
            {
                director.Update(subject, 1);
                var view = new CameraView(director.Pose, 852, 393);
                Assert.That(view.ProjectPoint(subject.position, out double x, out double y), Is.True);
                Assert.That(x, Is.InRange(500, 680));
                Assert.That(y, Is.InRange(150, 250));
            }
        }

        [Test]
        public void Lines_are_clipped_to_the_glass()
        {
            var canvas = new VectorCanvas();
            double[] x = { 0, 10, 10, 0 }, y = { 0, 0, 10, 10 };
            canvas.Width = 0.01;
            canvas.SetClip(x, y, 4);
            canvas.Line(-50, 5, 50, 5);
            Assert.That(canvas.VertexCount, Is.EqualTo(4));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(canvas.Vertices[i].x, Is.InRange(-0.1f, 10.1f));
            }

            canvas.Line(-50, 20, 50, 20);
            canvas.Line(20, -5, 20, 50);
            Assert.That(canvas.VertexCount, Is.EqualTo(4), "nothing outside is drawn");
            canvas.Clear();
            canvas.Line(-50, 20, 50, 20);
            Assert.That(canvas.VertexCount, Is.EqualTo(4), "clearing also removes the clip region");
        }

        private static HudFrame Frame(bool cockpit, Warning warnings)
        {
            Quatd attitude = Quatd.FromEuler(0.3, 0.1, 1.0);
            var position = new Vec3d(-6000, 200, -500);
            Vec3d eye = position + attitude.Rotate(new Vec3d(3.95, 0, -1.18));
            return new HudFrame
            {
                telemetry = new FlightTelemetry
                {
                    roll = 0.3, pitch = 0.1, heading = 1, alpha = 0.1, loadFactor = 2.3, calibratedKnots = 312, trueKnots = 330,
                    mach = 0.55, altitudeFt = 1640, radarAltitudeFt = 900, verticalSpeedFpm = -1200, gearHandleDown = true, gear = 0.5,
                    fuelKg = 1200, fuelFraction = 0.4, surfaces = new SurfacePositions { speedBrake = 1 },
                },
                position = position,
                attitude = attitude,
                velocity = attitude.Rotate(new Vec3d(170, 2, 14)),
                view = new CameraView(new CameraPose { position = cockpit ? eye : position + new Vec3d(-10, -5, -4), attitude = attitude, fovDeg = 57 }, 852, 393),
                layout = ScreenLayout.Phone,
                free = FreeSpace.Find(ScreenLayout.Phone, new TouchControls(new ControlSettings(), 0.77).Widgets),
                cockpit = cockpit,
                combiner = new[]
                {
                    new Vec3d(4.57, -0.17, -1.04), new Vec3d(4.57, 0.17, -1.04), new Vec3d(4.57, 0.17, -1.27), new Vec3d(4.57, -0.17, -1.27),
                },
                warnings = warnings,
                runway = new RunwayGuide
                {
                    valid = true, name = "27", threshold = new Vec3d(0, 1500, -28), direction = new Vec3d(0, -1, 0), length = 3000,
                    width = 45, glidePathDeg = 3, aimDistance = 300,
                },
                showApproach = true, showTarget = true, target = new Vec3d(0.8, 0.6, 0),
                showWaypoint = true, waypoint = new Vec3d(3000, -8000, -160), waypointName = "LIGHTHOUSE",
                showHome = true, home = new Vec3d(9000, 4000, -30), showFuel = true,
                wheelBrakes = true, approachPower = true, time = 0.1, opacity = 1, clarity = 0.7,
            };
        }

        [Test]
        public void Flight_display_draws_without_garbage([Values] bool cockpit, [Values] bool full, [Values("en", "es")] string language)
        {
            var canvas = new VectorCanvas(16384);
            var display = new FlightDisplay { Words = new HudWords(TestData.Texts(language)) };
            HudFrame frame = Frame(cockpit, (Warning)0x3FF & ~Warning.PullUp);
            frame.full = full;
            frame.telemetry.fuelFraction = 0.2;
            display.Draw(canvas, frame);
            Assert.That(canvas.VertexCount, Is.GreaterThan(full ? 600 : 250));
            for (int i = 0; i < canvas.VertexCount; i++)
            {
                CanvasVertex v = canvas.Vertices[i];
                Assert.That(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.x) || float.IsInfinity(v.y), Is.False);
            }

            for (int i = 0; i < canvas.IndexCount; i++)
            {
                Assert.That(canvas.Indices[i], Is.InRange(0, canvas.VertexCount - 1));
            }

            canvas.Clear();
            long before = GC.GetAllocatedBytesForCurrentThread();
            display.Draw(canvas, frame);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        // The number, the word and the ring that closes: all of it inside the button, whatever there is to show.
        [Test]
        public void Weapon_buttons_show_what_is_left_and_what_comes_back([Values("en", "es")] string language)
        {
            var touch = new TouchControls(new ControlSettings(), 0.77);
            var view = new TouchControlsView { Words = new HudWords(TestData.Texts(language)) };
            var canvas = new VectorCanvas(16384);
            int Draw(bool armed)
            {
                touch.Armed = armed;
                touch.SetContext(onGround: false, gearDown: false);
                canvas.Clear();
                view.Draw(canvas, touch, default, WidgetId.None, 0, 1);
                return canvas.VertexCount;
            }

            ControlWidget[] weapons = { touch.Find(WidgetId.Cannon), touch.Find(WidgetId.Missile), touch.Find(WidgetId.Bomb), touch.Find(WidgetId.Flares) };
            int Show(int left, double refill)
            {
                foreach (ControlWidget w in weapons)
                {
                    touch.ShowStock(w.Id, left, refill);
                }

                int others = Draw(armed: false), count = Draw(armed: true);
                for (int i = others; i < count; i++)
                {
                    CanvasVertex v = canvas.Vertices[i];
                    double outside = weapons.Min(w => Math.Sqrt((v.x - w.X) * (v.x - w.X) + (v.y - w.Y) * (v.y - w.Y)) - w.Width / 2);
                    Assert.That(outside, Is.LessThan(4), $"{left} left");
                }

                return count - others;
            }

            int full = Show(4, 1);
            Assert.That(full, Is.GreaterThan(400));
            Assert.That(Show(3, 0.5), Is.GreaterThan(full), "a ring for what is on its way back");
            Assert.That(Show(0, 0.9), Is.GreaterThan(Show(0, 0.2)), "and it grows");
            Show(999, 1);
            canvas.Clear();
            long before = GC.GetAllocatedBytesForCurrentThread();
            view.Draw(canvas, touch, default, WidgetId.None, 0, 1);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Pages_stay_inside_their_screen([Values("en", "es")] string language)
        {
            var pages = new MfdPages { Words = new HudWords(TestData.Texts(language)) };
            HudFrame f = Frame(false, Warning.None);
            for (int page = 0; page < 3; page++)
            {
                var canvas = new VectorCanvas();
                if (page == 0) pages.Systems(canvas, f.telemetry, 3100);
                if (page == 1) pages.Navigation(canvas, f.telemetry, f.position, f.runway, 30);
                if (page == 2) pages.Attitude(canvas, f.telemetry);
                Assert.That(canvas.VertexCount, Is.GreaterThan(100));
                for (int i = 0; i < canvas.VertexCount; i++)
                {
                    Assert.That(canvas.Vertices[i].x, Is.InRange(-4f, 104f), $"page {page}");
                    Assert.That(canvas.Vertices[i].y, Is.InRange(-4f, 104f), $"page {page}");
                }
            }
        }

        private static WarningSystem Warn(AircraftConfig config, RigidState state, FlightTelemetry t, IGroundModel ground, double seconds)
        {
            var warnings = new WarningSystem(config);
            for (double s = 0; s < seconds; s += 1 / 60.0)
            {
                warnings.Update(state, t, ground, agile: false, falling: false, 1 / 60.0);
            }

            return warnings;
        }

        [Test]
        public void Pull_up_is_called_when_little_more_than_the_escape_is_left()
        {
            // A 45 degree dive at 400 knots: one second to react costs 145 m, a 5.5 g pull about 280 m.
            AircraftConfig config = TestData.LoadAircraft("kestrel");
            var ground = new FlatGround();
            var t = new FlightTelemetry { calibratedKnots = 400, radarAltitudeFt = 2000, engineRunning = true, fuelFraction = 0.5, loadFactor = 1 };
            var dive = new RigidState { position = new Vec3d(0, 0, -400), velocity = new Vec3d(145, 0, 145), attitude = Quatd.Identity };
            t.verticalSpeedFpm = -28500;
            Assert.That(Warn(config, dive, t, ground, 3).Primary, Is.EqualTo(Warning.PullUp));
            dive.position.z = -600;
            Assert.That(Warn(config, dive, t, ground, 3).Active, Is.EqualTo(Warning.None), "still room to recover");

            var level = new RigidState { position = new Vec3d(0, 0, -60), velocity = new Vec3d(205, 0, 0), attitude = Quatd.Identity };
            t.verticalSpeedFpm = 0;
            t.radarAltitudeFt = 200;
            Assert.That(Warn(config, level, t, ground, 3).Active, Is.EqualTo(Warning.None));
        }

        [Test]
        public void Landing_without_wheels_is_called_out()
        {
            AircraftConfig config = TestData.LoadAircraft("kestrel");
            var t = new FlightTelemetry
            {
                calibratedKnots = 150, radarAltitudeFt = 500, verticalSpeedFpm = -750, engineRunning = true, fuelFraction = 0.5, throttle = 0.2, loadFactor = 1,
            };
            var state = new RigidState { position = new Vec3d(0, 0, -152), velocity = new Vec3d(77, 0, 3.8), attitude = Quatd.Identity };
            Assert.That(Warn(config, state, t, new FlatGround(), 4).Is(Warning.GearUp), Is.True);
            t.gearHandleDown = true;
            Assert.That(Warn(config, state, t, new FlatGround(), 4).Active, Is.EqualTo(Warning.None));
        }
    }
}
