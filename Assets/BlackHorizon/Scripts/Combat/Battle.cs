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
        /// <summary>Nobody bothers the player, as it is during the lesson.</summary>
        public bool peaceful;
        /// <summary>The wheels are out. Fighters go home then, and no new ones come.</summary>
        public bool landing;
        /// <summary>The brake is held. That is one way to get rid of a fighter behind.</summary>
        public bool braking;
        /// <summary>It has run out of speed. Nobody shoots at someone who has trouble enough.</summary>
        public bool falling;
        /// <summary>The view of the bomb is open, and the aircraft flies on by itself.</summary>
        public bool aiming;
        /// <summary>The button of the bomb is held: the thumb pushes the mark about inside the fence instead of steering.</summary>
        public bool marking;
        /// <summary>-1..1, how it pushes: onward and to the right.</summary>
        public double pushAhead;
        public double pushRight;
        /// <summary>0..1, how badly the nose is damaged. The ring then takes longer to fill.</summary>
        public double dazed;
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
        /// <summary>From here on it is the opponents against the player.</summary>
        GunShot,
        RocketAway,
        /// <summary>The moment has come to turn away.</summary>
        DodgeNow,
        Dodged,
        Fooled,
        PlayerHit,
        /// <summary>Fighters have come. The score says how many.</summary>
        FightersComing,
        FighterDestroyed,
        /// <summary>One that was shot down has reached the ground.</summary>
        FighterCrashed,
        /// <summary>A missile of the player went for the flares of a fighter.</summary>
        FighterFooled,
        /// <summary>A fighter passes close by.</summary>
        FlyBy,
        /// <summary>The last one of a wave is gone, and the player shot at least one of them down.</summary>
        SkyClear,
        /// <summary>The fighter behind the player could not follow any longer and flies past.</summary>
        ShakenOff,
        /// <summary>A bomb was wanted too close to the ground.</summary>
        TooLow,
        /// <summary>One that does not fight to the end has had enough and flies home.</summary>
        GaveUp,
        /// <summary>One on an errand has reached its place.</summary>
        Arrived,
        /// <summary>One of <see cref="Battle.Wards"/> was hit. The score says which, counted from 1.</summary>
        WardHit,
        /// <summary>The player wanted to shoot and is not allowed to.</summary>
        Locked,
    }

    /// <summary>What hit the player.</summary>
    public enum HitBy
    {
        Gun,
        Missile,
        FighterGun,
        /// <summary>The two aircraft have touched.</summary>
        Fighter,
    }

    public struct BattleEvent
    {
        public BattleEventKind kind;
        public Vec3d position;
        public Weapon weapon;
        /// <summary>Whom it is about, a place in <see cref="FoeList"/>, or -1.</summary>
        public int target;
        public int score;
        /// <summary>For a hit on the player: the part, and the share of its strength that is gone.</summary>
        public AirframePart part;
        public double share;
        public HitBy by;
        /// <summary>By a missile or by an aircraft, and not by a gun.</summary>
        public bool heavy;
        /// <summary>For one on an errand that has arrived: whom it wanted to reach.</summary>
        public string name;
    }

    /// <summary>What the opponents are up to, for the display.</summary>
    public struct Danger
    {
        /// <summary>0..1, how far the warning of a launcher or a fighter has run. 1 when its missile leaves.</summary>
        public double warning;
        public bool incoming;
        public Vec3d position;
        public double secondsLeft;
        /// <summary>A turn counts now, and how much of it is done, 0..1.</summary>
        public bool dodge;
        public double dodged;
        /// <summary>A fighter is behind the player, where it is, and how much has been done to shake it off, 0..1.</summary>
        public bool hunted;
        public Vec3d hunter;
        public double shaken;

        public bool Any => incoming || hunted || warning > 0;
    }

    /// <summary>
    /// The arcade fight between the player and the opponents on the ground and in the air. Buttons in, pictures and events out.
    /// Everything is settled by simple rules: inside the circle or not, ring full or not, turned in time or not, and now and then a
    /// dice. It allocates nothing after it is made. This file holds the side of the player, BattleFoes.cs that of the opponents.
    /// </summary>
    public sealed partial class Battle
    {
        public const int MostStreaks = 80;
        public const int MostRockets = 6;
        public const int MostDrops = 6;
        public const int MostSparks = 24;
        private const int MostEvents = 64;
        private const double ToFlaresSeconds = 0.9;
        /// <summary>So many of the shots miss a fighter at the rim of the circle, and none in its middle.</summary>
        private const double MissesAtTheRim = 0.75;
        /// <summary>With less of the way than this along the ground nobody can say where an aircraft is going.</summary>
        private const double Steep = 0.3;

        private readonly IGroundModel _ground;
        private readonly BattleEvent[] _events = new BattleEvent[MostEvents];
        /// <summary>How many of them everybody has had a frame to see.</summary>
        private int _told;
        private readonly double[] _expected;
        private DeterministicRandom _dice = new DeterministicRandom(1);
        private Vec3d _ahead = new Vec3d(1, 0, 0);
        /// <summary>The same seen from above. In a dive it stays as it was before.</summary>
        private Vec3d _along = new Vec3d(1, 0, 0);
        private double _turnRate;
        private double _sinceShot;
        private bool _wasFull;
        private bool _wantsMissile;
        private bool _wantsBomb;
        private bool _wantsFlares;
        private double _side = 1;

        public WeaponsConfig Config { get; }
        /// <summary>What stands on the ground or swims, what flies, and both in one list.</summary>
        public TargetSet Targets { get; }
        public FighterSet Fighters { get; }
        public FoeList Foes { get; }
        public AimCircle Aim { get; }
        /// <summary>Where the next bomb lands.</summary>
        public BombMark Mark { get; }
        /// <summary>Which of the <see cref="Drops"/> has left during the last update, or -1.</summary>
        public int JustDropped { get; private set; } = -1;
        public WeaponStock Cannon { get; }
        public WeaponStock Missiles { get; }
        public WeaponStock Bombs { get; }
        public WeaponStock Flares { get; }
        public int Score { get; private set; }
        /// <summary>In this flight so far.</summary>
        public int FightersDown { get; private set; }
        public int MissilesFooled { get; private set; }
        public int BombsLanded { get; private set; }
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
            Fighters = new FighterSet(config.fighters, ground);
            Foes = new FoeList(Targets, Fighters, config.fighters);
            Aim = new AimCircle(config, Foes, ground);
            Mark = new BombMark(config.bomb, Targets, ground);
            Cannon = new WeaponStock(config.cannon.shots, 1 / config.cannon.backPerSecond);
            Missiles = new WeaponStock(config.missile.count, config.missile.backSeconds);
            Bombs = new WeaponStock(config.bomb.count, config.bomb.backSeconds);
            Flares = new WeaponStock(config.flares.count, config.flares.backSeconds);
            _expected = new double[Foes.Count];
            _warning = new double[Foes.Count];
            _rest = new double[Foes.Count];
            _burst = new double[Foes.Count];
            _near = new bool[Fighters.Count];
            _waves = new WaveClock(config.waves);
            _level = config.Level(Difficulty.Normal);
            Reset(1);
        }

        public ref readonly BattleEvent Event(int index) => ref _events[index];

        /// <summary>A new flight: everything stands, everything is loaded, nothing is in the air.</summary>
        public void Reset(ulong seed)
        {
            _dice = new DeterministicRandom(seed);
            Targets.Reset(_ground);
            Aim.Reset();
            Mark.Reset();
            FillUp();
            Score = FightersDown = MissilesFooled = BombsLanded = EventCount = _told = 0;
            Danger = default;
            Array.Clear(Streaks, 0, Streaks.Length);
            Array.Clear(Rockets, 0, Rockets.Length);
            Array.Clear(Drops, 0, Drops.Length);
            Array.Clear(Sparks, 0, Sparks.Length);
            ResetFoes();
            for (int i = 0; i < Rockets.Length; i++)
            {
                Rockets[i].gone = 100;
            }

            _turnRate = _sinceShot = 0;
            _wasFull = _wantsMissile = _wantsBomb = _wantsFlares = false;
            _player = default;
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
            KeepLateEvents();
            JustDropped = -1;
            if (dt <= 0)
            {
                _told = EventCount;
                return;
            }

            Targets.Update(dt);
            FollowPath(player, dt);
            SendWaves(player, dt);
            MoveFighters(player, dt);
            Missiles.Update(dt);
            Bombs.Update(dt);
            Flares.Update(dt);
            CountExpected();
            Aim.Update(player, _ahead, _expected, Missiles.Left > 0, dt);
            Mark.Update(player, _along, _expected, Bombs.Left > 0, dt);
            if (Aim.Full && !_wasFull)
            {
                Raise(BattleEventKind.RingFull, Foes.Middle(Aim.Target), Weapon.Missile, Aim.Target);
            }

            _wasFull = Aim.Full;
            AnswerButtons(player);
            FireCannon(player, dt);
            MoveStreaks(player, dt);
            MoveDrops(dt);
            MoveSparks(dt);
            MoveRockets(player, dt);
            LetFoesShoot(player, dt);
            _told = EventCount;
        }

        // What a story has caused since the last frame has not been told to anybody yet.
        private void KeepLateEvents()
        {
            int late = 0;
            for (int i = _told; i < EventCount; i++)
            {
                _events[late++] = _events[i];
            }

            EventCount = late;
        }

        private void FollowPath(in PlayerState player, double dt)
        {
            Vec3d ahead = player.velocity.Magnitude > 30 ? player.velocity.Normalized : player.attitude.Rotate(new Vec3d(1, 0, 0));
            double turned = Math.Acos(SimMath.Clamp(Vec3d.Dot(ahead, _ahead), -1, 1)) * SimMath.Rad2Deg;
            _ahead = ahead;
            _along = ahead.x * ahead.x + ahead.y * ahead.y > Steep * Steep ? Flat(ahead) : _along;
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

            foreach (Drop d in Drops)
            {
                if (d.Live && d.target >= 0)
                {
                    _expected[d.target] += Config.bomb.damage;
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

            if (Locked && (missile || bomb))
            {
                Raise(BattleEventKind.Locked, player.position, missile ? Weapon.Missile : Weapon.Bomb);
                missile = bomb = false;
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
            Vec3d from = player.position + player.attitude.Rotate(new Vec3d(0.5, 2.4 * _side, 0.6)), to = Foes.Middle(Aim.Target);
            Vec3d way = to - from;
            double far = way.Magnitude, seconds = SimMath.Clamp(far / Config.missile.pace, Config.missile.shortest, Config.missile.longest);
            // It leaves faster than the aircraft and comes down on a target on the ground from above.
            Vec3d leaving = _ahead * Math.Max(0.7 * far, (player.velocity.Magnitude + 90) * seconds);
            Vec3d arriving = (way / Math.Max(far, 1) + new Vec3d(0, 0, Foes.InTheAir(Aim.Target) ? 0 : 0.3)).Normalized * (0.7 * far);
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

            if (!Mark.Shown)
            {
                Raise(BattleEventKind.TooLow, player.position, Weapon.Bomb);
                return;
            }

            for (int i = 0; i < Drops.Length; i++)
            {
                if (Drops[i].Live)
                {
                    continue;
                }

                Bombs.Take();
                Vec3d from = player.position + player.attitude.Rotate(new Vec3d(0, 0, 1.2));
                // It leaves along with the aircraft, but never so fast that it would have to turn back.
                Vec3d most = (Mark.Place - from) * (2 / Mark.Seconds);
                Vec3d leaving = _along * SimMath.Clamp(Vec3d.Dot(player.velocity, _along), 0, Math.Max(0, Vec3d.Dot(most, _along)));
                leaving.z = Math.Min(player.velocity.z, most.z);
                Drops[i] = new Drop { from = from, to = Mark.Place, leaving = leaving, seconds = Mark.Seconds, target = Mark.On };
                JustDropped = i;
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
            Scatter(tail, player.velocity, player.attitude);
            Raise(BattleEventKind.FlaresAway, tail, Weapon.Flares);
            for (int i = 0; i < Rockets.Length; i++)
            {
                ref Rocket r = ref Rockets[i];
                if (r.Live && r.atPlayer && r.fate == RocketFate.OnItsWay && (r.gentle || _dice.NextDouble() < Config.flares.chance))
                {
                    SendPast(ref r, RocketFate.Fooled, tail + new Vec3d(0, 0, 25), Math.Min(ToFlaresSeconds, r.Left));
                    MissilesFooled++;
                    Raise(BattleEventKind.Fooled, r.position, Weapon.Flares);
                }
            }
        }

        // The lights of one drop: a fan to both sides that rises a little and then falls.
        private void Scatter(in Vec3d tail, in Vec3d velocity, in Quatd attitude)
        {
            int lights = Config.flares.sparks;
            for (int i = 0; i < Sparks.Length && lights > 0; i++)
            {
                if (Sparks[i].left > 0)
                {
                    continue;
                }

                double side = lights - 0.5 * (Config.flares.sparks + 1);
                Sparks[i] = new Spark
                {
                    position = tail,
                    velocity = velocity + attitude.Rotate(new Vec3d(_dice.Range(-5, 5), 6 * side, _dice.Range(-9, 0))),
                    left = Config.flares.seconds * _dice.Range(0.85, 1.1),
                };
                lights--;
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

            if (Locked)
            {
                // Once for every time the button is pressed.
                if (_sinceShot > 0)
                {
                    Raise(BattleEventKind.Locked, player.position, Weapon.Cannon);
                }

                _sinceShot = 0;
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

                Vec3d from = player.position + player.attitude.Rotate(new Vec3d(5.2, -0.8, -0.2)), beside = Vec3d.Zero, to;
                int target = -1;
                if (Aim.CannonReaches && !(Foes.InTheAir(Aim.Target) && _dice.NextDouble() < MissesAtTheRim * Aim.Off))
                {
                    target = Aim.Target;
                    double size = 0.35 * Foes.Height(target);
                    beside = new Vec3d(_dice.Range(-size, size), _dice.Range(-size, size), _dice.Range(-size, size));
                    to = Foes.Middle(target) + beside;
                }
                else
                {
                    to = Straight(from, Aim.CannonReaches ? (Foes.Middle(Aim.Target) - from).Normalized : _ahead);
                }

                double seconds = Math.Max(0.05, Vec3d.Distance(from, to) / Config.cannon.pace);
                Show(new Streak { from = from, to = to, seconds = seconds, target = target, beside = beside });
                Raise(BattleEventKind.CannonShot, from, Weapon.Cannon, target);
            }
        }

        /// <summary>Where a shot without a target ends: on the ground ahead, or in the air when there is none.</summary>
        private Vec3d Straight(in Vec3d from, in Vec3d ahead)
        {
            const int Looks = 10;
            Vec3d wander = new Vec3d(_dice.Range(-1, 1), _dice.Range(-1, 1), _dice.Range(-1, 1)) * (Aim.CannonReaches ? 0.02 : 0.004);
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
                if (s.atPlayer || s.target >= 0)
                {
                    // It ends where the target is by then.
                    s.to = (s.atPlayer ? player.position : Foes.Middle(s.target)) + s.beside;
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
                BombsLanded++;
                Raise(BattleEventKind.Boom, d.to, Weapon.Bomb, d.target);
                for (int k = 0; k < Targets.Count && !Parcels; k++)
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
                if (r.fate == RocketFate.OnItsWay && (r.atPlayer || r.target >= 0))
                {
                    r.curve.to = r.atPlayer ? player.position : Foes.Middle(r.target);
                }

                // Slow at first and fast at the end.
                double s = Math.Min(1, r.clock / r.seconds);
                s = r.fate == RocketFate.OnItsWay ? s * (0.65 + 0.35 * s) : s;
                r.position = r.curve.At(s);
                r.heading = r.curve.Heading(s);
                if (r.fate == RocketFate.OnItsWay)
                {
                    if (r.atPlayer)
                    {
                        WatchTurn(player, ref r, dt);
                    }
                    else
                    {
                        WatchFlares(ref r, dt);
                    }
                }

                if (r.clock >= r.seconds)
                {
                    Arrive(player, ref r);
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
            bool arrives = r.fate == RocketFate.OnItsWay;
            Raise(BattleEventKind.Boom, r.position, Weapon.Missile, r.atPlayer || !arrives ? -1 : r.target);
            if (!arrives)
            {
                return;
            }

            if (r.atPlayer)
            {
                HitPlayer(player, HitBy.Missile, Config.launchers.share, player.position - r.heading * 100, r.target);
            }
            else if (r.target >= 0)
            {
                Damage(r.target, Config.missile.damage);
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
            bool fighter = Foes.InTheAir(target);
            if (!(fighter ? Fighters.Hit(Foes.Fighter(target), damage) : Targets.Hit(target, damage)))
            {
                if (fighter)
                {
                    HadEnough(Foes.Fighter(target));
                }

                return;
            }

            int score = fighter ? Config.fighters.score : Targets.Config(target).score;
            Score += score;
            Raise(fighter ? BattleEventKind.FighterDestroyed : BattleEventKind.TargetDestroyed, Foes.Middle(target), Weapon.Cannon, target, score);
            if (fighter)
            {
                FightersDown++;
                _shotDown++;
            }
            else if (Targets.Standing == 0)
            {
                Raise(BattleEventKind.AllDestroyed, Targets[target].Middle, Weapon.Cannon, target);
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
