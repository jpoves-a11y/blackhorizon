using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    public enum Weapon
    {
        Cannon,
        Missile,
        Bomb,
        Flares,
    }

    /// <summary>What the game needs to know about the player in one frame.</summary>
    public struct PlayerState
    {
        /// <summary>North-east-down.</summary>
        public Vec3d position;
        public Vec3d velocity;
        public Quatd attitude;
        /// <summary>Metres above the ground.</summary>
        public double height;
        /// <summary>In the air and in one piece. Nobody fights on the runway.</summary>
        public bool flying;
        /// <summary>The button of the cannon is held.</summary>
        public bool cannon;
        /// <summary>The targets leave the player alone, as they do during the lesson.</summary>
        public bool peaceful;
    }

    public enum BattleEventKind
    {
        CannonShot,
        MissileAway,
        BombAway,
        FlaresAway,
        RingFull,
        /// <summary>The button of the missile was pressed before the ring was full.</summary>
        NotReady,
        Empty,
        /// <summary>A streak ended at a target, or on the ground or the water.</summary>
        ShotLanded,
        /// <summary>A missile or a bomb has arrived.</summary>
        Boom,
        TargetDestroyed,
        AllDestroyed,
        /// <summary>From here on it is the ground against the player.</summary>
        GunShot,
        RocketAway,
        /// <summary>The moment has come to turn away.</summary>
        DodgeNow,
        Dodged,
        Fooled,
        PlayerHit,
    }

    public struct BattleEvent
    {
        public BattleEventKind kind;
        public Vec3d position;
        public Weapon weapon;
        /// <summary>The target it is about, or -1.</summary>
        public int target;
        public int score;
        /// <summary>For a hit on the player: the part, and the share of its strength that is gone.</summary>
        public AirframePart part;
        public double share;
        /// <summary>By a missile and not by a gun.</summary>
        public bool heavy;
    }

    /// <summary>What the ground is up to, for the display.</summary>
    public struct Danger
    {
        /// <summary>0..1, how far the warning of a launcher has run. 1 when its missile leaves.</summary>
        public double warning;
        public bool incoming;
        public Vec3d position;
        public double secondsLeft;
        /// <summary>A turn counts now, and how much of it is done, 0..1.</summary>
        public bool dodge;
        public double dodged;
    }

    /// <summary>
    /// The arcade fight between the player and the targets on the ground. Buttons in, pictures and events out. Everything is
    /// settled by simple rules: inside the circle or not, ring full or not, turned in time or not, and now and then a dice.
    /// It allocates nothing after it is made.
    /// </summary>
    public sealed class Battle
    {
        public const int MostStreaks = 80;
        public const int MostRockets = 6;
        public const int MostDrops = 6;
        public const int MostSparks = 24;
        private const int MostEvents = 64;
        /// <summary>A radar helps the launchers within this distance.</summary>
        private const double Island = 3000;
        /// <summary>Whether a missile was dodged is settled this long before it arrives, so that one sees it fly past.</summary>
        private const double Settled = 0.35;
        private const double PastSeconds = 1.1;
        private const double ToFlaresSeconds = 0.9;
        /// <summary>Who turns faster than this, degrees per second, is hard to hit for a gun.</summary>
        private const double Turning = 10;
        private const double GunShotEvery = 0.1;
        /// <summary>A missile that hits a part shakes the fuselage as well, by this share of it.</summary>
        private const double Shaken = 0.4;

        private static readonly AirframePart[] Hittable =
        {
            AirframePart.LeftTip, AirframePart.RightTip, AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTail,
            AirframePart.RightTail, AirframePart.Fin, AirframePart.Engine, AirframePart.Nose,
        };

        private readonly IGroundModel _ground;
        private readonly BattleEvent[] _events = new BattleEvent[MostEvents];
        private readonly double[] _expected;
        private readonly double[] _warning;
        private readonly double[] _rest;
        private readonly double[] _burst;
        private DeterministicRandom _dice = new DeterministicRandom(1);
        private Vec3d _ahead = new Vec3d(1, 0, 0);
        private double _turnRate;
        private double _sinceShot;
        private bool _wasFull;
        private bool _wantsMissile;
        private bool _wantsBomb;
        private bool _wantsFlares;
        private double _side = 1;

        public WeaponsConfig Config { get; }
        public TargetSet Targets { get; }
        public AimCircle Aim { get; }
        public WeaponStock Cannon { get; }
        public WeaponStock Missiles { get; }
        public WeaponStock Bombs { get; }
        public WeaponStock Flares { get; }
        public int Score { get; private set; }
        public int EventCount { get; private set; }

        // The pictures. A place in a list is free while its clock has no length.
        public Streak[] Streaks { get; } = new Streak[MostStreaks];
        public Rocket[] Rockets { get; } = new Rocket[MostRockets];
        public Drop[] Drops { get; } = new Drop[MostDrops];
        public Spark[] Sparks { get; } = new Spark[MostSparks];
        public Danger Danger { get; private set; }

        public Battle(WeaponsConfig config, TargetSite[] sites, IGroundModel ground)
        {
            Config = config;
            _ground = ground;
            Targets = new TargetSet(config, sites);
            Aim = new AimCircle(config, Targets, ground);
            Cannon = new WeaponStock(config.cannon.shots, 1 / config.cannon.backPerSecond);
            Missiles = new WeaponStock(config.missile.count, config.missile.backSeconds);
            Bombs = new WeaponStock(config.bomb.count, config.bomb.backSeconds);
            Flares = new WeaponStock(config.flares.count, config.flares.backSeconds);
            _expected = new double[sites.Length];
            _warning = new double[sites.Length];
            _rest = new double[sites.Length];
            _burst = new double[sites.Length];
            Reset(1);
        }

        public ref readonly BattleEvent Event(int index) => ref _events[index];

        /// <summary>0..1, how far a launcher has got with its warning. Always 0 for other targets.</summary>
        public double Warning(int target) => _warning[target];

        /// <summary>A new flight: everything stands, everything is loaded, nothing is in the air.</summary>
        public void Reset(ulong seed)
        {
            _dice = new DeterministicRandom(seed);
            Targets.Reset(_ground);
            Aim.Reset();
            FillUp();
            Score = EventCount = 0;
            Danger = default;
            Array.Clear(Streaks, 0, Streaks.Length);
            Array.Clear(Rockets, 0, Rockets.Length);
            Array.Clear(Drops, 0, Drops.Length);
            Array.Clear(Sparks, 0, Sparks.Length);
            Array.Clear(_warning, 0, _warning.Length);
            Array.Clear(_burst, 0, _burst.Length);
            for (int i = 0; i < _rest.Length; i++)
            {
                _rest[i] = _dice.Range(0, 1.5);
            }

            for (int i = 0; i < Rockets.Length; i++)
            {
                Rockets[i].gone = 100;
            }

            _turnRate = _sinceShot = 0;
            _wasFull = _wantsMissile = _wantsBomb = _wantsFlares = false;
        }

        /// <summary>Nothing is missing.</summary>
        public bool Loaded => Cannon.Left == Cannon.Most && Missiles.Left == Missiles.Most && Bombs.Left == Bombs.Most && Flares.Left == Flares.Most;

        /// <summary>Everything is loaded at once, as it is at the base.</summary>
        public void FillUp()
        {
            Cannon.Fill();
            Missiles.Fill();
            Bombs.Fill();
            Flares.Fill();
        }

        // The buttons only leave a wish. The next frame answers it, so that nothing happens between two frames.
        public void PressMissile() => _wantsMissile = true;

        public void PressBomb() => _wantsBomb = true;

        public void PressFlares() => _wantsFlares = true;

        public void Update(in PlayerState player, double dt)
        {
            EventCount = 0;
            if (dt <= 0)
            {
                return;
            }

            Targets.Update(dt);
            FollowPath(player, dt);
            Missiles.Update(dt);
            Bombs.Update(dt);
            Flares.Update(dt);
            CountExpected();
            Aim.Update(player, _ahead, _expected, Missiles.Left > 0, Bombs.Left > 0, dt);
            if (Aim.Full && !_wasFull)
            {
                Raise(BattleEventKind.RingFull, Targets[Aim.Target].Middle, Weapon.Missile, Aim.Target);
            }

            _wasFull = Aim.Full;
            AnswerButtons(player);
            FireCannon(player, dt);
            MoveStreaks(player, dt);
            MoveDrops(dt);
            MoveSparks(dt);
            MoveRockets(player, dt);
            Defend(player, dt);
        }

        private void FollowPath(in PlayerState player, double dt)
        {
            Vec3d ahead = player.velocity.Magnitude > 30 ? player.velocity.Normalized : player.attitude.Rotate(new Vec3d(1, 0, 0));
            double turned = Math.Acos(SimMath.Clamp(Vec3d.Dot(ahead, _ahead), -1, 1)) * SimMath.Rad2Deg;
            _ahead = ahead;
            _turnRate = SimMath.Damp(_turnRate, Math.Min(90, turned / dt), 5, dt);
        }

        private void CountExpected()
        {
            Array.Clear(_expected, 0, _expected.Length);
            foreach (Rocket r in Rockets)
            {
                if (r.Live && !r.atPlayer && r.target >= 0)
                {
                    _expected[r.target] += Config.missile.damage;
                }
            }
        }

        // --- The player ---------------------------------------------------------------------------------------------------

        private void AnswerButtons(in PlayerState player)
        {
            bool missile = _wantsMissile, bomb = _wantsBomb, flares = _wantsFlares;
            _wantsMissile = _wantsBomb = _wantsFlares = false;
            if (!player.flying)
            {
                return;
            }

            if (missile)
            {
                SendMissile(player);
            }

            if (bomb)
            {
                DropBomb(player);
            }

            if (flares)
            {
                DropFlares(player);
            }
        }

        private void SendMissile(in PlayerState player)
        {
            int place = FreeRocket();
            if (Missiles.Left == 0)
            {
                Raise(BattleEventKind.Empty, player.position, Weapon.Missile);
                return;
            }

            if (!Aim.Full || place < 0)
            {
                Raise(BattleEventKind.NotReady, player.position, Weapon.Missile);
                return;
            }

            Missiles.Take();
            _side = -_side;
            Vec3d from = player.position + player.attitude.Rotate(new Vec3d(0.5, 2.4 * _side, 0.6)), to = Targets[Aim.Target].Middle;
            Vec3d way = to - from;
            double far = way.Magnitude, seconds = SimMath.Clamp(far / Config.missile.pace, Config.missile.shortest, Config.missile.longest);
            // It leaves faster than the aircraft and comes down on the target from above.
            Vec3d leaving = _ahead * Math.Max(0.7 * far, (player.velocity.Magnitude + 90) * seconds);
            Vec3d arriving = (way / Math.Max(far, 1) + new Vec3d(0, 0, 0.3)).Normalized * (0.7 * far);
            Rockets[place] = new Rocket
            {
                curve = new Curve(from, to, leaving, arriving), seconds = seconds, target = Aim.Target, position = from, heading = _ahead,
            };
            Aim.EmptyRing();
            Raise(BattleEventKind.MissileAway, from, Weapon.Missile, Aim.Target);
        }

        private void DropBomb(in PlayerState player)
        {
            if (Bombs.Left == 0)
            {
                Raise(BattleEventKind.Empty, player.position, Weapon.Bomb);
                return;
            }

            for (int i = 0; i < Drops.Length; i++)
            {
                if (Drops[i].Live || !Aim.HasMark)
                {
                    continue;
                }

                Bombs.Take();
                Vec3d from = player.position + player.attitude.Rotate(new Vec3d(0, 0, 1.2));
                Drops[i] = new Drop { from = from, to = Aim.Mark, sinking = player.velocity.z, seconds = Aim.MarkSeconds, target = Aim.MarkOn };
                Raise(BattleEventKind.BombAway, from, Weapon.Bomb);
                return;
            }
        }

        private void DropFlares(in PlayerState player)
        {
            if (!Flares.Take())
            {
                Raise(BattleEventKind.Empty, player.position, Weapon.Flares);
                return;
            }

            Vec3d tail = player.position + player.attitude.Rotate(new Vec3d(-5.5, 0, 0.6));
            int lights = Config.flares.sparks;
            for (int i = 0; i < Sparks.Length && lights > 0; i++)
            {
                if (Sparks[i].left > 0)
                {
                    continue;
                }

                // A fan to both sides that rises a little and then falls.
                double side = lights - 0.5 * (Config.flares.sparks + 1);
                Sparks[i] = new Spark
                {
                    position = tail,
                    velocity = player.velocity + player.attitude.Rotate(new Vec3d(_dice.Range(-5, 5), 6 * side, _dice.Range(-9, 0))),
                    left = Config.flares.seconds * _dice.Range(0.85, 1.1),
                };
                lights--;
            }

            Raise(BattleEventKind.FlaresAway, tail, Weapon.Flares);
            for (int i = 0; i < Rockets.Length; i++)
            {
                ref Rocket r = ref Rockets[i];
                if (r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay && _dice.NextDouble() < Config.flares.chance)
                {
                    SendPast(ref r, RocketFate.Fooled, tail + new Vec3d(0, 0, 25), Math.Min(ToFlaresSeconds, r.Left));
                    Raise(BattleEventKind.Fooled, r.position, Weapon.Flares);
                }
            }
        }

        private void FireCannon(in PlayerState player, double dt)
        {
            double every = 1 / Config.cannon.perSecond;
            if (!player.cannon || !player.flying)
            {
                // The first shot comes at once when the button is pressed.
                _sinceShot = every;
                Cannon.Update(dt);
                return;
            }

            _sinceShot += dt;
            while (_sinceShot >= every)
            {
                _sinceShot -= every;
                if (!Cannon.Take())
                {
                    if (_sinceShot < every)
                    {
                        Raise(BattleEventKind.Empty, player.position, Weapon.Cannon);
                    }

                    continue;
                }

                Vec3d from = player.position + player.attitude.Rotate(new Vec3d(5.2, -0.8, -0.2)), to;
                int target = -1;
                if (Aim.CannonReaches)
                {
                    target = Aim.Target;
                    double size = 0.35 * Targets[target].height;
                    to = Targets[target].Middle + new Vec3d(_dice.Range(-size, size), _dice.Range(-size, size), _dice.Range(-size, size));
                }
                else
                {
                    to = Straight(from, _ahead);
                }

                Show(new Streak { from = from, to = to, seconds = Math.Max(0.05, Vec3d.Distance(from, to) / Config.cannon.pace), target = target });
                Raise(BattleEventKind.CannonShot, from, Weapon.Cannon, target);
            }
        }

        /// <summary>Where a shot without a target ends: on the ground ahead, or in the air when there is none.</summary>
        private Vec3d Straight(in Vec3d from, in Vec3d ahead)
        {
            const int Looks = 10;
            Vec3d wander = new Vec3d(_dice.Range(-1, 1), _dice.Range(-1, 1), _dice.Range(-1, 1)) * 0.004;
            Vec3d end = from + (ahead + wander) * Config.cannon.reach, last = from;
            for (int i = 1; i <= Looks; i++)
            {
                Vec3d p = Vec3d.Lerp(from, end, (double)i / Looks);
                double under = _ground.Elevation(p.x, p.y) + p.z;
                if (under >= 0)
                {
                    double over = Math.Max(0, -last.z - _ground.Elevation(last.x, last.y));
                    p = Vec3d.Lerp(last, p, over / Math.Max(over + under, 1e-3));
                    p.z = -_ground.Elevation(p.x, p.y);
                    return p;
                }

                last = p;
            }

            return end;
        }

        // --- The pictures -------------------------------------------------------------------------------------------------

        private void Show(in Streak streak)
        {
            for (int i = 0; i < Streaks.Length; i++)
            {
                if (!Streaks[i].Live)
                {
                    Streaks[i] = streak;
                    return;
                }
            }
        }

        private void MoveStreaks(in PlayerState player, double dt)
        {
            for (int i = 0; i < Streaks.Length; i++)
            {
                ref Streak s = ref Streaks[i];
                if (!s.Live)
                {
                    continue;
                }

                s.clock += dt;
                if (s.atPlayer)
                {
                    s.to = player.position + s.beside;
                }

                if (s.clock < s.seconds)
                {
                    continue;
                }

                s.seconds = 0;
                if (s.atPlayer)
                {
                    continue;
                }

                if (s.target >= 0)
                {
                    Raise(BattleEventKind.ShotLanded, s.to, Weapon.Cannon, s.target);
                    Damage(s.target, Config.cannon.damage);
                }
                else if (-s.to.z <= _ground.Elevation(s.to.x, s.to.y) + 0.5)
                {
                    Raise(BattleEventKind.ShotLanded, s.to, Weapon.Cannon);
                }
            }
        }

        private void MoveDrops(double dt)
        {
            for (int i = 0; i < Drops.Length; i++)
            {
                ref Drop d = ref Drops[i];
                if (!d.Live)
                {
                    continue;
                }

                d.clock += dt;
                if (d.target >= 0)
                {
                    // A boat has moved on in the meantime.
                    d.to = Targets[d.target].position;
                }

                if (d.clock < d.seconds)
                {
                    continue;
                }

                d.seconds = 0;
                Raise(BattleEventKind.Boom, d.to, Weapon.Bomb, d.target);
                for (int k = 0; k < Targets.Count; k++)
                {
                    double away = Vec3d.Distance(Targets[k].position, d.to) / Config.bomb.circle;
                    if (away < 1)
                    {
                        Damage(k, Config.bomb.damage * (1 - 0.7 * away * away));
                    }
                }
            }
        }

        private void MoveSparks(double dt)
        {
            // They stay behind little by little, so that the player sees the fan open.
            double slower = Math.Exp(-0.1 * dt);
            for (int i = 0; i < Sparks.Length; i++)
            {
                ref Spark s = ref Sparks[i];
                if (s.left <= 0)
                {
                    continue;
                }

                s.left -= dt;
                s.velocity = s.velocity * slower + new Vec3d(0, 0, 9 * dt);
                s.position += s.velocity * dt;
            }
        }

        private void MoveRockets(in PlayerState player, double dt)
        {
            for (int i = 0; i < Rockets.Length; i++)
            {
                ref Rocket r = ref Rockets[i];
                if (!r.Live)
                {
                    r.gone += dt;
                    continue;
                }

                r.clock += dt;
                if (r.fate == RocketFate.OnItsWay)
                {
                    r.curve.to = r.atPlayer ? player.position : Targets[r.target].Middle;
                }

                // Slow at first and fast at the end.
                double s = Math.Min(1, r.clock / r.seconds);
                s = r.fate == RocketFate.OnItsWay ? s * (0.65 + 0.35 * s) : s;
                r.position = r.curve.At(s);
                r.heading = r.curve.Heading(s);
                if (r.atPlayer && r.fate == RocketFate.OnItsWay)
                {
                    WatchTurn(player, ref r, dt);
                }

                if (r.clock >= r.seconds)
                {
                    Arrive(player, ref r);
                }
            }
        }

        // The player has the last seconds to turn away. Only how far the path has turned counts, not where to.
        private void WatchTurn(in PlayerState player, ref Rocket r, double dt)
        {
            LauncherConfig rules = Config.launchers;
            if (r.Left < rules.dodgeSeconds)
            {
                if (r.Left + dt >= rules.dodgeSeconds)
                {
                    Raise(BattleEventKind.DodgeNow, r.position, Weapon.Missile);
                }

                r.turned += _turnRate * dt;
            }

            if (!player.flying || r.Left < Settled && r.turned >= rules.dodgeDeg)
            {
                double pace = Vec3d.Distance(r.curve.from, player.position) / r.seconds;
                SendPast(ref r, RocketFate.Dodged, r.position + r.heading * (Math.Max(250, pace) * PastSeconds), PastSeconds);
                if (player.flying)
                {
                    Raise(BattleEventKind.Dodged, r.position, Weapon.Missile);
                }
            }
        }

        private static void SendPast(ref Rocket r, RocketFate fate, in Vec3d to, double seconds)
        {
            Vec3d on = r.heading * Vec3d.Distance(r.position, to);
            r.curve = new Curve(r.position, to, on, on);
            r.fate = fate;
            r.clock = 0;
            r.seconds = Math.Max(0.1, seconds);
        }

        private void Arrive(in PlayerState player, ref Rocket r)
        {
            r.seconds = 0;
            r.gone = 0;
            if (!r.atPlayer)
            {
                Raise(BattleEventKind.Boom, r.position, Weapon.Missile, r.target);
                Damage(r.target, Config.missile.damage);
                return;
            }

            Raise(BattleEventKind.Boom, r.position, Weapon.Missile);
            if (r.fate == RocketFate.OnItsWay)
            {
                HitPlayer(player, Config.launchers.share, heavy: true);
            }
        }

        private int FreeRocket()
        {
            int best = -1;
            for (int i = 0; i < Rockets.Length; i++)
            {
                // The place that has been free for longest, so that no smoke is cut off.
                if (!Rockets[i].Live && (best < 0 || Rockets[i].gone > Rockets[best].gone))
                {
                    best = i;
                }
            }

            return best;
        }

        private void Damage(int target, double damage)
        {
            if (!Targets.Hit(target, damage))
            {
                return;
            }

            int score = Targets.Config(target).score;
            Score += score;
            Raise(BattleEventKind.TargetDestroyed, Targets[target].Middle, Weapon.Cannon, target, score);
            if (Targets.Standing == 0)
            {
                Raise(BattleEventKind.AllDestroyed, Targets[target].Middle, Weapon.Cannon, target);
            }
        }

        // --- The ground ---------------------------------------------------------------------------------------------------

        private void Defend(in PlayerState player, double dt)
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
                    danger.dodge = r.Left < Config.launchers.dodgeSeconds;
                    danger.dodged = SimMath.Clamp01(r.turned / Config.launchers.dodgeDeg);
                }
            }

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
                bool notices = player.flying && !player.peaceful && player.height > lowest
                    && Vec3d.Distance(t.position, player.position) < reach && Aim.Visible(player.position, t.Top);
                _rest[i] = Math.Max(0, _rest[i] - dt);
                if (launcher)
                {
                    Warn(player, i, notices && !underWay, dt);
                    danger.warning = Math.Max(danger.warning, _warning[i]);
                    danger.position = _warning[i] > 0 && !danger.incoming ? t.Top : danger.position;
                    underWay |= notices && _warning[i] > 0;
                }
                else
                {
                    Shoot(player, i, notices, dt);
                }
            }

            Danger = danger;
        }

        private void Warn(in PlayerState player, int index, bool notices, double dt)
        {
            if (!notices || _rest[index] > 0)
            {
                _warning[index] = Math.Max(0, _warning[index] - dt / Config.launchers.warnSeconds);
                return;
            }

            double slower = Targets.RadarStands(index, Island) ? 1 : Config.launchers.withoutRadar;
            _warning[index] += dt / (Config.launchers.warnSeconds * slower);
            int place = FreeRocket();
            if (_warning[index] < 1 || place < 0)
            {
                _warning[index] = Math.Min(1, _warning[index]);
                return;
            }

            _warning[index] = 0;
            _rest[index] = Config.launchers.restSeconds;
            Vec3d from = Targets[index].Top, way = player.position - from;
            double far = way.Magnitude;
            Vec3d towards = way / Math.Max(far, 1), up = (towards + new Vec3d(0, 0, -0.9)).Normalized;
            Rockets[place] = new Rocket
            {
                curve = new Curve(from, player.position, up * (0.8 * far), towards * (0.7 * far)),
                seconds = SimMath.Clamp(far / Config.launchers.pace, Config.launchers.shortest, Config.launchers.longest),
                target = index,
                atPlayer = true,
                position = from,
                heading = up,
            };
            Raise(BattleEventKind.RocketAway, from, Weapon.Missile, index);
        }

        private void Shoot(in PlayerState player, int index, bool notices, double dt)
        {
            if (!notices || _rest[index] > 0)
            {
                _burst[index] = 0;
                return;
            }

            GunConfig rules = Config.guns;
            double before = _burst[index], now = _burst[index] = before + dt;
            Vec3d from = Targets[index].Top;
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
                Raise(BattleEventKind.GunShot, from, Weapon.Cannon, index);
            }

            if (now < rules.burstSeconds)
            {
                return;
            }

            _burst[index] = 0;
            _rest[index] = rules.restSeconds * _dice.Range(0.8, 1.3);
            if (_dice.NextDouble() < (_turnRate > Turning ? rules.turning : rules.steady))
            {
                HitPlayer(player, rules.share, heavy: false);
            }
        }

        private void HitPlayer(in PlayerState player, double share, bool heavy)
        {
            AirframePart part = Hittable[(int)(_dice.NextDouble() * Hittable.Length)];
            RaiseHit(player, part, share, heavy);
            if (heavy)
            {
                RaiseHit(player, AirframePart.Fuselage, Shaken * share, true);
            }
        }

        private void RaiseHit(in PlayerState player, AirframePart part, double share, bool heavy)
        {
            int index = EventCount;
            Raise(BattleEventKind.PlayerHit, player.position, heavy ? Weapon.Missile : Weapon.Cannon);
            if (index < EventCount)
            {
                _events[index].part = part;
                _events[index].share = share;
                _events[index].heavy = heavy;
            }
        }

        private void Raise(BattleEventKind kind, in Vec3d position, Weapon weapon, int target = -1, int score = 0)
        {
            if (EventCount < MostEvents)
            {
                _events[EventCount++] = new BattleEvent { kind = kind, position = position, weapon = weapon, target = target, score = score };
            }
        }
    }
}
