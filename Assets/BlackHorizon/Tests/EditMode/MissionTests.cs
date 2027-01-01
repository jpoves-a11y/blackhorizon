using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Story;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The director of a flight: every order that a screenplay can give, and everything it can wait for.</summary>
    public sealed class MissionTests
    {
        private const double Frame = 1 / 60.0;
        private static readonly CalderCoast Terrain = new CalderCoast();
        private const string Frames = @"
person ada
side varkos
name: Ada Lum
==
call: Lamp
= Farol
says: Counts.
= Cuenta.
end
person bo
name: Bo
==
end
place reef -9000,-9000,0
name: The Reef
= El arrecife
place north 0,9000,600
place sea -9000,-4000,0
shot far -9000,-9300,60 -9000,-9000,10 40 2
shot near -9000,-9100,20 -9000,-9000,10 30 0
chapter test 1 1
title: Test
= Prueba
flight hop
";

        private static readonly string[] Setting = { "sky", "start", "targets", "add", "weapons", "guard", "circle", "lead", "route", "ghosts", "hide", "clock" };

        private FlightSession _session;
        private Storyteller _teller;
        private SyntheticPilot _pilot;
        private List<SessionEvent> _events;
        private List<Step> _noted;

        private Mission Mission => _session.Story;
        private MissionCast Cast => _session.Story.Cast;
        private Battle Battle => _session.Combat.Battle;

        /// <param name="lines">What the flight consists of. It begins over the sea unless it says something else.</param>
        private void Fly(string lines, bool start = true)
        {
            if (!lines.Contains("fly"))
            {
                // Whatever stands at the beginning and sets the stage belongs before it.
                string[] all = lines.Split('\n');
                int early = all.TakeWhile(l => Setting.Contains(l.Trim().Split(' ')[0])).Count();
                lines = string.Join("\n", all.Take(early).Append("fly").Concat(all.Skip(early)));
            }

            string text = Frames + (lines.Contains("start ") ? "" : "start 0,-9000,900 0 700\n") + lines + "\nend\n";
            Screenplay play = ScreenplayReader.Read(new[] { "test" }, new[] { text }, out string[] problems);
            Assert.That(problems, Is.Empty);
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                TestData.LoadWeapons()) { Texts = TestData.Texts("en") };
            _session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            _noted = new List<Step>();
            _session.EventRaised += _events.Add;
            Mission.Noted += _noted.Add;
            _pilot = new SyntheticPilot(_session);
            _teller = new Storyteller(play, new Facts());
            Mission.Prepare(_teller, play.Steps.First(s => s.Kind == StepKind.Flight));
            if (start)
            {
                Mission.Start();
            }
        }

        private bool Until(Func<bool> done, double seconds, Action everyFrame = null) => _pilot.FlyUntil(done, seconds, everyFrame ?? Hold);

        private void Hold() => _pilot.HoldPath((900 + _session.Position.z) * 0.0006, SimMath.WrapPi(-_pilot.See.track));

        private void Around() => _pilot.HoldPath((900 + _session.Position.z) * 0.0006, 0.3);

        private void Run(double seconds) => Until(() => false, seconds);

        private void Put(Vec3d at, double headingDeg = 0, double speed = 190)
        {
            _session.Aircraft.ResetInFlight(at, headingDeg * SimMath.Deg2Rad, speed, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
        }

        private ref readonly CastMember Who(string id) => ref Cast[Cast.Find(id)];

        private double AwayFrom(string id) => Vec3d.Distance(Who(id).position, _session.Position);

        // ---- The stage --------------------------------------------------------------------------------------------------------------------

        [Test]
        public void Before_the_flight_everything_stands_still_and_the_briefing_is_heard()
        {
            Fly("sky 21.5 storm\nstart reef+0,0,500 90 650\nweapons off\nadd ada korshun beside you 0,60,0\nbrief: Listen.\n= Oye.\nada: Hello.\n= Hola.\nfly\nwait 1", start: false);
            Assert.That(Mission.State, Is.EqualTo(MissionState.Ready));
            Assert.That(Mission.Briefing.Select(b => b.Text.En), Is.EqualTo(new[] { "Listen.", "Hello." }));
            Vec3d at = _session.Position;
            Run(1);
            Assert.That(_session.Position, Is.EqualTo(at));
            Assert.That((at.x, at.y, at.z), Is.EqualTo((-9000, -9000, -500)));
            Assert.That(_session.Sky.Hour, Is.EqualTo(21.5).Within(0.02));
            Assert.That(AwayFrom("ada"), Is.EqualTo(60).Within(1));
            Assert.That(_session.Controls.Touch.Armed, Is.False);
            Mission.Start();
            Run(2);
            Assert.That(Vec3d.Distance(_session.Position, at), Is.GreaterThan(200));
            Assert.That(Mission.State, Is.EqualTo(MissionState.Done));
        }

        [Test]
        public void A_flight_can_begin_on_the_runway()
        {
            Fly("start runway\ntask airborne\nwait done", start: true);
            Assert.That(_session.Aircraft.Telemetry.weightOnWheels, Is.True);
            Assert.That(Until(() => Mission.State == MissionState.Done, 60, () =>
            {
                _pilot.Throttle(1);
                _pilot.HoldPath(_pilot.See.calibratedKnots > 140 ? 0.12 : 0, SimMath.WrapPi(1.5 * Math.PI - _pilot.See.track));
            }), Is.True);
        }

        // ---- The cast ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void Somebody_keeps_formation_through_a_turn()
        {
            Fly("add ada kestrel beside you 30,60,5\nwait 99");
            double worst = 0;
            Until(() => false, 25, () =>
            {
                _pilot.HoldPath(0, _pilot.Seconds < 5 ? 0 : 0.4);
                worst = _pilot.Seconds > 2 ? Math.Max(worst, AwayFrom("ada")) : worst;
            });
            Assert.That(worst, Is.LessThan(140));
            Assert.That(Math.Abs(Who("ada").bank), Is.GreaterThan(0.2), "and leans into it");
            Assert.That(Math.Abs(SimMath.WrapPi(Who("ada").heading - _session.Aircraft.Telemetry.track)), Is.LessThan(0.25));
        }

        [Test]
        public void Somebody_flies_from_place_to_place_and_arrives()
        {
            Fly("add ada kestrel at reef+0,0,800 0 600\nroute ada 700 reef+0,4000,800 north\nwait arrived ada\nset there = 1\nwait 99");
            Assert.That(Until(() => _teller.Facts.Is("there"), 120), Is.True);
            Assert.That(Vec3d.Distance(Who("ada").position, new Vec3d(9000, 0, -600)), Is.LessThan(900));
        }

        [Test]
        public void Whoever_leads_stays_ahead_of_a_slow_player_too()
        {
            Fly("add ada kestrel at you^400,0,0 0 600\nlead ada 260 0,20000,900\nwait 99");
            double near = 1e9, far = 0;
            Until(() => false, 40, () =>
            {
                Hold();
                _pilot.Throttle(_pilot.Seconds < 20 ? 0.9 : 0.2);
                if (_pilot.Seconds > 6)
                {
                    near = Math.Min(near, AwayFrom("ada"));
                    far = Math.Max(far, AwayFrom("ada"));
                }
            });
            Assert.That(near, Is.GreaterThan(120));
            Assert.That(far, Is.LessThan(500));
        }

        [Test]
        public void Somebody_circles_lands_leaves_or_falls()
        {
            Fly(@"add ada drover at reef+0,0,500 0 400
circle ada reef+0,0,500 1500 400
add bo kestrel at -9000,0,400 90 400
land bo
wait 999");
            double off = 0;
            Until(() => Who("bo").arrived, 200, () =>
            {
                Around();
                Vec3d a = Who("ada").position;
                off = _pilot.Seconds > 80 ? Math.Max(off, Math.Abs(Math.Sqrt((a.x + 9000) * (a.x + 9000) + (a.y + 9000) * (a.y + 9000)) - 1500)) : off;
            });
            Assert.That(off, Is.LessThan(420));
            Assert.That(Who("bo").arrived, Is.True);
            Assert.That(Math.Abs(Who("bo").position.x), Is.LessThan(8), "on the runway");
            Assert.That(Who("bo").position.y, Is.InRange(-1500, 1500));

            Fly("add ada kestrel beside you 0,80,0\nleave ada\nadd bo kestrel at you^800,0,0 0 600\ndown bo\nwait gone bo\nset fell = 1\nwait gone ada\nset left = 1\nwait 99");
            Assert.That(Until(() => _teller.Facts.Is("fell"), 60, Around), Is.True);
            Assert.That(Until(() => _teller.Facts.Is("left"), 120, Around), Is.True);
        }

        /// <summary>They come from anywhere, and the player is waiting to hear that everybody is home.</summary>
        [TestCase(-5200, -1900, 60, 75)]
        [TestCase(-4000, 900, 110, 75)]
        [TestCase(-3000, -1500, 30, 130)]
        [TestCase(-7000, 4000, 180, 130)]
        [TestCase(2500, -2500, 270, 170)]
        [TestCase(5600, 1500, 250, 75)]
        [TestCase(4300, -700, 300, 75)]
        public void Somebody_lands_from_wherever_they_are(double east, double north, double heading, double most)
        {
            Fly($"add bo kestrel at {east},{north},400 {heading} 430\nland bo\nwait arrived bo\nset home = 1\nwait 999");
            Assert.That(Until(() => _teller.Facts.Is("home"), most, Around), Is.True, $"still at {Who("bo").position}");
            Assert.That(Math.Abs(Who("bo").position.x), Is.LessThan(8), "on the runway");
        }

        [Test]
        public void A_ghost_is_gone_as_soon_as_somebody_comes_to_look()
        {
            Fly("ghosts 5 around 6000,-9000,900 100\nwait vanished\nset seen = 1\nwait 99");
            Assert.That(Enumerable.Range(0, MissionCast.Most).Count(i => Cast[i].there && Cast[i].ghost), Is.EqualTo(5));
            Vec3d middle = new Vec3d(-9000, 6000, -900);
            Assert.That(Until(() => _teller.Facts.Is("seen"), 60, () => _pilot.HeadFor(middle)), Is.True);
            Assert.That(_events.Any(e => e.cue == SessionCue.Vanished), Is.True);
            Assert.That(Enumerable.Range(0, MissionCast.Most).Count(i => Cast[i].there), Is.LessThan(5));
        }

        // ---- What a flight waits for --------------------------------------------------------------------------------------------------------

        [TestCase("reach 0,-6000,900 500", 8, 25)]
        [TestCase("far reef 12000", 1, 60)]
        [TestCase("3", 2.9, 3.3)]
        [TestCase("time", 4.9, 5.4)]
        [TestCase("low 950", 0, 0.2)]
        [TestCase("reach reef 100 or 2", 1.9, 2.3)]
        [TestCase("stay ada 4 400", 3.9, 5)]
        [TestCase("clear", 0, 0.2)]
        public void It_goes_on_when_that_happens(string condition, double from, double to)
        {
            Fly($"clock 5\nadd ada kestrel beside you 0,60,0\nwait {condition}\nset done = 1\nwait 99");
            Assert.That(Until(() => _teller.Facts.Is("done"), to + 1), Is.True);
            Assert.That(_pilot.Seconds, Is.InRange(from, to));
        }

        [Test]
        public void Braking_with_somebody_behind_puts_the_player_behind_them()
        {
            Fly("add ada kestrel beside you -350,0,15\ntask brake\nwait done\nset braked = 1\nroute ada 760 0,30000,900\ntask behind ada 1 1200\nwait done");
            Run(2);
            Assert.That(_teller.Facts.Is("braked"), Is.False);
            Assert.That(Until(() => _teller.Facts.Is("braked"), 3, () =>
            {
                Hold();
                _pilot.HoldBrake();
            }), Is.True);
            _pilot.ReleaseBrake();
            _pilot.LetGo();
            var bot = new StoryPilot(_session);
            Assert.That(bot.Hands.FlyUntil(() => Mission.State == MissionState.Done, 60, bot.Think), Is.True);
        }

        [Test]
        public void A_signal_grows_until_the_place_is_found_and_then_there_is_a_photograph()
        {
            Fly("task search reef 900\nwait done\ntask photo sea 700\nwait done", start: true);
            Run(1);
            Assert.That(Mission.Gauge, Is.EqualTo(GaugeKind.Signal));
            double far = Mission.GaugeValue;
            Assert.That(Mission.Marker(out _, out _), Is.False, "nobody says where it is");
            Assert.That(Until(() => Mission.TaskDone || Mission.Gauge != GaugeKind.Signal, 90, () =>
            {
                _pilot.HeadFor(new Vec3d(-9000, -9000, -700));
                far = Math.Max(far, Mission.GaugeValue);
            }), Is.True);
            Assert.That(far, Is.GreaterThan(0.85));
            Assert.That(_events.Count(e => e.cue == SessionCue.Signal), Is.GreaterThan(10));
            Assert.That(Until(() => Mission.State == MissionState.Done, 90, () => _pilot.HeadFor(new Vec3d(-4000, -9000, -500))), Is.True);
            Assert.That(_events.Any(e => e.cue == SessionCue.Photo), Is.True);
        }

        [Test]
        public void Whoever_flies_high_where_nobody_may_see_them_is_seen()
        {
            Fly("hide 300\nwait seen\nset seen = 1\nwait 99");
            Run(2);
            Assert.That(Mission.Gauge, Is.EqualTo(GaugeKind.Seen));
            Assert.That(Mission.GaugeValue, Is.InRange(0.3, 0.5));
            Assert.That(Until(() => _teller.Facts.Is("seen"), 5), Is.True);

            Fly("start 0,-9000,150 0 650\nhide 300\nwait seen\nset seen = 1\nwait 99");
            Until(() => false, 8, () => _pilot.HoldPath((150 + _session.Position.z) * 0.001, SimMath.WrapPi(-_pilot.See.track)));
            Assert.That(_teller.Facts.Is("seen"), Is.False);
            Assert.That(Mission.Gauge, Is.EqualTo(GaugeKind.None));
        }

        // ---- The fight ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void Nobody_comes_unless_they_are_sent()
        {
            Fly("wait 99");
            Run(60);
            Assert.That(Battle.Fighters.Flying, Is.Zero);
            Assert.That(Battle.Targets.Standing, Is.Zero, "and nothing stands on the islands");
            Fly("targets\nwait 99");
            Run(1);
            Assert.That(Battle.Targets.Standing, Is.EqualTo(13));
        }

        [Test]
        public void Whoever_was_a_companion_can_become_an_opponent_who_gives_up()
        {
            Fly("add ada korshun at you^1500,0,0 0 600\nwait 1\nhostile ada gives 0.9\ntask quits 1\nwait done\nset over = 1\nwait 99");
            Run(1.5);
            Assert.That(Who("ada").there, Is.False);
            Assert.That(Battle.Fighters.Flying, Is.EqualTo(1));
            Assert.That(Battle.Fighters[0].name, Is.EqualTo("ada"), "the opponent keeps the name");
            Battle.Assist(0, _session.Position, 0.5 * Battle.Fighters[0].whole);
            Run(2);
            Assert.That(_teller.Facts.Is("over"), Is.True);
            Assert.That(_teller.Facts["flight.quits"], Is.EqualTo(1));
        }

        [Test]
        public void Drones_come_for_somebody_and_hurt_them()
        {
            Fly(@"add ada raft at reef
guard ada
drones 2 from reef+3000,0,250 to ada 400
on lost ada
fail: Lost.
= Perdida.
end
wait leaks 2
set leaked = 1
drones 3 from reef+3000,0,250 to ada 400
wait 99");
            Assert.That(Until(() => _teller.Facts.Is("leaked"), 60), Is.True);
            Assert.That(Who("ada").health, Is.EqualTo(0.4).Within(0.01));
            Assert.That(Until(() => Mission.State == MissionState.Failed, 60), Is.True);
            Assert.That(Mission.Failure.Text.En, Is.EqualTo("Lost."));
        }

        [Test]
        public void Somebody_helps_in_the_fight()
        {
            Fly("add ada kestrel beside you 20,80,0\nenemies 1 tough 0.6 ahead\nfight ada\ntask clear\nwait done\nset over = 1\nwait 99");
            Assert.That(Until(() => _teller.Facts.Is("over"), 90), Is.True, "without a single shot by the player");
            Assert.That(_teller.Facts["flight.down"], Is.EqualTo(1));
        }

        [Test]
        public void Weapons_can_be_locked_missing_or_parcels()
        {
            Fly("weapons locked\nwait locked\nset tried = 1\nweapons off\nwait 1\nweapons free\nwait shot\nset shot = 1\nwait 99");
            Run(0.1);
            _session.Use(ControlCommand.LaunchMissile);
            Run(0.2);
            Assert.That(_teller.Facts.Is("tried"), Is.True);
            Assert.That(_teller.Facts.Is("shot"), Is.False);
            Assert.That(_session.Controls.Touch.Armed, Is.False);
            Run(1.2);
            Assert.That(_session.Controls.Touch.Armed, Is.True);
            _session.Controls.Touch.TouchDown(5, _session.Controls.Touch.Find(WidgetId.Cannon).X, _session.Controls.Touch.Find(WidgetId.Cannon).Y);
            Run(0.5);
            _session.Controls.Touch.TouchUp(5);
            Assert.That(_teller.Facts.Is("shot"), Is.True);
        }

        [Test]
        public void A_parcel_lands_where_it_is_asked_for()
        {
            Fly("start reef+-4500,0,350 90 600\nweapons parcels\ntask drop reef 220\nwait done\nset there = 1\nwait 99");
            Run(0.1);
            Assert.That(Mission.Marker(out _, out string name), Is.True);
            Assert.That(name, Is.EqualTo("The Reef"));
            var bot = new StoryPilot(_session);
            Assert.That(bot.Hands.FlyUntil(() => _teller.Facts.Is("there"), 150, bot.Think), Is.True);
            Assert.That(Battle.Bombs.Left, Is.LessThan(Battle.Bombs.Most));
        }

        // ---- Switches ---------------------------------------------------------------------------------------------------------------------

        [Test]
        public void The_engine_the_lamps_and_the_display_can_be_switched_off()
        {
            Fly("wait 1\nengine off\nlamps off Mercy Field\ndisplay off\nwait 5\nengine on\nlamps on Mercy\ndisplay on\nwait 99");
            Assert.That(_session.LampGroups.Burns(LampGroup.Mercy), Is.True);
            Run(3);
            Assert.That(_session.Controls.Gliding, Is.True);
            Assert.That(_session.LampGroups.Burns(LampGroup.Mercy) || _session.LampGroups.Burns(LampGroup.Field), Is.False);
            Assert.That(Mission.Blind, Is.True);
            Run(4);
            Assert.That(_session.Controls.Gliding, Is.False);
            Assert.That(_session.LampGroups.Burns(LampGroup.Mercy), Is.True);
            Assert.That(_session.LampGroups.Burns(LampGroup.Field), Is.False);
            Assert.That(Mission.Blind, Is.False);
            Mission.Close();
            Assert.That(_session.LampGroups.Burns(LampGroup.Field), Is.True, "and all is as usual when the story is over");
        }

        [Test]
        public void The_picture_goes_dark_and_a_cut_ends_the_flight_at_once()
        {
            Fly("wait 1\nfade out 1\nwait 2\nfade in 1\nwait 2\ncut\nwait 50");
            Run(2.4);
            Assert.That(Mission.Dark, Is.EqualTo(1));
            Run(2.2);
            Assert.That(Mission.Dark, Is.Zero);
            Run(1);
            Assert.That(Mission.State, Is.EqualTo(MissionState.Done));
            Assert.That(Mission.Dark, Is.EqualTo(1));
        }

        [Test]
        public void An_alarm_that_is_none_does_no_harm()
        {
            Fly("alarm 5\nwait 99");
            Run(1);
            Assert.That(Battle.Danger.secondsLeft, Is.InRange(3, 5));
            Run(12);
            Assert.That(Battle.Danger.incoming, Is.False);
            Assert.That(_teller.Facts["flight.hits"], Is.Zero);
        }

        // ---- Talk, decisions, second chances -----------------------------------------------------------------------------------------------

        [Test]
        public void Whatever_has_just_happened_is_said_first_and_nobody_is_cut_off()
        {
            Fly("ada: One.\n= Uno.\nada: Two.\n= Dos.\nbo: Three.\n= Tres.\non 1\nbo: Look!\n= ¡Mira!\nend\nwait 99");
            var said = new List<string>();
            Until(() => false, 14, () =>
            {
                if (Mission.Line != "" && (said.Count == 0 || said[said.Count - 1] != Mission.Line))
                {
                    said.Add(Mission.Line);
                }
            });
            Assert.That(said, Is.EqualTo(new[] { "One.", "Two.", "Three.", "Look!" }), "an event whose line stands further down begins later");

            Fly("on 1\nbo: Look!\n= ¡Mira!\nend\nada: One.\n= Uno.\nada: Two.\n= Dos.\nwait 99");
            said.Clear();
            Until(() => false, 14, () =>
            {
                if (Mission.Line != "" && (said.Count == 0 || said[said.Count - 1] != Mission.Line))
                {
                    said.Add(Mission.Line);
                }
            });
            Assert.That(said, Is.EqualTo(new[] { "One.", "Look!", "Two." }));
            Assert.That(_events.Count(e => e.cue == SessionCue.Radio), Is.EqualTo(3));
        }

        [Test]
        public void Somebody_new_stops_the_picture_until_the_player_has_read_who_it_is()
        {
            Fly("wait 1\nmeet ada\nset met = 1\nwait 99");
            Run(1.2);
            Assert.That(Mission.Introduced.Id, Is.EqualTo("ada"));
            Vec3d at = _session.Position;
            Run(0.3);
            Mission.NextLine();
            Assert.That(Mission.Frozen, Is.True, "a tap that was meant for something else does not count");
            Run(1);
            Assert.That(_session.Position, Is.EqualTo(at));
            Mission.NextLine();
            Run(0.5);
            Assert.That(Mission.Frozen, Is.False);
            Assert.That(_teller.Facts.Is("met"), Is.True);
            Assert.That(Vec3d.Distance(_session.Position, at), Is.GreaterThan(50));
            Assert.That(_noted.Select(n => n.Kind), Is.EqualTo(new[] { StepKind.Meet }));

            Fly("meet ada\nwait 99");
            Run(8);
            Assert.That(Mission.Frozen, Is.False, "nobody waits for ever");
        }

        [Test]
        public void A_second_try_begins_at_the_last_safe_place_with_everybody_there()
        {
            Fly(@"goal: First.
= Primero.
add ada kestrel beside you 0,60,0
wait 2
goal: Second.
= Segundo.
set far = 1
on low 200
fail: Too low.
= Demasiado bajo.
end
checkpoint
wait 2
set further = 1
leave ada
wait 99");
            Run(5);
            Assert.That(_teller.Facts.Is("further"), Is.True);
            Put(new Vec3d(-3000, 0, -150));
            Run(0.2);
            Assert.That(Mission.State, Is.EqualTo(MissionState.Failed));
            Assert.That(Mission.Failure.Text.Es, Is.EqualTo("Demasiado bajo."));
            Mission.Retry();
            Assert.That(Mission.State, Is.EqualTo(MissionState.Flying));
            Assert.That(Mission.Goal, Is.EqualTo("Second."));
            Assert.That(_teller.Facts.Is("far"), Is.True);
            Assert.That(_teller.Facts.Is("further"), Is.False);
            Assert.That(-_session.Position.z, Is.EqualTo(900).Within(60));
            Assert.That(AwayFrom("ada"), Is.LessThan(100));
            Assert.That(Mission.Failures, Is.EqualTo(1));
            Put(new Vec3d(-3000, 0, -150));
            Run(0.2);
            Assert.That(Mission.State, Is.EqualTo(MissionState.Failed), "whatever watches the player still does");
        }

        [Test]
        public void One_ground_target_can_be_wrecked_or_waited_for_by_its_place()
        {
            // The radar on the big island.
            Fly("sky 9 clear\ntargets\nfly\ntask wrecked -11405,-5115\nwait 1\nwreck -11405,-5115\nwait done\nset gone = 1\nwait 3");
            int standing = Battle.Targets.Standing;
            Assert.That(standing, Is.EqualTo(Battle.Targets.Count));
            Run(0.5);
            Assert.That(Mission.Marker(out Vec3d at, out _), Is.True, "the arrow points there");
            Assert.That(Math.Sqrt(Math.Pow(at.x + 5115, 2) + Math.Pow(at.y + 11405, 2)), Is.LessThan(1));
            Run(2);
            Assert.That(Battle.Targets.Standing, Is.EqualTo(standing - 1));
            Assert.That(_teller.Facts.Is("gone"));
        }

        [Test]
        public void Somebody_can_stand_on_a_deck_and_never_under_water()
        {
            Fly("add ada kestrel on 0,-9000,9 57\nadd bo korshun at -9000,-4000 90\nwait 3");
            Run(1);
            Assert.That(-Who("ada").position.z, Is.EqualTo(9).Within(0.01));
            Assert.That(Who("ada").heading, Is.EqualTo(57 * SimMath.Deg2Rad).Within(0.001));
            Assert.That(-Who("bo").position.z, Is.EqualTo(0).Within(0.01), "the bottom of the sea is no place to stand");
        }

        [TestCase("ferry", "Ferry")]
        [TestCase("vesper", "Vesper")]
        [TestCase("strip", "Strip")]
        [TestCase("twins", "Twins")]
        public void Walls_are_where_the_eye_sees_them(string word, string model)
        {
            Fly($"add thing {word} at 0,-9000 0\nwait 9");
            Run(0.1);
            var walls = new ObstacleList();
            _session.Aircraft.Obstacles.Gather(-9000, 0, 700, walls);
            Assert.That(walls.Count, Is.GreaterThan(1));
            TestData.Model seen = TestData.Bounds(model);
            double highest = 0;
            for (int i = 0; i < walls.Count; i++)
            {
                Obstacle w = walls[i];
                string what = $"{model}, box {i}";
                Assert.That(w.north + 9000 - w.halfLength, Is.GreaterThan(seen.low.z - 0.6), what);
                Assert.That(w.north + 9000 + w.halfLength, Is.LessThan(seen.high.z + 0.6), what);
                Assert.That(w.east - w.halfWidth, Is.GreaterThan(seen.low.x - 0.6), what);
                Assert.That(w.east + w.halfWidth, Is.LessThan(seen.high.x + 0.6), what);
                Assert.That(w.bottom, Is.GreaterThan(seen.low.y - 0.1), what);
                Assert.That(w.top, Is.LessThan(seen.high.y + 0.1), what);
                highest = Math.Max(highest, w.top);
            }

            Assert.That(_session.Aircraft.Obstacles.Tallest, Is.GreaterThanOrEqualTo(highest), "or its top would never be looked at");
            _session.Aircraft.Obstacles.Gather(-9000, 2000, 50, walls);
            int before = walls.Count;
            _session.Aircraft.Obstacles.Gather(-9000, 2000, 50, walls);
            Assert.That(walls.Count, Is.EqualTo(before), "nothing of it is out at sea");
        }

        [TestCase("vesper", 60, CrashCause.Building)]
        [TestCase("vesper", 27, CrashCause.Building)]
        [TestCase("strip", 20, CrashCause.Building)]
        [TestCase("ferry", 13, CrashCause.Ship)]
        public void What_the_story_builds_cannot_be_flown_through(string word, double height, CrashCause cause)
        {
            // From the left, so that the airfield shows its doors and the ship its side.
            Fly($"add thing {word} at 0,-9000 270\nwait 60");
            _session.Controls.Settings.groundGuard = false;
            Put(new Vec3d(-9200, 0, -height));
            Until(() => _session.Phase == SessionPhase.Crashed || _session.Lost, 3, () => _pilot.HoldPath((height + _session.Position.z) * 0.01, 0));
            Assert.That(_session.Phase == SessionPhase.Crashed || _session.Lost, $"{word}: {_session.Position}");
            Assert.That(Math.Abs(_session.Position.x + 9000), Is.LessThan(70), "right there");
            Assert.That(_session.CrashCause, Is.EqualTo(cause));
        }

        [Test]
        public void One_can_fly_over_the_airfield_and_between_the_legs_of_the_platform()
        {
            Fly("add runway strip at 0,-9000 270\nadd twins twins at 0,-9000 270\nadd gas vesper at 0,-6000 0\nwait 60");
            _session.Controls.Settings.groundGuard = false;
            Put(new Vec3d(-9900, 0, -52));
            double lower = 52;
            Until(() => _session.Position.x > -5900, 25, () =>
            {
                lower = _session.Position.x > -8600 ? 13 : 52;
                _pilot.HoldPath((lower + _session.Position.z) * 0.01, 0);
            });
            Assert.That(_session.Lost, Is.False, $"{_session.Position} {_session.CrashCause}");
            Assert.That(_session.Position.x, Is.GreaterThan(-5900));
        }

        // ---- What the camera shows --------------------------------------------------------------------------------------------------------

        private static readonly Vec3d Far = new Vec3d(-9300, -9000, -60);

        private int Drawn()
        {
            var canvas = new VectorCanvas();
            _session.DrawOverlay(canvas);
            return canvas.VertexCount;
        }

        private static void Nothing()
        {
        }

        [Test]
        public void The_camera_leaves_the_aircraft_for_a_few_lines_and_comes_back()
        {
            Fly("goal: Fly on\n= Sigue\nwait 1\nlook far\nada: There it is.\n= Ahí está.\nwait 2\nlook near\nwait 1\nlook back\nwait 99");
            Run(0.8);
            Assert.That((Mission.Sight, _session.Camera.Mode), Is.EqualTo((MissionSight.Flight, CameraMode.Chase)));
            Assert.That(Drawn(), Is.Positive);
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 0.5), Is.True);
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Scene));
            Assert.That(Vec3d.Distance(_session.Camera.Pose.position, Far), Is.LessThan(1));
            Assert.That(_session.Camera.Pose.fovDeg, Is.EqualTo(40));
            Assert.That(Drawn(), Is.Zero, "no symbols and no buttons");
            Run(1);
            Assert.That(Mission.Line, Is.EqualTo("There it is."));
            Assert.That(Until(() => Vec3d.Distance(_session.Camera.Pose.position, new Vec3d(-9100, -9000, -20)) < 1, 6), Is.True, "the next view");
            Assert.That(Until(() => Mission.Sight == MissionSight.Flight, 1.2), Is.True);
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Chase));
            Assert.That(Vec3d.Distance(_session.Camera.Pose.position, _session.Position), Is.LessThan(60));
            Run(1);
            Assert.That(Drawn(), Is.Positive);
        }

        /// <summary>Whoever pulls, fires or looks for another view meanwhile does nothing. A thumb that stays on the joystick steers again afterwards.</summary>
        [Test]
        public void Meanwhile_the_aircraft_flies_on_by_itself()
        {
            Fly("weapons free\nwait 1\nlook far\nwait 6\nlook back\nwait 99");
            TouchControls glass = _session.Controls.Touch;
            ControlWidget stick = glass.Find(WidgetId.Stick);
            glass.TouchDown(70, glass.Find(WidgetId.Cannon).X, glass.Find(WidgetId.Cannon).Y);
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 2, Nothing), Is.True);
            Assert.That(glass.CannonHeld, Is.False, "whoever was firing has stopped");
            (int missiles, int flares, int shots) = (Battle.Missiles.Left, Battle.Flares.Left, _events.Count(e => e.cue == SessionCue.CannonShot));
            Vec3d at = _session.Position;
            double track = _pilot.See.track;
            glass.TouchDown(71, stick.X, stick.Y);
            glass.TouchMove(71, stick.X + 50, stick.Y + 50);
            int frame = 0;
            bool over = Until(() => Mission.Sight == MissionSight.Flight, 7, () =>
            {
                WidgetId id = new[] { WidgetId.Missile, WidgetId.Flares, WidgetId.Cannon, WidgetId.Bomb, WidgetId.Camera }[frame++ / 9 % 5];
                if (frame % 9 == 1)
                {
                    glass.TouchDown(100 + frame, glass.Find(id).X, glass.Find(id).Y);
                }
                else if (frame % 9 == 5)
                {
                    glass.TouchUp(96 + frame);
                }

                _session.Use(ControlCommand.LaunchMissile);
                _session.NextView();
                Assert.That(Math.Abs(_session.Position.z - at.z), Is.LessThan(40), "it holds its height");
            });
            Assert.That(over, Is.True);
            Assert.That(SimMath.WrapPi(_pilot.See.track - track), Is.Zero.Within(0.05), "and its course");
            Assert.That(Vec3d.Distance(_session.Position, at), Is.GreaterThan(900));
            Assert.That((Battle.Missiles.Left, Battle.Flares.Left, _events.Count(e => e.cue == SessionCue.CannonShot)), Is.EqualTo((missiles, flares, shots)));
            Assert.That((Battle.Bombs.Left, _session.Camera.Mode), Is.EqualTo((Battle.Bombs.Most, CameraMode.Chase)));
            Until(() => false, 2, Nothing);
            Assert.That(Math.Abs(SimMath.WrapPi(_pilot.See.track - track)), Is.GreaterThan(0.2), "the thumb has never let go");
        }

        [Test]
        public void Nobody_does_any_harm_to_somebody_who_cannot_see_it()
        {
            int Hits() => _events.Count(e => e.cue == SessionCue.AircraftHit);
            const string Before = "clock 90\nenemies 3 wraith behind tough 9\nwait 15\n";
            Fly(Before + "wait 12\nwait 99");
            _session.Combat.Battle.Difficulty = Difficulty.Hard;
            Run(15);
            int hits = Hits();
            Run(12);
            Assert.That(Hits(), Is.GreaterThan(hits), "usually they do");

            Fly(Before + "look far\nwait 12\nlook back\nwait 99");
            _session.Combat.Battle.Difficulty = Difficulty.Hard;
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 16), Is.True);
            double clock = Mission.GaugeValue;
            hits = Hits();
            Run(0.05);
            Assert.That(Until(() => Mission.Sight == MissionSight.Flight, 13, () => Assert.That(Battle.Danger.incoming, Is.False)), Is.True);
            Assert.That(Hits(), Is.EqualTo(hits));
            Assert.That(Mission.GaugeValue, Is.EqualTo(clock).Within(0.05), "the clock has waited");
            Run(1);
            Assert.That(Mission.GaugeValue, Is.EqualTo(clock - 1).Within(0.1));
        }

        [Test]
        public void A_photograph_stands_still()
        {
            Fly("add ada kestrel beside you 30,60,5\nwait 1\nlook photo near\nada: Look.\n= Mira.\nwait 1\nlook back\nwait 99");
            Assert.That(Until(() => Mission.Sight == MissionSight.Photo, 2), Is.True);
            Run(0.1);
            Vec3d at = _session.Position, hers = Who("ada").position, camera = _session.Camera.Pose.position;
            Run(2);
            Assert.That((_session.Position, Who("ada").position, _session.Camera.Pose.position), Is.EqualTo((at, hers, camera)));
            Assert.That(Mission.Line, Is.EqualTo("Look."));
            Assert.That(Drawn(), Is.Zero);
            Assert.That(Until(() => Mission.Sight == MissionSight.Flight, 3), Is.True);
            Run(1);
            Assert.That(Vec3d.Distance(_session.Position, at), Is.GreaterThan(100));
            Assert.That(AwayFrom("ada"), Is.EqualTo(Vec3d.Distance(at, hers)).Within(15), "nobody has been left behind");
        }

        [TestCase("bo", 120, 200, 60)]
        [TestCase("you", 60, -14, 5)]
        public void The_camera_can_fly_along_with_somebody(string whom, double ahead, double right, double up)
        {
            Fly($"add bo kestrel at reef+900,0,700 90 400\nwait 1\nlook along {whom} {ahead},{right},{up} 50\nwait 5\nlook back\nwait 99");
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 2), Is.True);
            Assert.That(_session.Camera.Pose.fovDeg, Is.EqualTo(50));
            double far = new Vec3d(ahead, right, up).Magnitude;
            bool over = Until(() => Mission.Sight == MissionSight.Flight, 6, () =>
            {
                Vec3d place = whom == "you" ? _session.Position : Who(whom).position, eye = _session.Camera.Pose.position;
                if (Mission.Sight == MissionSight.Film && _session.Camera.Mode == CameraMode.Scene)
                {
                    Assert.That(Vec3d.Distance(eye, place), Is.EqualTo(far).Within(6));
                    Assert.That(Vec3d.Dot(_session.Camera.Pose.attitude.Rotate(new Vec3d(1, 0, 0)), (place - eye).Normalized), Is.GreaterThan(0.995));
                }
            });
            Assert.That(over, Is.True);
        }

        [Test]
        public void The_camera_can_look_past_somebody_at_somebody_else()
        {
            Fly("add bo kestrel at reef+900,0,700 90 400\nwait 1\nlook past you at bo 30\nwait 5\nlook back\nwait 99");
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 2), Is.True);
            int seen = 0;
            Until(() => Mission.Sight == MissionSight.Flight, 6, () =>
            {
                if (Mission.Sight == MissionSight.Film && _session.Camera.Mode == CameraMode.Scene)
                {
                    seen++;
                    Vec3d eye = _session.Camera.Pose.position, ahead = _session.Camera.Pose.attitude.Rotate(new Vec3d(1, 0, 0));
                    Assert.That(Vec3d.Dot(ahead, (Who("bo").position - eye).Normalized), Is.GreaterThan(0.999), "the other one is in the middle");
                    Assert.That(Vec3d.Dot(ahead, (_session.Position - eye).Normalized), Is.InRange(0.9, 0.975), "and the first one beside it");
                }
            });
            Assert.That(seen, Is.GreaterThan(10));
        }

        [Test]
        public void Whoever_speaks_finishes_first_and_everything_else_waits()
        {
            Fly("on 1\nbo: Wait for me.\n= Espérame.\nwait 2\nbo: Done.\n= Ya.\nend\nwait 1.5\nlook far\nada: There.\n= Ahí.\nwait 2\nlook back\nwait 99");
            var heard = new List<string>();
            void Listen()
            {
                Hold();
                string line = $"{Mission.Sight} {Mission.Line}";
                if (Mission.Line.Length > 0 && !heard.Contains(line))
                {
                    heard.Add(line);
                }
            }

            Run(1.8);
            Assert.That((Mission.Sight, Mission.Line), Is.EqualTo((MissionSight.Flight, "Wait for me.")), "the view waits for the end of the line");
            Until(() => false, 12, Listen);
            Assert.That(heard, Is.EqualTo(new[] { "Flight Wait for me.", "Film There.", "Flight Done." }));
        }

        [Test]
        public void A_flight_that_ends_meanwhile_leaves_nothing_behind()
        {
            void Check(MissionState state)
            {
                Assert.That(Mission.State, Is.EqualTo(state));
                Assert.That(Mission.Sight, Is.EqualTo(MissionSight.Flight));
                Assert.That(_session.Camera.Mode, Is.Not.EqualTo(CameraMode.Scene));
                Assert.That(_session.Controls.Touch.Resting, Is.False);
            }

            Fly("wait 1\nlook far\nwait 1");
            Until(() => Mission.State == MissionState.Done, 4);
            Mission.Leave();
            Check(MissionState.None);
            Fly("wait 1\nlook far\nwait 1\nfail: Over.\n= Se acabó.");
            Until(() => Mission.State == MissionState.Failed, 4);
            Check(MissionState.Failed);
            Fly("wait 1\nlook far\nwait 9\nlook back\nwait 99");
            Until(() => Mission.Sight == MissionSight.Film, 4);
            Mission.Retry();
            Check(MissionState.Flying);
            Until(() => Mission.Sight == MissionSight.Film, 4);
            _session.Aircraft.Hit(AirframePart.Fuselage, 9, CrashCause.Missile, _session.Position);
            Run(2);
            Assert.That(Mission.Sight, Is.EqualTo(MissionSight.Flight));
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Wreck));
            Assert.That(Vec3d.Distance(_session.Camera.Pose.position, _session.Position), Is.LessThan(400), "the wreck, and not the view from before");
        }

        [Test]
        public void The_ground_gets_ready_where_the_camera_will_stand()
        {
            Fly("task reach reef 1\nwait done or 2\nif test.never\nlook near\nelse\nada: Well.\n= Bueno.\nlook far\nend\nwait 2\nlook back\nwait done or 60\nlook near");
            Run(0.5);
            Assert.That(_session.AlsoNear(out Vec3d place), Is.True);
            Assert.That(Vec3d.Distance(place, Far), Is.LessThan(1));
            Assert.That(Until(() => Mission.Sight == MissionSight.Film, 6), Is.True);
            Assert.That(_session.AlsoNear(out place), Is.True);
            Assert.That(place, Is.EqualTo(_session.Position), "and now the aircraft is far away from the view");
            Assert.That(Until(() => Mission.Sight == MissionSight.Flight, 3), Is.True);
            Run(0.5);
            Assert.That(_session.AlsoNear(out place), Is.True, "the next one, for as long as it may take");
            Assert.That(Vec3d.Distance(place, new Vec3d(-9100, -9000, -20)), Is.LessThan(1));
        }

        [Test]
        public void A_place_can_burn()
        {
            Fly("burn sea 2 6\nwait 99");
            Run(3);
            Assert.That(_session.Trails.Combat.Fire(0, out Vec3d at), Is.GreaterThan(0.5));
            Assert.That(at, Is.EqualTo(new Vec3d(-4000, -9000, 0)));
            Run(4);
            Assert.That(_session.Trails.Combat.Fire(0, out _), Is.Zero);
        }

        [Test]
        public void A_fire_travels_with_the_ship_that_burns()
        {
            Fly("add bo ferry at reef 90 14\nwait 1\nburn bo 1.5 60\nwait 99");
            Run(2);
            Vec3d before = Who("bo").position;
            Assert.That(_session.Trails.Combat.Fire(0, out Vec3d at), Is.GreaterThan(0.5));
            Assert.That(Vec3d.Distance(at, before), Is.LessThan(40));
            Assert.That(at.z, Is.LessThan(-4), "on its deck");
            Run(15);
            Assert.That(Vec3d.Distance(Who("bo").position, before), Is.GreaterThan(45));
            _session.Trails.Combat.Fire(0, out at);
            Assert.That(Vec3d.Distance(at, Who("bo").position), Is.LessThan(40));
        }

        [Test]
        public void An_explosion_high_up_throws_up_neither_earth_nor_water()
        {
            Fly("wait 99");
            var drawn = new PuffInstance[PuffField.Capacity];
            int Puffs(bool high)
            {
                _session.Trails.Puffs.Clear();
                _session.Trails.Combat.Boom(new Vec3d(-9000, -9000, -30), 3, water: true, high);
                Run(0.1);
                return _session.Trails.WritePuffs(drawn, Vec3d.Zero, Vec3d.Zero);
            }

            int low = Puffs(false), up = Puffs(true);
            Assert.That(up, Is.InRange(1, low - 1));
        }

        [Test]
        public void Lights_can_go_out_and_come_on_one_by_one()
        {
            int Burning()
            {
                Run(0.3);
                return _session.Combat.Lights.Count;
            }

            Fly("sky 23 clear\nadd ada kestrel beside you 60,-80,5\nadd bo korshun beside you 60,80,5\nlights off all\nwait 1\nlights on bo\nwait 1\nlights on all\nwait 1\nlights off ada\nwait 99");
            int none = Burning();
            Run(1);
            int one = Burning();
            Run(1);
            int both = Burning();
            Run(1);
            Assert.That((one > none, both > one, Burning()), Is.EqualTo((true, true, one)));
            Fly("lights on nobody\nwait 1", start: false);
            Assert.That(Mission.Rehearse(_teller, _teller.Play.Steps.First(s => s.Kind == StepKind.Flight)), Has.Count.EqualTo(1));
        }

        [Test]
        public void Somebody_without_lights_can_still_carry_a_searchlight()
        {
            int Burning()
            {
                Run(0.3);
                return _session.Combat.Lights.Count;
            }

            Fly("sky 23 clear\nadd bo korshun beside you 60,80,5\nlights off bo\nwait 1\nlights bright bo\nwait 1\nlights off bo\nwait 99");
            int none = Burning();
            Run(1);
            int one = Burning();
            Run(1);
            Assert.That((one, Burning()), Is.EqualTo((none + 1, none)));
        }

        [Test]
        public void A_picture_of_the_night_can_be_lighter_than_the_eye_would_see_it()
        {
            Fly("sky 22 clear\nwait 1\nlook along you 30,5,2 50 2\nwait 1\nlook far\nwait 1\nlook along you 30,5,2 50 2\nwait 1\nlook back\nwait 99");
            Run(0.5);
            double usual = _session.Sky.State.exposure;
            Run(1);
            Assert.That(_session.Sky.State.exposure, Is.EqualTo(2 * usual).Within(2).Percent);
            Run(1);
            Assert.That(_session.Sky.State.exposure, Is.EqualTo(usual).Within(2).Percent, "the next picture says nothing about it");
            Run(2);
            Assert.That(Mission.Sight, Is.EqualTo(MissionSight.Flight));
            Assert.That(_session.Sky.State.exposure, Is.EqualTo(usual).Within(2).Percent);
        }

        [Test]
        public void Nobody_sits_in_the_aircraft_that_stands_in_a_scene()
        {
            bool Lit() => _session.Lamps.Beam > 0 || _session.Lamps.Lamps.Any(l => l.r + l.g + l.b > 0);

            Fly("sky 23 clear\nwait 99");
            Run(0.5);
            Assert.That(Lit(), Is.True);
            Mission.Close();
            _session.ShowScene(_teller.Play.View("far"), 23, WeatherKind.Clear);
            Run(0.5);
            Assert.That(Lit(), Is.False);
        }

        [Test]
        public void A_scene_without_power_is_dark_until_the_next_one()
        {
            Fly("wait 99");
            Mission.Close();
            Shot far = _teller.Play.View("far");
            (bool, bool) Burning() => (_session.LampGroups.Burns(LampGroup.Houses) && _session.LampPower > 0.5, _session.LampGroups.Burns(LampGroup.Field));

            _session.ShowScene(far, 21, WeatherKind.Clear);
            Run(0.1);
            Assert.That(Burning(), Is.EqualTo((true, true)));
            _session.ShowScene(far, 21, WeatherKind.Clear, dark: true);
            Run(0.1);
            Assert.That(Burning(), Is.EqualTo((false, false)));
            _session.ShowScene(far, 21, WeatherKind.Clear);
            Run(0.1);
            Assert.That(Burning(), Is.EqualTo((true, true)), "the power is back");
        }

        [TestCase("look nowhere")]
        [TestCase("look photo nowhere")]
        [TestCase("look along nobody 1,2,3")]
        [TestCase("look past you at nobody")]
        public void A_view_that_does_not_exist_is_found_before_anybody_flies(string line)
        {
            Fly("wait 1\n" + line + "\nwait 1", start: false);
            Assert.That(Mission.Rehearse(_teller, _teller.Play.Steps.First(s => s.Kind == StepKind.Flight)), Has.Count.EqualTo(1));
        }

        [Test]
        public void An_opponent_with_a_name_can_calm_down_where_it_is()
        {
            Fly("ace ada wraith tough 9\nwait 6\ncalm ada\nroute ada 520 ada^2000,0,0\nwait 6");
            Run(5.9);
            int foe = Enumerable.Range(0, FighterSet.Most).First(i => Battle.Fighters[i].name == "ada");
            Vec3d before = Battle.Fighters[foe].position;
            Run(0.3);
            Assert.That(Battle.Fighters.Flying, Is.Zero, "nobody is left to fight");
            Assert.That(Who("ada").model, Is.EqualTo(CombatModel.Wraith));
            Assert.That(Vec3d.Distance(Who("ada").position, before), Is.LessThan(120), "and nobody has seen it change");
        }

        [Test]
        public void Somebody_who_has_flown_off_can_be_calmed_down_all_the_same()
        {
            Fly("task near ada 900\nwait 1\ncalm ada\nwait 2");
            Run(0.5);
            Assert.That(Mission.TaskDone, "nobody waits for somebody who is not there");
            Run(1.5);
            Assert.That(AwayFrom("ada"), Is.LessThan(600));
        }

        [Test]
        public void Ghosts_can_be_sent_away_all_at_once()
        {
            Fly("ghosts 5 around you 3000\nadd ada korshun beside you 0,60,0\nwait 1\nghosts off\nwait 2");
            Run(0.5);
            Assert.That(Enumerable.Range(0, MissionCast.Most).Count(i => Cast[i].there), Is.EqualTo(6));
            Run(1);
            Assert.That(Enumerable.Range(0, MissionCast.Most).Where(i => Cast[i].there).Select(i => Cast[i].id), Is.EqualTo(new[] { "ada" }));
        }

        [Test]
        public void A_rehearsal_finds_the_order_that_nobody_can_carry_out()
        {
            Fly("wait 1\nif never\ndance ada\nend\non near nowhere\nset x = 1\nend\nwait 1");
            List<string> problems = Mission.Rehearse(_teller, _teller.Play.Steps.First(s => s.Kind == StepKind.Flight));
            Assert.That(problems.Count, Is.EqualTo(2));
            Assert.That(problems[0], Does.Contain("dance ada"));
            Assert.That(problems[1], Does.Contain("nowhere"));
            Assert.That(Mission.State, Is.EqualTo(MissionState.None));
        }

        [Test]
        public void An_order_that_nobody_understands_says_where_it_stands()
        {
            var e = Assert.Throws<FormatException>(() =>
            {
                Fly("dance ada");
                Run(1);
            });
            Assert.That(e.Message, Does.Contain("test:").And.Contain("dance ada"));
            Assert.Throws<FormatException>(() =>
            {
                Fly("wait for ever");
                Run(1);
            });
            Assert.Throws<FormatException>(() =>
            {
                Fly("add ada zeppelin at reef");
                Run(1);
            });
        }
    }
}
