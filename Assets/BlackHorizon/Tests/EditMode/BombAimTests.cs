using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Audio;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The view of the bomb: held open with a button, the mark pushed with the joystick, dropped by letting go, cancelled by sliding away.</summary>
    public sealed class BombAimTests
    {
        private const double Frame = 1 / 60.0;
        private const int BombThumb = 7;
        private const int StickThumb = 1;
        private const int Depot = 3;
        private static readonly CalderCoast Terrain = new CalderCoast();

        private List<SessionEvent> _events;
        private FlightSession _session;
        private bool _key;

        private Battle Battle => _session.Combat.Battle;
        private BombMark Mark => Battle.Mark;
        private TouchControls Glass => _session.Controls.Touch;
        private bool Open => _session.Camera.Mode == CameraMode.Bomb;

        private void Create(ControlScheme scheme = ControlScheme.Arcade, Action<ControlSettings> change = null)
        {
            WeaponsConfig weapons = TestData.LoadWeapons();
            weapons.waves.firstSeconds = 1e9;
            var settings = new ControlSettings { scheme = scheme };
            change?.Invoke(settings);
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), settings, new PilotLog(), Terrain, weapons) { Texts = TestData.Texts("es") };
            _session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            _session.EventRaised += _events.Add;
            _session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            _key = false;
            for (int i = 0; i < Battle.Targets.Count; i++)
            {
                if (Battle.Targets[i].kind == TargetKind.Gun || Battle.Targets[i].kind == TargetKind.Launcher)
                {
                    Battle.Targets.Hit(i, 1e6);
                }
            }
        }

        /// <summary>On its way to a target, so many metres before it and above the sea, and so far to one side.</summary>
        private void Approach(int target, double before, double height, double fromDeg = 90, double aside = 0, double gamma = 0)
        {
            Vec3d there = Battle.Targets[target].position;
            double heading = fromDeg * SimMath.Deg2Rad, c = Math.Cos(heading), s = Math.Sin(heading);
            var from = new Vec3d(there.x - before * c - aside * s, there.y - before * s + aside * c, -height);
            _session.Aircraft.ResetInFlight(from, heading, 190, gamma, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
        }

        private void Fly(double seconds, Action everyFrame = null) => FlyUntil(() => false, seconds, everyFrame);

        private bool FlyUntil(Func<bool> done, double seconds, Action everyFrame = null)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                everyFrame?.Invoke();
                _session.Update(new SessionInput { hardware = new HardwareInput { bomb = _key } }, Frame);
                if (done())
                {
                    return true;
                }
            }

            return false;
        }

        private int Heard(SessionCue cue) => _events.Count(e => e.cue == cue);

        private void Hold()
        {
            ControlWidget w = Glass.Find(WidgetId.Bomb);
            Glass.TouchDown(BombThumb, w.X, w.Y);
        }

        private void LetGo() => Glass.TouchUp(BombThumb);

        private void SlideAway()
        {
            ControlWidget w = Glass.Find(WidgetId.Bomb);
            Glass.TouchMove(BombThumb, w.X - Glass.BombReach - 1, w.Y);
        }

        private void Thumb(double right, double up)
        {
            if (!Glass.StickHeld)
            {
                Glass.TouchDown(StickThumb, 190, 150);
            }

            double r = _session.Controls.Settings.stickRadius;
            Glass.TouchMove(StickThumb, 190 + right * r, 150 + up * r);
        }

        /// <summary>Pushes the mark towards a place the way somebody does who sees both: straight at it, more gently when it is close.</summary>
        private void PushTowards(Vec3d place)
        {
            Vec3d to = place - Mark.Chosen, v = _session.Aircraft.State.velocity;
            double course = Math.Atan2(v.y, v.x), ahead = to.x * Math.Cos(course) + to.y * Math.Sin(course), right = to.y * Math.Cos(course) - to.x * Math.Sin(course);
            double far = Math.Max(1, Math.Sqrt(ahead * ahead + right * right)), hard = Math.Min(1, 0.25 + far / 300);
            Thumb(hard * right / far, hard * ahead / far);
        }

        [Test]
        public void Holding_the_button_opens_the_view_and_letting_go_drops_on_the_mark([Values(-250, 0, 250)] double aside, [Values(300, 700)] double height)
        {
            Create();
            Approach(Depot, 3300, height, aside: aside);
            Fly(1);
            Hold();
            Fly(0.1);
            Assert.That(Open, Is.False, "it may still become a tap");
            Fly(0.2);
            Assert.That(Open, Is.True);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
            int heard = Heard(SessionCue.LockedOn);
            bool on = FlyUntil(() => Mark.On == Depot, 12, () => PushTowards(Battle.Targets[Depot].position));
            Assert.That(on, Is.True, $"{Mark.Chosen} instead of {Battle.Targets[Depot].position}");
            Assert.That(Heard(SessionCue.LockedOn), Is.EqualTo(heard + 1), "one hears it take hold");
            LetGo();
            Fly(Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1), "in the very next frame");
            Assert.That(Open, Is.False);
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Chase));
            Assert.That(FlyUntil(() => Battle.Targets[Depot].destroyed, 16), Is.True);
        }

        [Test]
        public void A_short_tap_drops_at_once_and_opens_nothing()
        {
            Create();
            Approach(Depot, 6000, 500);
            Fly(0.5);
            Hold();
            Fly(0.15, () => Assert.That(Open, Is.False));
            LetGo();
            Fly(Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1));
            Fly(1, () => Assert.That(Open, Is.False));
        }

        [Test]
        public void Sliding_away_closes_the_view_without_a_bomb()
        {
            Create();
            Approach(Depot, 4500, 500);
            Hold();
            Fly(1);
            Assert.That(Open, Is.True);
            SlideAway();
            Fly(Frame);
            Assert.That(Open, Is.False);
            LetGo();
            Fly(1);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
            Assert.That(Battle.Bombs.Left, Is.EqualTo(Battle.Bombs.Most));
            Hold();
            Fly(1);
            Assert.That(Open, Is.True, "and it can be pressed again");
        }

        [Test]
        public void The_camera_button_leads_back_without_a_bomb([Values] bool key)
        {
            Create();
            Approach(Depot, 4500, 500);
            void Press()
            {
                if (key)
                {
                    _key = true;
                }
                else
                {
                    Hold();
                }
            }

            Press();
            Fly(1);
            Assert.That(Open, Is.True);
            _session.NextView();
            Fly(1);
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Chase), "and not on to the next view, however long the button is held");
            LetGo();
            _key = false;
            Fly(0.5);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
            Press();
            Fly(1);
            Assert.That(Open, Is.True);
        }

        [Test]
        public void A_key_does_the_same_as_the_button()
        {
            Create();
            Approach(Depot, 6000, 500);
            Fly(0.5);
            _key = true;
            Fly(0.1);
            _key = false;
            Fly(Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1), "a tap");
            _key = true;
            Fly(0.5);
            Assert.That(Open, Is.True);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1));
            _key = false;
            Fly(Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(2));
            Assert.That(Open, Is.False);
        }

        [Test]
        public void A_pause_drops_nothing([Values] bool key)
        {
            Create();
            Approach(Depot, 6000, 500);
            if (key)
            {
                _key = true;
            }
            else
            {
                Hold();
            }

            Fly(1);
            Assert.That(Open, Is.True);
            _session.SetPaused(true);
            Fly(0.2);
            Assert.That(Open, Is.False);
            _key = false;
            LetGo();
            Fly(0.2);
            _session.SetPaused(false);
            Fly(1);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
            Assert.That(Open, Is.False);
        }

        [Test]
        public void There_is_no_view_with_the_wheels_out_without_bombs_or_close_to_the_ground()
        {
            Create();
            Approach(Depot, 6000, 500);
            for (int i = 0; i < 4; i++)
            {
                _session.Use(ControlCommand.DropBomb);
                Fly(Frame);
            }

            Hold();
            Fly(1, () => Assert.That(Open, Is.False));
            LetGo();
            Fly(Frame);
            Assert.That(Heard(SessionCue.WeaponRefused), Is.EqualTo(1), "it says why");

            Create();
            Approach(Depot, 6000, 500);
            Hold();
            Fly(1);
            Assert.That(Open, Is.True);
            _session.ToggleGear();
            Fly(1);
            Assert.That(Open, Is.False, "whoever lets the wheels out wants to land");
            LetGo();
            Fly(1);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
        }

        [Test]
        public void Whoever_loses_the_aircraft_meanwhile_sees_where_it_goes()
        {
            Create();
            Approach(Depot, 4500, 900);
            Hold();
            Fly(1.5);
            Assert.That(Open, Is.True);
            for (int i = 0; i < 12 && !_session.Lost; i++)
            {
                _session.Aircraft.Hit(AirframePart.Fuselage, 0.3, CrashCause.Missile, _session.Position);
                Fly(0.1);
            }

            Assert.That(_session.Lost, Is.True);
            FlyUntil(() => _session.Phase == SessionPhase.Crashed, 60);
            Fly(1);
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Wreck));
            Assert.That(Vec3d.Distance(_session.Camera.Pose.position, _session.Position), Is.LessThan(250));
            LetGo();
            Fly(1);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
        }

        // Turrets miss somebody who swerves. While the game flies for the player it would be unfair if they did not.
        [Test]
        public void Turrets_shoot_no_better_at_somebody_who_aims()
        {
            int Hits(bool aiming)
            {
                int hits = 0;
                for (ulong seed = 1; seed < 60; seed++)
                {
                    var battle = new Battle(TestData.LoadWeapons(), new[] { new TargetSite(TargetKind.Gun, 0, 1200, 0) }, new FlatGround()) { Difficulty = Difficulty.Normal };
                    battle.Reset(seed);
                    for (int i = 0; i < 900; i++)
                    {
                        battle.Update(new PlayerState
                        {
                            position = new Vec3d(0, 0, -400), velocity = new Vec3d(190, 0, 0), attitude = Quatd.Identity, height = 400, flying = true, landing = true,
                            aiming = aiming,
                        }, Frame);
                        for (int k = 0; k < battle.EventCount; k++)
                        {
                            hits += battle.Event(k).kind == BattleEventKind.PlayerHit ? 1 : 0;
                        }
                    }
                }

                return hits;
            }

            int straight = Hits(false), aims = Hits(true);
            TestContext.WriteLine($"{straight} hits on somebody who flies straight on, {aims} on somebody who aims");
            Assert.That(aims, Is.GreaterThan(0).And.LessThan(0.5 * straight));
        }

        // Whatever the thumb does and however it was flying: it levels out, keeps clear of the hills and does not run into anything.
        [Test]
        public void Meanwhile_the_aircraft_flies_on_level_by_itself([Values] ControlScheme scheme, [Values(-22, 0, 22)] double gammaDeg, [Values(-1, 1)] int thumb)
        {
            Create(scheme, s => s.groundGuard = false);
            Approach(Depot, 6000, 900, 60, gamma: gammaDeg * SimMath.Deg2Rad);
            Fly(0.2);
            Hold();
            Fly(2.5);
            Assert.That(Open, Is.True);
            double level = -_session.Position.z, lowest = double.MaxValue, most = 0;
            Fly(16, () =>
            {
                Thumb(0.7 * thumb, 0.7 * thumb);
                double ground = _session.Ground.Elevation(_session.Position.x, _session.Position.y);
                lowest = Math.Min(lowest, -_session.Position.z - ground);
                most = Math.Max(most, Math.Abs(-_session.Position.z - level));
            });
            Assert.That(_session.Lost, Is.False);
            Assert.That(Open, Is.True);
            Assert.That(lowest, Is.GreaterThan(60));
            Assert.That(most, Is.LessThan(150), "about as high as it was");
            Assert.That(Math.Abs(_session.Aircraft.Telemetry.gamma), Is.LessThan(0.06));
        }

        [Test]
        public void Afterwards_the_joystick_comes_back_gently()
        {
            Create();
            Approach(Depot, 6000, 700);
            Hold();
            Fly(1.5, () => Thumb(0, 1));
            LetGo();
            double steepest = 0;
            Fly(0.35, () => steepest = Math.Max(steepest, Math.Abs(_session.Aircraft.Telemetry.gamma)));
            Assert.That(steepest, Is.LessThan(0.06), "the thumb was pushing the mark away a moment ago");
            Fly(2);
            Assert.That(Math.Abs(_session.Aircraft.Telemetry.gamma), Is.GreaterThan(0.2), "and it steers again");
        }

        [Test]
        public void Up_the_glass_is_onward_even_for_whoever_pulls_to_climb([Values] bool invert)
        {
            Create(change: s => s.invertPitch = invert);
            Approach(Depot, 7000, 600, aside: 2000);
            Hold();
            Fly(1);
            double Ahead() => Along(Mark.Chosen - _session.Position);
            double before = Ahead();
            Fly(1.2, () => Thumb(0, 1));
            Assert.That(Ahead(), Is.GreaterThan(before + 100));
            Fly(1.5, () => Thumb(0, -1));
            Assert.That(Ahead(), Is.LessThan(before));
        }

        private static double Along(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);

        // The mark lies in the middle part of the picture and no hill hides it, wherever on the land it is and from wherever one comes.
        [Test]
        public void The_view_shows_the_mark_and_the_ground_around_it()
        {
            var ground = new WorldGround(Terrain);
            var director = new CameraDirector();
            var random = new Random(11);
            double Pick(double low, double high) => low + (high - low) * random.NextDouble();
            int hidden = 0, looked = 0;
            for (int i = 0; i < 400; i++)
            {
                double course = Pick(-Math.PI, Math.PI), before = Pick(400, 3000), north = Pick(-9000, 9000), east = Pick(-9000, 9000);
                var mark = new Vec3d(north, east, -ground.Elevation(north, east));
                var subject = new CameraSubject
                {
                    position = mark + new Vec3d(-before * Math.Cos(course), -before * Math.Sin(course), -Pick(150, 900)),
                    velocity = new Vec3d(190 * Math.Cos(course), 190 * Math.Sin(course), 0), attitude = Quatd.Identity, mark = mark, ground = ground,
                    markRight = Pick(-0.5, 0.5),
                };
                director.SetMode(CameraMode.Chase);
                director.Update(subject, Frame);
                director.SetMode(CameraMode.Bomb);
                for (int k = 0; k < 40; k++)
                {
                    director.Update(subject, Frame);
                }

                var view = new CameraView(director.Pose, 844, 390);
                Assert.That(view.ProjectPoint(mark, out double x, out double y), Is.True);
                Assert.That(x, Is.EqualTo(422 + 195 * subject.markRight).Within(20), "where no thumb is");
                Assert.That(y, Is.InRange(0.3 * 390, 0.55 * 390));
                Assert.That(Vec3d.Distance(director.Pose.position, mark), Is.InRange(150, 450));
                looked++;
                for (int k = 1; k < 40; k++)
                {
                    Vec3d p = Vec3d.Lerp(mark, director.Pose.position, k / 40.0);
                    if (-p.z < ground.Elevation(p.x, p.y) - 1)
                    {
                        hidden++;
                        break;
                    }
                }
            }

            TestContext.WriteLine($"{hidden} of {looked} behind a hill");
            Assert.That(hidden, Is.LessThan(5));
        }

        [Test]
        public void The_view_glides_there_and_back_without_a_jump([Values(CameraMode.Chase, CameraMode.Cockpit)] CameraMode from)
        {
            Create();
            Approach(Depot, 4500, 600);
            _session.Camera.SetMode(from);
            Fly(1);
            double Step()
            {
                Vec3d before = _session.Camera.Pose.position;
                Fly(Frame);
                return Vec3d.Distance(before, _session.Camera.Pose.position);
            }

            Hold();
            Fly(0.15);
            var steps = new List<double>();
            for (int i = 0; i < 60; i++)
            {
                steps.Add(Step());
            }

            Assert.That(Open, Is.True);
            double way = Vec3d.Distance(_session.Position, _session.Camera.Pose.position);
            Assert.That(way, Is.GreaterThan(800), "it is down at the mark");
            Assert.That(steps.Max(), Is.LessThan(0.09 * way), "about a tenth of the way in a frame at the most");
            Assert.That(steps.Skip(40).Max(), Is.LessThan(12), "and there it stays with the mark");
            LetGo();
            steps.Clear();
            for (int i = 0; i < 40; i++)
            {
                steps.Add(Step());
            }

            Assert.That(_session.Camera.Mode, Is.EqualTo(from));
            Assert.That(Vec3d.Distance(_session.Position, _session.Camera.Pose.position), Is.LessThan(40));
            if (from == CameraMode.Chase)
            {
                Assert.That(steps.Max(), Is.LessThan(0.09 * way));
            }
        }

        [Test]
        public void Ground_and_trees_get_ready_where_one_will_look()
        {
            Create();
            Approach(Depot, 9000, 600);
            Fly(Frame);
            Assert.That(_session.AlsoNear(out _), Is.False, "nothing is worth a look yet");
            Assert.That(FlyUntil(() => _session.AlsoNear(out _), 60), Is.True);
            _session.AlsoNear(out Vec3d there);
            Assert.That(Along(there - Mark.Place), Is.LessThan(1));
            Assert.That(Along(there - _session.Position), Is.GreaterThan(1000));
            Hold();
            Fly(1);
            Assert.That(_session.AlsoNear(out there), Is.True);
            Assert.That(there, Is.EqualTo(_session.Position), "and where one returns to it stays ready");
            Assert.That(Along(_session.Camera.Goal.position - Mark.Chosen), Is.LessThan(500));
        }

        [Test]
        public void The_ear_stays_with_the_aircraft()
        {
            Create();
            Approach(Depot, 4500, 600);
            Fly(2);
            LayerState before = _session.Sound.Layers[(int)SoundLayer.Roar];
            double least = double.MaxValue, most = 0, low = double.MaxValue, high = 0;
            void Listen()
            {
                LayerState now = _session.Sound.Layers[(int)SoundLayer.Roar];
                least = Math.Min(least, now.gain / before.gain);
                most = Math.Max(most, now.gain / before.gain);
                low = Math.Min(low, now.pitch / before.pitch);
                high = Math.Max(high, now.pitch / before.pitch);
            }

            Hold();
            Fly(2, Listen);
            LetGo();
            Fly(2, Listen);
            TestContext.WriteLine($"loudness {least:F2} to {most:F2}, pitch {low:F3} to {high:F3}");
            Assert.That(least, Is.GreaterThan(0.6));
            Assert.That(most, Is.LessThan(1.5));
            Assert.That(low, Is.GreaterThan(0.95));
            Assert.That(high, Is.LessThan(1.05), "and nothing howls when the view comes and goes");
        }

        [Test]
        public void The_view_of_the_bomb_draws_without_garbage([Values("en", "es")] string language, [Values] bool full, [Values] bool key)
        {
            Create();
            _session.Display.detail = full ? HudDetail.Full : HudDetail.Simple;
            _session.Texts = TestData.Texts(language);
            Approach(Depot, 3800, 500, aside: 150);
            _session.EventRaised -= _events.Add;
            var canvas = new VectorCanvas(32768);
            bool on = false, off = false;
            for (int round = 0; round < 2; round++)
            {
                if (key)
                {
                    _key = true;
                }
                else
                {
                    Hold();
                }

                for (int i = 0; i < 700; i++)
                {
                    PushTowards(Battle.Targets[Depot].position);
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    _session.Update(new SessionInput { hardware = new HardwareInput { bomb = _key } }, Frame);
                    _session.DrawOverlay(canvas);
                    long used = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.That(round > 0 ? used : 0, Is.Zero);
                    on |= Open && Mark.On >= 0;
                    off |= Open && Mark.On < 0;
                    for (int k = 0; k < canvas.VertexCount; k++)
                    {
                        Assert.That(float.IsNaN(canvas.Vertices[k].x + canvas.Vertices[k].y), Is.False);
                    }
                }

                _key = false;
                LetGo();
                Approach(Depot, 3800, 500, aside: 150);
            }

            Assert.That(on && off, Is.True, $"{on} {off}");
        }
    }
}
