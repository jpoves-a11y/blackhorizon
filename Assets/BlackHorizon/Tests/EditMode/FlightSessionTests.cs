using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Audio;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>Whole flights through the same interface the game uses: touches and tilt in, events out.</summary>
    public sealed class FlightSessionTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();

        private List<SessionEvent> _events;

        private FlightSession Create(ControlScheme scheme)
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = scheme }, new PilotLog(), Terrain);
            session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            session.EventRaised += _events.Add;
            return session;
        }

        private bool Heard(SessionCue cue) => _events.Any(e => e.cue == cue);

        /// <summary>The four schemes, and the assisted one a second time with its joystick instead of a finger in the view.</summary>
        private static readonly object[] WaysToSteer =
        {
            new object[] { ControlScheme.Gyroscope, false },
            new object[] { ControlScheme.VirtualStick, false },
            new object[] { ControlScheme.TouchAssisted, false },
            new object[] { ControlScheme.TouchAssisted, true },
            new object[] { ControlScheme.Advanced, false },
        };

        [Test]
        public void Changing_the_conditions_leaves_the_aircraft_alone()
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            Vec3d before = session.Aircraft.State.position;
            session.SetConditions(21, WeatherKind.AfterRain);
            Assert.That(session.Aircraft.State.position, Is.EqualTo(before));
            Assert.That(session.Sky.State.lamps, Is.GreaterThan(0.9));
            Assert.That(session.Ground.Wetness, Is.GreaterThan(0.5));
            session.Restart();
            Assert.That(session.Plan.hour, Is.EqualTo(21), "a restart keeps what the player chose");
            Assert.That(session.Plan.start, Is.EqualTo(StartPoint.OverTheIslands));
        }

        [TestCaseSource(nameof(WaysToSteer))]
        public void Take_off_and_climb_with_every_scheme(ControlScheme scheme, bool joystick)
        {
            FlightSession session = Create(scheme);
            session.Begin(new FlightPlan { start = StartPoint.Runway, hour = 9, guided = true });
            var pilot = new SyntheticPilot(session) { Joystick = joystick };
            double offCentre = 0;
            bool airborne = pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 80, 40, () =>
            {
                FlightTelemetry t = pilot.See;
                pilot.Throttle(1);
                offCentre = Math.Max(offCentre, Math.Abs(session.Position.x));
                double drift = SimMath.WrapPi(-Math.PI / 2 - t.heading) - session.Position.x * 0.004;
                pilot.Rudder(t.weightOnWheels ? drift * 5 : 0);
                double pull = t.calibratedKnots > 145 ? (10 * SimMath.Deg2Rad - t.pitch) * 5 : 0;
                pilot.Stick(pull, -t.roll);
            });
            Assert.That(airborne, Is.True, $"{pilot.Seconds:F0} s, {pilot.See.calibratedKnots:F0} kt");
            Assert.That(offCentre, Is.LessThan(12), "stays on the runway");
            Assert.That(Heard(SessionCue.Liftoff), Is.True);
            Assert.That(session.Log.takeoffs, Is.EqualTo(1));

            pilot.Tap(WidgetId.Gear);
            bool climbed = pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 1200, 40,
                () => pilot.HoldPath(9 * SimMath.Deg2Rad, 0));
            Assert.That(climbed, Is.True);
            Assert.That(pilot.See.gear, Is.LessThan(0.01));
            Assert.That(Heard(SessionCue.GearLocked), Is.True);
            Assert.That(session.Guide.Step, Is.GreaterThanOrEqualTo(GuideStep.Steer));
        }

        [TestCaseSource(nameof(WaysToSteer))]
        public void Approach_landing_and_stop_with_every_scheme(ControlScheme scheme, bool joystick)
        {
            FlightSession session = Create(scheme);
            session.Begin(new FlightPlan { start = StartPoint.Approach, hour = 9, guided = true });
            var pilot = new SyntheticPilot(session) { Joystick = joystick };
            RunwayGuide runway = session.Runway;
            Assert.That(runway.name, Is.EqualTo("09"));

            bool down = pilot.FlyUntil(() => Heard(SessionCue.Touchdown), 160, () =>
            {
                double height = pilot.See.radarAltitudeFt;
                if (scheme == ControlScheme.TouchAssisted && !joystick)
                {
                    pilot.PointAt(runway.AimPoint + runway.direction * (height < 60 ? 900 : 0));
                    return;
                }

                if (scheme == ControlScheme.Advanced && height > 25)
                {
                    pilot.HoldApproachSpeed();
                }
                else if (height < 25)
                {
                    pilot.Throttle(0);
                }

                pilot.FlyApproach(runway);
            });
            Assert.That(down, Is.True, $"touchdown after {pilot.Seconds:F0} s at {session.Position}, {session.CrashCause}");

            pilot.LetGo();
            bool stopped = pilot.FlyUntil(() => Heard(SessionCue.Landed), 60, () =>
            {
                pilot.Throttle(0);
                pilot.HoldBrake();
                double drift = SimMath.WrapPi(Math.PI / 2 - pilot.See.heading) + session.Position.x * 0.004;
                pilot.Rudder(drift * 4);
                pilot.Stick(0, scheme == ControlScheme.Advanced ? 0 : drift * 4);
            });
            LandingReport report = session.LastLanding;
            TestContext.WriteLine($"{scheme}: {report.grade} {report.score}, sink {report.sinkFpm:F0} fpm, {report.speedKnots:F0} kt, "
                + $"{report.centrelineOffset:F1} m off centre, {report.longitudinalError:F0} m from the aiming point, "
                + $"roll-out {report.rollout:F0} m, {report.bounces} bounces");
            Assert.That(stopped, Is.True, $"ends at {session.Position}");
            Assert.That(report.offRunway, Is.False);
            Assert.That(report.sinkFpm, Is.LessThan(700));
            Assert.That(report.centrelineOffset, Is.LessThan(12));
            Assert.That(report.grade, Is.GreaterThanOrEqualTo(LandingGrade.Acceptable));
            Assert.That(session.Log.landings, Is.EqualTo(1));
            Assert.That(session.Guide.Step, Is.EqualTo(GuideStep.Finished).Or.EqualTo(GuideStep.Brake));
        }

        [Test]
        public void The_guided_first_flight_can_be_completed_by_following_the_prompts([Values] bool joystick)
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = StartPoint.Runway, hour = 17, guided = true });
            var pilot = new SyntheticPilot(session) { Joystick = joystick };
            var steps = new List<GuideStep>();
            bool finished = pilot.FlyUntil(() => Heard(SessionCue.Landed), 600, () =>
            {
                GuideStep step = session.Guide.Step;
                if (steps.Count == 0 || steps[steps.Count - 1] != step)
                {
                    steps.Add(step);
                }

                FlightTelemetry t = pilot.See;
                switch (step)
                {
                    case GuideStep.PushThrottle: pilot.Throttle(1); break;
                    case GuideStep.RaiseGear:
                        if (session.Controls.GearDown && t.radarAltitudeFt > 100) pilot.Tap(WidgetId.Gear);
                        break;
                    case GuideStep.Steer:
                    case GuideStep.Lighthouse:
                        pilot.Throttle(0.55);
                        pilot.HeadFor(new Vec3d(2900, -8250, -420));
                        break;
                    case GuideStep.ReturnToBase:
                    {
                        pilot.Throttle(0.45);
                        Vec3d gate = session.Guide.Waypoint;
                        if (joystick || session.View.ProjectPoint(gate, out _, out _))
                        {
                            pilot.HeadFor(gate);
                        }
                        else
                        {
                            // Off screen: hold a finger at the side the arrow points to.
                            double side = SimMath.WrapPi(Math.Atan2(gate.y - session.Position.y, gate.x - session.Position.x) - t.track);
                            Vec3d ahead = session.Position + new Vec3d(Math.Cos(t.track + Math.Sign(side) * 0.5), Math.Sin(t.track + Math.Sign(side) * 0.5), 0) * 4000;
                            pilot.PointAt(ahead);
                        }

                        break;
                    }
                    case GuideStep.SlowDown:
                        pilot.Throttle(0.05);
                        pilot.HoldBrake();
                        pilot.HeadFor(session.Guide.Waypoint + session.Runway.direction * 5000 + new Vec3d(0, 0, 60));
                        break;
                    case GuideStep.LowerGear:
                        pilot.ReleaseBrake();
                        pilot.Tap(WidgetId.Gear);
                        break;
                    case GuideStep.FinalApproach when joystick:
                        pilot.FlyApproach(session.Runway);
                        break;
                    case GuideStep.FinalApproach:
                        pilot.PointAt(session.Runway.AimPoint + session.Runway.direction * (t.radarAltitudeFt < 60 ? 900 : 0));
                        break;
                    case GuideStep.Brake:
                        pilot.Throttle(0);
                        pilot.HoldBrake();
                        break;
                }
            });
            TestContext.WriteLine($"{pilot.Seconds:F0} s; " + string.Join(", ", steps));
            TestContext.WriteLine($"{session.LastLanding.grade} {session.LastLanding.score}, sink {session.LastLanding.sinkFpm:F0} fpm");
            Assert.That(finished, Is.True, $"stuck at {session.Guide.Step}, {session.Position}, {session.CrashCause}, {pilot.See.calibratedKnots:F0} kt");
            Assert.That(new[] { GuideStep.Lighthouse, GuideStep.LowerGear, GuideStep.Brake }, Is.SubsetOf(steps));
        }

        private (FlightSession session, SyntheticPilot pilot) Assisted(StartPoint start)
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = start, hour = 9 });
            return (session, new SyntheticPilot(session) { Joystick = true });
        }

        [Test]
        public void The_joystick_turns_level_and_letting_go_keeps_the_new_course([Values(-1, 1)] int side)
        {
            (_, SyntheticPilot pilot) = Assisted(StartPoint.OverTheIslands);
            double altitude = pilot.See.altitudeFt, track = pilot.See.track;
            pilot.FlyUntil(() => false, 5, () => pilot.Stick(0, side));
            Assert.That(SimMath.WrapPi(pilot.See.track - track) * side * SimMath.Rad2Deg, Is.InRange(40, 80), "a full push turns briskly");
            pilot.LetGo();
            pilot.FlyUntil(() => false, 3, null);
            Assert.That(pilot.See.roll * SimMath.Rad2Deg, Is.EqualTo(0).Within(2), "the wings come level by themselves");
            double course = pilot.See.track;
            pilot.FlyUntil(() => false, 20, null);
            Assert.That(SimMath.WrapPi(pilot.See.track - course) * SimMath.Rad2Deg, Is.EqualTo(0).Within(1));
            Assert.That(pilot.See.altitudeFt, Is.EqualTo(altitude).Within(80));
        }

        [Test]
        public void The_joystick_sets_a_climb_that_stays_and_a_push_ends_it()
        {
            (_, SyntheticPilot pilot) = Assisted(StartPoint.OverTheIslands);
            pilot.FlyUntil(() => false, 2.5, () => pilot.Stick(0.5, 0));
            pilot.LetGo();
            pilot.FlyUntil(() => false, 2, null);
            double climb = pilot.See.gamma * SimMath.Rad2Deg;
            Assert.That(climb, Is.InRange(8, 22));
            pilot.FlyUntil(() => false, 6, null);
            Assert.That(pilot.See.gamma * SimMath.Rad2Deg, Is.EqualTo(climb).Within(1.5));
            bool level = pilot.FlyUntil(() => pilot.See.gamma < 0.03, 8, () => pilot.Stick(-0.6, 0));
            Assert.That(level, Is.True);
            pilot.LetGo();
            pilot.FlyUntil(() => false, 3, null);
            double altitude = pilot.See.altitudeFt;
            pilot.FlyUntil(() => false, 10, null);
            Assert.That(pilot.See.altitudeFt, Is.EqualTo(altitude).Within(40), "nearly level means level");
        }

        [Test]
        public void Pulling_all_the_way_flies_a_loop_and_letting_go_recovers([Values] bool untilTheEnd)
        {
            (FlightSession session, SyntheticPilot pilot) = Assisted(StartPoint.OverTheIslands);
            pilot.FlyUntil(() => pilot.See.calibratedKnots > 390, 40, () => pilot.Throttle(1));
            double course = pilot.See.track;
            bool over = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) > 2.8 && pilot.See.gamma < 0.3, 16, () => pilot.Stick(1, 0));
            Assert.That(over, Is.True, "on its back over the top");
            Assert.That(pilot.See.calibratedKnots, Is.GreaterThan(140));
            if (untilTheEnd)
            {
                bool round = pilot.FlyUntil(() => Math.Abs(pilot.See.roll) < 0.4 && pilot.See.gamma > -0.1, 16, () => pilot.Stick(1, 0));
                Assert.That(round, Is.True, "and round");
            }

            pilot.LetGo();
            pilot.FlyUntil(() => false, 9, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(pilot.See.roll * SimMath.Rad2Deg, Is.EqualTo(0).Within(6), "wings level");
            Assert.That(pilot.See.gamma * SimMath.Rad2Deg, Is.InRange(-8, 36));
            double away = Math.Abs(SimMath.WrapPi(pilot.See.track - course)) * SimMath.Rad2Deg;
            Assert.That(away, untilTheEnd ? Is.LessThan(30) : Is.GreaterThan(150), "a whole loop comes back to the course, half of one turns round");
        }

        [TestCase(24, 0)]
        [TestCase(-20, 9)]
        [TestCase(12, -7)]
        public void A_tap_sends_the_aircraft_to_the_place_touched(double aside, double up)
        {
            (FlightSession session, SyntheticPilot pilot) = Assisted(StartPoint.OverTheIslands);
            pilot.FlyUntil(() => false, 1, null);
            double track = pilot.See.track + aside * SimMath.Deg2Rad, gamma = up * SimMath.Deg2Rad;
            pilot.TapAt(new Vec3d(Math.Cos(gamma) * Math.Cos(track), Math.Cos(gamma) * Math.Sin(track), -Math.Sin(gamma)));
            Assert.That(session.Controls.Assist.Travelling, Is.True);
            pilot.FlyUntil(() => false, 8, null);
            Assert.That(SimMath.WrapPi(pilot.See.track - track) * SimMath.Rad2Deg, Is.EqualTo(0).Within(1.5));
            Assert.That(pilot.See.gamma * SimMath.Rad2Deg, Is.EqualTo(up).Within(1.5));
            Assert.That(session.Controls.Assist.Travelling, Is.False, "it has arrived");
        }

        // Wheels that were forgotten allow hardly any load, so every dive has to end earlier.
        [Test]
        public void Forgotten_wheels_do_not_switch_off_the_protection([Values] bool joystick)
        {
            (FlightSession session, SyntheticPilot pilot) = Assisted(StartPoint.OverTheIslands);
            pilot.FlyUntil(() => pilot.See.calibratedKnots < 285, 40, () => pilot.Throttle(0));
            pilot.Tap(WidgetId.Gear);
            pilot.FlyUntil(() => pilot.See.calibratedKnots > 340, 60, () => pilot.Throttle(1));
            double lowest = double.MaxValue;
            bool lost = pilot.FlyUntil(() => session.Phase != SessionPhase.Flying, 60, () =>
            {
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
                if (joystick)
                {
                    pilot.Stick(-1, 0.4);
                }
                else
                {
                    pilot.PointAt(session.Position + new Vec3d(600, 900, 900));
                }
            });
            Assert.That(session.Controls.GearDown, Is.True);
            Assert.That(lost || session.Phase != SessionPhase.Flying, Is.False, $"{session.CrashCause} at {pilot.See.calibratedKnots:F0} kt");
            Assert.That(lowest, Is.InRange(40, 1500), "low, but not in the water");
        }

        // Thumbs that push the joystick anywhere, hold and tap at random, and change the view meanwhile: the ground is never hit.
        [Test]
        public void Careless_fingers_cannot_lose_the_aircraft([Range(1, 12)] int seed)
        {
            StartPoint start = seed % 2 == 0 ? StartPoint.FjordRun : StartPoint.OverTheIslands;
            (FlightSession session, SyntheticPilot pilot) = Assisted(start);
            var random = new Random(seed);
            TouchControls glass = session.Controls.Touch;
            ControlWidget stick = glass.Find(WidgetId.Stick);
            double Any(double from, double to) => from + random.NextDouble() * (to - from);
            for (int act = 0; act < 28; act++)
            {
                bool joystick = random.NextDouble() < 0.6;
                session.Camera.SetMode((CameraMode)random.Next(3));
                glass.Throttle.Set(Any(0.4, 1));
                glass.TouchDown(3, joystick ? stick.X : Any(230, 690), joystick ? stick.Y : Any(20, 370));
                glass.TouchMove(3, joystick ? stick.X + Any(-70, 70) : Any(230, 690), joystick ? stick.Y + Any(-70, 70) : Any(20, 370));
                bool flying = !pilot.FlyUntil(() => session.Phase != SessionPhase.Flying, Any(0.05, 5), null);
                glass.TouchUp(3);
                Assert.That(flying && session.Phase == SessionPhase.Flying, Is.True,
                    $"{session.CrashCause} after {pilot.Seconds:F0} s at {session.Position}");
            }
        }

        [Test]
        public void Letting_go_in_the_assisted_scheme_holds_a_level_course()
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            var pilot = new SyntheticPilot(session);
            pilot.FlyUntil(() => false, 6, () => pilot.PointAt(session.Position + new Vec3d(3000, 1500, 0)));
            pilot.LetGo();
            pilot.FlyUntil(() => false, 5, null);
            double altitude = pilot.See.altitudeFt, track = pilot.See.track;
            pilot.FlyUntil(() => false, 30, null);
            Assert.That(pilot.See.altitudeFt, Is.EqualTo(altitude).Within(80));
            Assert.That(SimMath.WrapPi(pilot.See.track - track) * SimMath.Rad2Deg, Is.EqualTo(0).Within(1.5));
            Assert.That(pilot.See.roll * SimMath.Rad2Deg, Is.EqualTo(0).Within(1.5));
        }

        [Test]
        public void The_assisted_scheme_refuses_to_fly_into_the_mountains()
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = StartPoint.FjordRun, hour = 9 });
            var pilot = new SyntheticPilot(session);
            double lowest = double.MaxValue;
            bool avoided = false;
            // The finger stays on a point at sea level in the middle of the massif.
            pilot.FlyUntil(() => false, 55, () =>
            {
                pilot.Throttle(0.7);
                pilot.PointAt(new Vec3d(14500, 13500, 0));
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt);
                avoided |= session.Controls.Assist.AvoidingTerrain;
            });
            TestContext.WriteLine($"lowest {lowest:F0} ft above ground");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause} at {session.Position}");
            Assert.That(avoided, Is.True);
            Assert.That(lowest, Is.GreaterThan(30));
        }

        [Test]
        public void Hitting_the_sea_ends_the_flight_and_restart_begins_a_new_one()
        {
            FlightSession session = Create(ControlScheme.VirtualStick);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            session.Camera.SetMode(CameraMode.Cockpit);
            var pilot = new SyntheticPilot(session);
            pilot.FlyUntil(() => false, 60, () => pilot.Stick(-0.4, 0));
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));
            Assert.That(session.CrashCause, Is.EqualTo(CrashCause.Water));
            Assert.That(_events.Count(e => e.cue == SessionCue.Crash), Is.EqualTo(1));
            Assert.That(_events.Any(e => e.cue == SessionCue.Warning && ((Warning)(int)e.value & Warning.PullUp) != 0), Is.True, "with a warning first");
            Assert.That(session.Camera.Mode, Is.EqualTo(CameraMode.Wreck));
            for (int i = 0; i < 180; i++)
            {
                session.Update(default, 1 / 60.0);
            }

            Assert.That(session.SinceCrash, Is.EqualTo(3).Within(0.05));
            Vec3d away = session.Camera.Pose.position - session.Position;
            Assert.That(away.Magnitude, Is.InRange(60, 110), "the view draws back");
            Vec3d sight = session.Camera.Pose.Forward;
            Assert.That(Vec3d.Dot(sight, away) / away.Magnitude, Is.LessThan(-0.98), "and looks at the place");
            session.Restart();
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(session.Camera.Mode, Is.EqualTo(CameraMode.Cockpit), "back in the seat the player chose");
            Assert.That(session.Log.aircraftLost, Is.EqualTo(1));
        }

        [Test]
        public void Gear_is_refused_on_the_ground_and_at_high_speed()
        {
            FlightSession session = Create(ControlScheme.VirtualStick);
            session.Begin(new FlightPlan { start = StartPoint.Runway, hour = 9 });
            session.Update(default, 1 / 60.0);
            session.ToggleGear();
            Assert.That(session.Controls.GearDown, Is.True);
            Assert.That(Heard(SessionCue.GearBlocked), Is.True);

            session.Begin(new FlightPlan { start = StartPoint.FjordRun, hour = 9 });
            session.Update(default, 1 / 60.0);
            Assert.That(session.Aircraft.Telemetry.calibratedKnots, Is.GreaterThan(300));
            session.ToggleGear();
            Assert.That(session.Controls.GearDown, Is.False);
        }

        [Test]
        public void Pausing_freezes_the_flight()
        {
            FlightSession session = Create(ControlScheme.TouchAssisted);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            session.Update(default, 1 / 60.0);
            session.SetPaused(true);
            Vec3d before = session.Position;
            for (int i = 0; i < 30; i++)
            {
                session.Update(default, 1 / 60.0);
            }

            Assert.That(session.Position, Is.EqualTo(before));
            session.SetPaused(false);
            session.Update(default, 1 / 60.0);
            Assert.That(session.Position, Is.Not.EqualTo(before));
        }

        [Test]
        public void A_frame_allocates_nothing([Values] ControlScheme scheme)
        {
            FlightSession session = Create(scheme);
            session.Begin(new FlightPlan { start = StartPoint.Approach, hour = 9, weather = WeatherKind.Breezy, guided = false });
            var canvas = new VectorCanvas(32768);
            var gravity = new SessionInput { gravity = new Vec3d(0.5, -8, -5) };
            void Run(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    session.Update(gravity, 1 / 60.0);
                    session.DrawOverlay(canvas);
                    session.DrawScreen(FlightSession.CockpitScreen.Left, canvas);
                    session.DrawScreen(FlightSession.CockpitScreen.Right, canvas);
                    session.DrawScreen(FlightSession.CockpitScreen.Standby, canvas);
                }
            }

            Run(120);
            int events = _events.Count;
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(120);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(_events.Count, Is.EqualTo(events), "an event would allocate in this test's own list");
            Assert.That(bytes, Is.Zero);
        }

        [Test]
        public void The_same_inputs_give_the_same_flight()
        {
            Vec3d Fly()
            {
                FlightSession session = Create(ControlScheme.VirtualStick);
                session.Begin(new FlightPlan { start = StartPoint.FjordRun, hour = 9, weather = WeatherKind.AfterRain });
                var pilot = new SyntheticPilot(session);
                pilot.FlyUntil(() => false, 10, () => pilot.Stick(0.2 * Math.Sin(pilot.Seconds), 0.4 * Math.Cos(pilot.Seconds * 0.7)));
                return session.Position;
            }

            Assert.That(Fly(), Is.EqualTo(Fly()));
        }

        [Test]
        public void Engine_gets_louder_with_power_and_quieter_with_distance()
        {
            var sound = new FlightSoundscape();
            double Roar(double power, double distance, bool cockpit)
            {
                var t = new FlightTelemetry { enginePower = power, rpm = 70 + power * 0.6, engineRunning = true };
                sound.Update(t, new ListenerFrame
                {
                    position = new Vec3d(-distance, 0, 0), sourceForward = new Vec3d(1, 0, 0), speedOfSound = 340, cockpit = cockpit,
                }, 1);
                return sound.Layers[(int)SoundLayer.Roar].gain;
            }

            Assert.That(Roar(50, 15, false), Is.GreaterThan(3 * Roar(5, 15, false)));
            double close = Roar(50, 15, false);
            Assert.That(Roar(50, 2000, false), Is.LessThan(0.1 * close));
            Assert.That(sound.Layers[(int)SoundLayer.Roar].cutoff, Is.LessThan(9000));
            Assert.That(Roar(50, 0, true), Is.LessThan(Roar(50, 1, false)));

            // Approaching aircraft sound higher, supersonic ones are not heard until they have passed.
            double Pitch(double speed)
            {
                var t = new FlightTelemetry { enginePower = 50, rpm = 100, engineRunning = true };
                for (int i = 0; i < 60; i++)
                {
                    sound.Update(t, new ListenerFrame
                    {
                        position = new Vec3d(500, 0, 0), sourceVelocity = new Vec3d(speed, 0, 0), sourceForward = new Vec3d(1, 0, 0), speedOfSound = 340,
                    }, 1 / 60.0);
                }

                return sound.Layers[(int)SoundLayer.Roar].pitch;
            }

            Assert.That(Pitch(150), Is.GreaterThan(1.5 * Pitch(-150)));
            Pitch(420);
            Assert.That(sound.Layers[(int)SoundLayer.Roar].gain, Is.Zero);
        }

        [TestCase(180, 1, 20, false, ExpectedResult = LandingGrade.Superb)]
        [TestCase(420, 4, 200, false, ExpectedResult = LandingGrade.Good)]
        [TestCase(850, 10, 400, false, ExpectedResult = LandingGrade.Rough)]
        [TestCase(150, 0, 0, true, ExpectedResult = LandingGrade.Rough)]
        public LandingGrade Landing_grades(double sink, double offset, double longitudinal, bool offRunway)
        {
            var report = new LandingReport { sinkFpm = sink, centrelineOffset = offset, longitudinalError = longitudinal, offRunway = offRunway };
            LandingJudge.Grade(ref report);
            return report.grade;
        }
    }
}
