using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// What the arcade scheme promises: a joystick, quick turns that cost nothing, an aircraft that flies on the way it points when
    /// the joystick is let go, a landing that needs no hands, and, with the ground guard switched on, an aircraft nobody can lose.
    /// </summary>
    public sealed class ArcadeTests
    {
        private const double Gate = 0.77;
        private const double Frame = 1 / 60.0;

        private static readonly CalderCoast Terrain = new CalderCoast();

        private List<SessionEvent> _events;

        private (FlightSession session, SyntheticPilot pilot) Begin(StartPoint start, ControlScheme scheme = ControlScheme.Arcade,
            WeatherKind weather = WeatherKind.Clear, bool guard = false)
        {
            var controls = new ControlSettings { scheme = scheme, groundGuard = guard };
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), controls, new PilotLog(), Terrain);
            session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            session.EventRaised += _events.Add;
            session.Begin(new FlightPlan { start = start, hour = 9, weather = weather });
            return (session, new SyntheticPilot(session));
        }

        private bool Heard(SessionCue cue) => _events.Any(e => e.cue == cue);

        private static double Degrees(double radians) => radians * SimMath.Rad2Deg;

        // Puts the throttle where it stands for this speed and waits until the aircraft flies it, level.
        private static void Settle(FlightSession session, SyntheticPilot pilot, double knots)
        {
            session.Controls.Touch.Throttle.Set(CruiseControl.Lever(knots, Gate));
            pilot.FlyUntil(() => Math.Abs(pilot.See.gamma) < 0.03, 10, () => pilot.HoldPath(0, 0));
            pilot.LetGo();
            pilot.FlyUntil(() => false, 40, null);
            Assert.That(pilot.See.calibratedKnots, Is.EqualTo(knots).Within(12));
        }

        [Test]
        public void The_joystick_understands_an_inexact_thumb()
        {
            var settings = new ControlSettings();
            ArcadeDemand aside = ArcadeDemand.From(0.95, 0.2, settings, 0);
            Assert.That(aside.turn, Is.GreaterThan(0.9));
            Assert.That(aside.climb, Is.Zero, "nearly sideways means sideways");
            Assert.That(ArcadeDemand.From(0.9, 0.4, settings, 0).climb, Is.Zero, "all the more because the nose would stay there");
            ArcadeDemand down = ArcadeDemand.From(-0.2, 0.95, settings, 0);
            Assert.That(down.climb, Is.GreaterThan(0.9));
            Assert.That(down.turn, Is.Zero, "and nearly straight down means straight down");
            ArcadeDemand corner = ArcadeDemand.From(Math.Sqrt(0.5), Math.Sqrt(0.5), settings, 0);
            Assert.That(Math.Min(corner.turn, corner.climb), Is.EqualTo(1).Within(1e-9), "the rim is all the way in every direction");
            Assert.That(ArcadeDemand.From(0.05, -0.05, settings, 0).Steering, Is.False, "a resting thumb does nothing");
            Assert.That(ArcadeDemand.From(0.15, -0.5, settings, 1).turn, Is.GreaterThan(0.05), "on final a small correction counts as well");
        }

        [Test]
        public void A_turn_is_quick_and_costs_neither_height_nor_speed([Values(220, 300, 400, 550)] double knots, [Values(-1, 1)] int side)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            Settle(session, pilot, knots);
            double altitude = pilot.See.altitudeFt, last = pilot.See.track, turned = 0, start = pilot.Seconds, quarter = 0;
            bool round = pilot.FlyUntil(() => turned > 180, 12, () =>
            {
                pilot.Stick(0, side);
                turned += Degrees(SimMath.WrapPi(pilot.See.track - last)) * side;
                last = pilot.See.track;
                quarter = quarter == 0 && turned > 90 ? pilot.Seconds - start : quarter;
            });
            TestContext.WriteLine($"{knots} kt: 90 degrees in {quarter:F1} s, 180 in {pilot.Seconds - start:F1} s");
            Assert.That(round, Is.True);
            Assert.That(quarter, Is.LessThan(5));
            Assert.That(pilot.Seconds - start, Is.LessThan(9));
            Assert.That(pilot.See.altitudeFt, Is.EqualTo(altitude).Within(30));
            Assert.That(pilot.See.calibratedKnots, Is.EqualTo(knots).Within(15));

            pilot.LetGo();
            double let = pilot.See.track;
            pilot.FlyUntil(() => false, 0.8, null);
            Assert.That(Degrees(pilot.See.roll), Is.EqualTo(0).Within(3), "level again in less than a second");
            Assert.That(Degrees(SimMath.WrapPi(pilot.See.track - let)) * side, Is.InRange(0, 9), "and it stops turning");
        }

        [Test]
        public void How_far_the_joystick_goes_says_how_tight_and_the_setting_scales_it()
        {
            double Rate(double push, double quickness)
            {
                (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
                session.Controls.Settings.stickSensitivity = quickness;
                pilot.FlyUntil(() => false, 2, () => pilot.Stick(0, push));
                double track = pilot.See.track;
                pilot.FlyUntil(() => false, 1, () => pilot.Stick(0, push));
                return Degrees(SimMath.WrapPi(pilot.See.track - track));
            }

            double full = Rate(1, 1);
            Assert.That(full, Is.InRange(26, 32));
            Assert.That(Rate(0.5, 1), Is.InRange(0.3 * full, 0.6 * full));
            Assert.That(Rate(1, 0.5), Is.EqualTo(0.5 * full).Within(1.5));
        }

        // Up and to the right, let go, and it goes on up there. The same for every other direction, and for level.
        [TestCase(0, 1)]
        [TestCase(0.7, 0.7)]
        [TestCase(0.6, 0)]
        [TestCase(-0.5, -0.6)]
        [TestCase(-0.7, 0)]
        public void Letting_go_it_flies_on_the_way_it_points(double pull, double side)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            session.Controls.Touch.Throttle.Set(1);
            if (pull < 0)
            {
                pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 9000, 60, () => pilot.HoldPath(0.5, 0));
                pilot.FlyUntil(() => Math.Abs(pilot.See.gamma) < 0.01, 10, () => pilot.HoldPath(0, 0));
            }

            double before = pilot.See.track;
            pilot.FlyUntil(() => false, 1.6, () => pilot.Stick(pull, side));
            double gamma = pilot.See.gamma, track = pilot.See.track;
            pilot.LetGo();
            pilot.FlyUntil(() => false, 1, null);
            TestContext.WriteLine($"let go at {Degrees(gamma):F1} degrees up and {Degrees(SimMath.WrapPi(track - before)):F1} to the right; "
                + $"a second later {Degrees(pilot.See.gamma):F1} and {Degrees(SimMath.WrapPi(pilot.See.track - before)):F1}");
            Assert.That(Math.Abs(Degrees(gamma)), pull == 0 ? Is.LessThan(1) : Is.InRange(10, 50));
            Assert.That(Degrees(pilot.See.gamma - gamma) * Math.Sign(pull), Is.InRange(-1, 6), "the nose stays where it was let go");
            Assert.That(Degrees(SimMath.WrapPi(pilot.See.track - track)) * Math.Sign(side), Is.InRange(-1, 9));
            gamma = pilot.See.gamma;
            track = pilot.See.track;
            double height = pilot.See.altitudeFt, off = 0, aside = 0;
            pilot.FlyUntil(() => false, 9, () =>
            {
                off = Math.Max(off, Math.Abs(Degrees(pilot.See.gamma - gamma)));
                aside = Math.Max(aside, Math.Abs(Degrees(SimMath.WrapPi(pilot.See.track - track))));
            });
            Assert.That(off, Is.LessThan(1.5), "and it goes on there");
            Assert.That(aside, Is.LessThan(1));
            Assert.That(Degrees(pilot.See.roll), Is.EqualTo(0).Within(1), "with its wings level");
            Assert.That(pilot.See.altitudeFt - height, pull == 0 ? Is.EqualTo(0).Within(30) : pull > 0 ? Is.GreaterThan(1200) : Is.LessThan(-1200));
        }

        // Nobody meets the horizon exactly. Close to it the nose catches.
        [TestCase(1.2, true)]
        [TestCase(-1.2, true)]
        [TestCase(5, false)]
        [TestCase(-5, false)]
        public void Let_go_close_to_level_it_flies_level(double degrees, bool level)
        {
            (_, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            int up = Math.Sign(degrees);
            bool there = pilot.FlyUntil(() => Degrees(pilot.See.gamma) * up > degrees * up, 5, () => pilot.Stick(0.3 * up, 0));
            Assert.That(there, Is.True);
            pilot.LetGo();
            pilot.FlyUntil(() => false, 4, null);
            Assert.That(Degrees(pilot.See.gamma), level ? Is.EqualTo(0).Within(0.3) : Is.EqualTo(degrees).Within(1.5));
        }

        // Hands off, every dive ends above the ground, at the last moment. Only somebody who pushes flies into it.
        [Test]
        public void No_dive_ends_in_the_sea_unless_somebody_pushes([Values(8, 25, 45)] double steep, [Values(250, 420, 650)] double knots)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            Dive(session, new Vec3d(-1500, -21500, -1700), 4.2, steep, knots);
            pilot.FlyUntil(() => pilot.See.radarAltitudeFt < 2000, 60, null);
            Assert.That(Degrees(pilot.See.gamma), Is.EqualTo(-steep).Within(2), "nothing helps before it is needed");
            double lowest = double.MaxValue;
            bool level = pilot.FlyUntil(() => pilot.See.gamma > -0.005, 40, () => lowest = Math.Min(lowest, pilot.See.radarAltitudeFt));
            TestContext.WriteLine($"level {lowest:F0} ft over the water");
            Assert.That(level, Is.True, $"{session.CrashCause} at {session.Position}");
            Assert.That(lowest, Is.InRange(80, 550));
            pilot.FlyUntil(() => false, 20, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(Degrees(pilot.See.gamma), Is.EqualTo(0).Within(1), "and it stays there");
        }

        // Places where the ground rises behind the lowest point. Saved from the dive, the aircraft is not left to the next slope.
        [TestCase(-616, 12771, 1437, 1.61, 32.5, 593)]
        [TestCase(-279, 5037, 1741, 0.56, 25, 545)]
        [TestCase(-7917, 1892, 1115, 2.15, 33.8, 475)]
        [TestCase(-12232, 12881, 1189, 2.83, 38.7, 389)]
        [TestCase(-6078, 3858, 832, 1.86, 8.8, 609)]
        [TestCase(-1047, 12827, 1530, -3.05, 28.7, 317)]
        public void After_a_dive_that_nobody_pushed_there_is_time_to_take_over(double north, double east, double height, double heading, double steep,
            double knots)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            Dive(session, new Vec3d(north, east, -height), heading, steep, knots);
            Assert.That(pilot.FlyUntil(() => pilot.See.gamma > -0.005, 60, null), Is.True, $"{session.CrashCause} at {session.Position}");
            double lowest = double.MaxValue;
            pilot.FlyUntil(() => false, 10, () => lowest = Math.Min(lowest, pilot.See.radarAltitudeFt));
            TestContext.WriteLine($"never lower than {lowest:F0} ft");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {session.Position}");
        }

        private static void Dive(FlightSession session, Vec3d from, double heading, double steep, double knots)
        {
            session.Aircraft.ResetInFlight(from, heading, knots * SimMath.KnotsToMs, -steep * SimMath.Deg2Rad, 0.6, gearDown: false);
            session.Controls.Reset(session.Aircraft.State, session.Aircraft.Telemetry, false);
            session.Controls.Touch.Throttle.Set(CruiseControl.Lever(knots, Gate));
        }

        // A climb that is left alone costs speed, and gets shallower before that is gone.
        [Test]
        public void A_climb_goes_on_but_never_until_it_falls([Values(0.4, 0.77)] double lever)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            session.Controls.Touch.Throttle.Set(lever);
            pilot.FlyUntil(() => pilot.See.gamma > 0.95, 6, () => pilot.Stick(1, 0));
            pilot.LetGo();
            pilot.FlyUntil(() => false, 2, null);
            double height = pilot.See.altitudeFt, slowest = double.MaxValue;
            Assert.That(Degrees(pilot.See.gamma), Is.GreaterThan(50));
            pilot.FlyUntil(() => false, 60, () =>
            {
                Assert.That(session.Controls.Arcade.Falling, Is.False);
                slowest = Math.Min(slowest, pilot.See.calibratedKnots);
            });
            TestContext.WriteLine($"{pilot.See.altitudeFt - height:F0} ft higher after a minute, never slower than {slowest:F0} kt, now climbing at {Degrees(pilot.See.gamma):F0} degrees");
            Assert.That(slowest, Is.GreaterThan(125));
            Assert.That(pilot.See.altitudeFt, Is.GreaterThan(height + 3000));
        }

        // A setting for whoever wants the turn to go on as well: the joystick then leans the aircraft over, and over it stays.
        [Test]
        public void A_turn_goes_on_as_well_for_whoever_wants_that([Values(-1, 1)] int side)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            session.Controls.Settings.keepTurning = true;
            Settle(session, pilot, 350);
            double Rate(double seconds, Action thumb)
            {
                double last = pilot.See.track, turned = 0;
                pilot.FlyUntil(() => false, seconds, () =>
                {
                    thumb?.Invoke();
                    turned += Degrees(SimMath.WrapPi(pilot.See.track - last)) * side;
                    last = pilot.See.track;
                });
                return turned / seconds;
            }

            Rate(0.55, () => pilot.Stick(0.75, 0.75 * side));
            pilot.LetGo();
            Rate(1, null);
            double gamma = pilot.See.gamma, bank = pilot.See.roll, rate = Rate(3, null), later = Rate(5, null);
            TestContext.WriteLine($"let go at {Degrees(gamma):F0} degrees up and {Degrees(bank):F0} over: {rate:F0} degrees/s, and later {later:F0}");
            Assert.That(rate, Is.InRange(8, 32), "up and to the side it goes on");
            Assert.That(later, Is.EqualTo(rate).Within(2.5));
            Assert.That(Degrees(pilot.See.gamma - gamma), Is.EqualTo(0).Within(1.5));
            Assert.That(Degrees(pilot.See.roll - bank), Is.EqualTo(0).Within(6));

            // The other way: the wings come level and catch there, so that everybody finds straight on.
            bool level = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) < 0.03, 3, () => pilot.Stick(0, -side));
            Assert.That(level, Is.True);
            pilot.LetGo();
            Assert.That(Rate(1, null), Is.InRange(-6, 6));
            Assert.That(Rate(4, null), Is.EqualTo(0).Within(0.5), "straight on");
            Assert.That(Degrees(pilot.See.roll), Is.EqualTo(0).Within(1));
        }

        [Test]
        public void The_throttle_stands_for_a_speed()
        {
            foreach (double knots in new[] { 190.0, 300, 460, 500, 610, 700 })
            {
                Assert.That(CruiseControl.Knots(CruiseControl.Lever(knots, Gate), Gate), Is.EqualTo(knots <= 460 ? knots : Math.Max(500, knots)).Within(41));
            }

            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            foreach (double knots in new[] { 450.0, 250 })
            {
                Settle(session, pilot, knots);
                Assert.That(session.Controls.CruiseKnots, Is.EqualTo(knots).Within(1));
                pilot.FlyUntil(() => false, 15, () => pilot.Stick(0, 1));
                pilot.LetGo();
                Assert.That(pilot.See.calibratedKnots, Is.EqualTo(knots).Within(15), "also after a long turn");
            }
        }

        [Test]
        public void The_joystick_held_back_climbs_first_and_goes_over_the_top_later([Values] bool untilTheEnd)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            // High enough for a whole loop: with less room it rolls upright at the top.
            pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 4000, 40, () => pilot.Stick(0.6, 0));
            Settle(session, pilot, 400);
            double course = pilot.See.track;
            bool turnedOver = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) > 1.5, 3, () => pilot.Stick(1, 0));
            Assert.That(turnedOver, Is.False, "three seconds are a climb");
            Assert.That(Degrees(pilot.See.gamma), Is.InRange(50, 65));
            bool over = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) > 2.8 && pilot.See.gamma < 0.3, 9, () => pilot.Stick(1, 0));
            Assert.That(over, Is.True, "on its back over the top");
            if (untilTheEnd)
            {
                bool round = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) < 0.4 && pilot.See.gamma > -0.1, 12, () => pilot.Stick(1, 0));
                Assert.That(round, Is.True, "and round");
            }

            double gamma = pilot.See.gamma;
            pilot.LetGo();
            pilot.FlyUntil(() => false, 6, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(Degrees(pilot.See.roll), Is.EqualTo(0).Within(2));
            Assert.That(Degrees(pilot.See.gamma - gamma), Is.EqualTo(0).Within(6), "the way it was going, but the right way up");
            double away = Math.Abs(Degrees(SimMath.WrapPi(pilot.See.track - course)));
            Assert.That(away, untilTheEnd ? Is.LessThan(5) : Is.GreaterThan(175), "a whole loop comes back to the course, half of one turns round");
        }

        [Test]
        public void Only_the_arcade_scheme_is_helped_beyond_physics([Values] ControlScheme scheme)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands, scheme);
            double strongest = 0;
            pilot.FlyUntil(() => false, 6, () =>
            {
                pilot.Stick(0.2, 0.5);
                strongest = Math.Max(strongest, session.Aircraft.Push.Magnitude);
            });
            Assert.That(strongest, scheme == ControlScheme.Arcade ? Is.GreaterThan(5) : Is.EqualTo(0));

            // Changing over in flight must not throw the aircraft about, in either direction.
            session.Controls.Settings.scheme = scheme == ControlScheme.Arcade ? ControlScheme.VirtualStick : ControlScheme.Arcade;
            pilot.LetGo();
            session.SettingsChanged();
            double roughest = 0;
            pilot.FlyUntil(() => false, 5, () => roughest = Math.Max(roughest, Math.Abs(pilot.See.loadFactor - 1)));
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(roughest, Is.LessThan(6));
        }

        [Test]
        public void With_the_guard_pushing_down_for_ever_ends_low_over_the_ground(
            [Values(StartPoint.OverTheIslands, StartPoint.FjordRun)] StartPoint start, [Values(0.2, 1)] double lever)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(start, guard: true);
            double lowest = double.MaxValue;
            pilot.FlyUntil(() => false, 60, () =>
            {
                pilot.Throttle(lever);
                pilot.Stick(-1, 0);
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
            });
            TestContext.WriteLine($"lowest {lowest:F0} ft");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {session.Position}");
            Assert.That(lowest, Is.InRange(25, 400));
            Assert.That(_events.Any(e => e.cue == SessionCue.Warning && ((Warning)(int)e.value & Warning.PullUp) != 0), Is.False,
                "no alarm about what cannot happen");
        }

        [Test]
        public void With_the_guard_it_refuses_to_fly_into_the_mountains()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.FjordRun, guard: true);
            double lowest = double.MaxValue;
            bool avoided = false;
            // Always towards a point at sea level in the middle of the massif.
            pilot.FlyUntil(() => false, 55, () =>
            {
                pilot.Throttle(0.7);
                pilot.HeadFor(new Vec3d(14500, 13500, 0));
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
                avoided |= session.Controls.Arcade.AvoidingTerrain;
            });
            TestContext.WriteLine($"lowest {lowest:F0} ft above ground");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {session.Position}");
            Assert.That(avoided, Is.True);
            Assert.That(lowest, Is.GreaterThan(30));
        }

        // Wheels that were forgotten allow hardly any load, so every dive has to end earlier.
        [Test]
        public void Forgotten_wheels_do_not_switch_off_the_guard()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands, guard: true);
            pilot.Tap(WidgetId.Gear);
            bool lowered = pilot.FlyUntil(() => session.Controls.GearDown, 20, null);
            Assert.That(lowered, Is.True);
            double lowest = double.MaxValue;
            pilot.FlyUntil(() => false, 60, () =>
            {
                pilot.Throttle(1);
                pilot.Stick(-1, 0.4);
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
            });
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {pilot.See.calibratedKnots:F0} kt");
            Assert.That(lowest, Is.InRange(25, 1500), "low, but not in the water");
        }

        // Thumbs that do anything with every control, from every starting point: with the guard the aircraft is never lost.
        [Test]
        public void With_the_guard_careless_thumbs_cannot_lose_the_aircraft([Range(1, 16)] int seed)
        {
            StartPoint start = seed % 4 == 0 ? StartPoint.Approach : seed % 2 == 0 ? StartPoint.FjordRun : StartPoint.OverTheIslands;
            (FlightSession session, SyntheticPilot pilot) = Begin(start, weather: (WeatherKind)(seed % 3), guard: true);
            var random = new Random(seed);
            TouchControls glass = session.Controls.Touch;
            session.Controls.Settings.stickSensitivity = 0.4 + 1.2 * random.NextDouble();
            session.Controls.Settings.landingHelp = seed % 5 != 0;
            double Any(double from, double to) => from + random.NextDouble() * (to - from);
            for (int act = 0; act < 30; act++)
            {
                session.Camera.SetMode((CameraMode)random.Next(3));
                glass.Throttle.Set(Any(0, 1));
                glass.TouchDown(3, Any(60, 300), Any(40, 250));
                glass.TouchMove(3, Any(0, 370), Any(0, 390));
                glass.TouchDown(4, Any(430, 700), Any(60, 330));
                glass.TouchMove(4, Any(430, 700), Any(60, 330));
                if (random.NextDouble() < 0.2)
                {
                    pilot.Tap(random.NextDouble() < 0.5 ? WidgetId.Gear : WidgetId.Brake);
                }

                pilot.FlyUntil(() => false, Any(0.05, 5), null);
                glass.TouchUp(3);
                glass.TouchUp(4);
                Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} after {pilot.Seconds:F0} s at {session.Position}");
            }
        }

        [Test]
        public void The_wheels_wait_until_the_aircraft_is_slow_enough()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.OverTheIslands);
            Settle(session, pilot, 450);
            pilot.Tap(WidgetId.Gear);
            pilot.FlyUntil(() => false, 0.5, null);
            Assert.That((session.Controls.GearDown, session.Controls.GearWaiting), Is.EqualTo((false, true)));
            Assert.That(session.Controls.Touch.Find(WidgetId.Gear).Lit, Is.True, "the button shows that it was understood");
            pilot.Tap(WidgetId.Gear);
            Assert.That(session.Controls.GearWaiting, Is.False, "a second tap takes it back");
            pilot.Tap(WidgetId.Gear);
            bool lowered = pilot.FlyUntil(() => Heard(SessionCue.GearLocked), 25, () =>
                Assert.That(session.Warnings.Is(Warning.GearOverspeed), Is.False));
            Assert.That(lowered, Is.True);
            Assert.That(Heard(SessionCue.GearBlocked), Is.False);
        }

        /// <summary>Metres before the touchdown point, to its right and above it, degrees off the landing direction, knots, weather.</summary>
        private static readonly object[] WaysIn =
        {
            new object[] { 7600.0, 0.0, 400.0, 0.0, 200.0, WeatherKind.Breezy },
            new object[] { 6000.0, -900.0, 300.0, 25.0, 260.0, WeatherKind.Clear },
            new object[] { 7000.0, 1500.0, 500.0, 35.0, 280.0, WeatherKind.AfterRain },
            new object[] { 5000.0, 0.0, 650.0, 0.0, 280.0, WeatherKind.Clear },
            new object[] { 6000.0, 300.0, 60.0, -10.0, 240.0, WeatherKind.Clear },
            new object[] { 9000.0, -2500.0, 500.0, 60.0, 300.0, WeatherKind.Breezy },
            new object[] { 5000.0, 100.0, 300.0, 0.0, 420.0, WeatherKind.Clear },
            new object[] { 6500.0, 400.0, 1000.0, -10.0, 300.0, WeatherKind.Clear },
        };

        // Puts the aircraft somewhere on the way in, with its wheels up.
        private static void Place(FlightSession session, double before, double aside, double above, double off, double knots)
        {
            RunwayGuide runway = session.Runway;
            var right = new Vec3d(-runway.direction.y, runway.direction.x, 0);
            double heading = Math.Atan2(runway.direction.y, runway.direction.x) + off * SimMath.Deg2Rad;
            session.Aircraft.ResetInFlight(runway.AimPoint - runway.direction * before + right * aside - new Vec3d(0, 0, above),
                heading, knots * SimMath.KnotsToMs, 0, 0.4, gearDown: false);
            session.Controls.Reset(session.Aircraft.State, session.Aircraft.Telemetry, false);
        }

        [TestCaseSource(nameof(WaysIn))]
        public void Tap_the_wheels_let_go_and_it_lands(double before, double aside, double above, double off, double knots, WeatherKind weather)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach, weather: weather);
            RunwayGuide runway = session.Runway;
            Place(session, before, aside, above, off, knots);
            pilot.Tap(WidgetId.Gear);
            bool landed = pilot.FlyUntil(() => Heard(SessionCue.Landed), 170, null);
            LandingReport report = session.LastLanding;
            TestContext.WriteLine($"{pilot.Seconds:F0} s: {report.grade} {report.score}, sink {report.sinkFpm:F0} fpm, {report.speedKnots:F0} kt, "
                + $"{report.centrelineOffset:F1} m beside the centreline, roll-out {report.rollout:F0} m");
            Assert.That(landed, Is.True, $"{session.Phase} {session.CrashCause} at {session.Position}");
            Assert.That(report.grade, Is.EqualTo(LandingGrade.Superb));
            Assert.That(report.offRunway, Is.False);
            Assert.That(Math.Abs(session.Position.x - runway.threshold.x), Is.LessThan(5), "it stops on the centreline");
        }

        // Lowered from anywhere, after any manoeuvre: whenever the game says that it lands by itself, it does. The careless
        // seconds before may end in a hill, unless the guard is on.
        [Test]
        public void It_keeps_its_promise_to_land([Range(1, 5)] int seed, [Values] bool guard)
        {
            var random = new Random(seed);
            double Any(double from, double to) => from + random.NextDouble() * (to - from);
            int promised = 0;
            for (int i = 0; i < 6; i++)
            {
                (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach, weather: (WeatherKind)(i % 3), guard: guard);
                double before = Any(2500, 12000);
                Place(session, before, Any(-1, 1) * (100 + 0.3 * before), Any(150, 900), Any(-80, 80), Any(150, 500));
                pilot.Tap(WidgetId.Gear);
                double pull = Any(-1, 1), side = Any(-1, 1);
                pilot.FlyUntil(() => false, Any(0, 8), () => pilot.Stick(pull, side));
                pilot.LetGo();
                pilot.FlyUntil(() => false, 1, null);
                bool promise = session.Controls.LandsItself && !session.Lost;
                bool landed = pilot.FlyUntil(() => Heard(SessionCue.Landed), promise ? 260 : 20, null);
                if (promise || guard)
                {
                    Assert.That(session.Lost, Is.False, $"case {i}: {session.CrashCause} at {session.Position}");
                    Assert.That(landed || !promise, Is.True, $"case {i}: still flying at {session.Position}");
                }

                promised += promise ? 1 : 0;
            }

            TestContext.WriteLine($"{promised} of 6 landed");
            Assert.That(promised, Is.GreaterThan(0), "otherwise this says nothing");
        }

        // Ready to land, but beside the way to the runway: the hills there are still hills.
        [Test]
        public void With_the_wheels_out_the_guard_still_climbs_over_hills()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach, weather: WeatherKind.AfterRain, guard: true);
            session.Controls.Settings.landingHelp = false;
            Assert.That(session.Runway.name, Is.EqualTo("27"));
            Place(session, 6500, -1400, 90, 0, 200);
            pilot.Tap(WidgetId.Gear);
            pilot.Throttle(0);
            double lowest = double.MaxValue;
            bool avoided = false;
            pilot.FlyUntil(() => false, 45, () =>
            {
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
                avoided |= session.Controls.Arcade.AvoidingTerrain;
            });
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {session.Position}");
            Assert.That(avoided, Is.True, "there is a hill");
            Assert.That(lowest, Is.GreaterThan(60));
        }

        // Neither the wind nor its gusts turn the nose away from the runway in the last moment.
        [Test]
        public void It_touches_down_straight_in_any_weather([Values] WeatherKind weather)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach, weather: weather);
            bool down = pilot.FlyUntil(() => Heard(SessionCue.Touchdown), 170, null);
            Assert.That(down, Is.True);
            FlightTelemetry t = pilot.See;
            double runway = Math.Atan2(session.Runway.direction.y, session.Runway.direction.x);
            double askew = Degrees(SimMath.WrapPi(t.heading - runway)), turning = Degrees(session.Aircraft.State.angularVelocity.z);
            TestContext.WriteLine($"{askew:F1} degrees askew, turning {turning:F1} degrees/s");
            Assert.That(Math.Abs(askew), Is.LessThan(1.5));
            Assert.That(Math.Abs(turning), Is.LessThan(4));
        }

        // Only the throttle is touched, and however far it goes: the aircraft takes off within the runway and climbs away.
        [Test]
        public void It_takes_off_by_itself([Values(0.25, 0.5, 0.77, 1)] double lever)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Runway);
            session.Controls.Touch.Throttle.Set(lever);
            bool off = pilot.FlyUntil(() => !pilot.See.weightOnWheels, 90, null);
            double used = Vec3d.Dot(session.Position - session.Runway.threshold, session.Runway.direction);
            TestContext.WriteLine($"after {pilot.Seconds:F0} s and {used:F0} m at {pilot.See.calibratedKnots:F0} kt");
            Assert.That(off, Is.True);
            Assert.That(used, Is.LessThan(session.Runway.length - 500));
            Assert.That(Math.Abs(session.Position.x - session.Runway.threshold.x), Is.LessThan(3));
            bool high = pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 1200, 60, null);
            Assert.That(high, Is.True);
        }

        // From a standstill to flying speed with the joystick from one side to the other.
        [Test]
        public void Steering_on_the_wheels_never_tips_the_aircraft_over(
            [Values(ControlScheme.Arcade, ControlScheme.VirtualStick, ControlScheme.Gyroscope)] ControlScheme scheme,
            [Values(1.5, 4, 30)] double swing)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Runway, scheme, WeatherKind.AfterRain);
            double hardest = 0, widest = 0;
            bool fast = pilot.FlyUntil(() => pilot.See.calibratedKnots > 125 || pilot.See.radarAltitudeFt > 20, 40, () =>
            {
                pilot.Throttle(1);
                pilot.Stick(0, pilot.Seconds % (2 * swing) < swing ? 1 : -1);
                hardest = Math.Max(hardest, Math.Abs(pilot.See.lateralG));
                widest = Math.Max(widest, Math.Abs(session.Position.x - session.Runway.threshold.x));
            });
            TestContext.WriteLine($"{hardest:F2} g sideways, {widest:F0} m from the centreline");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {pilot.See.groundSpeedKnots:F0} kt");
            Assert.That(fast, Is.True);
            Assert.That(hardest, Is.LessThan(0.5));
            Assert.That(widest, Is.LessThan(scheme == ControlScheme.Arcade ? 22 : 200), "the arcade scheme stays on the runway");
        }

        [Test]
        public void The_player_can_take_over_and_go_around()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            pilot.FlyUntil(() => false, 5, null);
            Assert.That(session.Controls.Landing.Active, Is.True);
            Assert.That(session.Controls.AutomaticPower, Is.True);
            double track = pilot.See.track;
            pilot.FlyUntil(() => false, 2, () => pilot.Stick(0, 0.8));
            Assert.That(session.Controls.Landing.Active, Is.False, "the joystick comes first");
            Assert.That(Degrees(SimMath.WrapPi(pilot.See.track - track)), Is.GreaterThan(5));
            Assert.That(Degrees(pilot.See.gamma), Is.InRange(-5, -1), "and the way down goes on under a turn");
            pilot.LetGo();
            pilot.FlyUntil(() => false, 2, null);
            Assert.That(session.Controls.Landing.Active, Is.True, "and letting go gives the approach back");

            bool low = pilot.FlyUntil(() => pilot.See.radarAltitudeFt < 150, 120, null);
            Assert.That(low, Is.True);
            bool away = pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 600, 40, () =>
            {
                pilot.Throttle(1);
                pilot.Stick(0.5, 0);
            });
            Assert.That(away, Is.True);
            Assert.That(Heard(SessionCue.Touchdown), Is.False);
            pilot.LetGo();
            pilot.FlyUntil(() => false, 5, null);
            Assert.That(session.Controls.Landing.Active || session.Controls.AutomaticPower, Is.False, "full power means going around");
        }

        [Test]
        public void Without_the_landing_help_nothing_lands_by_itself()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            session.Controls.Settings.landingHelp = false;
            double gamma = pilot.See.gamma, track = pilot.See.track;
            pilot.FlyUntil(() => false, 20, () =>
            {
                Assert.That(session.Controls.Landing.Active || session.Controls.AutomaticPower || session.Controls.LandsItself, Is.False);
                Assert.That(Degrees(pilot.See.gamma - gamma), Is.EqualTo(0).Within(0.6), "hands off it flies on the way it points, as everywhere else");
                Assert.That(Degrees(SimMath.WrapPi(pilot.See.track - track)), Is.EqualTo(0).Within(0.6));
            });
        }

        [Test]
        public void Settings_from_before_the_arcade_scheme_start_with_it()
        {
            var settings = new GameSettings { version = 1 };
            settings.controls.scheme = ControlScheme.VirtualStick;
            settings.controls.stickSensitivity = 0.4;
            settings.controls.leftHanded = true;
            settings.Sanitise();
            Assert.That(settings.controls.scheme, Is.EqualTo(ControlScheme.Arcade));
            Assert.That(settings.controls.stickSensitivity, Is.EqualTo(1));
            Assert.That(settings.controls.leftHanded, Is.True, "everything else stays as it was");
            settings.controls.scheme = ControlScheme.Advanced;
            settings.Sanitise();
            Assert.That(settings.controls.scheme, Is.EqualTo(ControlScheme.Advanced), "and later choices are kept");
        }
    }
}
