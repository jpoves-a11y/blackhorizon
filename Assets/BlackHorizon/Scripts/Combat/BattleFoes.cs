using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The side of the opponents. Guns and fighters shoot in bursts with a dice at the end. Launchers and fighters aim for a while, which
    /// the player sees, and then send a missile with a clock. Fighters come in waves, and only one of them attacks at a time, after the player
    /// has had a turn: it was ahead for a moment, where one can aim at it.
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>A radar helps the launchers within this distance.</summary>
        private const double Island = 3000;
        /// <summary>Whether a missile was dodged is settled this long before it arrives, so that one sees it fly past.</summary>
        private const double Settled = 0.35;
        private const double PastSeconds = 1.1;
        /// <summary>Who turns faster than this, degrees per second, is hard to hit for a gun.</summary>
        private const double Turning = 10;
        private const double GunShotEvery = 0.1;
        /// <summary>A missile that hits a part shakes the fuselage as well, by this share of it.</summary>
        private const double Shaken = 0.4;
        /// <summary>A fighter that is this close can be heard, and at this distance the two aircraft touch, metres.</summary>
        private const double Close = 240;
        private const double Touch = 13;
        /// <summary>After a wave has come its fighters look around for so long before the first one attacks.</summary>
        private const double LookAround = 5;
        /// <summary>Whoever always turns away from them does not have peace for that. After so long they attack from anywhere.</summary>
        private const double Patience = 14;
        /// <summary>The good news waits until the last one has been seen to burn.</summary>
        private const double NewsAfter = 1.8;
        /// <summary>Two of a wave appear this far apart, metres.</summary>
        private const double Apart = 260;
        /// <summary>For the lesson: how long the missile takes, so that nobody has to hurry, and where a fighter appears, metres.</summary>
        private const double GentleSeconds = 11;
        private const double TameBehind = 600;
        private const double TameBeside = 130;

        private static readonly AirframePart[] Hittable =
        {
            AirframePart.LeftTip, AirframePart.RightTip, AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTail,
            AirframePart.RightTail, AirframePart.Fin, AirframePart.Engine, AirframePart.Nose,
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
                _rest[i] = _dice.Range(0, 1.5);
            }

            _quiet = _waveAge = _news = 0;
            _shotDown = 0;
        }

        // --- Waves --------------------------------------------------------------------------------------------------------

        private void SendWaves(in PlayerState player, double dt)
        {
            if (_news > 0 && (_news -= dt) <= 0)
            {
                Raise(BattleEventKind.SkyClear, player.position, Weapon.Cannon);
            }

            bool wanted = player.flying && !player.peaceful && !player.landing;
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

            int size = _waves.Update(_level.most, Fighters.Room, dt);
            if (size > 0)
            {
                Come(player, size);
            }
        }

        // Mostly they come from behind, overtake the player and are then right ahead. Sometimes they come from ahead, but not the first one.
        private void Come(in PlayerState player, int size)
        {
            WaveConfig rules = Config.waves;
            bool behind = _dice.NextDouble() < rules.behind || _waves.Number == 1;
            double course = Math.Atan2(_ahead.y, _ahead.x) + _dice.Range(-1, 1) * rules.sideDeg * SimMath.Deg2Rad;
            Vec3d way = new Vec3d(Math.Cos(course), Math.Sin(course), 0) * (behind ? -rules.near : rules.far);
            double down = Math.Max(player.position.z, -Config.fighters.highest) + _dice.Range(-110, 50);
            double pace = Math.Max(140, player.velocity.Magnitude) * (behind ? 1.8 : 1);
            int side = _dice.NextDouble() < 0.5 ? -1 : 1, came = 0;
            for (int i = 0; i < size; i++)
            {
                double beside = (i - 0.5 * (size - 1)) * Apart;
                Vec3d at = player.position + way + new Vec3d(-Math.Sin(course), Math.Cos(course), 0) * beside;
                at.z = down - 45 * i;
                came += Fighters.Add(at, behind ? course : course + Math.PI, pace, i % 2 == 0 ? side : -side, _level.tough, tame: false,
                    Config.fighters.ahead + 110 * i) ? 1 : 0;
            }

            if (came > 0)
            {
                _waveAge = 1e-3;
                _shotDown = 0;
                _news = 0;
                _quiet = LookAround * _level.rest;
                Raise(BattleEventKind.FightersComing, player.position + way, Weapon.Cannon, -1, came);
            }
        }

        /// <summary>
        /// For the lesson: one that overtakes the player and stays this far ahead. It neither shoots nor turns away, and whoever follows it
        /// comes to the given place. False when there is no room for it.
        /// </summary>
        public bool SendTame(double ahead, Vec3d? towards = null)
        {
            Vec3d way = Flat(_ahead), at = _player.position - way * TameBehind + new Vec3d(-way.y, way.x, -0.15) * TameBeside;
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
                Vec3d way = Flat(_ahead), from = _player.position + way * ahead + new Vec3d(0, 0, -120);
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
                if (!Fighters[i].Flies)
                {
                    if (Fighters.Fall(i, dt))
                    {
                        Forget(foe);
                        Raise(BattleEventKind.FighterCrashed, Fighters[i].position, Weapon.Cannon, foe);
                    }

                    continue;
                }

                if (!Fighters.Fly(i, player, _ahead, Aim.Target == foe && Aim.Inside, _level.turn, dt))
                {
                    Forget(foe);
                    continue;
                }

                Meet(player, i, before);
            }

            _player = player;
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
                HitPlayer(player, HitBy.Fighter, Config.fighters.crashShare, foe);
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

            bool fair = player.flying && !player.peaceful;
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

        // One fighter at a time attacks, with a burst from close by or with a missile. A dice says which.
        private void Attack(in PlayerState player, bool fair, ref Danger danger, bool underWay, double dt)
        {
            int index = Fighters.Attacker;
            for (int i = 0; i < Fighters.Count; i++)
            {
                if (i != index)
                {
                    int other = Foes.OfFighter(i);
                    _warning[other] = _burst[other] = 0;
                }
            }

            if (index < 0)
            {
                _quiet -= dt;
                if (fair && _quiet <= 0 && !underWay)
                {
                    int watched = Aim.Target >= 0 && Foes.InTheAir(Aim.Target) ? Foes.Fighter(Aim.Target) : -1;
                    int next = Fighters.Next(player.position, watched, _quiet > -Patience ? Config.fighters.showSeconds * _level.rest : 0);
                    if (next >= 0)
                    {
                        Fighters.Attack(next, player.position, _dice.NextDouble() < Config.fighters.missileChance);
                        _quiet = 0.5 * Config.fighters.restSeconds * _level.rest;
                    }
                }

                return;
            }

            FighterConfig rules = Config.fighters;
            Fighter f = Fighters[index];
            int foe = Foes.OfFighter(index);
            Vec3d to = player.position - f.position, nose = f.At(8, 0, 0.6);
            double far = to.Magnitude;
            bool sees = fair && Vec3d.Dot(to, f.Forward) > far * Math.Cos(rules.noseDeg * SimMath.Deg2Rad) && Aim.Visible(player.position, f.position);
            bool done = Shoot(player, foe, nose, sees && !f.missile && far < rules.gunReach, dt);
            done |= Warn(player, foe, nose, f.Forward, rules.warnSeconds, rules.warnSeconds, sees && f.missile && !underWay && far < rules.missileReach, dt);
            Point(ref danger, foe, f.position);
            if (done)
            {
                Fighters.Turn(index, FighterMood.Passing, 2.6);
                _quiet = rules.restSeconds * _level.rest * _dice.Range(0.8, 1.2);
            }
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
            if (_dice.NextDouble() < (_turnRate > Turning ? rules.turning : rules.steady) * _level.luck)
            {
                HitPlayer(player, Foes.InTheAir(foe) ? HitBy.FighterGun : HitBy.Gun, rules.share, foe);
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
                SendPast(ref r, RocketFate.Dodged, r.position + r.heading * (Math.Max(250, pace) * PastSeconds), PastSeconds);
                if (player.flying && !r.gentle)
                {
                    Raise(BattleEventKind.Dodged, r.position, Weapon.Missile);
                }
            }
        }

        private void HitPlayer(in PlayerState player, HitBy by, double share, int foe)
        {
            AirframePart part = Hittable[(int)(_dice.NextDouble() * Hittable.Length)];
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
