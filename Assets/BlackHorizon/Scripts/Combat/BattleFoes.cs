using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The side of the opponents. Guns and fighters shoot in bursts with a dice at the end. Launchers and fighters aim for a while, which
    /// the player sees, and then send a missile with a clock. Fighters come in waves and take turns: whoever attacks was ahead for a
    /// moment before that, where one can aim at it. Clever ones do more. They get behind the player and stay there until a hard turn or
    /// the brake shakes them off, they turn the tables on whoever chases them, and they come to the help of each other.
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>A radar helps the launchers within this distance.</summary>
        private const double Island = 3000;
        /// <summary>Whether a missile was dodged is settled this long before it arrives, so that one sees it fly past.</summary>
        private const double Settled = 0.35;
        private const double PastSeconds = 1.1;
        /// <summary>At least so fast, metres per second.</summary>
        private const double PastPace = 250;
        /// <summary>Who turns faster than this, degrees per second, is hard to hit for a gun.</summary>
        private const double Turning = 10;
        private const double GunShotEvery = 0.1;
        /// <summary>A missile that hits a part shakes the fuselage as well, by this share of it.</summary>
        private const double Shaken = 0.4;
        /// <summary>A fighter that is this close can be heard, and at this distance the two aircraft touch, metres.</summary>
        private const double Close = 240;
        private const double Touch = 13;
        /// <summary>After a wave has come its fighters look around for so long before the first one attacks.</summary>
        private const double LookAround = 3.5;
        /// <summary>Whoever always turns away from them does not have peace for that. After so long they attack from anywhere.</summary>
        private const double Patience = 14;
        /// <summary>After so long in the circle of the player one of them gets help. The clever ones are so many times quicker then.</summary>
        private const double HelpAfter = 0.6;
        private const double Hurry = 5;
        /// <summary>Small corrections do not shake anybody off, degrees per second.</summary>
        private const double Steady = 5;
        /// <summary>The good news waits until the last one has been seen to burn.</summary>
        private const double NewsAfter = 1.8;
        /// <summary>Two of a wave appear this far apart, metres.</summary>
        private const double Apart = 260;
        /// <summary>For the lesson: how long the missile takes, so that nobody has to hurry, and where a fighter appears, metres.</summary>
        private const double GentleSeconds = 11;
        private const double TameBehind = 600;
        private const double TameBeside = 130;

        /// <summary>
        /// How much more often a hit finds what faces it, how little what faces away, how many times a little to one side counts as that
        /// side, and how much more often it finds the part that was hit last: one zone suffers, and not a bit of everything.
        /// </summary>
        private const double Facing = 2;
        private const double Hidden = 0.15;
        private const double Aside = 3;
        private const double Again = 3;

        /// <summary>A part that can be hit.</summary>
        private readonly struct Spot
        {
            public readonly AirframePart part;
            /// <summary>How large it is beside the others.</summary>
            public readonly double size;
            /// <summary>On which side of the aircraft it sits: forward, right and down.</summary>
            public readonly Vec3d side;

            public Spot(AirframePart part, double size, double forward, double right, double down)
            {
                this.part = part;
                this.size = size;
                side = new Vec3d(forward, right, down);
            }
        }

        private static readonly Spot[] Spots =
        {
            new Spot(AirframePart.LeftTip, 1, 0, -1, 0), new Spot(AirframePart.RightTip, 1, 0, 1, 0),
            new Spot(AirframePart.LeftWing, 2, 0, -1, 0), new Spot(AirframePart.RightWing, 2, 0, 1, 0),
            new Spot(AirframePart.LeftTail, 1, -0.7, -0.7, 0), new Spot(AirframePart.RightTail, 1, -0.7, 0.7, 0),
            new Spot(AirframePart.Fin, 1, -0.8, 0, -0.6), new Spot(AirframePart.Engine, 1.6, -1, 0, 0), new Spot(AirframePart.Nose, 1, 1, 0, 0),
        };

        // One for every foe: how far its warning has run, how long it rests, how long its burst has lasted.
        private readonly double[] _warning;
        private readonly double[] _rest;
        private readonly double[] _burst;
        private readonly bool[] _near;
        private readonly WaveClock _waves;
        private LevelConfig _level;
        /// <summary>The player in the last frame.</summary>
        private PlayerState _player;
        /// <summary>Seconds until a fighter may attack. Below zero they wait for one of them to have been seen.</summary>
        private double _quiet;
        /// <summary>How far the player has to turn in the last seconds to dodge a missile.</summary>
        private double DodgeDeg => Config.launchers.dodgeDeg * _level.luck;
        private double _waveAge;
        private int _shotDown;
        private double _news;
        private AirframePart _hitLast;

        /// <summary>How hard the opponents make it. It can change at any time.</summary>
        public Difficulty Difficulty
        {
            get => _difficulty;
            set
            {
                _difficulty = value;
                _level = Config.Level(value);
            }
        }

        private Difficulty _difficulty = Difficulty.Normal;

        /// <summary>0..1, how far a launcher or a fighter has got with its warning. Always 0 for other foes.</summary>
        public double Warning(int foe) => _warning[foe];

        private void ResetFoes()
        {
            Fighters.Reset();
            _waves.Reset();
            Array.Clear(_warning, 0, _warning.Length);
            Array.Clear(_burst, 0, _burst.Length);
            Array.Clear(_near, 0, _near.Length);
            for (int i = 0; i < _rest.Length; i++)
            {
                // Those that only a story sends do not touch the dice of a free flight.
                _rest[i] = i < _rest.Length - FighterSet.Most + FighterSet.MostInWave ? _dice.Range(0, 1.5) : 1;
            }

            _quiet = _waveAge = _news = FalseAlarm = 0;
            _shotDown = 0;
            _hitLast = AirframePart.Fuselage;
            Array.Clear(Wards, 0, Wards.Length);
        }

        // --- Waves --------------------------------------------------------------------------------------------------------

        private void SendWaves(in PlayerState player, double dt)
        {
            if (_news > 0 && (_news -= dt) <= 0)
            {
                Raise(BattleEventKind.SkyClear, player.position, Weapon.Cannon);
            }

            bool wanted = player.flying && !player.peaceful && !player.landing;
            if (Scripted)
            {
                AskNobody(player, dt);
                return;
            }

            if (Fighters.Flying > 0)
            {
                _waveAge += dt;
                if (!player.flying || player.landing || _waveAge > Config.waves.staySeconds)
                {
                    Fighters.SendHome();
                }

                return;
            }

            if (_waveAge > 0)
            {
                // The last one has just gone, shot down or not.
                _news = _shotDown > 0 && wanted ? NewsAfter : 0;
                _waveAge = _shotDown = 0;
                _waves.Rest(_level.rest);
            }

            if (!wanted)
            {
                _waves.Hold();
                return;
            }

            int size = _waves.Update(_level.least, _level.most, Fighters.Room, dt);
            if (size > 0)
            {
                Come(player, size);
            }
        }

        // Mostly they come from behind, overtake the player and are then right ahead. Sometimes they come from ahead, but not the first one.
        // Clever ones come from both sides, and one of them has its eye on the place behind the player from the beginning.
        private void Come(in PlayerState player, int size)
        {
            WaveConfig rules = Config.waves;
            bool behind = _dice.NextDouble() < rules.behind || _waves.Number == 1, split = _level.wits > 0 && _dice.NextDouble() < _level.wits;
            double course = Math.Atan2(_along.y, _along.x) + _dice.Range(-1, 1) * rules.sideDeg * SimMath.Deg2Rad;
            Vec3d way = new Vec3d(Math.Cos(course), Math.Sin(course), 0), from = player.position + way * (behind ? -rules.near : rules.far);
            double down = Math.Max(player.position.z, -Config.fighters.highest) + _dice.Range(-110, 50);
            int side = _dice.NextDouble() < 0.5 ? -1 : 1, came = 0;
            for (int i = 0; i < size; i++)
            {
                bool follows = split && i % 2 == 1 ? !behind : behind;
                double beside = (i - 0.5 * (size - 1)) * Apart, pace = Math.Max(140, player.velocity.Magnitude) * (follows ? 1.8 : 1);
                Vec3d at = player.position + way * (follows ? -rules.near : rules.far) + new Vec3d(-way.y, way.x, 0) * beside;
                at.z = down - 45 * i;
                came += Fighters.Add(at, follows ? course : course + Math.PI, pace, i % 2 == 0 ? side : -side, _level.tough, tame: false,
                    Config.fighters.ahead + 110 * i, eager: follows && _level.wits > 0 && _dice.NextDouble() < _level.wits) ? 1 : 0;
            }

            if (came > 0)
            {
                _waveAge = 1e-3;
                _shotDown = 0;
                _news = 0;
                _quiet = LookAround * _level.rest;
                Raise(BattleEventKind.FightersComing, from, Weapon.Cannon, -1, came);
            }
        }

        /// <summary>
        /// For the lesson: one that overtakes the player and stays this far ahead. It neither shoots nor turns away, and whoever follows it
        /// comes to the given place. False when there is no room for it.
        /// </summary>
        public bool SendTame(double ahead, Vec3d? towards = null)
        {
            Vec3d way = _along, at = _player.position - way * TameBehind + new Vec3d(-way.y, way.x, -0.15) * TameBeside;
            if (!Fighters.Add(at, Math.Atan2(way.y, way.x), 1.8 * Math.Max(140, _player.velocity.Magnitude), 1, 1, tame: true, ahead, towards))
            {
                return false;
            }

            _waveAge = 1e-3;
            return true;
        }

        /// <summary>For the lesson: a missile that takes its time, goes for every flare and never hits. It comes from this far ahead.</summary>
        public void SendGentle(double ahead)
        {
            int place = FreeRocket();
            if (place >= 0)
            {
                Vec3d way = _along, from = _player.position + way * ahead + new Vec3d(0, 0, -120);
                SendAtPlayer(_player, place, -1, from, way * -1);
                Rockets[place].seconds = GentleSeconds;
                Rockets[place].gentle = true;
            }
        }

        /// <summary>For the lesson: whoever is still there flies home.</summary>
        public void SendHome() => Fighters.SendHome();

        private static Vec3d Flat(in Vec3d v)
        {
            double length = Math.Sqrt(v.x * v.x + v.y * v.y);
            return length < 1e-6 ? new Vec3d(1, 0, 0) : new Vec3d(v.x / length, v.y / length, 0);
        }

        // --- Fighters -----------------------------------------------------------------------------------------------------

        private void MoveFighters(in PlayerState player, double dt)
        {
            for (int i = 0; i < Fighters.Count; i++)
            {
                if (!Fighters[i].There)
                {
                    continue;
                }

                int foe = Foes.OfFighter(i);
                Vec3d before = Fighters[i].position;
                FighterMood mood = Fighters[i].mood;
                if (!Fighters[i].Flies)
                {
                    if (Fighters.Fall(i, dt))
                    {
                        Forget(foe);
                        Raise(BattleEventKind.FighterCrashed, Fighters[i].position, Weapon.Cannon, foe);
                    }

                    continue;
                }

                if (!FlyAfter(i, player, Aim.Target == foe && Aim.Inside, dt))
                {
                    Forget(foe);
                    continue;
                }

                if (Fighters[i].mood != mood)
                {
                    ThinkAgain(i, mood);
                }

                Meet(player, i, before);
            }

            _player = player;
        }

        // Something it was doing is over.
        private void ThinkAgain(int index, FighterMood before)
        {
            if (before == FighterMood.Hunting)
            {
                _quiet = _level.pause * _dice.Range(0.8, 1.2);
            }

            if (Fighters[index].mood != FighterMood.Roaming || Fighters[index].tame || before == FighterMood.Overtaking || _level.wits <= 0
                || _dice.NextDouble() >= _level.wits)
            {
                return;
            }

            // It has flown past or turned away, so it is close to the place behind the player. Whoever was chased turns the tables at once.
            Fighters.Urge(index);
            _quiet = before == FighterMood.Breaking ? Math.Min(_quiet, 0) : _quiet;
        }

        // How close the two came between the last frame and this one.
        private void Meet(in PlayerState player, int index, in Vec3d before)
        {
            Vec3d from = before - _player.position, to = Fighters[index].position - player.position, moved = to - from;
            double t = moved.SqrMagnitude > 1e-9 ? SimMath.Clamp01(-Vec3d.Dot(from, moved) / moved.SqrMagnitude) : 1;
            double closest = (from + moved * t).Magnitude;
            bool near = closest < Close;
            if (near && !_near[index] && player.flying)
            {
                Raise(BattleEventKind.FlyBy, Fighters[index].position, Weapon.Cannon, Foes.OfFighter(index));
            }

            // Only when it has been away for a while can it be heard coming again.
            _near[index] = near || _near[index] && closest < 2 * Close;
            if (closest < Touch && player.flying)
            {
                int foe = Foes.OfFighter(index);
                Damage(foe, double.MaxValue);
                HitPlayer(player, HitBy.Fighter, Config.fighters.crashShare, Fighters[index].position, foe);
            }
        }

        // What was on its way to someone who has gone flies on to where that one was last.
        private void Forget(int foe)
        {
            _warning[foe] = _burst[foe] = 0;
            _near[Foes.Fighter(foe)] = false;
            for (int i = 0; i < Rockets.Length; i++)
            {
                Rockets[i].target = Rockets[i].target == foe ? -1 : Rockets[i].target;
            }

            for (int i = 0; i < Streaks.Length; i++)
            {
                Streaks[i].target = Streaks[i].target == foe ? -1 : Streaks[i].target;
            }
        }

        // Halfway a fighter sees the missile, turns away and drops its flares. Then a dice says whether they help.
        private void WatchFlares(ref Rocket r, double dt)
        {
            double half = 0.5 * r.seconds;
            if (r.target < 0 || !Foes.InTheAir(r.target) || r.clock < half || r.clock - dt >= half)
            {
                return;
            }

            int index = Foes.Fighter(r.target);
            Fighter f = Fighters[index];
            Fighters.Break(index);
            if (!f.Flies || f.tame || _dice.NextDouble() >= _level.flares)
            {
                return;
            }

            Vec3d tail = f.At(-6, 0, 0.5);
            Scatter(tail, f.Velocity, Quatd.FromEuler(f.bank, f.climb, f.heading));
            SendPast(ref r, RocketFate.Fooled, tail + f.Velocity * (0.5 * ToFlaresSeconds) + new Vec3d(0, 0, 45), ToFlaresSeconds);
            Raise(BattleEventKind.FighterFooled, tail, Weapon.Flares, r.target);
        }

        // --- Shooting -----------------------------------------------------------------------------------------------------

        private void LetFoesShoot(in PlayerState player, double dt)
        {
            var danger = new Danger();
            bool underWay = false;
            for (int i = 0; i < Rockets.Length; i++)
            {
                ref readonly Rocket r = ref Rockets[i];
                if (r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay)
                {
                    underWay = true;
                    danger.incoming = true;
                    danger.position = r.position;
                    danger.secondsLeft = r.Left;
                    danger.dodge = r.Left < Config.launchers.dodgeSeconds && !r.gentle;
                    danger.dodged = SimMath.Clamp01(r.turned / DodgeDeg);
                }
            }

            bool fair = player.flying && !player.peaceful && !player.falling;
            for (int i = 0; i < Targets.Count; i++)
            {
                ref readonly GroundTarget t = ref Targets[i];
                bool launcher = t.kind == TargetKind.Launcher, gun = t.kind == TargetKind.Gun || t.kind == TargetKind.Boat;
                if (t.destroyed || !launcher && !gun)
                {
                    continue;
                }

                double reach = launcher ? Config.launchers.reach : Config.guns.reach;
                double lowest = launcher ? Config.launchers.lowest : Config.guns.lowest;
                bool notices = fair && player.height > lowest && Vec3d.Distance(t.position, player.position) < reach
                    && Aim.Visible(player.position, t.Top);
                _rest[i] = Math.Max(0, _rest[i] - dt);
                if (!launcher)
                {
                    if (Shoot(player, i, t.Top, notices && _rest[i] <= 0, dt))
                    {
                        _rest[i] = Config.guns.restSeconds * _level.rest * _dice.Range(0.8, 1.3);
                    }

                    continue;
                }

                double seconds = Config.launchers.warnSeconds * (Targets.RadarStands(i, Island) ? 1 : Config.launchers.withoutRadar);
                Vec3d up = ((player.position - t.Top).Normalized + new Vec3d(0, 0, -0.9)).Normalized;
                if (Warn(player, i, t.Top, up, seconds, Config.launchers.warnSeconds, notices && !underWay && _rest[i] <= 0, dt))
                {
                    _rest[i] = Config.launchers.restSeconds * _level.rest;
                }

                underWay |= notices && _warning[i] > 0;
                Point(ref danger, i, t.Top);
            }

            Attack(player, fair, ref danger, underWay, dt);
            if (FalseAlarm > 0)
            {
                danger.incoming = true;
                danger.position = player.position + _ahead * (300 * FalseAlarm);
                danger.secondsLeft = FalseAlarm;
            }

            Danger = danger;
        }

        private void Point(ref Danger danger, int foe, in Vec3d from)
        {
            if (_warning[foe] > danger.warning)
            {
                danger.warning = _warning[foe];
                danger.position = danger.incoming ? danger.position : from;
            }
        }

        // They take turns: one at a time attacks, on the hardest level two, and never two from behind.
        private void Attack(in PlayerState player, bool fair, ref Danger danger, bool underWay, double dt)
        {
            int busy = 0;
            for (int i = 0; i < Fighters.Count; i++)
            {
                int foe = Foes.OfFighter(i);
                _rest[foe] = Math.Max(0, _rest[foe] - dt);
                if (!Fighters[i].Attacks)
                {
                    _warning[foe] = _burst[foe] = 0;
                    continue;
                }

                busy++;
                if (Fighters[i].mood == FighterMood.Hunting)
                {
                    Follow(player, i, fair, ref danger, ref underWay, dt);
                }
                else
                {
                    Strike(player, i, fair, ref danger, ref underWay, dt);
                }
            }

            if (busy >= _level.atOnce)
            {
                return;
            }

            // Whoever is busy with one of them has the next one behind soon.
            int watched = Aim.Target >= 0 && Foes.InTheAir(Aim.Target) ? Foes.Fighter(Aim.Target) : -1;
            bool helps = _level.wits > 0 && watched >= 0 && Fighters[watched].nerves > HelpAfter;
            _quiet -= dt * (helps ? 1 + Hurry * _level.wits : 1);
            if (!fair || _quiet > 0 || underWay)
            {
                return;
            }

            int next = Fighters.Next(player.position, watched, helps || _quiet < -Patience ? 0 : Config.fighters.showSeconds * _level.rest);
            if (next < 0)
            {
                return;
            }

            if (Fighters.Hunter < 0 && _level.wits > 0 && (Fighters[next].eager || _dice.NextDouble() < _level.wits))
            {
                Fighters.Hunt(next, _dice.NextDouble() < Config.fighters.missileChance);
            }
            else
            {
                Fighters.Attack(next, player.position, _dice.NextDouble() < Config.fighters.missileChance);
            }

            _quiet = 0.5 * _level.pause;
        }

        // One attack: a burst from close by or a missile. A dice has said which.
        private void Strike(in PlayerState player, int index, bool fair, ref Danger danger, ref bool underWay, double dt)
        {
            FighterConfig rules = Config.fighters;
            Fighter f = Fighters[index];
            int foe = Foes.OfFighter(index);
            Vec3d to = player.position - f.position, nose = f.At(8, 0, 0.6);
            double far = to.Magnitude;
            bool sees = fair && !f.harmless && Vec3d.Dot(to, f.Forward) > far * Math.Cos(rules.noseDeg * SimMath.Deg2Rad) && Aim.Visible(player.position, f.position);
            bool done = Shoot(player, foe, nose, sees && !f.missile && far < rules.gunReach, dt);
            bool sent = Warn(player, foe, nose, f.Forward, rules.warnSeconds, rules.warnSeconds, sees && f.missile && !underWay && far < rules.missileReach, dt);
            underWay |= sent;
            Point(ref danger, foe, f.position);
            if (done || sent)
            {
                Fighters.Turn(index, FighterMood.Passing, 2.6);
                _quiet = _level.pause * _dice.Range(0.8, 1.2);
            }
        }

        // Burst after burst from behind, and a missile for whoever does nothing about it. A hard turn or the brake shakes it off, and then
        // it flies past and is right ahead.
        private void Follow(in PlayerState player, int index, bool fair, ref Danger danger, ref bool underWay, double dt)
        {
            FighterConfig rules = Config.fighters;
            Fighter f = Fighters[index];
            int foe = Foes.OfFighter(index);
            if (!f.behind)
            {
                _burst[foe] = 0;
                return;
            }

            if (Fighters.Shake(index, (player.braking ? dt / rules.shakeSeconds : (_turnRate - Steady) * dt / rules.shakeDeg) / _level.luck))
            {
                _quiet = _level.pause * _dice.Range(0.8, 1.2);
                Raise(BattleEventKind.ShakenOff, f.position, Weapon.Cannon, foe);
                return;
            }

            bool sees = fair && !f.harmless && Aim.Visible(player.position, f.position), aims = f.missile && f.sits > rules.huntMissileSeconds;
            Vec3d nose = f.At(8, 0, 0.6);
            bool shoots = sees && !aims && f.sits > rules.huntWarnSeconds && _rest[foe] <= 0 && Vec3d.Distance(player.position, f.position) < rules.gunReach;
            if (Shoot(player, foe, nose, shoots, dt))
            {
                _rest[foe] = rules.huntPause * _level.rest * _dice.Range(0.7, 1.3);
            }

            if (Warn(player, foe, nose, f.Forward, rules.warnSeconds, rules.warnSeconds, sees && aims && !underWay, dt))
            {
                underWay = true;
                Fighters.Turn(index, FighterMood.Passing, 2.6);
                _quiet = _level.pause * _dice.Range(0.8, 1.2);
                return;
            }

            danger.hunted = true;
            danger.hunter = f.position;
            danger.shaken = Fighters[index].shaken;
            Point(ref danger, foe, f.position);
        }

        /// <param name="seconds">How long the warning takes.</param>
        /// <param name="back">How long it takes to run back when the player gets away.</param>
        /// <returns>True when the missile has just left.</returns>
        private bool Warn(in PlayerState player, int foe, in Vec3d from, in Vec3d leaving, double seconds, double back, bool notices, double dt)
        {
            if (!notices)
            {
                _warning[foe] = Math.Max(0, _warning[foe] - dt / back);
                return false;
            }

            _warning[foe] = Math.Min(1, _warning[foe] + dt / seconds);
            int place = FreeRocket();
            if (_warning[foe] < 1 || place < 0)
            {
                return false;
            }

            _warning[foe] = 0;
            SendAtPlayer(player, place, foe, from, leaving);
            return true;
        }

        private void SendAtPlayer(in PlayerState player, int place, int foe, in Vec3d from, in Vec3d leaving)
        {
            Vec3d way = player.position - from;
            double far = way.Magnitude;
            Rockets[place] = new Rocket
            {
                curve = new Curve(from, player.position, leaving * (0.8 * far), way / Math.Max(far, 1) * (0.7 * far)),
                seconds = SimMath.Clamp(far / Config.launchers.pace, Config.launchers.shortest, Config.launchers.longest),
                target = foe,
                atPlayer = true,
                position = from,
                heading = leaving,
            };
            Raise(BattleEventKind.RocketAway, from, Weapon.Missile, foe);
        }

        /// <returns>True when a burst is over.</returns>
        private bool Shoot(in PlayerState player, int foe, in Vec3d from, bool notices, double dt)
        {
            if (!notices)
            {
                _burst[foe] = 0;
                return false;
            }

            GunConfig rules = Config.guns;
            double before = _burst[foe], now = _burst[foe] = before + dt;
            if (Math.Floor(now / GunShotEvery) > Math.Floor(before / GunShotEvery) || before == 0)
            {
                var beside = new Vec3d(_dice.NextGaussian(), _dice.NextGaussian(), _dice.NextGaussian()) * 9;
                Show(new Streak
                {
                    from = from,
                    to = player.position + beside,
                    seconds = Math.Max(0.1, Vec3d.Distance(from, player.position) / Config.cannon.pace),
                    target = -1,
                    atPlayer = true,
                    beside = beside,
                });
                Raise(BattleEventKind.GunShot, from, Weapon.Cannon, foe);
            }

            if (now < rules.burstSeconds)
            {
                return false;
            }

            _burst[foe] = 0;
            // Whoever aims a bomb cannot swerve, so the turrets take it as if one did.
            bool fighter = Foes.InTheAir(foe), turns = _turnRate > Turning || player.aiming && !fighter;
            double chance = fighter ? turns ? Config.fighters.turning : Config.fighters.steady : turns ? rules.turning : rules.steady;
            if (_dice.NextDouble() < chance * _level.luck)
            {
                HitPlayer(player, fighter ? HitBy.FighterGun : HitBy.Gun, fighter ? Config.fighters.share : rules.share, from, foe);
            }

            return true;
        }

        // The player has the last seconds to turn away. Only how far the path has turned counts, not where to.
        private void WatchTurn(in PlayerState player, ref Rocket r, double dt)
        {
            LauncherConfig rules = Config.launchers;
            if (r.Left < rules.dodgeSeconds && !r.gentle)
            {
                if (r.Left + dt >= rules.dodgeSeconds)
                {
                    Raise(BattleEventKind.DodgeNow, r.position, Weapon.Missile);
                }

                r.turned += _turnRate * dt;
            }

            if (!player.flying || r.Left < Settled && (r.gentle || r.turned >= DodgeDeg))
            {
                double pace = Vec3d.Distance(r.curve.from, player.position) / r.seconds;
                SendPast(ref r, RocketFate.Dodged, r.position + r.heading * (Math.Max(PastPace, pace) * PastSeconds), PastSeconds);
                if (player.flying && !r.gentle)
                {
                    Raise(BattleEventKind.Dodged, r.position, Weapon.Missile);
                }
            }
        }

        /// <summary>Whatever is on its way to the player flies past. Nobody is hit while they cannot see what comes.</summary>
        public void LetOff()
        {
            for (int i = 0; i < Rockets.Length; i++)
            {
                ref Rocket r = ref Rockets[i];
                if (r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay)
                {
                    SendPast(ref r, RocketFate.Dodged, r.position + r.heading * (PastPace * PastSeconds), PastSeconds);
                }
            }

            for (int i = 0; i < Streaks.Length; i++)
            {
                if (Streaks[i].atPlayer)
                {
                    Streaks[i] = default;
                }
            }
        }

        // The side that the hit comes from suffers most.
        private AirframePart HitWhere(in PlayerState player, in Vec3d from)
        {
            Vec3d to = player.attitude.InverseRotate(from - player.position);
            to.y *= Aside;
            to = to.SqrMagnitude > 1 ? to.Normalized : Vec3d.Zero;
            double all = 0;
            foreach (Spot spot in Spots)
            {
                all += Chance(spot, to);
            }

            double pick = _dice.NextDouble() * all;
            foreach (Spot spot in Spots)
            {
                pick -= Chance(spot, to);
                if (pick < 0)
                {
                    return spot.part;
                }
            }

            return AirframePart.Nose;
        }

        private double Chance(in Spot spot, in Vec3d from)
            => spot.size * Math.Max(Hidden, 1 + Facing * Vec3d.Dot(spot.side, from)) * (spot.part == _hitLast ? Again : 1);

        private void HitPlayer(in PlayerState player, HitBy by, double share, in Vec3d from, int foe)
        {
            AirframePart part = _hitLast = HitWhere(player, from);
            bool heavy = by == HitBy.Missile || by == HitBy.Fighter;
            RaiseHit(player, by, part, share * _level.hurt, heavy, foe);
            if (heavy)
            {
                RaiseHit(player, by, AirframePart.Fuselage, Shaken * share * _level.hurt, true, foe);
            }
        }

        private void RaiseHit(in PlayerState player, HitBy by, AirframePart part, double share, bool heavy, int foe)
        {
            int index = EventCount;
            Raise(BattleEventKind.PlayerHit, player.position, heavy ? Weapon.Missile : Weapon.Cannon, foe);
            if (index < EventCount)
            {
                _events[index].part = part;
                _events[index].share = share;
                _events[index].by = by;
                _events[index].heavy = heavy;
            }
        }
    }
}
