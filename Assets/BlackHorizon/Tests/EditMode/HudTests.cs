using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The easy flight display: little of it, one thing at a time, never under a thumb, in the units of every day.</summary>
    public sealed class HudTests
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

        private static TouchControls Glass(in ScreenLayout screen, ControlScheme scheme, bool leftHanded)
        {
            var touch = new TouchControls(new ControlSettings { scheme = scheme, leftHanded = leftHanded }, 0.77) { Armed = true };
            touch.SetLayout(screen);
            touch.SetContext(onGround: false, gearDown: true);
            return touch;
        }

        private static HudFrame Frame(in ScreenLayout screen, IReadOnlyList<ControlWidget> widgets, bool full = false)
        {
            var velocity = new Vec3d(180, 20, 30);
            return new HudFrame
            {
                telemetry = new FlightTelemetry { heading = 0.4, calibratedKnots = 361, altitudeFt = 2900, radarAltitudeFt = 2700, loadFactor = 1, fuelFraction = 0.8 },
                position = new Vec3d(0, 0, -900),
                attitude = Quatd.Identity,
                velocity = velocity,
                view = new CameraView(new CameraPose { position = new Vec3d(-15, 0, -904), attitude = Quatd.Identity, fovDeg = 53 }, screen.width, screen.height),
                layout = screen,
                free = FreeSpace.Find(screen, widgets),
                full = full,
                opacity = 1,
                clarity = 0.7,
            };
        }

        private static VectorCanvas Draw(in HudFrame frame)
        {
            var canvas = new VectorCanvas(16384);
            new FlightDisplay { Words = new HudWords(TestData.Texts("es")) }.Draw(canvas, frame);
            return canvas;
        }

        private static IEnumerable<CanvasVertex> Vertices(VectorCanvas canvas) => canvas.Vertices.Take(canvas.VertexCount);

        private static bool Under(ControlWidget w, double x, double y, double margin = 0)
            => w.Visible && Math.Abs(x - w.X) < 0.5 * w.Width + margin && Math.Abs(y - w.Y) < 0.5 * w.Height + margin;

        [Test]
        public void The_easy_display_draws_much_less_than_the_full_one()
        {
            TouchControls touch = Glass(ScreenLayout.Phone, ControlScheme.Arcade, false);
            int easy = Draw(Frame(ScreenLayout.Phone, touch.Widgets)).VertexCount, full = Draw(Frame(ScreenLayout.Phone, touch.Widgets, full: true)).VertexCount;
            Assert.That(easy, Is.LessThan(0.5 * full), $"{easy} of {full}");
        }

        [Test]
        public void The_easy_display_counts_the_height_from_what_lies_below()
        {
            TouchControls touch = Glass(ScreenLayout.Phone, ControlScheme.Arcade, false);
            HudFrame frame = Frame(ScreenLayout.Phone, touch.Widgets);
            float[] Picture(double aboveSea, double aboveGround)
            {
                frame.telemetry.altitudeFt = aboveSea;
                frame.telemetry.radarAltitudeFt = aboveGround;
                return Vertices(Draw(frame)).SelectMany(v => new[] { v.x, v.y }).ToArray();
            }

            Assert.That(Picture(8000, 2700), Is.EqualTo(Picture(2700, 2700)), "the same over a mountain as over the sea");
            Assert.That(Picture(2700, 1200), Is.Not.EqualTo(Picture(2700, 2700)));
        }

        // In plain flight all of it stands in the top line, except the horizon and the marker of the flight path.
        [Test]
        public void Readings_and_corner_keep_clear_of_the_buttons([Values] ControlScheme scheme, [Values] bool leftHanded, [Range(0, 5)] int screen)
        {
            ScreenLayout layout = Screens[screen];
            TouchControls touch = Glass(layout, scheme, leftHanded);
            HudFrame frame = Frame(layout, touch.Widgets);
            frame.showHome = true;
            frame.home = new Vec3d(-20000, 3000, 0);
            foreach (CanvasVertex v in Vertices(Draw(frame)).Where(v => v.y > frame.free.readings - 26))
            {
                Assert.That(v.x, Is.InRange(layout.Left - 2, layout.Right + 2));
                Assert.That(v.y, Is.LessThan(layout.Top + 2));
                Assert.That(touch.Widgets.Where(w => Under(w, v.x, v.y)), Is.Empty, $"{v.x:0} {v.y:0}");
            }

            FreeSpace free = frame.free;
            for (double x = 0; x < 100; x += 4)
            {
                Assert.That(touch.Widgets.Where(w => Under(w, free.cornerX + free.side * x, free.cornerY + 6)), Is.Empty, "the corner is free");
            }
        }

        // The lessons of the guided flight. Three lines of them are as high as a button.
        [Test]
        public void There_is_room_for_a_message_that_covers_no_control([Values] ControlScheme scheme, [Values] bool leftHanded, [Range(0, 5)] int screen)
        {
            ScreenLayout layout = Screens[screen];
            TouchControls touch = Glass(layout, scheme, leftHanded);
            FreeSpace free = FreeSpace.Find(layout, touch.Widgets);
            Assert.That(free.messageRight - free.messageLeft, Is.GreaterThan(190));
            Assert.That(free.messageLeft, Is.GreaterThanOrEqualTo(layout.Left));
            Assert.That(free.messageRight, Is.LessThanOrEqualTo(layout.Right));
            // The advanced scheme fills the lower half of a phone. There it goes above the controls.
            Assert.That(free.messageBottom, Is.InRange(layout.Bottom, scheme == ControlScheme.Advanced ? 0.7 * layout.height : layout.CentreY));
            double x = 0.5 * (free.messageLeft + free.messageRight), half = 0.5 * (free.messageRight - free.messageLeft) - 1;
            Assert.That(free.Clear(x, free.messageBottom + 40, half, 39), Is.True);
            TestContext.WriteLine($"{free.messageLeft:0} to {free.messageRight:0} at {free.messageBottom:0}");
        }

        [Test]
        public void Only_the_most_urgent_warning_shows()
        {
            TouchControls touch = Glass(ScreenLayout.Phone, ControlScheme.VirtualStick, false);
            HudFrame frame = Frame(ScreenLayout.Phone, touch.Widgets);
            int Count(Warning warnings)
            {
                frame.warnings = warnings;
                return Draw(frame).VertexCount;
            }

            int none = Count(Warning.None), stall = Count(Warning.Stall);
            Assert.That(stall, Is.GreaterThan(none));
            Assert.That(Count(Warning.Stall | Warning.GearUp | Warning.Bingo), Is.EqualTo(stall));
            frame.full = true;
            Assert.That(Count(Warning.Stall | Warning.GearUp), Is.GreaterThan(Count(Warning.Stall)), "the full one lists them");
        }

        [Test]
        public void Transparency_spares_warnings_and_what_the_player_holds()
        {
            TouchControls touch = Glass(ScreenLayout.Phone, ControlScheme.Arcade, false);
            HudFrame frame = Frame(ScreenLayout.Phone, touch.Widgets);
            byte Strongest() => Vertices(Draw(frame)).Max(v => (byte)(v.color >> 24));
            frame.clarity = 1;
            byte solid = Strongest();
            frame.clarity = 1 - DisplaySettings.MostTransparent;
            byte light = Strongest();
            Assert.That(light, Is.LessThan(0.75 * solid));
            Assert.That(light, Is.GreaterThan(0.45 * solid), "it can still be read");
            frame.warnings = Warning.Stall;
            Assert.That(Strongest(), Is.GreaterThan(240));

            var view = new TouchControlsView { Words = new HudWords(TestData.Texts("es")) };
            double Weight()
            {
                var canvas = new VectorCanvas(16384);
                view.Draw(canvas, touch, default, WidgetId.None, 0, 1, 0.3);
                ControlWidget gear = touch.Find(WidgetId.Gear), brake = touch.Find(WidgetId.Brake);
                return Vertices(canvas).Where(v => Under(brake, v.x, v.y, 4) && !Under(gear, v.x, v.y, 4)).Average(v => (double)(v.color >> 24));
            }

            double idle = Weight();
            ControlWidget button = touch.Find(WidgetId.Brake);
            touch.TouchDown(1, button.X, button.Y);
            Assert.That(Weight(), Is.GreaterThan(1.3 * idle));
        }

        // Names, distances and arrows of the fight, wherever the target is and also when it aims at the player: never on a button.
        [Test]
        public void Marks_of_targets_never_lie_under_a_thumb([Values] bool leftHanded, [Values(0, 2, 4, 5)] int screen, [Values] bool cockpit, [Values] bool hostile)
        {
            ScreenLayout layout = Screens[screen];
            TouchControls touch = Glass(layout, ControlScheme.Arcade, leftHanded);
            HudFrame frame = Frame(layout, touch.Widgets);
            frame.cockpit = cockpit;
            // Straight ahead, where the circle lies between the thumbs. It is thin and says nothing that a button could hide.
            frame.velocity = new Vec3d(180, 0, 30);
            var display = new CombatDisplay { Words = new HudWords(TestData.Texts("es")) };
            var canvas = new VectorCanvas(16384);
            int warned = 0;
            for (double bearing = -175; bearing < 180; bearing += 5)
            {
                foreach (double distance in new[] { 1500.0, 2600, 6000 })
                {
                    double b = bearing * SimMath.Deg2Rad;
                    var place = new TargetSite(TargetKind.Launcher, distance * Math.Sin(b), distance * Math.Cos(b), 0);
                    var battle = new Battle(TestData.LoadWeapons(), new[] { place }, new FlatGround());
                    for (int i = 0; i < (hostile ? 20 : 1); i++)
                    {
                        battle.Update(new PlayerState
                        {
                            position = frame.position, velocity = frame.velocity, attitude = frame.attitude, height = 900, flying = true, peaceful = !hostile,
                        }, 1 / 60.0);
                    }

                    warned += battle.Danger.warning > 0 ? 1 : 0;
                    canvas.Clear();
                    display.Draw(canvas, frame, new CombatFrame { battle = battle, flying = true, seek = true });
                    foreach (CanvasVertex v in Vertices(canvas))
                    {
                        Assert.That(touch.Widgets.Where(w => w.Id != WidgetId.Throttle && Under(w, v.x, v.y, -4)), Is.Empty, $"{bearing} degrees, {distance} m: {v.x:0} {v.y:0}");
                        Assert.That(v.x, Is.InRange(-1f, (float)layout.width + 1), $"{bearing} degrees, {distance} m");
                        Assert.That(v.y, Is.InRange(-1f, (float)layout.height + 1), $"{bearing} degrees, {distance} m");
                    }
                }
            }

            Assert.That(warned, hostile ? Is.GreaterThan(72) : Is.EqualTo(0), "times that it aimed at the player");
        }

        // How the view of the bomb works, one line at a time: on the glass, on no control, and never across the words that say to dodge.
        [Test]
        public void Lines_about_the_bomb_keep_clear_of_everything_else([Values] ControlScheme scheme, [Values] bool leftHanded, [Range(0, 5)] int screen, [Values] bool hostile,
            [Values] bool moved)
        {
            ScreenLayout layout = Screens[screen];
            TouchControls touch = Glass(layout, scheme, leftHanded);
            HudFrame frame = Frame(layout, touch.Widgets);
            var ground = new FlatGround();
            var battle = new Battle(TestData.LoadWeapons(), new[] { new TargetSite(TargetKind.Launcher, 1500, 0, 0) }, ground);
            for (int i = 0; i < 20; i++)
            {
                battle.Update(new PlayerState
                {
                    position = frame.position, velocity = frame.velocity, attitude = frame.attitude, height = 900, flying = true, peaceful = !hostile, aiming = true,
                    marking = true,
                }, 1 / 60.0);
            }

            Assert.That(battle.Danger.Any, Is.EqualTo(hostile));
            foreach (string language in new[] { "en", "es" })
            {
                var display = new CombatDisplay { Words = new HudWords(TestData.Texts(language)) };
                CanvasVertex[] Picture(bool explain)
                {
                    var canvas = new VectorCanvas(16384);
                    display.Draw(canvas, frame, new CombatFrame
                    {
                        battle = battle, ground = ground, flying = true, aiming = true, explain = explain, moved = moved, tilt = scheme == ControlScheme.Gyroscope,
                    });
                    return Vertices(canvas).ToArray();
                }

                CanvasVertex[] without = Picture(false), with = Picture(true);
                int from = 0;
                while (from < without.Length && with[from].x == without[from].x && with[from].y == without[from].y)
                {
                    from++;
                }

                CanvasVertex[] lines = with.Skip(from).Take(with.Length - without.Length).ToArray();
                if (!hostile || scheme != ControlScheme.Advanced)
                {
                    Assert.That(lines, Is.Not.Empty, "only between the advanced controls there is no room for both");
                }

                foreach (CanvasVertex v in lines)
                {
                    Assert.That(touch.Widgets.Where(w => Under(w, v.x, v.y)), Is.Empty, $"{v.x:0} {v.y:0}");
                    Assert.That(v.x, Is.InRange(layout.Left, layout.Right));
                    Assert.That(v.y, hostile ? Is.LessThan(layout.CentreY + 0.235 * layout.height - 30) : Is.LessThan(frame.free.readings - 40));
                }
            }
        }

        [Test]
        public void Names_of_those_who_fly_side_by_side_stand_one_above_the_other()
        {
            TouchControls touch = Glass(ScreenLayout.Phone, ControlScheme.Arcade, false);
            HudFrame frame = Frame(ScreenLayout.Phone, touch.Widgets);
            var display = new CastDisplay();
            (float low, float high, int points) Names(params double[] east)
            {
                var canvas = new VectorCanvas(4096);
                display.Draw(canvas, frame, east.Select(y => new CastSign { position = new Vec3d(900, y, -900), name = "SLATE", health = -1 }).ToArray(), east.Length);
                return (Vertices(canvas).Min(v => v.y), Vertices(canvas).Max(v => v.y), canvas.VertexCount);
            }

            (float low, float high, int points) one = Names(0), apart = Names(-200, 200), close = Names(-8, 8), three = Names(-8, 0, 8), crowd = Names(-9, -3, 3, 9);
            Assert.That(apart.high, Is.EqualTo(one.high).Within(0.5), "there is room for both");
            Assert.That(close.high, Is.GreaterThan(one.high + 9));
            Assert.That(close.low, Is.EqualTo(one.low).Within(0.5), "the first one stays where it is");
            Assert.That(three.high, Is.GreaterThan(close.high + 9));
            Assert.That(crowd.points, Is.EqualTo(three.points), "a tower of names helps nobody");
        }

        [Test]
        public void Figures_follow_the_display()
        {
            TextTable es = TestData.Texts("es"), en = TestData.Texts("en");
            Assert.That(Figures.Speed(es, 285, everyday: true), Is.EqualTo("530 km/h"));
            Assert.That(Figures.Speed(es, 285, everyday: false), Is.EqualTo("285 nudos"));
            Assert.That(Figures.Height(es, 12000, everyday: true), Is.EqualTo("3.658 m"));
            Assert.That(Figures.Height(en, 12000, everyday: false), Is.EqualTo("12,000 ft"));
            Assert.That(Figures.Sinking(es, 480, everyday: true), Is.EqualTo("2,4 m/s"));
            Assert.That(Figures.Sinking(en, 1480, everyday: false), Is.EqualTo("1,480 ft/min"));
            var loss = new LossReport { cause = CrashCause.Terrain, knots = 300 };
            Assert.That(loss.Text(es), Does.Contain("560 km/h"));
            Assert.That(loss.Text(es, everyday: false), Does.Contain("300 nudos"));
        }

        [Test]
        public void Settings_without_a_display_get_the_easy_one()
        {
            var settings = new GameSettings { display = null };
            settings.Sanitise();
            Assert.That(settings.display.detail, Is.EqualTo(HudDetail.Simple));
            Assert.That(settings.display.Everyday, Is.True);
            settings.display.transparency = double.NaN;
            settings.display.detail = (HudDetail)9;
            settings.Sanitise();
            Assert.That(settings.display.transparency, Is.InRange(0.1, 0.5));
            Assert.That(settings.display.detail, Is.EqualTo(HudDetail.Simple));
            settings.display.transparency = 7;
            settings.Sanitise();
            Assert.That(settings.display.transparency, Is.EqualTo(DisplaySettings.MostTransparent));
        }

        // Parts that lie on top of each other would show as beads as soon as the line is half transparent.
        [Test]
        public void Parts_of_a_path_share_their_corners()
        {
            var canvas = new VectorCanvas();
            canvas.Path(new double[] { 0, 0, 40, 0, 40, 30, 10, 60 });
            Assert.That(canvas.VertexCount, Is.EqualTo(8), "two at each point");
            Assert.That(canvas.IndexCount, Is.EqualTo(18));
            canvas.Clear();
            canvas.Rect(0, 0, 40, 30);
            Assert.That(canvas.VertexCount, Is.EqualTo(8), "a closed path has no ends");
            Assert.That(canvas.IndexCount, Is.EqualTo(24));
            canvas.Clear();
            canvas.Path(new double[] { 0, 0, 40, 0, 0, 3 });
            Assert.That(canvas.VertexCount, Is.EqualTo(8), "where it turns back sharply both parts keep their own end");
            foreach (CanvasVertex v in Vertices(canvas))
            {
                Assert.That(v.x, Is.InRange(-5f, 45f));
            }

            canvas.Clear();
            canvas.Path(new double[] { 5, 5, 5, 5, 5, 5 });
            Assert.That(Vertices(canvas).All(v => Math.Abs(v.x - 5) < 5 && Math.Abs(v.y - 5) < 5), Is.True, "nothing but a dot");
        }

        [Test]
        public void Numbers_are_as_wide_as_they_say([Values(0, 7, 42, 660, 12345, -30)] int value)
        {
            var canvas = new VectorCanvas { Width = 0.01 };
            canvas.Number(value, 100, 0, 12);
            double wide = StrokeFont.MeasureNumber(value, 12);
            Assert.That(Vertices(canvas).Max(v => v.x), Is.InRange(100 + wide - 4, 100 + wide + VectorCanvas.Feather + 0.1));
            canvas.Clear();
            canvas.Number(value, 100, 0, 12, TextAlign.Right);
            Assert.That(Vertices(canvas).Max(v => v.x), Is.LessThan(100 + VectorCanvas.Feather + 0.1));
        }
    }
}
