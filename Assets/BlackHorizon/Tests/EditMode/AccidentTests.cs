using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>Whole flights that go wrong: into the ground, the sea, trees and buildings, with and without a way back.</summary>
    public sealed class AccidentTests
    {
        private const double Frame = 1 / 60.0;
        private static readonly CalderCoast Terrain = new CalderCoast();
        private static readonly double Field = AirfieldLayout.Elevation;

        private List<SessionEvent> _events;

        private (FlightSession session, SyntheticPilot pilot) Begin(StartPoint start = StartPoint.OverTheIslands,
            ControlScheme scheme = ControlScheme.Arcade)
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = scheme }, new PilotLog(), Terrain);
            session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            session.EventRaised += _events.Add;
            session.Begin(new FlightPlan { start = start, hour = 9 });
            return (session, new SyntheticPilot(session));
        }

        private static void Place(FlightSession session, double north, double east, double altitude, double headingDeg, double knots,
            double gammaDeg = 0, bool gear = false)
        {
            session.Aircraft.ResetInFlight(new Vec3d(north, east, -altitude), headingDeg * SimMath.Deg2Rad, knots * SimMath.KnotsToMs,
                gammaDeg * SimMath.Deg2Rad, 0.5, gear);
            session.Controls.Reset(session.Aircraft.State, session.Aircraft.Telemetry, gear);
        }

        /// <summary>Puts the aircraft in front of something and lets it fly straight on, at a height above its foot.</summary>
        private static void Aim(FlightSession session, PropKind kind, double height, double knots, double from, double aside = 0)
        {
            PropPlacement p = AirfieldLayout.Props.First(q => q.Kind == kind);
            Place(session, p.North - from, p.East + aside, Field + height, 0, knots);
        }

        private static void Watch(FlightSession session, double seconds, Func<bool> until = null)
        {
            for (int i = 0; i < seconds * 60 && !(until?.Invoke() ?? false); i++)
            {
                session.Update(default, Frame);
            }
        }

        private static uint Bits(params AirframePart[] parts) => parts.Aggregate(0u, (bits, part) => bits | AirframeDamage.Bit(part));

        private static void Tear(FlightSession session, AirframePart part)
        {
            RigidState s = session.Aircraft.State;
            session.Aircraft.Hit(part, 1, CrashCause.Tree, s.position + s.attitude.Rotate(session.Aircraft.Damage.Config(part).to));
        }

        private bool Heard(SessionCue cue) => _events.Any(e => e.cue == cue);

        [Test]
        public void Every_scheme_can_crash_into_everything([Values] ControlScheme scheme,
            [Values(CrashCause.Terrain, CrashCause.Water, CrashCause.Tree, CrashCause.Building)] CrashCause what)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(scheme: scheme);
            switch (what)
            {
                case CrashCause.Terrain: Place(session, 200, 1500, Field + 260, 270, 350, -30); break;
                case CrashCause.Water: Place(session, -9000, -14000, 260, 180, 350, -30); break;
                case CrashCause.Tree: Place(session, -5150, 768, 62, 0, 300); break;
                default: Aim(session, PropKind.MaintenanceHangar, 10, 300, 420); break;
            }

            pilot.FlyUntil(() => session.Lost, 12, () => pilot.Stick(what == CrashCause.Terrain || what == CrashCause.Water ? -1 : 0, 0));
            Assert.That(session.Lost, Is.True, $"still flying at {session.Position}");
            Assert.That(session.Loss.cause, Is.EqualTo(what));
            Watch(session, 20, () => session.Over);
            Assert.That(session.Over, Is.True, "the word about it comes by itself");
            Assert.That(session.Log.aircraftLost, Is.EqualTo(1));
        }

        [Test]
        public void A_wing_tip_in_the_grass_comes_off_and_the_aircraft_flies_on()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            Place(session, 150, 1500, Field + 3.3, 270, 260);
            RigidState level = session.Aircraft.State;
            pilot.FlyUntil(() => session.Aircraft.Damage.Any, 6, () => pilot.Stick(0, 1));
            AirframeDamage damage = session.Aircraft.Damage;
            Assert.That(damage.Missing, Is.EqualTo(Bits(AirframePart.RightTip)), $"{level.position} {session.Loss.cause}");
            Assert.That(damage.Controllable, Is.True);
            Assert.That(session.Lost, Is.False);
            SessionEvent torn = _events.First(e => e.cue == SessionCue.PartLost);
            Assert.That(torn.cause, Is.EqualTo(CrashCause.Terrain));
            Assert.That(torn.parts, Is.EqualTo(damage.Missing));
            Assert.That(Pieces(session), Is.EqualTo(1), "the tip falls down as a piece");
            // Upwards, away from there.
            pilot.FlyUntil(() => pilot.See.radarAltitudeFt > 600, 20, () => pilot.Stick(0.7, -0.45));
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause}");
            Assert.That(pilot.See.radarAltitudeFt, Is.GreaterThan(600));
        }

        // It falls down behind the aircraft, one hears it, and that is all.
        [Test]
        public void A_panel_that_falls_off_is_no_accident()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            Place(session, -9000, -14000, 900, 180, 350);
            pilot.FlyUntil(() => false, 1, null);
            session.Aircraft.Hit(AirframePart.RightWing, 0.35, CrashCause.Gunfire, session.Position);
            pilot.FlyUntil(() => false, 0.1, null);
            SessionEvent torn = _events.Single(e => e.cue == SessionCue.PartLost);
            Assert.That(torn.parts, Is.EqualTo(Bits(AirframePart.RightFlap)));
            Assert.That(torn.loudness, Is.LessThan(0.5));
            Assert.That(Pieces(session), Is.EqualTo(1));
            pilot.FlyUntil(() => false, 6, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(session.Lost, Is.False);
            Assert.That(session.Position.z, Is.LessThan(-700), "it still flies where the pilot wants");

            // Whatever ends the flight later, the card does not list it.
            Tear(session, AirframePart.RightWing);
            string text = session.Loss.Text(TestData.Texts("es"));
            Assert.That(session.Lost, Is.True);
            Assert.That(session.Loss.parts & AirframeDamage.Panels, Is.Zero);
            Assert.That(text, Does.Contain("ala derecha").And.Not.Contain("part."));
        }

        private static int Pieces(FlightSession session)
        {
            int count = 0;
            for (int i = 0; i < DebrisField.Capacity; i++)
            {
                count += session.Trails.Debris[i].id != 0 ? 1 : 0;
            }

            return count;
        }

        // Without a tip it pulls to that side the whole way. It can be brought back, and standing still repairs it.
        [Test]
        public void Without_a_small_part_one_can_come_back_and_land(
            [Values(AirframePart.LeftTip, AirframePart.RightTip, AirframePart.RightTail, AirframePart.Fin, AirframePart.Nose)] AirframePart part,
            [Values] bool byHand) => ComeBackAndLand(part, 1, byHand);

        // The same with any part shot to pieces that is still there.
        [Test]
        public void Shot_up_one_can_come_back_and_land(
            [Values(AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTail, AirframePart.Fin, AirframePart.Engine)] AirframePart part,
            [Values] bool byHand) => ComeBackAndLand(part, 0.8, byHand);

        private void ComeBackAndLand(AirframePart part, double lost, bool byHand)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            session.Controls.Settings.landingHelp = !byHand;
            RunwayGuide runway = session.Runway;
            Vec3d start = runway.AimPoint - runway.direction * 9000 - new Vec3d(0, 0, 620);
            Place(session, start.x, start.y, -start.z, Math.Atan2(runway.direction.y, runway.direction.x) * SimMath.Rad2Deg + 25, 260);
            pilot.FlyUntil(() => false, 1, null);
            RigidState s = session.Aircraft.State;
            session.Aircraft.Hit(part, lost, CrashCause.Gunfire, s.position + s.attitude.Rotate(session.Aircraft.Damage.Config(part).to));
            Assert.That(session.Lost, Is.False);
            Vec3d gate = runway.AimPoint - runway.direction * 5000 - new Vec3d(0, 0, 330);
            pilot.FlyUntil(() => Vec3d.Dot(gate - session.Position, runway.direction) < 0, 60, () => pilot.HeadFor(gate));
            pilot.Tap(WidgetId.Gear);
            if (!byHand)
            {
                pilot.LetGo();
            }

            bool landed = pilot.FlyUntil(() => Heard(SessionCue.Landed), 170, !byHand ? (Action)null : () =>
            {
                if (pilot.See.weightOnWheels)
                {
                    pilot.LetGo();
                    pilot.HoldBrake();
                    return;
                }

                pilot.Throttle(0);
                pilot.FlyApproach(session.Runway);
            });
            Assert.That(landed, Is.True, $"{session.Phase} {session.CrashCause} at {session.Position}, {session.Aircraft.Damage.Missing:X}");
            TestContext.WriteLine($"{session.LastLanding.grade} {session.LastLanding.score}, {session.LastLanding.sinkFpm:F0} fpm, "
                + $"{session.LastLanding.centrelineOffset:F1} m beside the centreline");
            Assert.That(session.Aircraft.Damage.Health(part), Is.LessThan(0.3), "nothing is mended before it stands");
            bool repaired = pilot.FlyUntil(() => Heard(SessionCue.Repaired), 10, null);
            Assert.That(repaired, Is.True);
            Assert.That(session.Aircraft.Damage.Any, Is.False);
            Assert.That(session.Log.aircraftLost, Is.Zero);
        }

        // The help still finds the runway for an aircraft whose wheels are gone, and nothing pushes it along on its belly.
        [Test]
        public void Without_wheels_the_landing_help_brings_it_down_on_its_belly()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            Assert.That(pilot.FlyUntil(() => session.Controls.LandsItself, 60, null), Is.True);
            foreach (AirframePart leg in new[] { AirframePart.NoseGear, AirframePart.LeftGear, AirframePart.RightGear })
            {
                Tear(session, leg);
            }

            Assert.That(session.Controls.LandsItself, Is.True);
            double pushed = 0;
            bool down = false;
            pilot.FlyUntil(() => session.Phase != SessionPhase.Flying, 170, () =>
            {
                down |= session.Aircraft.Telemetry.onHull;
                pushed = Math.Max(pushed, down ? session.Aircraft.Telemetry.throttle : 0);
            });
            Assert.That(session.CrashCause, Is.EqualTo(CrashCause.Stranded));
            Assert.That(session.Loss.unharmed, Is.True);
            Assert.That(Math.Abs(session.Position.x - session.Runway.threshold.x), Is.LessThan(20), "on the runway");
            Assert.That(pushed, Is.LessThan(0.3), "and the engine idles");
        }

        [Test]
        public void Without_a_wing_it_spins_down_whatever_the_pilot_does([Values(AirframePart.LeftWing, AirframePart.RightWing)] AirframePart wing,
            [Values(ControlScheme.Arcade, ControlScheme.VirtualStick)] ControlScheme scheme)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(scheme: scheme);
            pilot.FlyUntil(() => false, 1, null);
            Tear(session, wing);
            Assert.That(session.Lost, Is.True);
            double turned = 0, start = session.Position.z;
            for (int i = 0; i < 60 * 8; i++)
            {
                pilot.Stick(1, wing == AirframePart.LeftWing ? 1 : -1);
                session.Update(default, Frame);
                turned += Math.Abs(session.Aircraft.State.angularVelocity.x) * Frame;
            }

            Assert.That(turned, Is.GreaterThan(2 * Math.PI), "it rolls over and over");
            Assert.That(session.Position.z - start, Is.GreaterThan(80), "and falls");
            Assert.That(pilot.Seconds, Is.LessThan(2));
            Assert.That(session.Loss.parts, Is.EqualTo(session.Aircraft.Damage.Missing & ~AirframeDamage.Panels));
            Watch(session, 5, () => session.Over);
            Assert.That(session.Over, Is.True, "nobody has to watch it to the end");
            Assert.That(session.Log.aircraftLost, Is.EqualTo(1), "and it counts, even if the player starts again before it hits");
        }

        [Test]
        public void Gently_on_the_water_one_climbs_out_and_it_sinks()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(scheme: ControlScheme.VirtualStick);
            Place(session, -9000, -14000, 2.2, 180, 150, -1.5);
            session.Controls.Touch.Throttle.Set(0);
            pilot.FlyUntil(() => session.Over, 60, null);
            Assert.That(session.CrashCause, Is.EqualTo(CrashCause.Ditched));
            Assert.That(session.Loss.unharmed && session.Loss.afloat, Is.True);
            double before = session.Position.z;
            Watch(session, 14);
            Assert.That(session.Position.z, Is.GreaterThan(before + 2), "it goes down");
            Assert.That(session.Position.z, Is.LessThan(20), "and the camera does not follow it to the bottom");
        }

        [Test]
        public void A_belly_landing_scrapes_to_a_stop([Values(0, 150)] double aside)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(scheme: ControlScheme.VirtualStick);
            Place(session, aside, 1300, Field + 2.2, 270, 165, -1.5);
            session.Controls.Touch.Throttle.Set(0);
            pilot.FlyUntil(() => session.Phase == SessionPhase.Crashed, 60, null);
            Assert.That(session.CrashCause, Is.EqualTo(CrashCause.Stranded));
            Assert.That(session.Loss.unharmed && session.Loss.wheelsUp, Is.True);
            Assert.That(session.Aircraft.Damage.Missing & ~AirframeDamage.Panels, Is.Zero, "whatever fell off, it was only panels");
            Assert.That(session.Log.aircraftLost, Is.Zero, "it can be mended");
            Assert.That(_events.Count(e => e.cue == SessionCue.Scrape), Is.GreaterThan(5), "sparks all the way");
        }

        [Test]
        public void Fast_and_flat_it_goes_to_pieces([Values] bool sea)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(scheme: ControlScheme.VirtualStick);
            if (sea)
            {
                Place(session, -9000, -14000, 8, 180, 420, -3);
            }
            else
            {
                Place(session, 150, 1300, Field + 8, 270, 420, -4);
            }

            pilot.FlyUntil(() => session.Phase == SessionPhase.Crashed, 20, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));
            Assert.That(session.Loss.unharmed, Is.False);
            Assert.That(session.Loss.knots, Is.EqualTo(420).Within(25), "the speed at which it touched, not what was left of it");
            Assert.That(Pieces(session), Is.GreaterThan(4));
        }

        // A hard landing folds the legs; the flight then ends where it comes to rest.
        [Test]
        public void Dropped_on_its_wheels_it_loses_them()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            session.Controls.Settings.landingHelp = false;
            Place(session, 0, 1200, Field + 9, 270, 145, -5, gear: true);
            pilot.FlyUntil(() => session.Phase == SessionPhase.Crashed, 60, () => pilot.Stick(session.Aircraft.Damage.Any ? 0 : -1, 0));
            uint legs = Bits(AirframePart.LeftGear, AirframePart.RightGear, AirframePart.NoseGear);
            Assert.That(session.Aircraft.Damage.Missing & legs, Is.Not.Zero);
            Assert.That(session.Loss.cause, Is.EqualTo(CrashCause.GearCollapse));
            Assert.That(Heard(SessionCue.Landed), Is.False, "nobody gets points for that");
        }

        // The card names what the accident began with, not the last thing the wreck touched.
        [Test]
        public void The_report_names_the_first_blow()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            Place(session, 150, 1400, Field + 25, 270, 260);
            pilot.FlyUntil(() => false, 0.5, null);
            Tear(session, AirframePart.LeftWing);
            pilot.FlyUntil(() => session.Phase == SessionPhase.Crashed, 20, null);
            Watch(session, 20, () => session.Phase == SessionPhase.Crashed);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));
            Assert.That(session.CrashCause, Is.Not.EqualTo(CrashCause.Tree), "it ended on the ground");
            Assert.That(session.Loss.cause, Is.EqualTo(CrashCause.Tree));
            string text = session.Loss.Text(TestData.Texts("es"));
            Assert.That(text, Does.Contain("árbol"));
            Assert.That(text, Does.Contain("ala izquierda"));
            Assert.That(text, Does.Not.Contain("punta del ala izquierda"), "the wing took it along");
        }

        [Test]
        public void Every_way_to_lose_it_has_words([Values("en", "es")] string language)
        {
            TextTable texts = TestData.Texts(language);
            uint loose = (1u << AirframeDamage.PartCount) - 1 & ~Bits(AirframePart.Fuselage, AirframePart.Engine) & ~AirframeDamage.Panels;
            foreach (CrashCause cause in Enum.GetValues(typeof(CrashCause)))
            {
                foreach (bool resting in new[] { false, true })
                {
                    var report = new LossReport
                    {
                        cause = cause, knots = 251.4, resting = resting, unharmed = resting, wheelsUp = resting, parts = loose,
                    };
                    foreach (string line in new[] { report.Title(texts), report.Text(texts) })
                    {
                        Assert.That(line, Does.Not.Contain("lost.").And.Not.Contain("part.").And.Not.Contain("{"), $"{cause}");
                        Assert.That(line, Is.Not.Empty);
                    }

                    foreach (AirframePart part in Enum.GetValues(typeof(AirframePart)))
                    {
                        if ((loose & AirframeDamage.Bit(part)) != 0)
                        {
                            report.parts = AirframeDamage.Bit(part);
                            Assert.That(report.Text(texts), Does.Contain(texts["part." + part]), $"{part}");
                        }
                    }
                }
            }
        }

        /// <summary>Knots, degrees below the horizon.</summary>
        private static readonly object[] Dives =
        {
            new object[] { 220, 20 }, new object[] { 220, 60 }, new object[] { 350, 10 }, new object[] { 350, 35 }, new object[] { 350, 65 },
            new object[] { 500, 8 }, new object[] { 500, 30 }, new object[] { 500, 60 },
        };

        // Whoever pulls when the warning comes, after a moment to understand it, gets away. And it does not come for nothing.
        [TestCaseSource(nameof(Dives))]
        public void The_warning_comes_in_time(int knots, int steep)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            double height = 40 + 4.2 * knots * SimMath.KnotsToMs * Math.Sin(steep * SimMath.Deg2Rad) + 250;
            Place(session, -9000, -14000, height, 180, knots, -steep);
            // The thumb holds this dive.
            void Dive() => pilot.HoldPath(-steep * SimMath.Deg2Rad, 0);
            bool warned = pilot.FlyUntil(() => session.Warnings.Is(Warning.PullUp), 20, Dive);
            Assert.That(warned, Is.True, $"{session.Phase} without a word");
            double left = pilot.See.radarAltitudeFt * SimMath.FeetToMetres / Math.Max(1, session.Aircraft.State.velocity.z);
            pilot.FlyUntil(() => false, 0.35, Dive);
            double lowest = double.MaxValue;
            pilot.FlyUntil(() => pilot.See.gamma > 0.3, 8, () =>
            {
                pilot.Stick(1, 0);
                lowest = Math.Min(lowest, pilot.See.radarAltitudeFt * SimMath.FeetToMetres);
            });
            TestContext.WriteLine($"{left:F1} s before the sea, lowest {lowest:F0} m");
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying), $"{session.CrashCause}");
            Assert.That(session.Aircraft.Damage.Any, Is.False);
            Assert.That(lowest, Is.GreaterThan(3));
            Assert.That(left, Is.LessThan(7), "early enough is not the same as always");
        }

        [Test]
        public void Low_and_level_nothing_warns()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            Place(session, -9000, -14000, 25, 180, 400);
            pilot.FlyUntil(() => false, 15, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(_events.Any(e => e.cue == SessionCue.Warning && ((Warning)(int)e.value & Warning.PullUp) != 0), Is.False);
        }

        // The runway, the way to it and the first metres after take-off are clear of everything that stands around.
        [Test]
        public void Nothing_stands_in_the_way_of_a_landing([Values] WeatherKind weather)
        {
            (FlightSession session, SyntheticPilot pilot) = Begin(StartPoint.Approach);
            session.SetConditions(9, weather);
            bool landed = pilot.FlyUntil(() => Heard(SessionCue.Landed), 170, null);
            Assert.That(landed, Is.True, $"{session.Phase} {session.CrashCause} at {session.Position}");
            Assert.That(session.Aircraft.Damage.Any, Is.False);
            Assert.That(Heard(SessionCue.Scrape), Is.False);
        }

        /// <summary>Which lamps were lit at any moment of two and a half seconds; the strobes flash.</summary>
        private static bool[] Burning(FlightSession session)
        {
            var lit = new bool[AircraftLamps.Count];
            // What was torn off a moment ago still shines until the next frame.
            session.Update(default, Frame);
            Watch(session, 2.5, () =>
            {
                for (int i = 0; i < lit.Length; i++)
                {
                    LampInstance lamp = session.Lamps.Lamps[i];
                    lit[i] |= lamp.r + lamp.g + lamp.b > 0;
                }

                return false;
            });
            return lit;
        }

        // The part whose middle line runs closest to the place of a lamp on the aircraft.
        private static AirframePart Carrier(FlightSession session, in LampInstance lamp)
        {
            Vec3d at = session.Attitude.InverseRotate(new Vec3d(lamp.z, lamp.x, -lamp.y) - session.Position);
            return ((AirframePart[])Enum.GetValues(typeof(AirframePart))).OrderBy(part =>
            {
                PartConfig bar = session.Aircraft.Config.parts.First(p => p.part == part.ToString());
                Vec3d along = bar.to - bar.from;
                return Vec3d.Distance(at, bar.from + along * SimMath.Clamp01(Vec3d.Dot(at - bar.from, along) / along.SqrMagnitude));
            }).First();
        }

        // It goes out with the part it sits on, also when a wing takes the tip along, and no other lamp does.
        [Test]
        public void A_lamp_goes_out_with_the_part_it_sits_on([Values] AirframePart part)
        {
            (FlightSession session, SyntheticPilot _) = Begin();
            session.Model = TestData.LoadRig("kestrel");
            session.SetConditions(23, WeatherKind.Clear);
            Place(session, -9000, -14000, 1500, 180, 220, gear: true);
            Assert.That(Burning(session), Is.All.True, "all of them burn on a whole aircraft with its wheels out");
            Assert.That(session.Lamps.Beam, Is.EqualTo(1).Within(0.01), "and it is night");
            AirframePart[] carriers = session.Lamps.Lamps.Select(lamp => Carrier(session, lamp)).ToArray();
            Assert.That(carriers, Has.Member(AirframePart.LeftTip).And.Member(AirframePart.RightTip).And.Member(AirframePart.NoseGear));

            Tear(session, part);
            bool[] lit = Burning(session);
            AirframeDamage damage = session.Aircraft.Damage;
            for (int i = 0; i < lit.Length; i++)
            {
                Assert.That(lit[i], Is.EqualTo(!damage.Destroyed && damage.Has(carriers[i])), $"lamp {i} on the {carriers[i]}");
            }

            Assert.That(session.Lamps.Beam > 0, Is.EqualTo(!damage.Destroyed && damage.Has(AirframePart.NoseGear)), "the beam of the landing light");
        }

        /// <summary>Share of the light from the wreck that comes through the smoke to somebody who looks from there.</summary>
        private static double Seen(FlightSession session, in Vec3d eye, PuffInstance[] scratch)
        {
            Vec3d line = session.Position - eye;
            double length = line.Magnitude, through = 1;
            int count = session.Trails.Puffs.Write(scratch, Vec3d.Zero, eye);
            for (int i = 0; i < count; i++)
            {
                PuffInstance puff = scratch[i];
                Vec3d to = new Vec3d(puff.z, puff.x, -puff.y) - eye;
                double ahead = Vec3d.Dot(to, line) / length, aside = (to - line * (ahead / length)).Magnitude;
                // What rises right at the wreck belongs to it.
                if (ahead > 2 && ahead < length - 14 && aside < puff.size)
                {
                    through *= 1 - puff.alpha * (1 - aside / puff.size);
                }
            }

            return through;
        }

        // The wreck slides on for a while and leaves its smoke behind, where the view was a moment ago. Later the wind takes it along.
        [Test]
        public void The_view_of_a_wreck_stays_out_of_its_smoke([Values] WeatherKind weather, [Values(0, 90, 180, 270)] double heading)
        {
            (FlightSession session, SyntheticPilot _) = Begin(scheme: ControlScheme.VirtualStick);
            session.SetConditions(9, weather);
            Place(session, 200, 1500, Field + 200, heading, 300, -50);
            Watch(session, 10, () => session.Phase == SessionPhase.Crashed);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Crashed));

            var scratch = new PuffInstance[PuffField.Capacity];
            Vec3d wind = session.FieldWind, last = session.Position;
            double upwind = Math.Atan2(-wind.y, -wind.x), widest = 0, worst = 1, behind = 1;
            Watch(session, 25, () =>
            {
                Vec3d eye = session.Camera.Pose.position, back = eye - session.Position, drift = wind - (session.Position - last) / Frame;
                last = session.Position;
                if (session.SinceCrash > 1.5)
                {
                    worst = Math.Min(worst, Seen(session, eye, scratch));
                    var there = new Vec3d(drift.x, drift.y, 0);
                    behind = Math.Min(behind, Seen(session, last + there.Normalized * 62 + new Vec3d(0, 0, back.z), scratch));
                }

                if (session.SinceCrash > 17)
                {
                    widest = Math.Max(widest, Math.Abs(SimMath.WrapPi(Math.Atan2(back.y, back.x) - upwind)));
                }

                return false;
            });
            TestContext.WriteLine($"{worst:P0} of the light gets through, {behind:P0} to where the smoke goes; "
                + $"at rest {widest * SimMath.Rad2Deg:F0} degrees from upwind");
            Assert.That(worst, Is.GreaterThan(0.8), "the smoke hides nothing");
            Assert.That(behind, Is.LessThan(0.5), "there is smoke that could");
            Assert.That(widest * SimMath.Rad2Deg, Is.LessThan(66));
        }

        [Test]
        public void After_a_loss_everything_begins_anew()
        {
            (FlightSession session, SyntheticPilot pilot) = Begin();
            Place(session, -9000, -14000, 120, 180, 350, -40);
            pilot.FlyUntil(() => session.Phase == SessionPhase.Crashed, 10, () => pilot.Stick(-1, 0));
            Watch(session, 6);
            Assert.That(session.Over, Is.True);
            session.Restart();
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
            Assert.That(session.Lost || session.Over || session.Aircraft.Damage.Any, Is.False);
            Assert.That(Pieces(session), Is.Zero);
            Assert.That(session.Loss.Text(TestData.Texts("en")), Is.Empty);
            pilot.FlyUntil(() => false, 5, null);
            Assert.That(session.Phase, Is.EqualTo(SessionPhase.Flying));
        }
    }
}
