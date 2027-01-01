using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Story;

namespace BlackHorizon.Gameplay
{
    /// <summary>What somebody in a flight of the story is doing.</summary>
    public enum CastOrder
    {
        /// <summary>Stays where it is: a raft, a platform, a building.</summary>
        Still,
        /// <summary>From place to place. Somebody with a leash waits for the player.</summary>
        Route,
        /// <summary>In formation with the player or with somebody else.</summary>
        Beside,
        Circle,
        /// <summary>Goes after the fighters that are there, and stays near the player when there are none.</summary>
        Fight,
        /// <summary>Down the glide path, along the runway, and stands.</summary>
        Land,
        /// <summary>Flies away, and is gone once nobody can see it any more.</summary>
        Leave,
        Fall,
    }

    /// <summary>One aircraft, ship or thing that belongs to the story and not to the fight.</summary>
    public struct CastMember
    {
        public string id;
        /// <summary>Who sits in it, or nothing. It is the person of the same name.</summary>
        public Person who;
        public bool there;
        public CombatModel model;
        public Vec3d position;
        public Vec3d velocity;
        public double heading;
        public double climb;
        public double bank;
        public CastOrder order;
        /// <summary>With whom it flies in formation: another member, or -1 for the player. Metres ahead, to the right and above.</summary>
        public int mate;
        public Vec3d beside;
        /// <summary>The next of its places, and how many it has.</summary>
        public int stop;
        public int stops;
        /// <summary>Metres per second on its way.</summary>
        public double pace;
        /// <summary>It stays this far ahead of the player, metres, whatever the player's speed. 0: it minds nobody.</summary>
        public double leash;
        public Vec3d middle;
        public double radius;
        /// <summary>1 whole, 0 lost.</summary>
        public double health;
        /// <summary>The player has to look after it: its health is shown.</summary>
        public bool guarded;
        /// <summary>One of <see cref="Battle.Wards"/>, counted from 1, or 0.</summary>
        public int ward;
        /// <summary>Its name is shown.</summary>
        public bool named;
        /// <summary>It is only there on the displays, and it is gone as soon as somebody comes to look.</summary>
        public bool ghost;
        /// <summary>0..1, how badly it smokes.</summary>
        public double smoke;
        /// <summary>What burns on it: a fire of <see cref="Effects.CombatEffects"/>, or 0.</summary>
        public int fire;
        /// <summary>Its lights are switched off.</summary>
        public bool dark;
        /// <summary>A searchlight burns in its nose, which is seen from very far away.</summary>
        public bool bright;
        /// <summary>It has come to the last of its places, or it stands on the runway.</summary>
        public bool arrived;
        /// <summary>It lands coming from the east, because it is quicker at that end of the runway.</summary>
        public bool westward;
        public double turning;
        public double speed;
        public double clock;

        /// <summary>A ship stays on the water and does not lean into a turn.</summary>
        public bool Swims => model == CombatModel.Ferry || model == CombatModel.Boat || model == CombatModel.BoatWreck || model == CombatModel.Raft;
        /// <summary>It cannot turn like a fighter.</summary>
        public bool Heavy => model == CombatModel.Drover || Swims;
        public bool Flies => there && !ghost && !Swims && order != CastOrder.Still && order != CastOrder.Fall && !(order == CastOrder.Land && arrived);
        public Vec3d Forward => new Vec3d(Math.Cos(heading) * Math.Cos(climb), Math.Sin(heading) * Math.Cos(climb), -Math.Sin(climb));
        /// <summary>Where it burns when it burns: on the deck of a ship, and behind the middle of an aircraft.</summary>
        public Vec3d Deck => Swims ? position - Forward * 9 + new Vec3d(0, 0, -0.7 * CastWalls.Height(model)) : position - Forward * (Heavy ? 8 : 6);
    }

    /// <summary>Where the player is and goes, as far as it matters to the others.</summary>
    public struct Company
    {
        public Vec3d position;
        public Vec3d velocity;
        /// <summary>Radians from north, along the flight path.</summary>
        public double heading;
        public double bank;
        public bool flying;
    }

    /// <summary>
    /// Everybody in a flight of the story besides the player and the opponents. They are actors on a stage: each has one order at a time and
    /// moves towards its goal no faster than its kind allows. Nobody here can crash by accident, and nobody shoots by any rules of physics.
    /// </summary>
    public sealed class MissionCast
    {
        public const int Most = 14;
        public const int MostStops = 8;
        private const double Gravity = SimMath.StandardGravity;
        private const double TurnDeg = 13;
        private const double HeavyTurnDeg = 5;
        private const double ShipTurnDeg = 3;
        private const double ClimbDeg = 15;
        private const double HeavyClimbDeg = 7;
        private const double Slowest = 78;
        private const double Fastest = 330;
        private const double Faster = 28;
        /// <summary>Metres above the ground, and above what lies ahead.</summary>
        private const double Above = 70;
        private const double HeavyAbove = 120;
        /// <summary>A place counts as reached within this distance, metres.</summary>
        private const double There = 420;
        /// <summary>Whoever leads waits at a place until the player is this near.</summary>
        private const double WaitsFor = 3800;
        /// <summary>In formation: how eagerly a gap is closed, 1/s, and how fast at most, m/s.</summary>
        private const double Closes = 0.8;
        private const double Catches = 95;
        private const double GoneAt = 9000;
        /// <summary>A member of the fight flies this far behind the one it is after, and helps this often, seconds.</summary>
        private const double Trails = 420;
        private const double HelpsEvery = 9;
        private const double HelpsWithin = 1700;
        /// <summary>Share of the health of a fighter that such help takes.</summary>
        private const double Helps = 0.4;
        /// <summary>A ghost is seen through at this distance, metres.</summary>
        private const double SeenThrough = 750;

        private readonly CastMember[] _members = new CastMember[Most];
        private readonly Vec3d[] _stops = new Vec3d[Most * MostStops];

        public ref readonly CastMember this[int index] => ref _members[index];

        /// <summary>One of the cast hit the ground or the water in the last frame, or -1.</summary>
        public int Down { get; private set; } = -1;
        /// <summary>A ghost that the player has just seen through, or -1.</summary>
        public int Vanished { get; private set; } = -1;
        /// <summary>Metres from the sea to the top of the highest thing that one can fly into, or 0.</summary>
        internal double Tallest { get; private set; }

        internal ref CastMember Member(int index) => ref _members[index];

        internal void Clear()
        {
            Array.Clear(_members, 0, Most);
            Down = Vanished = -1;
            Tallest = 0;
        }

        internal void CopyFrom(MissionCast other)
        {
            Array.Copy(other._members, _members, Most);
            Array.Copy(other._stops, _stops, _stops.Length);
            Down = Vanished = -1;
        }

        /// <summary>The place of somebody in the list, or -1. Who has gone keeps the place, so that a flight can still ask about them.</summary>
        public int Find(string id)
        {
            for (int i = 0; i < Most && id != null; i++)
            {
                if (_members[i].id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Puts somebody on the stage, or puts them somewhere else. Returns the place in the list, or -1 when the stage is full.</summary>
        internal int Add(string id, Person who, CombatModel model, in Vec3d position, double heading, double speed)
        {
            int index = Find(id);
            for (int i = 0; i < Most && index < 0; i++)
            {
                index = _members[i].id == null ? i : -1;
            }

            if (index < 0)
            {
                return -1;
            }

            _members[index] = new CastMember
            {
                id = id, who = who, there = true, model = model, position = position, heading = heading, speed = speed, health = 1, named = who != null,
                order = CastOrder.Still, mate = -1, velocity = new Vec3d(Math.Cos(heading), Math.Sin(heading), 0) * speed,
            };
            return index;
        }

        internal void Send(int index, Vec3d[] places, double pace, double leash)
        {
            ref CastMember m = ref _members[index];
            m.order = CastOrder.Route;
            m.stop = 0;
            m.stops = Math.Min(places.Length, MostStops);
            m.pace = pace;
            m.leash = leash;
            m.arrived = false;
            m.clock = 0;
            for (int i = 0; i < m.stops; i++)
            {
                _stops[index * MostStops + i] = places[i];
            }
        }

        internal void Order(int index, CastOrder order)
        {
            ref CastMember m = ref _members[index];
            m.order = order;
            m.clock = 0;
            m.arrived = false;
            m.westward = order == CastOrder.Land && Way(m, -1) < Way(m, 1);
        }

        /// <summary>Takes health from somebody. True when that was the last of it.</summary>
        internal bool Hurt(int index, double share)
        {
            ref CastMember m = ref _members[index];
            if (!m.there || m.health <= 0)
            {
                return false;
            }

            m.health = Math.Max(0, m.health - share);
            m.smoke = Math.Max(m.smoke, SimMath.Clamp01(1.25 * (0.8 - m.health)));
            return m.health <= 0;
        }

        /// <summary>Adds what an aircraft could fly into around a place: a platform, a runway on piles, a ship.</summary>
        internal void Gather(double north, double east, double reach, ObstacleList into)
        {
            for (int i = 0; i < Most && Tallest > 0; i++)
            {
                if (_members[i].there && !_members[i].ghost)
                {
                    CastWalls.Gather(_members[i], north, east, reach, into);
                }
            }
        }

        internal void Update(in Company you, IGroundModel ground, Battle battle, double dt)
        {
            Down = Vanished = -1;
            Tallest = 0;
            for (int i = 0; i < Most; i++)
            {
                ref CastMember m = ref _members[i];
                if (!m.there)
                {
                    continue;
                }

                Tallest = Math.Max(Tallest, CastWalls.Height(m.model));
                m.clock += dt;
                if (m.ghost && you.flying && Vec3d.Distance(m.position, you.position) < SeenThrough)
                {
                    m.there = false;
                    Vanished = i;
                    continue;
                }

                switch (m.order)
                {
                    case CastOrder.Still:
                        m.velocity = Vec3d.Zero;
                        break;
                    case CastOrder.Route:
                        Travel(i, ref m, you, ground, dt);
                        break;
                    case CastOrder.Beside:
                        Join(ref m, you, m.beside, ground, dt);
                        break;
                    case CastOrder.Circle:
                        Round(ref m, you, ground, dt);
                        break;
                    case CastOrder.Fight:
                        Help(ref m, you, ground, battle, dt);
                        break;
                    case CastOrder.Land:
                        Land(ref m, ground, dt);
                        break;
                    case CastOrder.Leave:
                        Steer(ref m, m.position + new Vec3d(Math.Cos(m.heading), Math.Sin(m.heading), 0) * 3000 + new Vec3d(0, 0, m.Swims ? 0 : -500),
                            m.Swims ? m.speed : Math.Max(m.pace, m.Heavy ? 140 : 280), ground, dt);
                        m.there = Vec3d.Distance(m.position, you.position) < GoneAt;
                        break;
                    case CastOrder.Fall:
                        if (Drop(ref m, ground, dt))
                        {
                            Down = i;
                        }

                        break;
                }

                if (battle != null && m.ward > 0)
                {
                    ref Ward ward = ref battle.Wards[m.ward - 1];
                    ward.there = m.there && m.health > 0;
                    ward.position = m.position;
                    ward.velocity = m.velocity;
                }
            }
        }

        private void Travel(int index, ref CastMember m, in Company you, IGroundModel ground, double dt)
        {
            Vec3d goal = _stops[index * MostStops + Math.Min(m.stop, m.stops - 1)], to = goal - m.position;
            double far = Math.Sqrt(to.x * to.x + to.y * to.y), away = Vec3d.Distance(m.position, you.position);
            bool waits = m.leash > 0 && away > WaitsFor;
            if (far < (m.Swims ? 60 : There))
            {
                if (m.stop < m.stops - 1)
                {
                    m.stop += waits ? 0 : 1;
                }
                else
                {
                    m.arrived = true;
                    m.order = m.Swims ? CastOrder.Still : CastOrder.Circle;
                    m.middle = goal;
                    m.radius = m.Heavy ? 1600 : 1100;
                }
            }

            double speed = m.pace;
            if (m.leash > 0)
            {
                // Ahead of the player, measured along its own way: the player only has to steer.
                double lead = Vec3d.Dot(m.position - you.position, new Vec3d(Math.Cos(m.heading), Math.Sin(m.heading), 0));
                double going = Math.Sqrt(you.velocity.x * you.velocity.x + you.velocity.y * you.velocity.y);
                speed = waits ? Slowest : SimMath.Clamp(going + (m.leash - lead) * 0.14, Slowest, Fastest);
            }

            Steer(ref m, goal, speed, ground, dt, straight: true);
        }

        private void Join(ref CastMember m, in Company you, in Vec3d beside, IGroundModel ground, double dt)
        {
            Vec3d at = you.position, going = you.velocity;
            double course = you.heading, lean = you.bank;
            if (m.mate >= 0)
            {
                ref readonly CastMember mate = ref _members[m.mate];
                at = mate.position;
                going = mate.velocity;
                course = mate.heading;
                lean = mate.bank;
            }

            double c = Math.Cos(course), s = Math.Sin(course);
            Vec3d want = at + new Vec3d(c * beside.x - s * beside.y, s * beside.x + c * beside.y, -beside.z);
            want.z = Math.Min(want.z, -(ground.Elevation(want.x, want.y) + 20));
            Vec3d gap = (want - m.position) * Closes;
            double fast = gap.Magnitude;
            gap = fast > Catches ? gap * (Catches / fast) : gap;
            m.velocity = Vec3d.Lerp(m.velocity, going + gap, 1 - Math.Exp(-2.4 * dt));
            m.position += m.velocity * dt;
            m.position.z = Math.Min(m.position.z, -(ground.Elevation(m.position.x, m.position.y) + 12));
            Pose(ref m, lean, dt);
        }

        // In formation it is moved, and its pose follows from that.
        private static void Pose(ref CastMember m, double lean, double dt)
        {
            double flat = Math.Sqrt(m.velocity.x * m.velocity.x + m.velocity.y * m.velocity.y);
            m.speed = m.velocity.Magnitude;
            if (flat > 25)
            {
                double heading = Math.Atan2(m.velocity.y, m.velocity.x), turned = SimMath.WrapPi(heading - m.heading);
                m.turning = dt > 0 ? SimMath.Damp(m.turning, SimMath.Clamp(turned / dt, -0.5, 0.5), 4, dt) : m.turning;
                m.heading = heading;
                m.climb = SimMath.Damp(m.climb, Math.Atan2(-m.velocity.z, flat), 6, dt);
            }

            double own = SimMath.Clamp(Math.Atan(m.turning * m.speed / Gravity), -1.2, 1.2);
            m.bank = SimMath.Damp(m.bank, SimMath.Clamp(0.65 * SimMath.WrapPi(lean) + 0.35 * own, -1.3, 1.3), 3.5, dt);
        }

        private void Round(ref CastMember m, in Company you, IGroundModel ground, double dt)
        {
            Vec3d off = m.position - m.middle;
            double angle = Math.Atan2(off.y, off.x) + 0.6;
            Vec3d goal = m.middle + new Vec3d(Math.Cos(angle), Math.Sin(angle), 0) * Math.Max(200, m.radius);
            double going = you.velocity.Magnitude;
            Steer(ref m, goal, m.leash > 0 && going > Slowest ? SimMath.Clamp(going, Slowest, 190) : m.pace > 0 ? m.pace : 130, ground, dt);
        }

        private void Help(ref CastMember m, in Company you, IGroundModel ground, Battle battle, double dt)
        {
            int nearest = -1;
            double best = double.MaxValue;
            for (int i = 0; battle != null && i < FighterSet.Most; i++)
            {
                double far = Vec3d.Distance(battle.Fighters[i].position, m.position);
                if (battle.Fighters[i].Flies && battle.Fighters[i].mood != FighterMood.Leaving && far < best)
                {
                    nearest = i;
                    best = far;
                }
            }

            if (nearest < 0)
            {
                Join(ref m, you, m.beside, ground, dt);
                m.clock = Math.Min(m.clock, HelpsEvery - 3);
                return;
            }

            Fighter f = battle.Fighters[nearest];
            Steer(ref m, f.position - f.Forward * Trails + new Vec3d(0, 0, -35), SimMath.Clamp(f.speed + (best - Trails) * 0.2, Slowest, Fastest), ground, dt);
            if (m.clock > HelpsEvery && best < HelpsWithin)
            {
                m.clock = 0;
                battle.Assist(nearest, m.position + m.Forward * 9, Helps * f.whole);
            }
        }

        /// <summary>Metres from the middle of the runway, along it: where they touch it, and where they line up if they have to begin anew.</summary>
        private const double Touch = -1200, Gate = Touch - 4600;

        // So much way is needed to get to the middle from so far aside.
        private static double Needed(double aside) => 300 + (aside > 550 ? 2 * aside - 276 : 1100 * Math.Log(Math.Max(1, aside / 260)));

        private static double Off(in CastMember m, double side) => Math.Abs(SimMath.WrapPi(m.heading - side * 0.5 * Math.PI));

        // About how far it has to fly until it touches the runway on its way to the east (side 1) or to the west (-1).
        private static double Way(in CastMember m, double side)
        {
            double along = side * m.position.y, aside = m.position.x;
            return Touch - along > Needed(Math.Abs(aside)) && Off(m, side) < 1.3
                ? Touch - along
                : Touch - Gate + Math.Sqrt((along - Gate) * (along - Gate) + aside * aside);
        }

        // Along the runway: down the glide path, a touch, and slower and slower.
        private void Land(ref CastMember m, IGroundModel ground, double dt)
        {
            const double Threshold = -1500, Slope = 0.0524, Stand = 1050;
            double side = m.westward ? -1 : 1, along = side * m.position.y, up = -m.position.z, field = ground.Elevation(0, 0);
            if (up < field + 3.2 && along > Threshold && along < Stand + 400)
            {
                m.speed = Math.Max(0, m.speed - (along > Stand - 250 ? 12 : 4.2) * dt);
                m.heading = side * 0.5 * Math.PI;
                m.climb = m.bank = 0;
                m.position.x = SimMath.Damp(m.position.x, 0, 1, dt);
                m.position.y += side * m.speed * dt;
                m.position.z = -(field + 2.1);
                m.velocity = new Vec3d(0, side * m.speed, 0);
                m.arrived |= m.speed < 1;
                return;
            }

            // Whoever is too close already begins once more from further out.
            double before = Touch - along, aside = Math.Abs(m.position.x), off = Off(m, side);
            bool lined = aside < 260 && before > -1200 && off < 0.7, joins = before > Needed(aside) && off < 1.3;
            Vec3d goal = lined ? new Vec3d(0, side * (along + 900), -(field + 1.5 + Slope * Math.Max(0, before - 900)))
                : joins ? new Vec3d(0, side * (along + Math.Max(1100, 2 * aside)), -(field + 40 + Slope * before))
                : new Vec3d(0, side * Gate, -(field + 270));
            Steer(ref m, goal, lined ? 72 : joins ? 95 : 120, null, dt);
            if (lined)
            {
                // The last bit has to fit.
                m.position.z = SimMath.Damp(m.position.z, -(field + 2.1 + Slope * Math.Max(0, before)), 0.9, dt);
                m.position.x = SimMath.Damp(m.position.x, 0, 0.35, dt);
            }
        }

        private static bool Drop(ref CastMember m, IGroundModel ground, double dt)
        {
            m.velocity += new Vec3d(0, 0, 6.5) * dt;
            m.velocity.x *= Math.Exp(-0.08 * dt);
            m.velocity.y *= Math.Exp(-0.08 * dt);
            m.position += m.velocity * dt;
            m.bank = SimMath.WrapPi(m.bank + (m.Heavy ? 0.35 : 1.6) * dt);
            m.heading = SimMath.WrapPi(m.heading + 0.12 * dt);
            m.climb = Math.Atan2(-m.velocity.z, Math.Max(1, Math.Sqrt(m.velocity.x * m.velocity.x + m.velocity.y * m.velocity.y)));
            m.smoke = 1;
            double least = ground.Elevation(m.position.x, m.position.y);
            if (-m.position.z > least)
            {
                return false;
            }

            m.position.z = -least;
            m.there = false;
            return true;
        }

        /// <param name="ground">What to stay clear of, or nothing.</param>
        /// <param name="straight">Only what lies between it and its goal is in the way. That keeps it low where a valley turns.</param>
        private static void Steer(ref CastMember m, in Vec3d goal, double speed, IGroundModel ground, double dt, bool straight = false)
        {
            double most = (m.Swims ? ShipTurnDeg : m.Heavy ? HeavyTurnDeg : TurnDeg) * SimMath.Deg2Rad;
            double off = SimMath.WrapPi(Math.Atan2(goal.y - m.position.y, goal.x - m.position.x) - m.heading);
            m.turning = SimMath.MoveTowards(m.turning, SimMath.Clamp(0.9 * off, -most, most), 1.6 * most * dt);
            m.heading = SimMath.WrapPi(m.heading + m.turning * dt);
            m.speed = SimMath.MoveTowards(m.speed, speed, (m.Swims ? 2 : Faster) * dt);
            if (m.Swims)
            {
                m.bank = m.climb = 0;
                m.velocity = m.Forward * m.speed;
                m.position += m.velocity * dt;
                m.position.z = 0;
                return;
            }

            m.bank = SimMath.Damp(m.bank, SimMath.Clamp(Math.Atan(m.turning * m.speed / Gravity), -1.25, 1.25), 3.2, dt);
            double height = -m.position.z, least = m.Heavy ? HeavyAbove : Above, floor = ground == null ? 0 : Floor(m, goal, straight, ground) + least;
            double usual = (m.Heavy ? HeavyClimbDeg : ClimbDeg) * SimMath.Deg2Rad;
            double wish = Math.Max(-goal.z, floor);
            double climb = height < floor - 0.4 * least ? 1.7 * usual : SimMath.Clamp(Math.Atan2(wish - height, 3.2 * Math.Max(m.speed, 40)), -usual, usual);
            m.climb = SimMath.MoveTowards(m.climb, climb, 0.30 * dt);
            m.velocity = m.Forward * m.speed;
            m.position += m.velocity * dt;
            double under = ground == null ? 0 : ground.Elevation(m.position.x, m.position.y) + 25;
            if (-m.position.z < under)
            {
                m.position.z = -under;
                m.climb = Math.Max(m.climb, 0.08);
            }
        }

        // The highest ground on the next stretch of its way, less what it can still climb until then.
        private static double Floor(in CastMember m, in Vec3d goal, bool straight, IGroundModel ground)
        {
            double floor = ground.Elevation(m.position.x, m.position.y), left = double.MaxValue, course = 0;
            if (straight)
            {
                Vec3d to = goal - m.position;
                left = Math.Sqrt(to.x * to.x + to.y * to.y);
                course = Math.Atan2(to.y, to.x);
            }

            for (int i = 1; i <= 5; i++)
            {
                double far = Math.Min(left, Math.Max(m.speed, 60) * 2.4 * i), heading = straight ? course : m.heading + 0.5 * m.turning * 2.4 * i;
                double there = ground.Elevation(m.position.x + Math.Cos(heading) * far, m.position.y + Math.Sin(heading) * far);
                floor = Math.Max(floor, there - 0.14 * far);
            }

            return floor;
        }
    }
}
