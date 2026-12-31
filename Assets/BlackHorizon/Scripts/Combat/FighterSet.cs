using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The fighters of a flight and how they move. Each picks a goal that fits its mood and turns towards it, no tighter than the data
    /// allows. They are fast when they are behind the player and slow when they are ahead, so that they stay near, and they keep clear of
    /// the ground, of each other and of the player.
    /// </summary>
    public sealed class FighterSet
    {
        /// <summary>Never more than this in the air at once, and never more than this in a wave of a free flight. A story needs more.</summary>
        public const int Most = 6;
        public const int MostInWave = 3;

        /// <summary>The way ahead is searched for hills at these moments, seconds from now. Close by a single rock counts.</summary>
        private static readonly double[] Looks = { 0.4, 0.8, 1.3, 1.9, 2.7, 4, 6, 9 };
        /// <summary>Radians. How steeply it climbs away from the ground, and how steeply it counts on being able to.</summary>
        private const double Steepest = 42 * SimMath.Deg2Rad;
        private const double CountsOn = 20 * SimMath.Deg2Rad;
        /// <summary>Metres above the ground below which nothing lets it sink.</summary>
        private const double Least = 45;
        /// <summary>Whoever has an errand flies this much lower than the others.</summary>
        private const double ErrandLow = 0.3;
        private const double ClimbPerSecond = 26 * SimMath.Deg2Rad;
        private const double Faster = 70;
        /// <summary>No faster than this when a hill is in the way, metres per second.</summary>
        private const double Uphill = 190;
        /// <summary>Each of a wave flies this much higher than the one before it, metres.</summary>
        private const double Layer = 55;
        /// <summary>It heads for a point this far beyond its place ahead of the player, so that it does not circle around that place.</summary>
        private const double Beyond = 700;
        /// <summary>
        /// Metres. An attack from ahead is over this close to the player. From behind it keeps this distance. It flies this far to one side
        /// and above, and when it lets the player pass it keeps to a lane of its own.
        /// </summary>
        private const double TooClose = 330;
        private const double Behind = 480;
        private const double RightBehind = 380;
        private const double Beside = 75;
        private const double Above = 40;
        private const double Lane = 170;
        private const double SlipFrom = 80;
        private const double SlipSpeed = 70;
        private const double PassingSeconds = 2.6;
        /// <summary>
        /// Shaken off, it shoots past on one side until it is so far ahead of the player, which takes no longer than this. There it stays for
        /// a moment, at this distance, where everybody can hit it. It minds nothing meanwhile, and does not attack again for a while.
        /// </summary>
        private const double WellAhead = 230;
        private const double Aside = 120;
        private const double RushSeconds = 7;
        private const double AheadSeconds = 5;
        private const double InFront = 450;
        private const double Dazed = 7;
        private const double PeaceSeconds = 16;
        /// <summary>Cosine of the angle from the path of the player up to which one of them is seen, and how tight it turns outside of that.</summary>
        private const double Seen = 0.45;
        private const double UnseenDeg = 32;
        /// <summary>The same for one that is well within the picture.</summary>
        private const double InView = 0.76;
        /// <summary>After it has turned away it does not mind the circle for a while.</summary>
        private const double Calm = 4;
        /// <summary>One that leads the player somewhere flies this much to that side, radians, until the place is this near.</summary>
        private const double Leading = 7 * SimMath.Deg2Rad;
        private const double Led = 3500;
        private const double HomeAfter = 24;
        private const double HomeAt = 6500;
        private const double FallsFor = 15;
        private const double Gravity = 9.8;

        private readonly FighterConfig _config;
        private readonly IGroundModel _ground;
        private readonly Fighter[] _fighters = new Fighter[Most];

        public int Count => Most;
        public ref readonly Fighter this[int index] => ref _fighters[index];

        /// <summary>How many are in one piece.</summary>
        public int Flying
        {
            get
            {
                int n = 0;
                foreach (Fighter f in _fighters)
                {
                    n += f.Flies ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>Somebody is here and does not mean to leave.</summary>
        public bool Fighting
        {
            get
            {
                foreach (Fighter f in _fighters)
                {
                    if (f.Flies && f.mood != FighterMood.Leaving)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>One that was shaken off is on its way past the player, so there will be something to shoot at in a moment.</summary>
        public bool OneRushesPast
        {
            get
            {
                foreach (Fighter f in _fighters)
                {
                    if (f.mood == FighterMood.Overtaking && f.rushes)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>How many more there is a place for. Whoever burns and falls still needs one.</summary>
        public int Room
        {
            get
            {
                int n = 0;
                foreach (Fighter f in _fighters)
                {
                    n += f.There ? 0 : 1;
                }

                return n;
            }
        }

        /// <summary>The one that is behind the player or on its way there, or -1.</summary>
        public int Hunter
        {
            get
            {
                for (int i = 0; i < Most; i++)
                {
                    if (_fighters[i].mood == FighterMood.Hunting)
                    {
                        return i;
                    }
                }

                return -1;
            }
        }

        /// <summary>How often the ground had to push one up. Good flying needs none of it.</summary>
        public int Pushed { get; private set; }

        public FighterSet(FighterConfig config, IGroundModel ground)
        {
            _config = config;
            _ground = ground;
        }

        public void Reset()
        {
            Array.Clear(_fighters, 0, Most);
            Pushed = 0;
        }

        /// <summary>One more, at this place or as much above it as the ground asks for. False when there is no room for it.</summary>
        /// <param name="tough">Times the usual health.</param>
        /// <param name="ahead">How far ahead of the player it wants to be.</param>
        /// <param name="towards">Where a tame one leads the player.</param>
        /// <param name="eager">It means to get behind the player first of all.</param>
        public bool Add(Vec3d position, double heading, double speed, int side, double tough, bool tame, double ahead, Vec3d? towards = null, bool eager = false)
        {
            for (int i = 0; i < Most; i++)
            {
                if (_fighters[i].There)
                {
                    continue;
                }

                ref Fighter f = ref _fighters[i];
                f = new Fighter
                {
                    mood = FighterMood.Roaming, position = position, heading = heading, speed = speed, side = side, weave = i * 2.1, tame = tame, ahead = ahead,
                    health = _config.health * tough, whole = _config.health * tough, leads = towards.HasValue, place = towards ?? default, eager = eager,
                };
                f.position.z = Math.Min(position.z, -(Floor(f) + _config.lowest));
                return true;
            }

            return false;
        }

        /// <summary>For a story: what is special about the one that was added last, or about any other.</summary>
        internal ref Fighter Special(int index) => ref _fighters[index];

        /// <summary>The first free place, or -1.</summary>
        internal int Free()
        {
            for (int i = 0; i < Most; i++)
            {
                if (!_fighters[i].There)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Changes what one of them has in mind.</summary>
        /// <param name="seconds">How long it lasts, for the moods that have an end of their own.</param>
        public void Turn(int index, FighterMood mood, double seconds = 0)
        {
            ref Fighter f = ref _fighters[index];
            f.mood = mood;
            f.clock = 0;
            f.until = seconds;
        }

        /// <summary>Everybody flies home.</summary>
        public void SendHome()
        {
            for (int i = 0; i < Most; i++)
            {
                if (_fighters[i].Flies && _fighters[i].mood != FighterMood.Leaving)
                {
                    _fighters[i].chases = 0;
                    Turn(i, FighterMood.Leaving);
                }
            }
        }

        /// <summary>
        /// Whose turn it is to attack: one that is eager to, or else the nearest one, and rather one that the player is not after. -1 when
        /// nobody has time.
        /// </summary>
        /// <param name="watched">The one the player aims at, or -1.</param>
        /// <param name="shown">Only one that the player has seen ahead for so many seconds. Whoever is eager does not wait for that.</param>
        public int Next(in Vec3d player, int watched, double shown)
        {
            int best = -1;
            double nearest = double.MaxValue;
            for (int i = 0; i < Most; i++)
            {
                ref readonly Fighter f = ref _fighters[i];
                double distance = Vec3d.Distance(f.position, player) + (f.eager ? -HomeAt : i == watched ? HomeAt : 0);
                if (f.mood == FighterMood.Roaming && !f.tame && f.chases == 0 && f.peace <= 0 && (f.eager || f.shown >= shown) && distance < nearest)
                {
                    nearest = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>It means to get behind the player as soon as it may.</summary>
        public void Urge(int index) => _fighters[index].eager = true;

        /// <summary>It gets behind the player and stays there.</summary>
        /// <param name="missile">In the end it means to send a missile as well.</param>
        public void Hunt(int index, bool missile)
        {
            Turn(index, FighterMood.Hunting, _config.attackSeconds);
            ref Fighter f = ref _fighters[index];
            f.missile = missile;
            f.eager = f.behind = false;
            f.shown = f.shaken = f.sits = 0;
        }

        /// <summary>The player does something about the one behind. True when that has shaken it off.</summary>
        /// <param name="effort">What was done in this frame. Together it takes 1. Below zero it settles down again.</param>
        public bool Shake(int index, double effort)
        {
            ref Fighter f = ref _fighters[index];
            f.shaken = SimMath.Clamp01(f.shaken + effort);
            if (f.shaken < 1)
            {
                return false;
            }

            Turn(index, FighterMood.Overtaking, AheadSeconds);
            f.rushes = true;
            f.behind = false;
            f.nerves = -Dazed;
            f.peace = PeaceSeconds;
            return true;
        }

        /// <param name="missile">It means to send a missile and not a burst. Whoever comes from afar and has the player before its nose always does.</param>
        public void Attack(int index, in Vec3d player, bool missile)
        {
            Turn(index, FighterMood.Attacking, _config.attackSeconds);
            ref Fighter f = ref _fighters[index];
            Vec3d to = player - f.position;
            double far = to.Magnitude;
            f.missile = missile || far > 1.5 * _config.gunReach && Vec3d.Dot(to, f.Forward) > 0.8 * far;
            f.eager = false;
            f.shown = 0;
        }

        /// <summary>Takes health from one of them. True when that was the end of it.</summary>
        public bool Hit(int index, double damage)
        {
            ref Fighter f = ref _fighters[index];
            if (!f.Flies)
            {
                return false;
            }

            f.health = Math.Max(f.health - damage, f.givesUp * f.whole);
            if (f.health > 0)
            {
                return false;
            }

            f.health = 0;
            f.torn = f.position;
            f.tornSpeed = f.Velocity;
            // It rolls towards the side it was turning to, and its nose drops.
            f.sinking = -Math.Sin(f.climb) * f.speed;
            f.speed *= Math.Cos(f.climb);
            f.side = f.bank < 0 ? -1 : 1;
            Turn(index, FighterMood.Falling);
            return true;
        }

        /// <summary>One frame of a fighter in one piece. False when it has flown out of sight.</summary>
        /// <param name="ahead">Where the player is going, a direction of length 1.</param>
        /// <param name="along">The same seen from above. In a steep dive it is where the player was going before.</param>
        /// <param name="watched">It is in the circle of the player.</param>
        public bool Fly(int index, in PlayerState player, in Vec3d ahead, in Vec3d along, bool watched, LevelConfig level, double dt)
        {
            ref Fighter f = ref _fighters[index];
            f.clock += dt;
            f.peace -= dt;
            f.weave += 0.6 * dt;
            f.nerves = watched ? f.nerves + dt : Math.Min(f.nerves + 0.3 * dt, 0);
            if (f.mood == FighterMood.Leaving && (f.clock > HomeAfter || Vec3d.Distance(f.position, player.position) > HomeAt))
            {
                f.mood = FighterMood.Gone;
                return false;
            }

            ChangeMind(index, ref f, along, player, level);
            double pace = Math.Max(100, player.velocity.Magnitude), turn = level.turn, speed;
            Vec3d right = new Vec3d(-along.y, along.x, 0), off = f.position - player.position, goal;
            double front = Vec3d.Dot(off, along);
            // Behind the player it turns as tight as it likes, because nobody can see it there.
            bool seen = Vec3d.Dot(off, ahead) > Seen * off.Magnitude;
            double unseen = Math.Max(UnseenDeg / turn, _config.hardDeg), tight = _config.hardDeg;
            f.shown += f.mood == FighterMood.Roaming && Vec3d.Dot(off, ahead) > InView * off.Magnitude ? dt : 0;
            switch (f.mood)
            {
                case FighterMood.Attacking:
                case FighterMood.Hunting:
                    if (Vec3d.Dot(-off, f.Forward) > 0.5 * off.Magnitude)
                    {
                        // It has the player before its nose, from ahead or from behind, and flies a little to one side of the player.
                        double keeps = f.mood == FighterMood.Hunting ? RightBehind : Behind;
                        goal = player.position + right * (Beside * (Vec3d.Dot(off, right) < 0 ? -1 : 1)) + new Vec3d(0, 0, -Above);
                        speed = pace * (front > 0 ? 0.9 : SimMath.Clamp(1 + (off.Magnitude - keeps) / 700, 0.8, 1.9));
                        tight = seen ? _config.hardDeg : unseen;
                    }
                    else if (front > -0.5 * Behind)
                    {
                        // It brakes and lets the player pass, but not while the player is right behind it.
                        bool followed = front > 0 && front < 700 && (off - along * front).Magnitude < 0.6 * Lane;
                        goal = player.position + along * (front + 1200) + right * (f.side * (followed ? 4 * Lane : Lane));
                        speed = (followed ? 1.1 : 0.5) * pace;
                    }
                    else
                    {
                        goal = player.position;
                        tight = unseen;
                        speed = pace;
                    }

                    break;
                case FighterMood.Passing:
                    goal = f.position + Flat(f.Forward) * 2000 + new Vec3d(0, 0, -Above);
                    speed = pace * 1.25;
                    break;
                case FighterMood.Overtaking:
                    bool rushes = f.rushes = front < WellAhead && f.clock < RushSeconds;
                    double lane = front < 0.5 * WellAhead ? Aside * (Vec3d.Dot(off, right) < 0 ? -1 : 1) : 0;
                    goal = player.position + along * (front + (rushes ? 900 : 500)) + right * lane + new Vec3d(0, 0, -Above);
                    speed = rushes ? Math.Max(1.9 * pace, pace + 110) : pace * SimMath.Clamp(1 + (InFront - front) / 700, 0.75, 1.4);
                    f.until = rushes ? f.clock + AheadSeconds : f.until;
                    tight = seen ? _config.hardDeg : unseen;
                    break;
                case FighterMood.Breaking:
                    // A clever one swings back halfway every second time, and climbs or dives as well.
                    double swings = level.wits > 0 && f.breaks % 2 == 0 && f.clock > 0.45 * f.until ? -f.side : f.side;
                    goal = f.position + new Vec3d(-Math.Sin(f.heading), Math.Cos(f.heading), 0) * (2000 * swings)
                        + new Vec3d(0, 0, -(120 + 400 * level.wits) * Math.Sin(f.weave));
                    speed = pace * 1.05;
                    break;
                case FighterMood.Errand:
                    goal = f.place;
                    tight = _config.turnDeg;
                    speed = f.ahead;
                    break;
                case FighterMood.Leaving:
                    goal = f.position + Flat(f.position - player.position) * 4000 + new Vec3d(0, 0, -500);
                    tight = _config.turnDeg;
                    speed = Math.Max(1.5 * pace, 230);
                    break;
                default:
                    double wish = f.ahead;
                    double swing = f.side * (f.tame ? 0.05 + 0.06 * Math.Sin(f.weave) : 0.20 + 0.24 * Math.Sin(f.weave));
                    Vec3d way = f.place - player.position;
                    if (f.leads && way.x * way.x + way.y * way.y > Led * Led)
                    {
                        swing += SimMath.Clamp(SimMath.WrapPi(Math.Atan2(way.y, way.x) - Math.Atan2(along.y, along.x)), -Leading, Leading);
                    }

                    goal = player.position + (along * Math.Cos(swing) + right * Math.Sin(swing)) * (wish + Beyond);
                    goal.z = player.position.z - (f.tame ? 10 : Layer * index + 70 * Math.Sin(0.7 * f.weave));
                    // Behind the player it hurries. Ahead of its place it waits.
                    bool onCourse = Vec3d.Dot(Flat(goal - f.position), Flat(f.Forward)) > 0.8;
                    double gap = wish - front;
                    tight = seen ? _config.turnDeg : unseen;
                    speed = pace * (onCourse ? SimMath.Clamp(1 + gap / 900, 0.72, 2.2) : 1);
                    break;
            }

            bool errand = f.mood == FighterMood.Errand;
            goal.z = errand ? goal.z : KeepApart(index, f, player, goal.z);
            Steer(ref f, goal, errand ? Vec3d.Zero : SlipAside(index, f, player), tight * turn, SimMath.Clamp(speed, _config.slowest, _config.fastest), dt);
            Sit(ref f, player, along, dt);
            return true;
        }

        // Whether one that wants to be behind the player is there now, close enough to shoot.
        private void Sit(ref Fighter f, in PlayerState player, in Vec3d along, double dt)
        {
            Vec3d to = player.position - f.position;
            double far = to.Magnitude;
            f.behind = f.mood == FighterMood.Hunting && far < 1.3 * _config.gunReach && Vec3d.Dot(to, along) > 0.6 * far && Vec3d.Dot(to, f.Forward) > 0.6 * far;
            f.sits += f.behind ? dt : 0;
        }

        private void ChangeMind(int index, ref Fighter f, in Vec3d along, in PlayerState player, LevelConfig level)
        {
            bool aimedAt = f.nerves > _config.nerveSeconds / level.turn && !f.tame;
            switch (f.mood)
            {
                case FighterMood.Roaming:
                    if (aimedAt)
                    {
                        Break(index);
                    }

                    break;
                case FighterMood.Attacking:
                case FighterMood.Hunting:
                    if (aimedAt && level.wits > 0 && Vec3d.Dot(f.Forward, along) > 0)
                    {
                        // It wanted to let the player pass, but the player has stayed behind it.
                        Break(index);
                    }
                    else if (f.mood == FighterMood.Hunting ? f.sits > _config.huntSeconds || f.sits <= 0 && f.clock > f.until
                        : f.clock > f.until || Vec3d.Distance(f.position, player.position) < TooClose && FromAhead(f, player))
                    {
                        Turn(index, FighterMood.Passing, PassingSeconds);
                    }

                    break;
                case FighterMood.Overtaking:
                    if (f.clock > f.until)
                    {
                        Turn(index, FighterMood.Roaming);
                    }

                    break;
                case FighterMood.Passing:
                case FighterMood.Breaking:
                    if (f.clock > f.until)
                    {
                        f.side = -f.side;
                        f.nerves = -Calm * Math.Min(1, level.rest);
                        Turn(index, FighterMood.Roaming);
                    }

                    break;
            }
        }

        /// <summary>It turns away hard for a moment, and is calm for a while after that.</summary>
        public void Break(int index)
        {
            FighterMood mood = _fighters[index].mood;
            if (mood == FighterMood.Roaming || mood == FighterMood.Passing || mood == FighterMood.Overtaking || _fighters[index].Attacks)
            {
                Turn(index, FighterMood.Breaking, _config.breakSeconds);
                _fighters[index].breaks++;
                _fighters[index].behind = false;
            }
        }

        private static bool FromAhead(in Fighter f, in PlayerState player)
            => Vec3d.Dot(f.position - player.position, player.velocity) > 0 && Vec3d.Dot(f.Forward, player.velocity) < 0;

        // Each has a height of its own, and whoever comes close to the player goes over or under.
        private double KeepApart(int index, in Fighter f, in PlayerState player, double down)
        {
            for (int i = 0; i < Most; i++)
            {
                Vec3d to = _fighters[i].position - f.position;
                if (i != index && _fighters[i].Flies && to.SqrMagnitude < 160 * 160)
                {
                    down = f.position.z < _fighters[i].position.z || f.position.z == _fighters[i].position.z && index > i
                        ? Math.Min(down, _fighters[i].position.z - Layer)
                        : Math.Max(down, _fighters[i].position.z + Layer);
                }
            }

            Vec3d off = f.position - player.position;
            if (off.SqrMagnitude < 420 * 420 && player.flying)
            {
                down = off.z <= 0 ? Math.Min(down, player.position.z - Layer) : Math.Max(down, player.position.z + Layer);
            }

            return down;
        }

        // Right before it would touch the player or one of its own it slips aside. Only somebody who really wants to can ram it.
        private Vec3d SlipAside(int index, in Fighter f, in PlayerState player)
        {
            Vec3d aside = player.flying ? Slip(f, player.position, player.velocity) : Vec3d.Zero;
            for (int i = 0; i < Most; i++)
            {
                aside += i != index && _fighters[i].Flies ? Slip(f, _fighters[i].position, _fighters[i].Velocity) : Vec3d.Zero;
            }

            return aside;
        }

        private static Vec3d Slip(in Fighter f, in Vec3d other, in Vec3d going)
        {
            Vec3d off = f.position - other, moving = f.Velocity - going;
            double seconds = SimMath.Clamp(-Vec3d.Dot(off, moving) / Math.Max(moving.SqrMagnitude, 1), 0, 1.5);
            Vec3d miss = off + moving * seconds;
            double close = miss.Magnitude;
            return close > SlipFrom ? Vec3d.Zero
                : (close > 1 ? miss / close : new Vec3d(0, 0, -1)) * (SlipSpeed * SimMath.Clamp01(1.5 * (1 - close / SlipFrom)));
        }

        private void Steer(ref Fighter f, in Vec3d goal, in Vec3d aside, double turnDeg, double speed, double dt)
        {
            double most = turnDeg * SimMath.Deg2Rad;
            double off = SimMath.WrapPi(Math.Atan2(goal.y - f.position.y, goal.x - f.position.x) - f.heading);
            f.turning = SimMath.MoveTowards(f.turning, SimMath.Clamp(1.2 * off, -most, most), 2.2 * most * dt);
            f.heading = SimMath.WrapPi(f.heading + f.turning * dt);
            f.bank = SimMath.Damp(f.bank, SimMath.Clamp(Math.Atan(f.turning * f.speed / Gravity), -1.4, 1.4), 5, dt);
            double height = -f.position.z, floor = Floor(f);
            bool low = height < floor;
            f.speed = SimMath.MoveTowards(f.speed, low ? Math.Min(speed, Uphill) : speed, Faster * dt);
            double lowest = Lowest(f), wish = SimMath.Clamp(-goal.z, floor + lowest, Math.Max(_config.highest, floor + lowest));
            double usual = _config.climbDeg * SimMath.Deg2Rad;
            double climb = low ? Steepest : SimMath.Clamp(Math.Atan2(wish - height, 2.5 * f.speed), -usual, 1.6 * usual);
            f.climb = SimMath.MoveTowards(f.climb, climb, (low ? 2 : 1) * ClimbPerSecond * dt);
            f.position += f.Forward * (f.speed * dt) + aside * dt;

            double least = _ground.Elevation(f.position.x, f.position.y) + Least;
            if (-f.position.z < least)
            {
                f.position.z = -least;
                f.climb = Math.Max(f.climb, 0.1);
                Pushed++;
            }
        }

        // The height it has to have now to get over everything on its way by climbing, whether it goes on turning or not.
        private double Floor(in Fighter f)
        {
            double floor = _ground.Elevation(f.position.x, f.position.y), rise = Math.Tan(CountsOn);
            foreach (double seconds in Looks)
            {
                double far = f.speed * seconds;
                for (int k = 0; k < 2; k++)
                {
                    double heading = f.heading + k * 0.5 * f.turning * seconds;
                    double ground = _ground.Elevation(f.position.x + Math.Cos(heading) * far, f.position.y + Math.Sin(heading) * far);
                    floor = Math.Max(floor, ground - far * rise);
                }
            }

            return floor + 0.5 * Lowest(f);
        }

        // Whoever is on an errand has a place to get to, and that is on the ground or on the water.
        private double Lowest(in Fighter f) => (f.mood == FighterMood.Errand ? ErrandLow : 1) * _config.lowest;

        /// <summary>One frame of a fighter that was shot down. True when it has reached the ground.</summary>
        public bool Fall(int index, double dt)
        {
            ref Fighter f = ref _fighters[index];
            f.clock += dt;
            f.sinking += Gravity * dt;
            f.speed *= Math.Exp(-0.10 * dt);
            f.heading = SimMath.WrapPi(f.heading + 0.25 * f.side * dt);
            f.bank = SimMath.WrapPi(f.bank + f.side * (1.5 + Math.Min(3, f.clock)) * dt);
            f.climb = -Math.Atan2(f.sinking, Math.Max(f.speed, 1));
            f.position += f.Velocity * dt;
            double ground = _ground.Elevation(f.position.x, f.position.y);
            if (-f.position.z > ground && f.clock < FallsFor)
            {
                return false;
            }

            f.position.z = Math.Min(f.position.z, -ground);
            f.mood = FighterMood.Gone;
            return true;
        }

        private static Vec3d Flat(in Vec3d v)
        {
            double length = Math.Sqrt(v.x * v.x + v.y * v.y);
            return length < 1e-6 ? new Vec3d(1, 0, 0) : new Vec3d(v.x / length, v.y / length, 0);
        }
    }
}
