using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The fighters by their rules alone: a player made of numbers flies over the islands or over flat ground, and nothing is drawn.</summary>
    public sealed class FighterTests
    {
        private const double Frame = 1 / 30.0;
        private static readonly WorldGround Islands = new WorldGround(new CalderCoast());
        private static readonly FlatGround Flat = new FlatGround();

        /// <summary>Somebody who flies like the arcade scheme: turns, climbs and brakes as told, and never touches the ground.</summary>
        private sealed class Flyer
        {
            private const double Fast = 190;
            private const double Slow = 60;

            public readonly Battle Battle;
            public readonly List<BattleEvent> Events = new List<BattleEvent>();
            /// <summary>When each of them happened.</summary>
            public readonly List<double> Times = new List<double>();
            public PlayerState State;
            private readonly IGroundModel _ground;
            private double _heading;
            private double _climb;
            private double _turning;

            public double Speed { get; private set; } = Fast;
            public double Seconds { get; private set; }

            public Flyer(Battle battle, IGroundModel ground, Vec3d position, double heading)
            {
                Battle = battle;
                _ground = ground;
                _heading = heading;
                State.position = position;
                State.flying = true;
                Move(0, 0, 0);
            }

            public int Heard(BattleEventKind kind) => Events.Count(e => e.kind == kind);

            private void Move(double turnDeg, double climb, double dt)
            {
                _turning = SimMath.MoveTowards(_turning, turnDeg, 80 * dt);
                _heading += _turning * SimMath.Deg2Rad * dt;
                double ground = _ground.Elevation(State.position.x, State.position.y), low = Math.Max(ground,
                    _ground.Elevation(State.position.x + 900 * Math.Cos(_heading), State.position.y + 900 * Math.Sin(_heading)));
                climb = -State.position.z < low + 90 ? 0.5 : climb;
                _climb = SimMath.MoveTowards(_climb, climb, 0.5 * dt);
                Speed = SimMath.MoveTowards(Speed, State.braking ? Slow : Fast, (State.braking ? 35 : 9) * dt);
                State.velocity = new Vec3d(Math.Cos(_heading) * Math.Cos(_climb), Math.Sin(_heading) * Math.Cos(_climb), -Math.Sin(_climb)) * Speed;
                State.position += State.velocity * dt;
                State.position.z = Math.Min(State.position.z, -ground - 30);
                State.height = -State.position.z - ground;
                State.attitude = Quatd.FromEuler(Math.Atan(_turning * SimMath.Deg2Rad * Speed / 9.8), _climb, _heading);
            }

            public void Step(double turnDeg = 0, double climb = 0)
            {
                Move(turnDeg, climb, Frame);
                Battle.Update(State, Frame);
                Seconds += Frame;
                for (int i = 0; i < Battle.EventCount; i++)
                {
                    Events.Add(Battle.Event(i));
                    Times.Add(Seconds);
                }
            }

            /// <summary>Flies on until something happens. False when it does not.</summary>
            public bool StepUntil(BattleEventKind kind, double seconds)
            {
                int before = Heard(kind);
                for (double end = Seconds + seconds; Seconds < end;)
                {
                    Step();
                    if (Heard(kind) > before)
                    {
                        return true;
                    }
                }

                return false;
            }

            /// <summary>Turns towards a place as far as thumbs would.</summary>
            public void StepTowards(in Vec3d place, double tight = 30)
            {
                Vec3d to = place - State.position;
                double off = SimMath.WrapPi(Math.Atan2(to.y, to.x) - _heading) * SimMath.Rad2Deg;
                Step(SimMath.Clamp(1.1 * off, -tight, tight), SimMath.Clamp(Math.Atan2(-to.z, Math.Sqrt(to.x * to.x + to.y * to.y)), -0.45, 0.45));
            }

            /// <summary>Goes for the nearest foe and sends a missile whenever the ring is full.</summary>
            public void Hunt(BattleEventKind until, double seconds)
            {
                int before = Heard(until);
                for (double end = Seconds + seconds; Seconds < end && Heard(until) == before;)
                {
                    AimCircle aim = Battle.Aim;
                    if (aim.Full)
                    {
                        Battle.PressMissile();
                    }

                    StepTowards(aim.Nearest < 0 ? State.position + State.velocity : Battle.Foes.Middle(aim.Target >= 0 ? aim.Target : aim.Nearest));
                }
            }
        }

        private static Flyer OverFlatGround(Difficulty difficulty, ulong seed = 1, WeaponsConfig config = null)
        {
            var battle = new Battle(config ?? TestData.LoadWeapons(), new TargetSite[0], Flat) { Difficulty = difficulty };
            battle.Reset(seed);
            return new Flyer(battle, Flat, new Vec3d(0, 0, -500), 0);
        }

        // --- Many whole fights --------------------------------------------------------------------------------------------

        public enum Style
        {
            Straight,
            Wild,
            /// <summary>Goes after them with cannon and missiles, dodges most of what comes, and needs a moment for everything.</summary>
            Fighting,
            /// <summary>The same, but slower in everything, with a gentler hand, and half of what comes is noticed too late.</summary>
            Learning,
        }

        private sealed class Tally
        {
            public int waves, came, down, cleared, missiles, hits, rammed, pushed, mostInTheAir, mostAttackers, mostHunters, mostMissiles, bursts, shaken;
            public double share, lowest = 1e9, closest = 1e9, hunted;
            public bool finite = true;
            /// <summary>Seconds from the arrival of a wave until the first of it is down.</summary>
            public readonly List<double> untilFirst = new List<double>();
            /// <summary>What those that touched the player were about.</summary>
            public readonly List<string> touched = new List<string>();
            public readonly FighterMood[] moods = new FighterMood[FighterSet.Most];

            public override string ToString()
                => $"{waves} waves with {came}, {down} down, the first after {untilFirst.DefaultIfEmpty().Average():F0} s, {cleared} beaten, {missiles} missiles, "
                    + $"{bursts} bursts, {hits} hits that cost {share:F1}, {hunted:F0} s with one behind, {shaken} shaken off, rammed {rammed} {string.Join(" ", touched)}, "
                    + $"pushed up {pushed}, never lower than {lowest:F0} m"
                    + (closest < 1e8 ? $", never closer than {closest:F0} m" : "");
        }

        private const int Fights = 30;
        private const double Long = 120;
        private static readonly Dictionary<(Difficulty, Style, bool), Tally> Tallies = new Dictionary<(Difficulty, Style, bool), Tally>();

        private static Tally Fight(Difficulty difficulty, Style style, bool mountains = false)
        {
            if (Tallies.TryGetValue((difficulty, style, mountains), out Tally tally))
            {
                return tally;
            }

            tally = Tallies[(difficulty, style, mountains)] = new Tally();
            for (ulong seed = 1; seed <= Fights; seed++)
            {
                var random = new DeterministicRandom(seed * 77 + 5);
                Vec3d position = mountains ? new Vec3d(random.Range(6000, 18000), random.Range(4000, 20000), 0)
                    : new Vec3d(random.Range(-9000, 7000), random.Range(-20000, 6000), 0);
                position.z = -Islands.Elevation(position.x, position.y) - random.Range(200, 1600);
                var battle = new Battle(TestData.LoadWeapons(), new TargetSite[0], Islands) { Difficulty = difficulty };
                battle.Reset(seed);
                var me = new Flyer(battle, Islands, position, random.Range(-Math.PI, Math.PI));
                var hand = new Hand(random);
                while (me.Seconds < Long)
                {
                    hand.Fly(me, style);
                    for (int i = 0; i < battle.EventCount; i++)
                    {
                        BattleEvent e = battle.Event(i);
                        if (e.kind == BattleEventKind.PlayerHit && e.by == HitBy.Fighter && e.part == AirframePart.Fuselage)
                        {
                            tally.touched.Add($"{tally.moods[battle.Foes.Fighter(e.target)]}{(me.State.braking ? "+brake" : "")}");
                        }
                    }

                    Watch(tally, battle);
                    tally.hunted += battle.Danger.hunted ? Frame : 0;
                }

                Count(tally, me);
            }

            return tally;
        }

        /// <summary>What a player does with joystick and buttons.</summary>
        private sealed class Hand
        {
            private readonly DeterministicRandom _random;
            private double _turn, _climb, _change, _full, _inside, _hunted;
            private bool _warned, _awake, _flares, _brakes;

            public Hand(DeterministicRandom random) => _random = random;

            public void Fly(Flyer me, Style style)
            {
                AimCircle aim = me.Battle.Aim;
                bool learning = style == Style.Learning;
                double late = learning ? 1.6 : 0.8, wakes = learning ? 0.5 : 0.7, tight = learning ? 20 : 30;
                if (style != Style.Fighting && !learning || aim.Nearest < 0)
                {
                    _change -= Frame;
                    if (style == Style.Wild && _change < 0)
                    {
                        _change = _random.Range(1, 6);
                        _turn = _random.Range(-30, 30);
                        _climb = _random.Range(-0.3, 0.3);
                    }

                    me.State.cannon = false;
                    me.Step(_turn, _climb);
                    return;
                }

                Danger danger = me.Battle.Danger;
                _full = aim.Full ? _full + Frame : 0;
                _inside = aim.CannonReaches ? _inside + Frame : 0;
                me.State.cannon = _inside > late;
                if (_full > late)
                {
                    me.Battle.PressMissile();
                    _full = 0;
                }

                if (danger.incoming && !_warned)
                {
                    _awake = _random.NextDouble() < wakes;
                    _flares = _random.NextDouble() < 0.4;
                }

                _warned = danger.incoming;
                if (danger.incoming && _flares && danger.secondsLeft < 3.5)
                {
                    me.Battle.PressFlares();
                    _flares = false;
                }

                if (_hunted <= 0 && danger.hunted)
                {
                    _awake = _random.NextDouble() < wakes;
                    _brakes = _random.NextDouble() < 0.5;
                }

                _hunted = danger.hunted ? _hunted + Frame : 0;
                bool acts = _awake && _hunted > late;
                me.State.braking = acts && _brakes;
                if (danger.dodge && _awake && danger.secondsLeft < 2.9 - late || acts && !_brakes)
                {
                    me.Step(tight);
                }
                else
                {
                    me.StepTowards(me.Battle.Foes.Middle(aim.Target >= 0 ? aim.Target : aim.Nearest), tight);
                }
            }
        }

        private static void Watch(Tally tally, Battle battle)
        {
            int flying = 0, attackers = 0, hunters = 0;
            for (int i = 0; i < battle.Fighters.Count; i++)
            {
                Fighter f = battle.Fighters[i];
                tally.moods[i] = f.mood;
                if (!f.Flies)
                {
                    continue;
                }

                flying++;
                attackers += f.Attacks ? 1 : 0;
                hunters += f.mood == FighterMood.Hunting ? 1 : 0;
                double sum = f.position.x + f.position.y + f.position.z + f.heading + f.climb + f.bank + f.speed;
                tally.finite &= !double.IsNaN(sum) && !double.IsInfinity(sum);
                tally.lowest = Math.Min(tally.lowest, -f.position.z - Islands.Elevation(f.position.x, f.position.y));
                for (int k = i + 1; k < battle.Fighters.Count; k++)
                {
                    Fighter other = battle.Fighters[k];
                    tally.closest = other.Flies ? Math.Min(tally.closest, Vec3d.Distance(f.position, other.position)) : tally.closest;
                }
            }

            tally.mostInTheAir = Math.Max(tally.mostInTheAir, flying);
            tally.mostAttackers = Math.Max(tally.mostAttackers, attackers);
            tally.mostHunters = Math.Max(tally.mostHunters, hunters);
            tally.mostMissiles = Math.Max(tally.mostMissiles, battle.Rockets.Count(r => r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay));
        }

        private static void Count(Tally tally, Flyer me)
        {
            tally.pushed += me.Battle.Fighters.Pushed;
            tally.waves += me.Heard(BattleEventKind.FightersComing);
            tally.came += me.Events.Where(e => e.kind == BattleEventKind.FightersComing).Sum(e => e.score);
            tally.down += me.Battle.FightersDown;
            tally.cleared += me.Heard(BattleEventKind.SkyClear);
            tally.missiles += me.Heard(BattleEventKind.RocketAway);
            tally.shaken += me.Heard(BattleEventKind.ShakenOff);
            tally.bursts += me.Heard(BattleEventKind.GunShot) / 12;
            BattleEvent[] hits = me.Events.Where(e => e.kind == BattleEventKind.PlayerHit).ToArray();
            tally.hits += hits.Length;
            tally.share += hits.Sum(e => e.share);
            tally.rammed += hits.Count(e => e.by == HitBy.Fighter && e.part == AirframePart.Fuselage);
            double came = -1;
            for (int i = 0; i < me.Events.Count; i++)
            {
                if (me.Events[i].kind == BattleEventKind.FightersComing)
                {
                    came = me.Times[i];
                }
                else if (me.Events[i].kind == BattleEventKind.FighterDestroyed && came >= 0)
                {
                    tally.untilFirst.Add(me.Times[i] - came);
                    came = -1;
                }
            }
        }

        // The first one that is after the player, or -1.
        private static int Attacker(Battle battle)
        {
            for (int i = 0; i < battle.Fighters.Count; i++)
            {
                if (battle.Fighters[i].Attacks)
                {
                    return i;
                }
            }

            return -1;
        }

        [Test]
        public void Whole_fights_over_the_islands_stay_in_order([Values] Difficulty difficulty, [Values] Style style)
        {
            Tally t = Fight(difficulty, style);
            TestContext.WriteLine(t);
            Assert.That(t.finite, Is.True);
            Assert.That(t.lowest, Is.GreaterThan(40), "metres above the ground");
            Assert.That(t.pushed, Is.LessThanOrEqualTo(2), "they find their own way over the hills");
            Assert.That(t.closest, Is.GreaterThan(18), "metres between two of them");
            Assert.That(t.rammed, Is.LessThanOrEqualTo(1));
            Assert.That(t.mostInTheAir, Is.InRange(1, TestData.LoadWeapons().Level(difficulty).most));
            Assert.That(t.mostAttackers, Is.InRange(1, TestData.LoadWeapons().Level(difficulty).atOnce), "they take turns");
            Assert.That(t.mostHunters, Is.EqualTo(difficulty == Difficulty.Easy ? 0 : 1), "and there is room for one behind the player");
            Assert.That(t.mostMissiles, Is.LessThanOrEqualTo(1));
        }

        // Around the fjord the mountains are up to 1,800 metres high, and the slopes are steep.
        [Test]
        public void Whole_fights_in_the_mountains_stay_in_order([Values] Style style)
        {
            Tally t = Fight(Difficulty.Normal, style, mountains: true);
            TestContext.WriteLine(t);
            Assert.That(t.finite, Is.True);
            Assert.That(t.lowest, Is.GreaterThan(40), "metres above the ground");
            Assert.That(t.pushed, Is.LessThanOrEqualTo(2), "they find their own way over the peaks");
            Assert.That(t.rammed, Is.LessThanOrEqualTo(1));
        }

        /// <summary>Somebody flies straight on and does nothing about whole waves. How often do they attack, and what does it cost?</summary>
        private static (double attacks, double share) Suffer(Difficulty difficulty)
        {
            const int flights = 20;
            int attacks = 0;
            double share = 0;
            for (ulong seed = 1; seed <= flights; seed++)
            {
                WeaponsConfig config = TestData.LoadWeapons();
                config.waves.sizes = new[] { FighterSet.MostInWave };
                Flyer me = OverFlatGround(difficulty, seed, config);
                for (int last = -1; me.Seconds < 110;)
                {
                    me.Step();
                    int now = Attacker(me.Battle);
                    attacks += now >= 0 && now != last ? 1 : 0;
                    last = now;
                }

                share += me.Events.Where(e => e.kind == BattleEventKind.PlayerHit).Sum(e => e.share);
            }

            return (attacks / (double)flights, share / flights);
        }

        [Test]
        public void A_harder_level_attacks_more_often_and_costs_more()
        {
            (double attacks, double share) easy = Suffer(Difficulty.Easy), normal = Suffer(Difficulty.Normal), hard = Suffer(Difficulty.Hard);
            TestContext.WriteLine($"{easy.attacks:F1}, {normal.attacks:F1} and {hard.attacks:F1} attacks that cost {easy.share:F2}, {normal.share:F2} and {hard.share:F2}");
            Assert.That(normal.attacks, Is.GreaterThan(easy.attacks));
            Assert.That(hard.attacks, Is.GreaterThan(normal.attacks));
            Assert.That(normal.share, Is.GreaterThan(1.5 * easy.share));
            Assert.That(hard.share, Is.GreaterThan(1.5 * normal.share));
            double middle = Fight(Difficulty.Normal, Style.Wild).share;
            Assert.That(middle, Is.GreaterThan(1.5 * Fight(Difficulty.Easy, Style.Wild).share), "and the same for whoever turns all the time");
            Assert.That(Fight(Difficulty.Hard, Style.Wild).share, Is.GreaterThan(1.5 * middle));
        }

        // They come from behind. Without this rule the first attack came from there as well, and whoever flew straight on never saw who it was.
        [Test]
        public void On_the_easy_level_nobody_attacks_before_it_was_ahead_where_one_can_see_it()
        {
            WeaponsConfig config = TestData.LoadWeapons();
            double turn = config.fighters.showSeconds * config.Level(Difficulty.Easy).rest;
            int early = 0;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                Flyer me = OverFlatGround(Difficulty.Easy, seed);
                Assert.That(me.StepUntil(BattleEventKind.FightersComing, 60), Is.True);
                var seen = new double[FighterSet.Most];
                double since = me.Seconds, first = -1;
                for (int last = -1; me.Seconds < 100;)
                {
                    for (int i = 0; i < seen.Length; i++)
                    {
                        Vec3d off = me.Battle.Fighters[i].position - me.State.position;
                        bool ahead = me.Battle.Fighters[i].Flies && Vec3d.Dot(off, me.State.velocity) > 0.7 * off.Magnitude * me.State.velocity.Magnitude;
                        seen[i] += ahead ? Frame : 0;
                        first = first < 0 && ahead ? me.Seconds - since : first;
                    }

                    me.Step();
                    int now = Attacker(me.Battle);
                    if (now >= 0 && now != last)
                    {
                        early += seen[now] < turn - 2 * Frame ? 1 : 0;
                        seen[now] = 0;
                    }

                    last = now;
                }

                Assert.That(first, Is.InRange(0, 13), "seconds until one sees the first one");
            }

            Assert.That(early, Is.Zero);
        }

        [Test]
        public void Whoever_never_looks_at_them_is_attacked_all_the_same()
        {
            WeaponsConfig config = TestData.LoadWeapons();
            config.fighters.showSeconds = 1e9;
            Flyer me = OverFlatGround(Difficulty.Easy, 1, config);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            double since = me.Seconds;
            while (Attacker(me.Battle) < 0 && me.Seconds < 100)
            {
                me.Step();
            }

            Assert.That(me.Seconds - since, Is.InRange(15, 25));
        }

        // --- One behind the player ----------------------------------------------------------------------------------------

        // Flies straight on until a fighter is behind. False when none comes.
        private static bool GetHunted(Flyer me, double seconds = 90)
        {
            for (double end = me.Seconds + seconds; me.Seconds < end && !me.Battle.Danger.hunted;)
            {
                me.Step();
            }

            return me.Battle.Danger.hunted;
        }

        // The one that is after the player from behind, as the display needs it.
        private static Fighter Hunter(Flyer me) => me.Battle.Fighters[me.Battle.Fighters.Hunter];

        [Test]
        public void Clever_ones_get_behind_the_player_and_say_so_before_they_shoot([Values] Difficulty difficulty)
        {
            WeaponsConfig config = TestData.LoadWeapons();
            int hunted = 0, bursts = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                Flyer me = OverFlatGround(difficulty, seed);
                if (!GetHunted(me, 45))
                {
                    continue;
                }

                hunted++;
                int foe = me.Battle.Foes.OfFighter(me.Battle.Fighters.Hunter), shots = me.Heard(BattleEventKind.GunShot);
                double since = me.Seconds, first = -1;
                while (me.Battle.Danger.hunted && me.Seconds < since + 30)
                {
                    Vec3d to = me.State.position - me.Battle.Danger.hunter;
                    Assert.That(Vec3d.Dot(to, me.State.velocity), Is.GreaterThan(0), "behind");
                    Assert.That(me.Battle.Danger.hunter, Is.EqualTo(Hunter(me).position));
                    me.Step();
                    first = first < 0 && me.Events.Any(e => e.kind == BattleEventKind.GunShot && e.target == foe) && me.Heard(BattleEventKind.GunShot) > shots
                        ? me.Seconds - since : first;
                }

                bursts += (me.Heard(BattleEventKind.GunShot) - shots) / 12;
                Assert.That(first < 0 || first >= config.fighters.huntWarnSeconds - 2 * Frame, Is.True, $"the first shot after {first:F1} s");
                Assert.That(me.Seconds - since, Is.LessThan(config.fighters.huntSeconds + 3), "it does not stay for ever");
            }

            TestContext.WriteLine($"{hunted} of 12 were hunted, with {bursts} bursts");
            Assert.That(hunted, difficulty == Difficulty.Easy ? Is.Zero : Is.GreaterThan(8));
            Assert.That(bursts, difficulty == Difficulty.Easy ? Is.Zero : Is.GreaterThan(2 * hunted), "one burst after the other");
        }

        [Test]
        public void A_hard_turn_or_the_brake_shakes_it_off_and_then_it_is_right_ahead([Values] bool brake, [Values(Difficulty.Normal, Difficulty.Hard)] Difficulty difficulty)
        {
            int inFront = 0, done = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                Flyer me = OverFlatGround(difficulty, seed);
                if (!GetHunted(me))
                {
                    continue;
                }

                int index = me.Battle.Fighters.Hunter;
                double since = me.Seconds, filled = 0;
                while (me.Heard(BattleEventKind.ShakenOff) == 0 && me.Battle.Danger.hunted && me.Seconds < since + 12)
                {
                    Assert.That(me.Battle.Danger.shaken, Is.GreaterThanOrEqualTo(filled - 0.02), "the bar fills");
                    filled = me.Battle.Danger.shaken;
                    me.State.braking = brake;
                    me.Step(brake ? 0 : 22);
                }

                me.State.braking = false;
                if (me.Heard(BattleEventKind.ShakenOff) == 0)
                {
                    continue;
                }

                done++;
                Assert.That(me.Seconds - since, brake ? Is.LessThan(1.8) : Is.InRange(2, 7.5));
                Assert.That(me.Battle.Danger.hunted, Is.False);
                Assert.That(me.Battle.Fighters[index].mood, Is.EqualTo(FighterMood.Overtaking));
                double ahead = 0;
                for (int i = 0; i < 30 * 12; i++)
                {
                    me.Step();
                    Vec3d off = me.Battle.Fighters[index].position - me.State.position;
                    ahead += off.Magnitude < 700 && me.Battle.Aim.Inside && me.Battle.Foes.Fighter(me.Battle.Aim.Target) == index ? Frame : 0;
                    Assert.That(me.Battle.Fighters[index].Attacks, Is.False, "for a while it has enough");
                }

                inFront += ahead > 1.5 ? 1 : 0;
            }

            TestContext.WriteLine($"{done} shaken off, {inFront} of them were in the circle soon without steering at all");
            Assert.That(done, Is.GreaterThan(7));
            Assert.That(inFront, Is.GreaterThan(0.8 * done));
        }

        [Test]
        public void Whoever_does_nothing_about_it_gets_a_missile_as_well()
        {
            int missiles = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                WeaponsConfig config = TestData.LoadWeapons();
                config.fighters.missileChance = 1;
                Flyer me = OverFlatGround(Difficulty.Normal, seed, config);
                if (!GetHunted(me))
                {
                    continue;
                }

                double since = me.Seconds;
                int before = me.Heard(BattleEventKind.RocketAway);
                while (me.Battle.Danger.hunted)
                {
                    me.Step();
                }

                if (me.Heard(BattleEventKind.RocketAway) > before)
                {
                    missiles++;
                    Assert.That(me.Seconds - since, Is.GreaterThan(config.fighters.huntMissileSeconds + config.fighters.warnSeconds - 0.2));
                }
            }

            Assert.That(missiles, Is.GreaterThan(8));
        }

        // Somebody follows one of them everywhere, until it has had enough of that.
        [Test]
        public void Whoever_is_chased_turns_away_and_a_clever_one_turns_the_tables([Values(0, 1)] int wits)
        {
            int broke = 0, tables = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                WeaponsConfig config = TestData.LoadWeapons();
                config.Level(Difficulty.Normal).wits = wits;
                Flyer me = OverFlatGround(Difficulty.Normal, seed, config);
                me.StepUntil(BattleEventKind.FightersComing, 60);
                bool breaking = false;
                for (double end = me.Seconds + 40; me.Seconds < end;)
                {
                    me.StepTowards(me.Battle.Fighters[0].position);
                    breaking |= me.Battle.Fighters[0].mood == FighterMood.Breaking;
                    if (breaking && me.Battle.Fighters[0].mood != FighterMood.Breaking)
                    {
                        broke++;
                        me.Step();
                        me.Step();
                        tables += me.Battle.Fighters[0].mood == FighterMood.Hunting ? 1 : 0;
                        break;
                    }
                }
            }

            TestContext.WriteLine($"{broke} turned away, {tables} went for the place behind the player at once");
            Assert.That(broke, Is.GreaterThan(9));
            Assert.That(tables, wits > 0 ? Is.GreaterThan(0.9 * broke) : Is.Zero);
        }

        // Two against one: whoever is after one of them hears from the other sooner than somebody who is not.
        [Test]
        public void They_come_to_the_help_of_each_other()
        {
            double Attacked(bool chases)
            {
                double sum = 0;
                for (ulong seed = 1; seed <= 30; seed++)
                {
                    WeaponsConfig config = TestData.LoadWeapons();
                    config.waves.sizes = new[] { 2 };
                    // Only the help counts here.
                    config.fighters.nerveSeconds = 1000;
                    config.Level(Difficulty.Normal).pause = 60;
                    config.Level(Difficulty.Normal).wits = 1;
                    Flyer me = OverFlatGround(Difficulty.Normal, seed, config);
                    me.StepUntil(BattleEventKind.FightersComing, 60);
                    while (me.Seconds < 40)
                    {
                        me.Step();
                    }

                    double since = me.Seconds;
                    int target = me.Battle.Aim.Target >= 0 ? me.Battle.Foes.Fighter(me.Battle.Aim.Target) : 0;
                    while (me.Seconds < since + 70 && Attacker(me.Battle) < 0)
                    {
                        if (chases)
                        {
                            me.StepTowards(me.Battle.Fighters[target].position);
                        }
                        else
                        {
                            me.Step(25);
                        }
                    }

                    sum += me.Seconds - since;
                }

                return sum / 30;
            }

            double chasing = Attacked(true), alone = Attacked(false);
            TestContext.WriteLine($"the next attack after {chasing:F0} s, or {alone:F0} s for somebody who chases nobody");
            Assert.That(chasing, Is.LessThan(0.6 * alone));
        }

        [Test]
        public void Nobody_shoots_at_somebody_who_is_falling()
        {
            Flyer me = OverFlatGround(Difficulty.Hard, 3);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            me.State.falling = true;
            Assert.That(me.StepUntil(BattleEventKind.GunShot, 60), Is.False);
            Assert.That(me.Heard(BattleEventKind.RocketAway), Is.Zero);
            me.State.falling = false;
            Assert.That(me.StepUntil(BattleEventKind.GunShot, 60), Is.True);
        }

        [Test]
        public void Whoever_goes_after_them_brings_them_down([Values] Difficulty difficulty)
        {
            Tally t = Fight(difficulty, Style.Fighting);
            Assert.That(t.down, Is.GreaterThan(0.75 * t.came));
            Assert.That(t.cleared, Is.GreaterThan(0.6 * t.waves));
        }

        // --- Waves --------------------------------------------------------------------------------------------------------

        [Test]
        public void Waves_have_the_sizes_and_the_pauses_of_the_file([Values] Difficulty difficulty)
        {
            WeaponsConfig config = TestData.LoadWeapons();
            LevelConfig level = config.Level(difficulty);
            Flyer me = OverFlatGround(difficulty);
            var sizes = new List<int>();
            var pauses = new List<double>();
            for (double last = 0; sizes.Count < 6; last = me.Seconds)
            {
                Assert.That(me.StepUntil(BattleEventKind.FightersComing, 120), Is.True);
                sizes.Add(me.Events.Last(e => e.kind == BattleEventKind.FightersComing).score);
                pauses.Add(me.Seconds - last);
                Assert.That(me.Battle.Fighters.Flying, Is.EqualTo(sizes.Last()));
                for (int i = 0; i < me.Battle.Fighters.Count; i++)
                {
                    me.Battle.Fighters.Hit(i, 1e9);
                }
            }

            Assert.That(sizes, Is.EqualTo(new[] { 1, 2, 2, 3, 3, 3 }.Select(n => Math.Max(level.least, Math.Min(n, level.most)))));
            Assert.That(pauses[0], Is.EqualTo(config.waves.firstSeconds).Within(0.1));
            Assert.That(pauses.Skip(1), Is.All.EqualTo(config.waves.pauseSeconds * level.rest).Within(0.2));
        }

        [Test]
        public void Nobody_comes_during_a_landing_or_a_lesson_or_on_the_ground([Values("landing", "lesson", "ground")] string when)
        {
            Flyer me = OverFlatGround(Difficulty.Hard);
            me.State.landing = when == "landing";
            me.State.peaceful = when == "lesson";
            me.State.flying = when != "ground";
            Assert.That(me.StepUntil(BattleEventKind.FightersComing, 60), Is.False);
            me.State.landing = me.State.peaceful = false;
            me.State.flying = true;
            double since = me.Seconds;
            Assert.That(me.StepUntil(BattleEventKind.FightersComing, 60), Is.True);
            Assert.That(me.Seconds - since, Is.EqualTo(TestData.LoadWeapons().waves.firstSeconds).Within(0.1), "and not right after it either");
        }

        [Test]
        public void They_leave_in_peace_whoever_lowers_the_wheels()
        {
            Flyer me = OverFlatGround(Difficulty.Hard);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            me.StepUntil(BattleEventKind.FlyBy, 6);
            me.State.landing = true;
            me.Step();
            int shots = me.Heard(BattleEventKind.GunShot) + me.Heard(BattleEventKind.RocketAway);
            for (int i = 0; i < me.Battle.Fighters.Count; i++)
            {
                Assert.That(me.Battle.Fighters[i].Flies, Is.EqualTo(me.Battle.Fighters[i].mood == FighterMood.Leaving));
            }

            Assert.That(me.StepUntil(BattleEventKind.FightersComing, 40), Is.False);
            Assert.That(me.Battle.Fighters.Flying, Is.Zero, "out of sight");
            Assert.That(me.Heard(BattleEventKind.GunShot) + me.Heard(BattleEventKind.RocketAway), Is.EqualTo(shots));
            Assert.That(me.Heard(BattleEventKind.SkyClear), Is.Zero, "nobody was shot down");
        }

        [Test]
        public void A_wave_does_not_stay_for_ever()
        {
            Flyer me = OverFlatGround(Difficulty.Easy);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            double stay = TestData.LoadWeapons().waves.staySeconds;
            for (double end = me.Seconds + stay + 30; me.Seconds < end;)
            {
                me.Step();
            }

            Assert.That(me.Heard(BattleEventKind.FightersComing), Is.EqualTo(1));
            Assert.That(me.Battle.Fighters.Flying, Is.Zero);
        }

        // --- Hits on them -------------------------------------------------------------------------------------------------

        [Test]
        public void A_harder_level_needs_more_missiles([Values] Difficulty difficulty)
        {
            WeaponsConfig config = TestData.LoadWeapons();
            LevelConfig level = config.Level(difficulty);
            level.flares = 0;
            Flyer me = OverFlatGround(difficulty, 1, config);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            me.Hunt(BattleEventKind.FighterDestroyed, 90);
            Assert.That(me.Heard(BattleEventKind.FighterDestroyed), Is.EqualTo(1));
            Assert.That(me.Heard(BattleEventKind.MissileAway), Is.EqualTo((int)Math.Ceiling(config.fighters.health * level.tough / config.missile.damage)));
            Assert.That(me.Battle.Score, Is.EqualTo(config.fighters.score));
            Assert.That(me.Battle.FightersDown, Is.EqualTo(1));
        }

        [Test]
        public void While_fighters_are_about_the_ground_counts_only_inside_the_circle([Values] bool inside)
        {
            // A depot straight ahead, or 18 degrees to the right of that and so outside of the circle.
            var battle = new Battle(TestData.LoadWeapons(), new[] { new TargetSite(TargetKind.Depot, inside ? 0 : 2400, 7400, 0) }, Flat);
            battle.Reset(1);
            var me = new Flyer(battle, Flat, new Vec3d(0, 0, -300), 0) { State = { peaceful = true } };
            me.Step();
            Assert.That(battle.Aim.Target, Is.EqualTo(0), "nobody else is there");
            Assert.That(battle.Aim.Inside, Is.EqualTo(inside));

            int fighter = battle.Foes.OfFighter(0);
            battle.SendTame(700);
            me.Step();
            Assert.That(battle.Aim.Target, Is.EqualTo(inside ? 0 : -1));
            Assert.That(battle.Aim.Nearest, Is.EqualTo(fighter), "the arrow points to the fighter, which is still behind");
            for (int i = 0; i < 30 * 20 && !(battle.Aim.Target == fighter && battle.Aim.Full); i++)
            {
                me.Step();
            }

            battle.PressMissile();
            me.Step();
            Assert.That(me.Heard(BattleEventKind.MissileAway), Is.EqualTo(1));
            me.Step();
            Assert.That(battle.Aim.Target, Is.EqualTo(inside ? 0 : fighter), "the fighter needs nothing more, but the eye stays on it when there is nothing else to do");
            Assert.That(me.StepUntil(BattleEventKind.FighterDestroyed, 5), Is.True);
            me.Step();
            Assert.That(battle.Aim.Target, Is.EqualTo(0));
        }

        [Test]
        public void Their_flares_work_as_often_as_the_level_says([Values] Difficulty difficulty)
        {
            int sent = 0, fooled = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                Flyer me = OverFlatGround(difficulty, seed);
                me.StepUntil(BattleEventKind.FightersComing, 60);
                me.Hunt(BattleEventKind.FighterDestroyed, 40);
                sent += me.Heard(BattleEventKind.MissileAway);
                fooled += me.Heard(BattleEventKind.FighterFooled);
            }

            TestContext.WriteLine($"{fooled} of {sent}");
            Assert.That(fooled / (double)sent, Is.EqualTo(TestData.LoadWeapons().Level(difficulty).flares).Within(0.06));
        }

        [Test]
        public void The_cannon_hits_better_in_the_middle_of_the_circle_than_at_its_rim()
        {
            double Damage(double offDeg)
            {
                Flyer me = OverFlatGround(Difficulty.Normal);
                me.State.peaceful = true;
                me.Step();
                me.Battle.SendTame(500);
                double before = 0;
                for (int i = 0; i < 30 * 21; i++)
                {
                    // Somebody who keeps it at the same place in the circle.
                    Vec3d to = me.Battle.Fighters[0].position - me.State.position;
                    double aside = to.Magnitude * Math.Tan(offDeg * SimMath.Deg2Rad);
                    me.StepTowards(me.Battle.Fighters[0].position + new Vec3d(to.y, -to.x, 0).Normalized * aside);
                    me.State.cannon = i > 30 * 20 && me.Battle.Aim.CannonReaches;
                    before = i == 30 * 20 ? me.Battle.Fighters[0].health : before;
                }

                return before - me.Battle.Fighters[0].health;
            }

            double middle = Damage(0), rim = Damage(8);
            TestContext.WriteLine($"{middle} in the middle, {rim} at the rim");
            Assert.That(middle, Is.GreaterThan(60));
            Assert.That(rim, Is.GreaterThan(0).And.LessThan(0.75 * middle));
        }

        [Test]
        public void Whoever_is_shot_down_falls_burning_to_the_ground_and_is_forgotten()
        {
            Flyer me = OverFlatGround(Difficulty.Easy);
            me.StepUntil(BattleEventKind.FightersComing, 60);
            me.Hunt(BattleEventKind.FighterDestroyed, 60);
            BattleEvent end = me.Events.Last();
            int foe = end.target, index = me.Battle.Foes.Fighter(foe);
            Assert.That(end.kind, Is.EqualTo(BattleEventKind.FighterDestroyed));
            Assert.That(me.Battle.Fighters[index].mood, Is.EqualTo(FighterMood.Falling));
            Assert.That(me.Battle.Foes.Stands(foe), Is.False, "nobody aims at it any more");
            double before = me.Seconds;
            Assert.That(me.StepUntil(BattleEventKind.SkyClear, 5), Is.True);
            Assert.That(me.StepUntil(BattleEventKind.FighterCrashed, 20), Is.True);
            Assert.That(me.Seconds - before, Is.InRange(3, 16));
            Assert.That(me.Events.Last().position.z, Is.EqualTo(0).Within(1), "on the ground");
            Assert.That(me.Battle.Fighters[index].There, Is.False);
            Assert.That(me.Battle.Rockets.Any(r => r.Live && r.target == foe) || me.Battle.Streaks.Any(s => s.Live && s.target == foe), Is.False);
        }

        // --- What they do to the player -----------------------------------------------------------------------------------

        [Test]
        public void They_hit_with_their_guns_and_with_missiles()
        {
            Flyer me = OverFlatGround(Difficulty.Hard);
            while (me.Seconds < 400)
            {
                me.Step();
            }

            BattleEvent[] hits = me.Events.Where(e => e.kind == BattleEventKind.PlayerHit).ToArray();
            Assert.That(hits.Any(e => e.by == HitBy.FighterGun), Is.True);
            Assert.That(hits.Any(e => e.by == HitBy.Missile), Is.True);
            Assert.That(hits.Any(e => e.by == HitBy.Gun), Is.False);
            Assert.That(me.Events.Where(e => e.kind == BattleEventKind.RocketAway || e.kind == BattleEventKind.GunShot).All(e => me.Battle.Foes.InTheAir(e.target)),
                Is.True);
            Assert.That(me.Heard(BattleEventKind.FlyBy), Is.GreaterThan(1), "one sees them close by");
        }

        [Test]
        public void One_sees_who_aims_before_the_missile_comes()
        {
            Flyer me = OverFlatGround(Difficulty.Normal);
            double warned = 0;
            while (me.Heard(BattleEventKind.RocketAway) == 0 && me.Seconds < 200)
            {
                me.Step();
                Danger danger = me.Battle.Danger;
                if (danger.warning > 0)
                {
                    int index = Attacker(me.Battle);
                    warned += Frame;
                    Assert.That(danger.incoming, Is.False);
                    Assert.That(me.Battle.Warning(me.Battle.Foes.OfFighter(index)), Is.EqualTo(danger.warning));
                    Assert.That(danger.position, Is.EqualTo(me.Battle.Fighters[index].position));
                }
            }

            Assert.That(me.Heard(BattleEventKind.RocketAway), Is.EqualTo(1));
            Assert.That(warned, Is.GreaterThan(TestData.LoadWeapons().fighters.warnSeconds - 0.1));
            me.Step();
            Assert.That(me.Battle.Danger.incoming, Is.True);
        }

        [Test]
        public void Ramming_one_brings_it_down_and_costs_the_player_dearly()
        {
            Flyer me = OverFlatGround(Difficulty.Normal);
            me.State.peaceful = true;
            me.Step();
            me.Battle.SendTame(500);
            for (int i = 0; i < 300; i++)
            {
                me.Step();
            }

            Assert.That(me.Heard(BattleEventKind.PlayerHit), Is.Zero);
            me.State.position = me.Battle.Fighters[0].position + new Vec3d(0, 6, 0);
            me.Step();
            Assert.That(me.Heard(BattleEventKind.FighterDestroyed), Is.EqualTo(1));
            BattleEvent[] hits = me.Events.Where(e => e.kind == BattleEventKind.PlayerHit).ToArray();
            Assert.That(hits.Length, Is.EqualTo(2), "a part, and a little of the fuselage");
            Assert.That(hits.All(e => e.by == HitBy.Fighter && e.heavy), Is.True);
            Assert.That(hits.Max(e => e.share), Is.EqualTo(TestData.LoadWeapons().fighters.crashShare));
        }

        // --- The lesson ---------------------------------------------------------------------------------------------------

        [Test]
        public void The_fighter_of_the_lesson_stays_ahead_and_does_no_harm([Values(500, 1100)] double ahead)
        {
            Flyer me = OverFlatGround(Difficulty.Hard);
            me.State.peaceful = true;
            me.Step();
            me.Battle.SendTame(ahead);
            int inside = 0, frames = 0;
            while (me.Seconds < 60)
            {
                me.Step();
                if (me.Seconds > 15)
                {
                    frames++;
                    inside += me.Battle.Aim.Inside ? 1 : 0;
                    Vec3d to = me.Battle.Fighters[0].position - me.State.position;
                    Assert.That(to.x, Is.EqualTo(ahead).Within(0.4 * ahead), "ahead");
                    Assert.That(Math.Abs(to.y) + Math.Abs(to.z), Is.LessThan(0.35 * ahead), "beside or above");
                }
            }

            TestContext.WriteLine($"in the circle {100.0 * inside / frames:F0} % of the time without steering at all");
            Assert.That(me.Battle.Fighters[0].mood, Is.EqualTo(FighterMood.Roaming), "it does not turn away");
            Assert.That(me.Events.Any(e => e.kind == BattleEventKind.GunShot || e.kind == BattleEventKind.RocketAway), Is.False);
            me.Hunt(BattleEventKind.FighterDestroyed, 20);
            Assert.That(me.Heard(BattleEventKind.MissileAway), Is.EqualTo(1), "one missile is enough, and it has no flares");
            Assert.That(me.Battle.FightersDown, Is.EqualTo(1));
        }

        [Test]
        public void The_missile_of_the_lesson_takes_its_time_goes_for_every_flare_and_never_hits([Values] bool flares)
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                Flyer me = OverFlatGround(Difficulty.Hard, seed);
                me.State.peaceful = true;
                me.Step();
                me.Battle.SendGentle(3000);
                double since = me.Seconds;
                bool dropped = false;
                do
                {
                    me.Step();
                    if (flares && !dropped && me.Seconds - since > 4)
                    {
                        dropped = true;
                        me.Battle.PressFlares();
                    }
                }
                while (me.Battle.Danger.incoming && me.Seconds < 60);

                Assert.That(me.Seconds - since, flares ? Is.EqualTo(4).Within(0.2) : Is.GreaterThan(9));
                me.StepUntil(BattleEventKind.Boom, 5);
                Assert.That(me.Heard(BattleEventKind.PlayerHit), Is.Zero);
                Assert.That(me.Battle.MissilesFooled, Is.EqualTo(flares ? 1 : 0));
            }
        }
    }
}
