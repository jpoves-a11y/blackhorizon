using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The map in the corner: where it stands, and that it tells the truth.</summary>
    public sealed class MiniMapTests
    {
        private static readonly ScreenLayout[] Screens =
        {
            ScreenLayout.Phone,
            new ScreenLayout { width = 844, height = 390, insetLeft = 47, insetRight = 47, insetBottom = 21 },
            new ScreenLayout { width = 667, height = 375 },
            new ScreenLayout { width = 956, height = 440, insetLeft = 62, insetRight = 62, insetBottom = 21 },
            new ScreenLayout { width = 1180, height = 820, insetTop = 24, insetBottom = 20 },
            new ScreenLayout { width = 390, height = 844, insetTop = 47, insetBottom = 34 },
        };

        private static readonly CalderCoast Coast = new CalderCoast();

        private static TouchControls Glass(in ScreenLayout screen, ControlScheme scheme, bool leftHanded)
        {
            var touch = new TouchControls(new ControlSettings { scheme = scheme, leftHanded = leftHanded }, 0.77) { Armed = true };
            touch.SetLayout(screen);
            touch.SetContext(onGround: false, gearDown: true);
            return touch;
        }

        private static HudFrame Frame(Vec3d position, double heading, in ScreenLayout screen, IReadOnlyList<ControlWidget> widgets) => new HudFrame
        {
            telemetry = new FlightTelemetry { heading = heading, calibratedKnots = 361, altitudeFt = 2900, radarAltitudeFt = 2700, loadFactor = 1, fuelFraction = 0.8 },
            position = position,
            attitude = Quatd.Identity,
            velocity = new Vec3d(180, 0, 0),
            view = new CameraView(new CameraPose { position = position, attitude = Quatd.Identity, fovDeg = 53 }, screen.width, screen.height),
            layout = screen,
            free = FreeSpace.Find(screen, widgets),
            home = position,
            opacity = 1,
            clarity = 0.7,
        };

        private static HudFrame Frame(Vec3d position, double heading) => Frame(position, heading, ScreenLayout.Phone,
            Glass(ScreenLayout.Phone, ControlScheme.Arcade, false).Widgets);

        private static VectorCanvas Draw(in HudFrame frame, params CastSign[] cast)
        {
            var canvas = new VectorCanvas(16384);
            new MiniMap(Coast.Shore).Draw(canvas, frame, new MapFrame { cast = cast, castCount = cast.Length });
            return canvas;
        }

        private static IEnumerable<CanvasVertex> Vertices(VectorCanvas canvas) => canvas.Vertices.Take(canvas.VertexCount);

        private static IEnumerable<CanvasVertex> Painted(VectorCanvas canvas, uint color) => Vertices(canvas).Where(v => (v.color & 0xFFFFFF) == (color & 0xFFFFFF));

        // The middle of everything in one colour, seen from the middle of the map.
        private static (double x, double y) Middle(VectorCanvas canvas, uint color, in FreeSpace free)
        {
            CanvasVertex[] all = Painted(canvas, color).ToArray();
            Assert.That(all, Is.Not.Empty);
            return (all.Average(v => v.x) - free.mapX, all.Average(v => v.y) - free.mapY);
        }

        [Test]
        public void The_map_stands_in_a_corner_of_its_own([Values] ControlScheme scheme, [Values] bool leftHanded, [Range(0, 5)] int screen)
        {
            ScreenLayout layout = Screens[screen];
            TouchControls touch = Glass(layout, scheme, leftHanded);
            HudFrame frame = Frame(new Vec3d(4200, -9000, -900), 2.2, layout, touch.Widgets);
            frame.showWaypoint = true;
            frame.waypoint = new Vec3d(-20000, 3000, 0);
            FreeSpace free = frame.free;
            Assert.That(free.side, Is.EqualTo(leftHanded ? -1 : 1), "where pause is not");
            Assert.That(free.mapX, leftHanded ? Is.GreaterThan(layout.CentreX) : Is.LessThan(layout.CentreX));
            Assert.That(free.mapY, Is.GreaterThan(layout.Top - 0.35 * layout.height), "at the top");
            foreach (CanvasVertex v in Vertices(Draw(frame)))
            {
                Assert.That(Math.Sqrt(Math.Pow(v.x - free.mapX, 2) + Math.Pow(v.y - free.mapY, 2)), Is.LessThan(free.mapRadius + 3.5));
                Assert.That(v.x, Is.InRange(layout.Left, layout.Right));
                Assert.That(v.y, Is.LessThan(layout.Top));
                Assert.That(touch.Widgets.Where(w => w.Visible && Math.Abs(v.x - w.X) < 0.5 * w.Width && Math.Abs(v.y - w.Y) < 0.5 * w.Height), Is.Empty, $"{v.x:0} {v.y:0}");
            }

            // Nor do the readings, or what stands below the map.
            var canvas = new VectorCanvas(16384);
            frame.showWaypoint = false;
            new FlightDisplay { Words = new HudWords(TestData.Texts("es")) }.Draw(canvas, frame);
            foreach (CanvasVertex v in Vertices(canvas))
            {
                Assert.That(Math.Sqrt(Math.Pow(v.x - free.mapX, 2) + Math.Pow(v.y - free.mapY, 2)), Is.GreaterThan(free.mapRadius + 3), $"{v.x:0} {v.y:0}");
            }

            Assert.That(free.cornerY + 12, Is.LessThan(free.mapY - free.mapRadius - 3));
            Assert.That(free.cornerY - 44, Is.GreaterThan(layout.Bottom + 150), "above the thumb");
        }

        [Test]
        public void Ahead_is_up_and_right_is_right([Values(0, 0.9, 2.5, -2.0)] double heading, [Values(0, 90, 180, 270)] int turned)
        {
            HudFrame frame = Frame(new Vec3d(3000, -6000, -900), heading);
            double bearing = heading + turned * SimMath.Deg2Rad;
            var sign = new CastSign { position = frame.position + new Vec3d(Math.Cos(bearing), Math.Sin(bearing), 0) * (0.5 * MiniMap.Reach), health = -1, heading = heading };
            (double x, double y) = Middle(Draw(frame, sign), HudPalette.Accent, frame.free);
            double half = 0.5 * frame.free.mapRadius;
            Assert.That(x, Is.EqualTo(half * Math.Sin(turned * SimMath.Deg2Rad)).Within(2));
            Assert.That(y, Is.EqualTo(half * Math.Cos(turned * SimMath.Deg2Rad)).Within(2));
        }

        [Test]
        public void A_goal_far_away_waits_on_the_rim_where_it_lies()
        {
            HudFrame frame = Frame(new Vec3d(0, -6000, -900), 0);
            frame.showWaypoint = true;
            frame.waypoint = frame.position + new Vec3d(0, 30000, 0);
            (double x, double y) = Middle(Draw(frame), HudPalette.Accent, frame.free);
            Assert.That(x, Is.InRange(0.75 * frame.free.mapRadius, frame.free.mapRadius));
            Assert.That(y, Is.EqualTo(0).Within(1));
        }

        [Test]
        public void Somebody_beside_the_player_is_not_hidden_under_the_player()
        {
            HudFrame frame = Frame(new Vec3d(0, -6000, -900), 0);
            var mate = new CastSign { position = frame.position + new Vec3d(-5, 60, 0), health = -1 };
            (double x, double y) = Middle(Draw(frame, mate), HudPalette.Accent, frame.free);
            Assert.That(Math.Sqrt(x * x + y * y), Is.GreaterThan(7));
        }

        // Green on the map is land that one can land on, and the rest is water: looked at in many places of the map, far apart.
        [Test]
        public void Land_on_the_map_is_land_in_the_world([Values(0, 1, 2, 3, 4)] int place, [Values(0.3, 3.9)] double heading)
        {
            double[,] places = { { 0, 0 }, { 2900, -8250 }, { 8450, 3600 }, { -6000, -29000 }, { -4700, -11000 } };
            HudFrame frame = Frame(new Vec3d(places[place, 0], places[place, 1], -900), heading);
            FreeSpace free = frame.free;
            VectorCanvas canvas = Draw(frame);
            uint land = Vertices(canvas).Skip(29).Select(v => v.color).DefaultIfEmpty().First();
            var triangles = new List<(CanvasVertex a, CanvasVertex b, CanvasVertex c)>();
            for (int i = 0; i < canvas.IndexCount; i += 3)
            {
                CanvasVertex a = canvas.Vertices[canvas.Indices[i]], b = canvas.Vertices[canvas.Indices[i + 1]], c = canvas.Vertices[canvas.Indices[i + 2]];
                if (a.color == land && a.half > 100 && b.half > 100 && c.half > 100)
                {
                    triangles.Add((a, b, c));
                }
            }

            bool Covered(double x, double y) => triangles.Any(t =>
            {
                double Turn(CanvasVertex p, CanvasVertex q) => (q.x - p.x) * (y - p.y) - (q.y - p.y) * (x - p.x);
                double u = Turn(t.a, t.b), v = Turn(t.b, t.c), w = Turn(t.c, t.a);
                return u >= 0 && v >= 0 && w >= 0 || u <= 0 && v <= 0 && w <= 0;
            });

            int right = 0, all = 0;
            double scale = MiniMap.Reach / free.mapRadius;
            for (double x = -free.mapRadius; x < free.mapRadius; x += 1.7)
            {
                for (double y = -free.mapRadius; y < free.mapRadius; y += 1.7)
                {
                    if (x * x + y * y < Math.Pow(free.mapRadius - 1, 2))
                    {
                        double ahead = y * scale, aside = x * scale;
                        double north = frame.position.x + ahead * Math.Cos(heading) - aside * Math.Sin(heading);
                        double east = frame.position.y + ahead * Math.Sin(heading) + aside * Math.Cos(heading);
                        all++;
                        right += Coast.Height(north, east) > 0 == Covered(free.mapX + x, free.mapY + y) ? 1 : 0;
                    }
                }
            }

            TestContext.WriteLine($"{right} of {all}, {triangles.Count} triangles, {canvas.VertexCount} corners");
            Assert.That(right, Is.GreaterThan(0.95 * all));
            Assert.That(canvas.VertexCount, Is.LessThan(5000));
        }

        [Test]
        public void The_shore_lies_where_the_ground_comes_out_of_the_water()
        {
            var random = new Random(7);
            for (int i = 0; i < 4000; i++)
            {
                double north = random.NextDouble() * 60000 - 30000, east = random.NextDouble() * 60000 - 32000;
                Assert.That(Coast.Shore(north, east) > 0, Is.EqualTo(Coast.Height(north, east) > 0), $"{north:0} {east:0}");
            }
        }

        [Test]
        public void The_map_needs_no_memory_while_one_flies()
        {
            HudFrame frame = Frame(new Vec3d(3000, -6000, -900), 0.4);
            frame.showWaypoint = true;
            var canvas = new VectorCanvas(16384);
            var map = new MiniMap(Coast.Shore);
            var signs = new[] { new CastSign { position = new Vec3d(4000, -5000, -800), health = -1 } };
            map.Draw(canvas, frame, new MapFrame { cast = signs, castCount = 1 });
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
            {
                canvas.Clear();
                frame.position += new Vec3d(40, 25, 0);
                frame.telemetry.heading += 0.02;
                map.Draw(canvas, frame, new MapFrame { cast = signs, castCount = 1 });
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
