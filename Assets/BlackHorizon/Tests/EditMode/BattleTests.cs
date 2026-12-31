using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The rules of the arcade fight on their own: circle, ring, mark, clocks and dice, over flat ground and without fighters.</summary>
    public sealed class BattleTests
    {
        private const double Frame = 1 / 60.0;
        private static readonly Vec3d North = new Vec3d(1, 0, 0);

        private Battle _battle;
        private PlayerState _player;
        private List<BattleEvent> _events;

        private void Begin(params TargetSite[] sites) => Begin(1, sites);

        private void Begin(ulong seed, params TargetSite[] sites)
        {
            _battle = new Battle(TestData.LoadWeapons(), sites, new FlatGround());
            _battle.Reset(seed);
            _events = new List<BattleEvent>();
            _player = new PlayerState
            {
                position = new Vec3d(0, 0, -400), velocity = North * 220, attitude = Quatd.Identity, height = 400, flying = true, peaceful = true,
                landing = true,
            };
        }

        private void Step(double dt = Frame, double turnDeg = 0)
        {
            if (turnDeg != 0)
            {
                _player.velocity = Quatd.FromAxisAngle(new Vec3d(0, 0, 1), turnDeg * SimMath.Deg2Rad * dt).Rotate(_player.velocity);
            }

            _player.position += _player.velocity * dt;
            _player.height = -_player.position.z;
            _battle.Update(_player, dt);
            for (int i = 0; i < _battle.EventCount; i++)
            {
                _events.Add(_battle.Event(i));
            }
        }

        private void Run(double seconds, double turnDeg = 0)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                Step(Frame, turnDeg);
            }
        }

        private bool RunUntil(Func<bool> done, double seconds)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                Step();
                if (done())
                {
                    return true;
                }
            }

            return false;
        }

        private int Heard(BattleEventKind kind) => _events.Count(e => e.kind == kind);

        /// <summary>Flies straight at a target, as the flight path marker on it would.</summary>
        private void AimAt(int target, double speed = 220)
            => _player.velocity = (_battle.Targets[target].Middle - _player.position).Normalized * speed;

        private static TargetSite At(TargetKind kind, double north, double east = 0, double circle = 0) => new TargetSite(kind, east, north, 0, circle);

        [Test]
        public void The_target_ahead_is_picked_and_one_behind_is_not()
        {
            Begin(At(TargetKind.Radar, 4000), At(TargetKind.Depot, -1500));
            Step();
            Assert.That(_battle.Aim.Target, Is.Zero);
            Assert.That(_battle.Aim.Inside, Is.True);
            Assert.That(_battle.Aim.Nearest, Is.EqualTo(1), "the arrow points to the nearest one, wherever it is");
        }

        [Test]
        public void A_target_beside_the_circle_is_marked_but_cannot_be_hit()
        {
            Begin(At(TargetKind.Radar, 1500, 600));
            Step();
            Assert.That(_battle.Aim.Target, Is.Zero);
            Assert.That(_battle.Aim.Inside, Is.False);
            Assert.That(_battle.Aim.CannonReaches, Is.False);
        }

        [Test]
        public void The_cannon_destroys_what_stays_in_the_circle([Values] TargetKind kind)
        {
            Begin(At(kind, 1900, 0, kind == TargetKind.Boat ? 300 : 0));
            _player.cannon = true;
            Vec3d there = _battle.Targets[0].Middle;
            _player.position = there + new Vec3d(-1500, 0, -200);
            AimAt(0, 120);
            bool gone = RunUntil(() => Heard(BattleEventKind.TargetDestroyed) > 0, 5);
            Assert.That(gone, Is.True, $"{_battle.Targets[0].health:F0} left");
            Assert.That(_battle.Targets.Standing, Is.Zero);
            Assert.That(Heard(BattleEventKind.AllDestroyed), Is.EqualTo(1));
            Assert.That(_battle.Score, Is.EqualTo(TestData.LoadWeapons().Target(kind).score));
        }

        [Test]
        public void The_cannon_hits_nothing_beside_the_circle_or_out_of_reach()
        {
            Begin(At(TargetKind.Radar, 1500, 700), At(TargetKind.Radar, 6000));
            _player.velocity = North * 10;
            _player.cannon = true;
            Run(4);
            Assert.That(Heard(BattleEventKind.CannonShot), Is.EqualTo(48).Within(2));
            Assert.That(_battle.Targets[0].Share, Is.EqualTo(1));
            Assert.That(_battle.Targets[1].Share, Is.EqualTo(1));
        }

        [Test]
        public void The_cannon_runs_empty_and_fills_up_again_when_it_rests()
        {
            Begin(At(TargetKind.Radar, 6000));
            _player.velocity = North * 10;
            _player.cannon = true;
            Run(21);
            Assert.That(_battle.Cannon.Left, Is.Zero);
            Assert.That(Heard(BattleEventKind.CannonShot), Is.EqualTo(TestData.LoadWeapons().cannon.shots));
            Assert.That(Heard(BattleEventKind.Empty), Is.GreaterThan(0));
            _player.cannon = false;
            Run(5);
            Assert.That(_battle.Cannon.Left, Is.EqualTo(40).Within(2));
        }

        [Test]
        public void A_missile_needs_a_full_ring_and_then_always_arrives()
        {
            Begin(At(TargetKind.Launcher, 4500, 300));
            AimAt(0);
            Step();
            _battle.PressMissile();
            Step();
            Assert.That(Heard(BattleEventKind.NotReady), Is.EqualTo(1));
            Assert.That(_battle.Missiles.Left, Is.EqualTo(4), "nothing is wasted");
            Assert.That(RunUntil(() => _battle.Aim.Full, 2), Is.True);
            Assert.That(Heard(BattleEventKind.RingFull), Is.EqualTo(1));
            _battle.PressMissile();
            Step();
            Assert.That(Heard(BattleEventKind.MissileAway), Is.EqualTo(1));
            Assert.That(_battle.Missiles.Left, Is.EqualTo(3));
            Assert.That(_battle.Aim.Full, Is.False, "every missile needs a ring of its own");
            Assert.That(RunUntil(() => Heard(BattleEventKind.TargetDestroyed) > 0, 9), Is.True);
            BattleEvent boom = _events.First(e => e.kind == BattleEventKind.Boom);
            Assert.That(Vec3d.Distance(boom.position, _battle.Targets[0].Middle), Is.LessThan(1));
        }

        [Test]
        public void The_ring_does_not_fill_for_what_is_already_as_good_as_gone()
        {
            Begin(At(TargetKind.Radar, 5000), At(TargetKind.Depot, 5000, 2500));
            AimAt(0, 100);
            RunUntil(() => _battle.Aim.Full, 3);
            _battle.PressMissile();
            Run(2);
            Assert.That(_battle.Rockets.Count(r => r.Live), Is.EqualTo(1));
            Assert.That(_battle.Aim.Ring, Is.Zero);
        }

        [Test]
        public void The_missile_moves_smoothly_and_ends_on_a_moving_boat()
        {
            Begin(At(TargetKind.Boat, 4000, 0, 500));
            AimAt(0);
            Assert.That(RunUntil(() => _battle.Aim.Full, 3), Is.True);
            _battle.PressMissile();
            Step();
            Vec3d last = _battle.Rockets.First(r => r.Live).position;
            double fastest = 0;
            while (_battle.Rockets.Any(r => r.Live))
            {
                Step();
                Rocket r = _battle.Rockets.FirstOrDefault(x => x.Live);
                if (r.Live)
                {
                    fastest = Math.Max(fastest, Vec3d.Distance(r.position, last) / Frame);
                    last = r.position;
                }
            }

            Assert.That(fastest, Is.InRange(400, 1600));
            Assert.That(Vec3d.Distance(last, _battle.Targets[0].Middle), Is.LessThan(40));
        }

        [Test]
        public void A_bomb_lands_on_its_mark([Values(80, 400, 1500)] double height, [Values(-15, 0, 15)] double climbDeg)
        {
            Begin(At(TargetKind.Radar, 90000));
            _player.position.z = -height;
            double climb = climbDeg * SimMath.Deg2Rad;
            _player.velocity = new Vec3d(Math.Cos(climb), 0, -Math.Sin(climb)) * 220;
            Step();
            Assert.That(_battle.Mark.Shown, Is.True);
            Vec3d mark = _battle.Mark.Place;
            _battle.PressBomb();
            Step();
            Assert.That(Heard(BattleEventKind.BombAway), Is.EqualTo(1));
            Assert.That(RunUntil(() => Heard(BattleEventKind.Boom) > 0, 40), Is.True);
            Assert.That(Vec3d.Distance(_events.First(e => e.kind == BattleEventKind.Boom).position, mark), Is.LessThan(12));
        }

        [Test]
        public void The_bomb_leaves_along_with_the_aircraft()
        {
            Begin(At(TargetKind.Radar, 90000));
            _player.velocity = new Vec3d(210, 0, 40);
            Step();
            _battle.PressBomb();
            Step();
            Vec3d a = _battle.Drops[0].Position;
            Step();
            Vec3d moved = (_battle.Drops[0].Position - a) / Frame;
            Assert.That(moved.x, Is.EqualTo(210).Within(6));
            Assert.That(moved.z, Is.EqualTo(40).Within(6));
        }

        [Test]
        public void The_mark_jumps_onto_a_target_that_comes_inside_the_fence_and_the_bomb_destroys_it()
        {
            Begin(At(TargetKind.Depot, 3000));
            BombConfig bomb = TestData.LoadWeapons().bomb;
            bool on = RunUntil(() => _battle.Mark.On == 0, 14);
            Assert.That(on, Is.True);
            Assert.That(3000 - _player.position.x, Is.EqualTo(bomb.ahead + bomb.zone).Within(5), "and not before");
            Assert.That(_battle.Mark.Place, Is.EqualTo(_battle.Targets[0].position));
            _battle.PressBomb();
            Assert.That(RunUntil(() => Heard(BattleEventKind.TargetDestroyed) > 0, 12), Is.True);
        }

        [Test]
        public void No_weapon_works_on_the_ground()
        {
            Begin(At(TargetKind.Radar, 1000));
            _player.flying = false;
            _player.cannon = true;
            _battle.PressMissile();
            _battle.PressBomb();
            _battle.PressFlares();
            Run(1);
            Assert.That(_events, Is.Empty);
            Assert.That(_battle.Aim.Target, Is.EqualTo(-1));
            _player.flying = true;
            Step();
            Assert.That(Heard(BattleEventKind.FlaresAway), Is.Zero, "a wish from the ground is not kept for later");
        }

        /// <summary>One missile from a launcher, against a player who circles nearby until it comes.</summary>
        private RocketFate Attack(ulong seed, Action<Rocket> everyFrame)
        {
            Begin(seed, At(TargetKind.Launcher, 3000));
            _player.peaceful = false;
            _player.velocity = North * 60;
            Assert.That(RunUntil(() => Heard(BattleEventKind.RocketAway) > 0, 12), Is.True, "it never came");
            var fate = RocketFate.OnItsWay;
            for (int i = 0; i < 60 * 14 && _battle.Rockets.Any(r => r.Live); i++)
            {
                Rocket rocket = _battle.Rockets.First(r => r.Live);
                everyFrame(rocket);
                Step();
                Rocket after = _battle.Rockets.FirstOrDefault(r => r.Live);
                fate = after.Live ? after.fate : fate;
            }

            return fate;
        }

        [Test]
        public void Whoever_flies_straight_on_is_hit()
        {
            RocketFate fate = Attack(3, r => { });
            Assert.That(fate, Is.EqualTo(RocketFate.OnItsWay));
            BattleEvent[] hits = _events.Where(e => e.kind == BattleEventKind.PlayerHit).ToArray();
            Assert.That(hits.Length, Is.EqualTo(2), "a part, and a little of the fuselage");
            Assert.That(hits.All(h => h.heavy && h.share > 0 && h.share < 1), Is.True, "the first hit never tears anything off");
            Assert.That(Heard(BattleEventKind.DodgeNow), Is.EqualTo(1));
        }

        [Test]
        public void A_turn_in_time_dodges_it_and_one_too_early_does_not()
        {
            double dodge = TestData.LoadWeapons().launchers.dodgeSeconds;
            RocketFate late = Attack(3, r => _player.velocity = Turned(r.Left < dodge - 0.8 && r.fate == RocketFate.OnItsWay ? 30 : 0));
            Assert.That(late, Is.EqualTo(RocketFate.Dodged));
            Assert.That(Heard(BattleEventKind.PlayerHit), Is.Zero);
            Assert.That(Heard(BattleEventKind.Dodged), Is.EqualTo(1));

            RocketFate early = Attack(3, r => _player.velocity = Turned(r.Left > dodge + 0.6 ? 30 : 0));
            Assert.That(early, Is.EqualTo(RocketFate.OnItsWay));
            Assert.That(Heard(BattleEventKind.PlayerHit), Is.GreaterThan(0));
        }

        [Test]
        public void The_harder_the_level_the_farther_one_has_to_turn([Values] Difficulty difficulty, [Values(0.85, 1.15)] double share)
        {
            WeaponsConfig config = TestData.LoadWeapons();
            double dodge = config.launchers.dodgeSeconds, needed = config.launchers.dodgeDeg * config.Level(difficulty).luck;
            RocketFate fate = Attack(3, r =>
            {
                _battle.Difficulty = difficulty;
                _player.velocity = Turned(r.Left < dodge && r.fate == RocketFate.OnItsWay ? share * needed / (dodge - 0.4) : 0);
            });
            Assert.That(fate, Is.EqualTo(share < 1 ? RocketFate.OnItsWay : RocketFate.Dodged));
        }

        private Vec3d Turned(double degPerSecond)
            => Quatd.FromAxisAngle(new Vec3d(0, 0, 1), degPerSecond * SimMath.Deg2Rad * Frame).Rotate(_player.velocity);

        [Test]
        public void Flares_work_about_as_often_as_the_file_says()
        {
            int fooled = 0;
            const int Tries = 200;
            for (ulong seed = 1; seed <= Tries; seed++)
            {
                bool dropped = false;
                fooled += Attack(seed, r =>
                {
                    if (!dropped && r.Left < 4)
                    {
                        dropped = true;
                        _battle.PressFlares();
                    }
                }) == RocketFate.Fooled ? 1 : 0;
            }

            Assert.That(fooled / (double)Tries, Is.EqualTo(TestData.LoadWeapons().flares.chance).Within(0.1));
        }

        [Test]
        public void Never_more_than_one_missile_is_on_its_way_to_the_player()
        {
            Begin(At(TargetKind.Launcher, 2500), At(TargetKind.Launcher, 2500, 400), At(TargetKind.Launcher, 2500, -400));
            _player.peaceful = false;
            _player.velocity = North * 20;
            for (int i = 0; i < 60 * 60; i++)
            {
                Step();
                Assert.That(_battle.Rockets.Count(r => r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay), Is.LessThanOrEqualTo(1));
            }

            Assert.That(Heard(BattleEventKind.RocketAway), Is.InRange(4, 14));
        }

        [Test]
        public void Without_its_radar_a_launcher_takes_twice_as_long()
        {
            double Wait(params TargetSite[] sites)
            {
                Begin(sites);
                _player.peaceful = false;
                _player.velocity = North * 20;
                double seconds = 0;
                while (Heard(BattleEventKind.RocketAway) == 0 && seconds < 30)
                {
                    Step();
                    seconds += Frame;
                }

                return seconds;
            }

            double with = Wait(At(TargetKind.Launcher, 3000), At(TargetKind.Radar, 3300));
            double without = Wait(At(TargetKind.Launcher, 3000));
            Assert.That(without - with, Is.EqualTo(TestData.LoadWeapons().launchers.warnSeconds).Within(0.3));
        }

        [Test]
        public void Guns_hit_someone_who_turns_less_often_than_someone_who_does_not()
        {
            int Hits(double turnDeg)
            {
                Begin(5, At(TargetKind.Gun, 0, 500));
                _player.peaceful = false;
                _player.velocity = North * 60;
                Vec3d home = _player.position;
                for (int i = 0; i < 60 * 300; i++)
                {
                    Step(Frame, turnDeg);
                    _player.position = home;
                }

                return Heard(BattleEventKind.PlayerHit);
            }

            int steady = Hits(0), turning = Hits(25);
            Assert.That(steady, Is.GreaterThan(10));
            Assert.That(turning, Is.LessThan(steady / 2));
        }

        [Test]
        public void Nobody_shoots_during_the_lesson_or_at_an_aircraft_that_is_too_low([Values] bool peaceful)
        {
            Begin(At(TargetKind.Launcher, 2000), At(TargetKind.Gun, 1000), At(TargetKind.Boat, 0, 900, 200));
            _player.peaceful = peaceful;
            _player.velocity = North * 1;
            _player.position.z = peaceful ? -400 : -12;
            Run(40);
            Assert.That(_events.Where(e => e.kind >= BattleEventKind.GunShot), Is.Empty);
            Assert.That(_battle.Danger.warning, Is.Zero);
        }

        [Test]
        public void Targets_are_things_one_can_fly_into()
        {
            Begin(At(TargetKind.Boat, 0, 0, 400), At(TargetKind.Depot, 900));
            Vec3d boat = _battle.Targets[0].position;
            var near = new ObstacleList();
            _battle.Targets.Gather(boat.x, boat.y, 10, near);
            Assert.That(near.Count, Is.EqualTo(1));
            Assert.That(near[0].kind, Is.EqualTo(ObstacleKind.Ship));
            double whole = near[0].top;
            _battle.Targets.Hit(0, 1e6);
            near.Clear();
            _battle.Targets.Gather(boat.x, boat.y, 10, near);
            Assert.That(near[0].top, Is.LessThan(whole), "a wreck lies lower");
        }

        [Test]
        public void A_boat_drives_its_circle_and_stops_when_it_is_destroyed()
        {
            Begin(At(TargetKind.Boat, 0, 0, 400));
            Vec3d a = _battle.Targets[0].position;
            _player.velocity = North * 1;
            Run(10);
            Vec3d b = _battle.Targets[0].position;
            Assert.That(Vec3d.Distance(a, b), Is.EqualTo(90).Within(2));
            Assert.That(Math.Sqrt(b.x * b.x + b.y * b.y), Is.EqualTo(400).Within(0.01));
            _battle.Targets.Hit(0, 1e6);
            Run(8);
            Vec3d c = _battle.Targets[0].position;
            Run(3);
            Assert.That(_battle.Targets[0].position, Is.EqualTo(c));
        }

        [Test]
        public void A_new_flight_begins_whole_and_loaded()
        {
            Begin(At(TargetKind.Radar, 1500));
            AimAt(0);
            _player.cannon = true;
            _battle.PressFlares();
            RunUntil(() => _battle.Targets.Standing == 0, 6);
            Assert.That(_battle.Score, Is.GreaterThan(0));
            _battle.Reset(2);
            Assert.That(_battle.Score, Is.Zero);
            Assert.That(_battle.Targets.Standing, Is.EqualTo(1));
            Assert.That(_battle.Cannon.Share + _battle.Flares.Share, Is.EqualTo(2));
            Assert.That(_battle.Streaks.Any(s => s.Live) || _battle.Sparks.Any(s => s.left > 0), Is.False);
        }

        [Test]
        public void The_same_flight_always_goes_the_same_way()
        {
            string Fly()
            {
                Begin(9, At(TargetKind.Launcher, 2500), At(TargetKind.Gun, 1500, 200));
                _player.peaceful = false;
                _player.velocity = North * 30;
                Run(40, 4);
                return string.Join(",", _events.Select(e => $"{e.kind}{e.part}{e.position}"));
            }

            Assert.That(Fly(), Is.EqualTo(Fly()));
        }

        [Test]
        public void A_frame_of_the_fight_allocates_nothing()
        {
            Begin(TargetSites.CalderCoast);
            _player.peaceful = _player.landing = false;
            _player.cannon = true;
            Vec3d home = _battle.Targets[1].position + new Vec3d(-2000, 0, -500);
            _player.position = home;
            // Until the first fighters have come as well.
            for (int i = 0; i < 1200; i++)
            {
                _battle.Update(_player, Frame);
            }

            Assert.That(_battle.Fighters.Flying, Is.GreaterThan(0));

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 3600; i++)
            {
                if (i % 200 == 0)
                {
                    _battle.PressMissile();
                    _battle.PressBomb();
                    _battle.PressFlares();
                }

                _battle.Update(_player, Frame);
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
