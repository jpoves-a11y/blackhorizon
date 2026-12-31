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
    /// <summary>
    /// The view of the bomb: held open with a button, the mark pushed about with the joystick inside a fence that goes along with the
    /// aircraft, dropped by letting go, cancelled by sliding away.
    /// </summary>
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
        private BombAim Aim => _session.Combat.Bombing;
        private BombConfig Bomb => Battle.Config.bomb;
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

        /// <summary>
        /// Pushes the mark the way somebody does who sees a place come in: to the side on which it will pass, more gently when that is close.
        /// Whoever is <paramref name="keen"/> also goes to meet it.
        /// </summary>
        private void PushTowards(Vec3d place, bool keen = false)
        {
            Vec3d to = place - Mark.Chosen;
            double right = Vec3d.Dot(to, Aside), ahead = keen ? Vec3d.Dot(to, Onward) : 0;
            double far = Math.Max(1, Math.Sqrt(ahead * ahead + right * right)), hard = Math.Min(1, far / 120);
            Thumb(hard * right / far, hard * ahead / far);
        }

        private Vec3d Onward => new Vec3d(_session.Aircraft.State.velocity.x, _session.Aircraft.State.velocity.y, 0).Normalized;
        private Vec3d Aside => new Vec3d(-Onward.y, Onward.x, 0);

        /// <summary>Seen from above.</summary>
        private static double Apart(in Vec3d a, in Vec3d b) => Along(a - b);

        [Test]
        public void Holding_the_button_opens_the_view_and_letting_go_drops_on_the_mark([Values(-250, 0, 250)] double aside, [Values(150, 300, 700, 2000)] double height)
        {
            Create();
            Approach(Depot, 2500, height, aside: aside);
            Fly(1);
            Hold();
            Fly(0.1);
            Assert.That(Open, Is.False, "it may still become a tap");
            Fly(0.2);
            Assert.That(Open, Is.True);
            Assert.That(Heard(SessionCue.BombAway), Is.Zero);
            Vec3d depot = Battle.Targets[Depot].position;
            int heard = Heard(SessionCue.LockedOn);
            bool on = FlyUntil(() => Mark.On == Depot, 14, () => PushTowards(depot));
            Assert.That(on, Is.True, $"{Mark.Chosen} instead of {depot}, the aircraft at {_session.Position}");
            Assert.That(Apart(depot, Mark.Centre), Is.LessThan(Bomb.zone), "never before it is inside the fence");
            Assert.That(Heard(SessionCue.LockedOn), Is.EqualTo(heard + 1), "one hears it take hold");
            Assert.That(Apart(depot, _session.Position), Is.LessThan(Bomb.zone + Bomb.ahead));
            LetGo();
            Fly(Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1), "in the very next frame");
            Assert.That(FlyUntil(() => Battle.Targets[Depot].destroyed, 5), Is.True);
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

        // The fence is where the aircraft is, whatever it does, and no thumb gets the mark or a bomb out of it.
        [Test]
        public void No_bomb_lands_outside_the_fence_around_the_aircraft([Values(ControlScheme.VirtualStick, ControlScheme.Arcade)] ControlScheme scheme,
            [Values(120, 600, 2500)] double height, [Values] bool held)
        {
            Create(scheme);
            Approach(Depot, 2600, height, aside: 300);
            Fly(Frame);
            var random = new Random(7);
            double thumbAhead = 0, thumbRight = 0, farthest = 0;
            for (int bomb = 0; bomb < 6; bomb++)
            {
                Battle.FillUp();
                if (held)
                {
                    Hold();
                }

                Fly(2.5, () =>
                {
                    if (random.Next(30) == 0)
                    {
                        (thumbAhead, thumbRight) = (2 * random.NextDouble() - 1, 2 * random.NextDouble() - 1);
                    }

                    if (held)
                    {
                        Thumb(thumbRight, thumbAhead);
                    }

                    Assert.That(Open, Is.EqualTo(Aim.Open));
                    Vec3d ground = Mark.Centre;
                    Assert.That(Apart(ground, _session.Position + Onward * Bomb.ahead), Is.LessThan(8), "it goes along with the aircraft");
                    Assert.That(Apart(ground, _session.Position), Is.LessThan(Bomb.zone), "which is inside");
                    Assert.That(-ground.z, Is.EqualTo(_session.Ground.Elevation(ground.x, ground.y)).Within(0.1));
                    Assert.That(Apart(Mark.Chosen, ground), Is.LessThan(Bomb.zone - Bomb.circle + 0.1));
                    Assert.That(Apart(Mark.Place, ground), Is.LessThan(Bomb.zone + 0.1));
                    farthest = Math.Max(farthest, Apart(Mark.Chosen, ground));
                });
                int before = Heard(SessionCue.BombAway);
                if (held)
                {
                    LetGo();
                }
                else
                {
                    _session.Use(ControlCommand.DropBomb);
                }

                Fly(Frame);
                Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(before + 1));
                Drop drop = Battle.Drops.First(d => d.Live && d.clock < 1.5 * Frame);
                Assert.That(Apart(drop.to, Mark.Centre), Is.LessThan(Bomb.zone + 5));
                Assert.That(drop.seconds, Is.InRange(Bomb.shortest, Bomb.longest));
                for (double s = 0; s < 1; s += 0.05)
                {
                    Assert.That(Vec3d.Dot(drop.At(s + 0.05) - drop.At(s), Onward), Is.GreaterThan(Math.Min(-0.5, 0.1 * Vec3d.Dot(drop.to - drop.from, Onward))));
                    Assert.That(drop.At(s + 0.05).z, Is.GreaterThan(drop.At(s).z - 1), "and it only ever falls");
                }

                Fly(1.5);
            }

            Assert.That(farthest, held ? Is.GreaterThan(0.95 * (Bomb.zone - Bomb.circle)) : Is.LessThan(1), "the thumb gets everywhere inside");
        }

        [Test]
        public void Where_the_thumb_leaves_it_the_mark_stays_and_goes_along_with_the_aircraft()
        {
            Create();
            Approach(Depot, 9000, 500);
            Hold();
            Fly(1);
            Assert.That(Apart(Mark.Chosen, Mark.Centre), Is.LessThan(1), "it begins in the middle");
            Fly(0.5, () => Thumb(0.6, 0.6));
            Glass.TouchUp(StickThumb);
            Fly(Frame);
            double Ahead() => Vec3d.Dot(Mark.Place - _session.Position, Onward);
            double Right() => Vec3d.Dot(Mark.Place - _session.Position, Aside);
            double ahead = Ahead(), right = Right();
            Vec3d from = Mark.Place;
            Assert.That(ahead, Is.GreaterThan(Bomb.ahead + 60));
            Assert.That(right, Is.GreaterThan(60));
            Fly(5, () =>
            {
                Assert.That(Ahead(), Is.EqualTo(ahead).Within(12));
                Assert.That(Right(), Is.EqualTo(right).Within(12));
            });
            Assert.That(Apart(Mark.Place, from), Is.EqualTo(5 * _session.Aircraft.State.velocity.Magnitude).Within(60), "over the ground it has come as far as the aircraft");
        }

        [Test]
        public void A_target_holds_the_mark_until_it_leaves_the_fence_or_the_thumb_pulls([Values] bool pull)
        {
            Create();
            Approach(Depot, 2200, 500);
            Hold();
            Assert.That(FlyUntil(() => Mark.On == Depot, 14), Is.True);
            Vec3d depot = Battle.Targets[Depot].position;
            double held = 0;
            bool gone = FlyUntil(() => Mark.On != Depot, 10, () =>
            {
                held += Frame;
                Assert.That(Mark.Place, Is.EqualTo(depot));
                Thumb(pull && held > 0.5 ? 1 : 0, 0);
            });
            Assert.That(gone, Is.True);
            double behind = Apart(depot, Mark.Centre);
            TestContext.WriteLine($"held for {held:F1} s, let go {behind:F0} m from the middle of the fence");
            if (pull)
            {
                Assert.That(held, Is.InRange(0.7, 1.4));
                Assert.That(behind, Is.LessThan(0.9 * Bomb.zone));
            }
            else
            {
                Assert.That(held, Is.GreaterThan(1.8), "time enough to let go");
                Assert.That(behind, Is.EqualTo(Bomb.zone).Within(5));
            }

            Fly(1, () => Thumb(0, 0));
            Assert.That(Apart(Mark.Place, Mark.Chosen), Is.LessThan(1), "back where the player has left it");
        }

        [Test]
        public void A_tap_takes_the_target_that_is_inside_the_fence([Values(-250, 0, 250)] double aside, [Values(100, 800)] double height)
        {
            Create();
            Approach(Depot, 2200, height, aside: aside);
            double ready = 0;
            Assert.That(FlyUntil(() => Mark.On == Depot, 14), Is.True, "the button turns green as soon as it comes in");
            Assert.That(Apart(Battle.Targets[Depot].position, Mark.Centre), Is.EqualTo(Bomb.zone).Within(6));
            Assert.That(Glass.Find(WidgetId.Bomb).Lit, Is.True);
            FlyUntil(() => Mark.On != Depot, 14, () => ready += Frame);
            Assert.That(ready, Is.GreaterThan(aside == 0 ? 3 : 2), "seconds to tap it");
            Approach(Depot, 1500, height, aside: aside);
            Assert.That(FlyUntil(() => Mark.On == Depot, 14), Is.True);
            Fly(0.6);
            Hold();
            Fly(0.1);
            LetGo();
            Fly(Frame);
            Assert.That(Open, Is.False);
            Fly(Frame);
            Assert.That(Mark.On, Is.EqualTo(-1), "one bomb is enough for it");
            Assert.That(FlyUntil(() => Battle.Targets[Depot].destroyed, 5), Is.True);
        }

        // --- Seeing it land ---------------------------------------------------------------------------------------------------

        [Test]
        public void The_view_stays_to_see_the_bomb_land_and_then_returns([Values] bool onTarget, [Values(150, 900)] double height)
        {
            Create();
            Approach(Depot, onTarget ? 2200 : 9000, height);
            Hold();
            Assert.That(FlyUntil(() => Open && (Mark.On == Depot || !onTarget), 14), Is.True);
            Fly(0.5);
            LetGo();
            Fly(Frame);
            Vec3d there = Battle.Drops.First(d => d.Live).to;
            Assert.That(Aim.Watching, Is.True);
            double seconds = 0, landed = 0, seen = 0;
            bool closer = false;
            Assert.That(FlyUntil(() => !Open, 6, () =>
            {
                seconds += Frame;
                landed = landed == 0 && !Battle.Drops.Any(d => d.Live) ? seconds : landed;
                var view = new CameraView(_session.Camera.Pose, 844, 390);
                bool inside = landed == 0 && view.ProjectPoint(Battle.Drops.First(d => d.Live).Position, out double bx, out double by)
                    && bx > 0 && bx < 844 && by > 0 && by < 390;
                Assert.That(inside || seen == 0 || landed > 0, Is.True, "once it is in the picture it stays there");
                seen += inside ? Frame : 0;
                if (seconds > 0.6)
                {
                    Assert.That(view.ProjectPoint(there, out double x, out double y), Is.True);
                    Assert.That(x, Is.InRange(200, 644));
                    Assert.That(y, Is.InRange(60, 330));
                }

                closer |= Vec3d.Distance(_session.Camera.Pose.position, there) < 450;
            }), Is.True);
            TestContext.WriteLine($"landed after {landed:F1} s, back after {seconds:F1} s, the bomb in the picture for {seen:F1} s");
            Assert.That(seen, Is.GreaterThan(height < 400 ? 0.8 * landed : 0.3), "one sees it come in");
            Assert.That(landed, Is.InRange(Bomb.shortest - 0.05, Bomb.longest + 0.05));
            Assert.That(seconds - landed, Is.InRange(0.5, 1));
            Assert.That(closer, Is.True, "and it goes down to look");
            Assert.That(Battle.Targets[Depot].destroyed, Is.EqualTo(onTarget));
            Assert.That(_session.Camera.Mode, Is.EqualTo(CameraMode.Chase));
        }

        public enum Reason
        {
            Steers,
            LiftsTheThumb,
            CameraButton,
            Aimed,
            Pause,
        }

        [Test]
        public void Whoever_has_something_better_to_do_is_back_at_once([Values] Reason reason)
        {
            Create();
            Approach(Depot, 9000, 900);
            Hold();
            Fly(1.5, () => Thumb(-0.8, 0));
            LetGo();
            Fly(0.4, () => Thumb(-0.8, 0));
            Assert.That(Aim.Watching, Is.True, "the thumb is still where it was");
            switch (reason)
            {
                case Reason.Steers:
                    Fly(0.1, () => Thumb(0.6, 0));
                    break;
                case Reason.LiftsTheThumb:
                    Glass.TouchUp(StickThumb);
                    Fly(0.5);
                    Assert.That(Open, Is.True, "that is no wish to steer");
                    return;
                case Reason.CameraButton:
                    _session.NextView();
                    Fly(Frame);
                    Assert.That(_session.Combat.Says, Is.Not.EqualTo(CombatNotice.Cancelled), "the bomb is on its way");
                    break;
                case Reason.Aimed:
                    Hold();
                    Fly(0.4);
                    Assert.That(Open && !Aim.Watching, Is.True, "the button was pressed anew: the next one");
                    return;
                default:
                    _session.SetPaused(true);
                    break;
            }

            Assert.That(Open, Is.False);
            _session.SetPaused(false);
            Assert.That(FlyUntil(() => Battle.BombsLanded == 1, 4), Is.True, "and the bomb lands all the same");
        }

        [Test]
        public void Nobody_watches_a_bomb_while_a_missile_comes()
        {
            WeaponsConfig weapons = TestData.LoadWeapons();
            weapons.waves.firstSeconds = 1e9;
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings(), new PilotLog(), Terrain, weapons) { Texts = TestData.Texts("es") };
            _session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            _session.EventRaised += _events.Add;
            _session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            Approach(1, 5000, 900);
            Assert.That(FlyUntil(() => Battle.Danger.incoming, 40), Is.True, "a launcher that stands");
            Hold();
            Fly(0.6);
            Assert.That(Open, Is.True);
            LetGo();
            Fly(2 * Frame);
            Assert.That(Heard(SessionCue.BombAway), Is.EqualTo(1));
            Assert.That(Open, Is.False, "it said: let go and turn");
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
            Assert.That(Aim.Watching, Is.True);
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
            void Look() => steepest = Math.Max(steepest, Math.Abs(_session.Aircraft.Telemetry.gamma));
            Assert.That(FlyUntil(() => !Open, 5, Look), Is.True);
            Fly(0.35, Look);
            Assert.That(steepest, Is.LessThan(0.06), "the thumb was pushing the mark away a moment ago");
            Fly(2);
            Assert.That(Math.Abs(_session.Aircraft.Telemetry.gamma), Is.GreaterThan(0.2), "and it steers again");
        }

        // Somebody who sees a target pass beside the fence leans that way, and lets go again.
        [Test]
        public void A_thumb_to_one_side_turns_the_aircraft_gently_and_let_go_it_flies_straight_on(
            [Values(ControlScheme.VirtualStick, ControlScheme.Arcade, ControlScheme.Advanced)] ControlScheme scheme, [Values(-1, 1)] int side)
        {
            Create(scheme);
            Approach(Depot, 6000, 700);
            Hold();
            Fly(1);
            double Course() => _session.Aircraft.Telemetry.track;
            double before = Course();
            Fly(3, () => Thumb(side, 0));
            double turned = side * SimMath.WrapPi(Course() - before) * SimMath.Rad2Deg;
            Glass.TouchUp(StickThumb);
            Fly(1.5);
            double after = Course();
            Fly(4);
            double drifts = Math.Abs(SimMath.WrapPi(Course() - after)) * SimMath.Rad2Deg;
            TestContext.WriteLine($"{turned:F0}° in three seconds, {drifts:F1}° in the four after them");
            Assert.That(turned, Is.InRange(8, 45));
            Assert.That(drifts, Is.LessThan(1.5));
            Assert.That(Open, Is.True);
        }

        [Test]
        public void Up_the_glass_is_onward_even_for_whoever_pulls_to_climb([Values] bool invert)
        {
            Create(change: s => s.invertPitch = invert);
            Approach(Depot, 7000, 600, aside: 2000);
            Hold();
            Fly(1);
            double Ahead() => Vec3d.Dot(Mark.Chosen - Mark.Centre, Onward);
            Fly(0.7, () => Thumb(0, 1));
            Assert.That(Ahead(), Is.GreaterThan(100));
            Fly(1.4, () => Thumb(0, -1));
            Assert.That(Ahead(), Is.LessThan(-100));
        }

        private static double Along(in Vec3d v) => Math.Sqrt(v.x * v.x + v.y * v.y);

        // All of the fence is in the picture and no hill hides its middle, wherever on the land it is and from wherever one comes.
        [Test]
        public void The_view_shows_the_whole_fence()
        {
            BombConfig bomb = TestData.LoadWeapons().bomb;
            var ground = new WorldGround(Terrain);
            var director = new CameraDirector();
            var random = new Random(11);
            double Pick(double low, double high) => low + (high - low) * random.NextDouble();
            int hidden = 0, cut = 0, looked = 0;
            for (int i = 0; i < 400; i++)
            {
                double course = Pick(-Math.PI, Math.PI), north = Pick(-9000, 9000), east = Pick(-9000, 9000);
                var mark = new Vec3d(north, east, -ground.Elevation(north, east));
                var subject = new CameraSubject
                {
                    position = mark + new Vec3d(-bomb.ahead * Math.Cos(course), -bomb.ahead * Math.Sin(course), -Pick(100, 2500)),
                    velocity = new Vec3d(190 * Math.Cos(course), 190 * Math.Sin(course), 0), attitude = Quatd.Identity, mark = mark, markRadius = bomb.zone,
                    ground = ground, markRight = Pick(-0.4, 0.4),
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
                double middle = 422 + 195 * subject.markRight;
                Assert.That(x, Is.EqualTo(middle).Within(20), "where no thumb is");
                Assert.That(y, Is.InRange(0.35 * 390, 0.6 * 390));
                looked++;
                for (int k = 0; k < 24; k++)
                {
                    double a = course + k * Math.PI / 12, n = north + bomb.zone * Math.Cos(a), e = east + bomb.zone * Math.Sin(a);
                    if (!view.ProjectPoint(new Vec3d(n, e, -ground.Elevation(n, e)), out double px, out double py) || Math.Abs(px - middle) > 260 || py < 0 || py > 350)
                    {
                        // On a steep slope a little of it may be missing.
                        cut++;
                        break;
                    }
                }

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

            TestContext.WriteLine($"{hidden} of {looked} behind a hill, {cut} not all in the picture");
            Assert.That(hidden, Is.LessThan(5));
            Assert.That(cut, Is.LessThan(40));
        }

        // The aircraft flies on, the fence with it, and the picture stands still while the ground slides by below.
        [Test]
        public void The_picture_goes_along_with_the_fence()
        {
            Create();
            Approach(Depot, 9000, 600);
            Hold();
            Fly(1.5);
            double left = double.MaxValue, right = 0, low = double.MaxValue, high = 0;
            Vec3d from = _session.Camera.Pose.position;
            Fly(5, () =>
            {
                Assert.That(_session.View.ProjectPoint(Mark.Centre, out double x, out double y), Is.True);
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                (low, high) = (Math.Min(low, y), Math.Max(high, y));
            });
            TestContext.WriteLine($"the middle of the fence between {left:F0} and {right:F0} across, {low:F0} and {high:F0} up");
            Assert.That(right - left, Is.LessThan(12));
            Assert.That(high - low, Is.LessThan(25), "over hills and water");
            Assert.That(Apart(_session.Camera.Pose.position, from), Is.EqualTo(5 * _session.Aircraft.State.velocity.Magnitude).Within(60));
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
            const double Most = 80;
            double onward = _session.Aircraft.State.velocity.Magnitude * Frame;
            TestContext.WriteLine($"there: {steps.Max():F0} m in a frame at the most, then {steps.Skip(40).Max():F1} m, the aircraft {onward:F1} m");
            Assert.That(steps.Max(), Is.LessThan(Most));
            Assert.That(steps.Skip(40).Max(), Is.LessThan(onward + 2), "and there it goes along with the aircraft");
            LetGo();
            steps.Clear();
            for (int i = 0; i < 300; i++)
            {
                steps.Add(Step());
            }

            TestContext.WriteLine($"and back: {steps.Max():F0} m");
            Assert.That(_session.Camera.Mode, Is.EqualTo(from));
            Assert.That(Vec3d.Distance(_session.Position, _session.Camera.Pose.position), Is.LessThan(40));
            if (from == CameraMode.Chase)
            {
                Assert.That(steps.Max(), Is.LessThan(Most));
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
            Assert.That(Apart(there, Mark.Centre), Is.LessThan(1));
            Hold();
            Fly(1);
            Assert.That(_session.AlsoNear(out there), Is.True);
            Assert.That(there, Is.EqualTo(_session.Position), "and where one returns to it stays ready");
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
            Approach(Depot, 2000, 500, aside: 150);
            _session.EventRaised -= _events.Add;
            var canvas = new VectorCanvas(32768);
            bool on = false, off = false, lands = false;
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
                    if (i == 500)
                    {
                        // The second half of it is about the bomb that falls.
                        _key = false;
                        LetGo();
                    }

                    long before = GC.GetAllocatedBytesForCurrentThread();
                    _session.Update(new SessionInput { hardware = new HardwareInput { bomb = _key } }, Frame);
                    _session.DrawOverlay(canvas);
                    long used = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.That(round > 0 ? used : 0, Is.Zero);
                    on |= Open && Mark.On >= 0;
                    off |= Open && Mark.On < 0;
                    lands |= Aim.Watching;
                    for (int k = 0; k < canvas.VertexCount; k++)
                    {
                        Assert.That(float.IsNaN(canvas.Vertices[k].x + canvas.Vertices[k].y), Is.False);
                    }
                }

                Battle.FillUp();
                Approach(Depot, 2000, 500, aside: 150);
            }

            Assert.That(on && off && lands, Is.True, $"{on} {off} {lands}");
        }
    }
}
