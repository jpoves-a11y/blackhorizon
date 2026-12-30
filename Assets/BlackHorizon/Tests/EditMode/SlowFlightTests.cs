using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// The engine and the brake in the arcade scheme: what the engine gives is all there is, the brake can take everything, and an
    /// aircraft without speed falls out of the sky until it is fast enough again.
    /// </summary>
    public sealed class SlowFlightTests
    {
        private const double Gate = 0.77;
        private static readonly CalderCoast Terrain = new CalderCoast();

        private static (FlightSession session, SyntheticPilot pilot) Begin(double lever, double knots = 400, double height = 2500, bool guard = false)
        {
            var controls = new ControlSettings { scheme = ControlScheme.Arcade, groundGuard = guard };
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), controls, new PilotLog(), Terrain);
            session.SetLayout(ScreenLayout.Phone);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9, weather = WeatherKind.Clear });
            session.Aircraft.ResetInFlight(new Vec3d(-1500, -21500, -height), 1.2, knots * SimMath.KnotsToMs, 0, 0.6, gearDown: false);
            session.Controls.Reset(session.Aircraft.State, session.Aircraft.Telemetry, false);
            session.Controls.Touch.Throttle.Set(lever);
            return (session, new SyntheticPilot(session));
        }

        private static double Degrees(double radians) => radians * SimMath.Rad2Deg;

        private static double Speed(FlightSession session) => session.Aircraft.State.velocity.Magnitude;

        // Brakes until it falls. Returns the seconds that took.
        private static double Stop(FlightSession session, SyntheticPilot pilot)
        {
            double begun = pilot.Seconds;
            Assert.That(pilot.FlyUntil(() => session.Controls.Arcade.Falling, 12, pilot.HoldBrake), Is.True, "it never fell");
            return pilot.Seconds - begun;
        }

        [Test]
        public void The_brake_stops_the_aircraft_in_the_air_and_it_falls_nose_first()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(Gate);
            double height = pilot.See.altitudeFt;
            pilot.FlyUntil(() => false, 2.5, pilot.HoldBrake);
            Assert.That(Speed(session), Is.LessThan(140), "a third of the speed is gone in no time");
            Assert.That(pilot.See.altitudeFt, Is.EqualTo(height).Within(20), "and as long as the wings carry it, it stays up");
            double seconds = 2.5 + Stop(session, pilot);
            double slowest = Speed(session);
            pilot.FlyUntil(() => pilot.See.gamma < -1.2, 4, () => slowest = Math.Min(slowest, Speed(session)));
            TestContext.WriteLine($"from 400 kt to {slowest * 3.6:F0} km/h in {seconds:F1} s");
            Assert.That(seconds, Is.LessThan(9));
            Assert.That(slowest, Is.LessThan(11), "it all but stands still");
            pilot.FlyUntil(() => false, 1.5, null);
            Assert.That(Degrees(pilot.See.pitch), Is.LessThan(-60), "nose down");
            Assert.That(Speed(session), Is.GreaterThan(slowest + 10), "and faster and faster");
        }

        [Test]
        public void Letting_go_of_the_brake_is_all_it_takes_to_fly_on()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(Gate);
            double height = pilot.See.altitudeFt;
            Stop(session, pilot);
            pilot.ReleaseBrake();
            double begun = pilot.Seconds;
            bool flies = pilot.FlyUntil(() => !session.Controls.Arcade.Falling && pilot.See.gamma > -0.05, 15, null);
            double lost = (height - pilot.See.altitudeFt) * SimMath.FeetToMetres;
            TestContext.WriteLine($"level again after {pilot.Seconds - begun:F1} s and {lost:F0} m");
            Assert.That(flies, Is.True);
            Assert.That(pilot.Seconds - begun, Is.LessThan(11));
            Assert.That(lost, Is.InRange(150, 550));
            pilot.FlyUntil(() => false, 25, null);
            Assert.That(pilot.See.calibratedKnots, Is.GreaterThan(380), "the throttle still stands for the same speed");
            Assert.That(Degrees(pilot.See.gamma), Is.EqualTo(0).Within(1));
        }

        [Test]
        public void Whoever_goes_on_braking_goes_on_falling()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(1);
            Stop(session, pilot);
            pilot.FlyUntil(() => false, 15, null);
            Assert.That(session.Controls.Arcade.Falling, Is.True);
            Assert.That(session.Warnings.Is(Warning.Stall), Is.True);
            Assert.That(Speed(session), Is.InRange(60, 100), "the brake holds it back in the fall as well");
        }

        [Test]
        public void With_the_throttle_closed_it_slows_down_and_falls_as_well()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(0, 300);
            Assert.That(session.Controls.CruiseKnots, Is.LessThanOrEqualTo(0));
            bool warned = pilot.FlyUntil(() => session.Warnings.Is(Warning.Stall), 25, null);
            double since = pilot.Seconds;
            bool fell = pilot.FlyUntil(() => session.Controls.Arcade.Falling, 25, null);
            TestContext.WriteLine($"warned after {since:F0} s, fell after {pilot.Seconds:F0} s");
            Assert.That((warned, fell), Is.EqualTo((true, true)));
            Assert.That(since, Is.InRange(4, 15));
            Assert.That(pilot.Seconds - since, Is.GreaterThan(3), "there is time to do something about it");

            // Enough power in time, and nothing happens.
            (session, pilot) = Begin(0, 300);
            pilot.FlyUntil(() => session.Warnings.Is(Warning.Stall), 25, null);
            session.Controls.Touch.Throttle.Set(Gate);
            pilot.FlyUntil(() => false, 10, () => Assert.That(session.Controls.Arcade.Falling, Is.False));
            Assert.That(session.Warnings.Is(Warning.Stall), Is.False);
            Assert.That(pilot.See.calibratedKnots, Is.GreaterThan(170));
        }

        // The engine makes the difference: with the afterburner it accelerates twice as fast, and climbs without slowing down.
        [Test]
        public void The_engine_gives_what_it_has_and_no_more()
        {
            double Gained(double lever, double climb)
            {
                (FlightSession session, SyntheticPilot pilot) = Begin(lever, 300, 700);
                pilot.FlyUntil(() => false, 3, () => pilot.Stick(climb, 0));
                double before = Speed(session);
                pilot.FlyUntil(() => false, 4, () => pilot.Stick(climb, 0));
                return (Speed(session) - before) / 4;
            }

            double gate = Gained(Gate, 0), all = Gained(1, 0);
            TestContext.WriteLine($"level: {gate:F1} m/s^2 at the gate and {all:F1} with the afterburner");
            Assert.That(gate, Is.InRange(3, 7));
            Assert.That(all, Is.GreaterThan(1.7 * gate));
            double up = Gained(Gate, 0.85), burning = Gained(1, 0.85);
            TestContext.WriteLine($"climbing: {up:F1} m/s^2 and {burning:F1}");
            Assert.That(up, Is.LessThan(-0.5), "a steep climb costs speed");
            Assert.That(burning, Is.GreaterThan(0.5), "unless the afterburner pays for it");
        }

        [Test]
        public void A_dive_makes_it_faster_than_the_throttle_says([Values(0.1, 0.4)] double lever)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(lever, 250);
            pilot.FlyUntil(() => false, 25, null);
            double level = pilot.See.calibratedKnots;
            pilot.FlyUntil(() => false, 6, () => pilot.Stick(-1, 0));
            Assert.That(pilot.See.calibratedKnots, Is.GreaterThan(level + 8));
        }

        [Test]
        public void The_joystick_chooses_the_way_out_of_a_fall()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(Gate);
            double track = pilot.See.track;
            Stop(session, pilot);
            pilot.ReleaseBrake();
            pilot.FlyUntil(() => !session.Controls.Arcade.Falling, 12, () => pilot.Stick(0, pilot.Seconds % 60 > 0 && Math.Abs(SimMath.WrapPi(pilot.See.track - track)) < 1.4 ? 1 : 0));
            pilot.LetGo();
            pilot.FlyUntil(() => Math.Abs(pilot.See.gamma) < 0.05, 10, null);
            double turned = Degrees(SimMath.WrapPi(pilot.See.track - track));
            TestContext.WriteLine($"turned {turned:F0} degrees while it fell");
            Assert.That(turned, Is.InRange(60, 170));
            Assert.That(Degrees(Math.Abs(pilot.See.roll)), Is.LessThan(15), "and it comes out the right way up");
        }

        // Straight up until nothing is left: it slides back, turns over and falls like anything else.
        [Test]
        public void It_also_recovers_from_standing_on_its_tail()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(Gate, 400, 3000);
            pilot.FlyUntil(() => pilot.See.gamma > 0.95, 8, () => pilot.Stick(0.89, 0));
            bool fell = pilot.FlyUntil(() => session.Controls.Arcade.Falling, 12, () =>
            {
                pilot.HoldBrake();
                pilot.Stick(0.89, 0);
            });
            Assert.That(fell, Is.True);
            pilot.ReleaseBrake();
            pilot.LetGo();
            double wildest = 0;
            bool flies = pilot.FlyUntil(() => !session.Controls.Arcade.Falling && pilot.See.gamma > -0.05, 20,
                () => wildest = Math.Max(wildest, session.Aircraft.State.angularVelocity.Magnitude));
            Assert.That(flies, Is.True);
            Assert.That(wildest, Is.LessThan(5), "without being thrown about");
            pilot.FlyUntil(() => false, 3, null);
            Assert.That(Degrees(Math.Abs(pilot.See.roll)), Is.LessThan(3));
        }

        [Test]
        public void The_guard_keeps_it_flying_whatever_happens([Values] bool brake)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(0, 400, 600, guard: true);
            pilot.FlyUntil(() => false, 40, () =>
            {
                if (brake)
                {
                    pilot.HoldBrake();
                }

                Assert.That(session.Controls.Arcade.Falling, Is.False);
            });
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(pilot.See.calibratedKnots, Is.InRange(155, 200));
            Assert.That(session.Warnings.Is(Warning.Stall), Is.False);
        }

        // Out of the approach by raising the wheels: the help on the way in had closed the throttle.
        [Test]
        public void Raising_the_wheels_on_the_way_in_keeps_the_aircraft_in_the_air()
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings(), new PilotLog(), Terrain);
            session.SetLayout(ScreenLayout.Phone);
            session.Begin(new FlightPlan { start = StartPoint.Approach, hour = 9, weather = WeatherKind.Clear });
            var pilot = new SyntheticPilot(session);
            pilot.FlyUntil(() => false, 20, null);
            Assert.That(session.Controls.Touch.Throttle.Value, Is.LessThan(0.02));
            pilot.Tap(WidgetId.Gear);
            pilot.FlyUntil(() => false, 30, () => Assert.That(session.Controls.Arcade.Falling, Is.False));
            Assert.That(session.Controls.GearDown, Is.False);
            Assert.That(pilot.See.calibratedKnots, Is.GreaterThan(200));
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
        }

        // With the wheels out the brake is for the last bit of speed, not for the last bit of height.
        [Test]
        public void With_the_wheels_out_the_brake_never_stops_it_in_the_air()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(0.3, 260);
            pilot.Tap(WidgetId.Gear);
            pilot.FlyUntil(() => false, 40, () =>
            {
                pilot.HoldBrake();
                Assert.That(session.Controls.Arcade.Falling, Is.False);
            });
            Assert.That(session.Controls.GearDown, Is.True);
            Assert.That(pilot.See.calibratedKnots, Is.InRange(125, 165));
        }

        [Test]
        public void It_says_what_to_do_and_afterwards_what_went_wrong()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(Gate, 300, 250);
            Assert.That(Shown(session, HudPalette.Danger), Is.False);
            pilot.FlyUntil(() => session.Warnings.Is(Warning.Stall), 10, pilot.HoldBrake);
            Assert.That(Shown(session, HudPalette.Danger), Is.True, "a word about it on the display");
            pilot.FlyUntil(() => false, 25, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));
            Assert.That(session.Loss.fell, Is.True);
            Assert.That(session.Loss.Text(TestData.Texts("es")), Does.Contain("sin velocidad"));
            Assert.That(session.Loss.Text(TestData.Texts("en")), Does.Contain("out of speed"));

            // Flown into the water at speed it is something else.
            (session, pilot) = Begin(Gate, 300, 250);
            pilot.FlyUntil(() => false, 25, () => pilot.Stick(-1, 0));
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));
            Assert.That(session.Loss.fell, Is.False);
        }

        // Whether anything is drawn in this colour, whatever its opacity. Half a second covers a blinking word.
        private static bool Shown(FlightSession session, uint colour)
        {
            var canvas = new VectorCanvas(32768);
            for (int i = 0; i < 30; i++)
            {
                session.Update(new SessionInput(), 1 / 60.0);
                session.DrawOverlay(canvas);
                for (int k = 0; k < canvas.VertexCount; k++)
                {
                    if ((canvas.Vertices[k].color & 0xFFFFFF) == (colour & 0xFFFFFF))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
