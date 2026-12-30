using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    /// <summary>A part of a broken aircraft on its own way, drawn as the whole model with nothing but these parts visible.</summary>
    public struct DebrisPiece
    {
        /// <summary>Counts up, so that whoever draws it notices a new piece in a place that is used again. Zero: nothing here.</summary>
        public int id;
        /// <summary>One bit per <see cref="AirframePart"/>.</summary>
        public uint parts;
        /// <summary>How its moving parts stood when it came off.</summary>
        public AirframePose pose;
        /// <summary>Where the centre of gravity of the whole aircraft would be, which is the origin of the model.</summary>
        public Vec3d position;
        public Quatd attitude;
        public Vec3d velocity;
        /// <summary>The middle of the piece itself.</summary>
        public Vec3d centre;
        /// <summary>Seconds that it goes on burning.</summary>
        public double fire;
        /// <summary>0 as painted to 1 black.</summary>
        public double scorch;
    }

    /// <summary>A piece came down on something, for dust, water and a sound.</summary>
    public struct DebrisHit
    {
        public Vec3d position;
        public Vec3d velocity;
        /// <summary>How fast it came down on it, m/s, and what it weighs.</summary>
        public double closing;
        public double massKg;
        public bool water;
    }

    /// <summary>
    /// The pieces of broken aircraft: they fly, bounce, slide, come to rest, or splash and sink. A fixed number of bodies with
    /// plain rigid body physics, much coarser than that of an aircraft. Never allocates after construction.
    /// </summary>
    public sealed class DebrisField
    {
        public const int Capacity = 24;
        private const int MostPoints = 40;
        private const double StepSize = 1.0 / 90;
        private const int MostSteps = 9;
        /// <summary>Metres under water from which nothing of a piece can be seen.</summary>
        private const double OutOfSight = 10;
        private const double Bounce = 0.35;
        private const double Friction = 0.62;
        /// <summary>A blow harder than this, m/s, bends more metal than it throws back.</summary>
        private const double SoftBlow = 6;
        /// <summary>Slower than this for a while, m/s, a piece lies still.</summary>
        private const double Still = 0.6;

        private sealed class Body
        {
            public DebrisPiece piece;
            public double mass;
            /// <summary>One over the moments of inertia about the body axes.</summary>
            public Vec3d ease;
            /// <summary>Middle of the piece in the axes of the aircraft it comes from.</summary>
            public Vec3d middle;
            public Vec3d at;
            public Vec3d spin;
            public double drag;
            /// <summary>Seconds that it stays afloat.</summary>
            public double floats;
            public double still;
            public double sinceHit;
            public bool asleep;
            public bool wet;
            public Vec3d along;
            public double reach;
            public readonly Vec3d[] points = new Vec3d[MostPoints];
            public int count;
        }

        private readonly Body[] _bodies = new Body[Capacity];
        private readonly ObstacleList _near = new ObstacleList();
        private readonly DeterministicRandom _random = new DeterministicRandom(4177);
        private int _lastId;

        /// <summary>What stands in the way besides the ground.</summary>
        public IObstacles Obstacles { get; set; }
        public event Action<DebrisHit> Hit;

        public DebrisField()
        {
            for (int i = 0; i < Capacity; i++)
            {
                _bodies[i] = new Body();
            }
        }

        /// <summary>One of the <see cref="Capacity"/> places. Only those with an id hold a piece.</summary>
        public ref readonly DebrisPiece this[int index] => ref _bodies[index].piece;

        public void Clear()
        {
            foreach (Body body in _bodies)
            {
                body.piece = default;
            }
        }

        private double Random(double most) => (2 * _random.NextDouble() - 1) * most;

        public Vec3d Scatter(double most) => new Vec3d(Random(most), Random(most), Random(most));

        /// <summary>Lets go of some parts of an aircraft.</summary>
        /// <param name="velocity">Of the piece, m/s in world axes.</param>
        /// <param name="spin">Radians per second about the axes of the aircraft.</param>
        /// <param name="fire">Seconds that it burns.</param>
        /// <returns>The id of the piece, or zero for no parts.</returns>
        public int Throw(AircraftConfig aircraft, uint parts, in AirframePose pose, in Vec3d position, in Quatd attitude,
            in Vec3d velocity, in Vec3d spin, double fire, double floats)
        {
            Body b = _bodies[FreePlace()];
            b.count = 0;
            b.mass = 0;
            b.along = b.middle = Vec3d.Zero;
            foreach (PartConfig part in aircraft.parts)
            {
                uint bit = AirframeDamage.Bit(AirframeDamage.Parse(part.part));
                if ((parts & bit) != 0)
                {
                    b.mass += part.massKg;
                    b.middle += (part.from + part.to) * (0.5 * part.massKg);
                    // A panel that is still in its place touches nothing before the wing does.
                    if (b.count == 0 || (bit & AirframeDamage.Panels) == 0)
                    {
                        AddPoints(b, part);
                    }
                }
            }

            if (b.count == 0)
            {
                b.piece = default;
                return 0;
            }

            b.middle /= b.mass;
            Settle(b);
            b.at = position + attitude.Rotate(b.middle);
            b.spin = spin;
            b.floats = floats;
            b.still = 0;
            b.sinceHit = 1;
            b.asleep = b.wet = false;
            b.piece = new DebrisPiece
            {
                id = ++_lastId, parts = parts, pose = pose, position = position, attitude = attitude, velocity = velocity, centre = b.at, fire = fire,
            };
            return _lastId;
        }

        /// <summary>The piece with this id, if it still exists.</summary>
        public bool TryFind(int id, out DebrisPiece piece)
        {
            foreach (Body body in _bodies)
            {
                if (id != 0 && body.piece.id == id)
                {
                    piece = body.piece;
                    return true;
                }
            }

            piece = default;
            return false;
        }

        // An empty place, or that of the oldest piece that lies still, or simply the oldest.
        private int FreePlace()
        {
            int best = 0;
            long least = long.MaxValue;
            for (int i = 0; i < Capacity; i++)
            {
                Body b = _bodies[i];
                long rank = b.piece.id == 0 ? -1 : b.piece.id + (b.asleep ? 0L : 1L << 32);
                if (rank < least)
                {
                    least = rank;
                    best = i;
                }
            }

            return best;
        }

        // The corners of a part, which is a bar with a width and a height.
        private static void AddPoints(Body b, PartConfig part)
        {
            Vec3d along = part.to - part.from;
            double length = along.Magnitude;
            Vec3d direction = length > 1e-6 ? along / length : new Vec3d(1, 0, 0);
            Vec3d wide = Vec3d.Cross(direction, new Vec3d(0, 0, 1));
            // An upright part is wide fore and aft.
            wide = (wide.Magnitude > 0.65 ? wide.Normalized : new Vec3d(1, 0, 0)) * part.halfWidth;
            Vec3d high = new Vec3d(0, 0, part.halfHeight);
            if (length > b.along.Magnitude)
            {
                b.along = along;
            }

            for (int i = 0; i < 4 && b.count + 2 <= MostPoints; i++)
            {
                Vec3d corner = (i < 2 ? part.from : part.to) + ((i & 1) == 0 ? wide : wide * -1);
                if (part.halfHeight > 0.3)
                {
                    b.points[b.count++] = corner + high;
                    b.points[b.count++] = corner - high;
                }
                else
                {
                    b.points[b.count++] = corner;
                }
            }
        }

        // Points about the middle, and the inertia of a box of that size.
        private static void Settle(Body b)
        {
            Vec3d low = b.points[0], high = b.points[0];
            for (int i = 0; i < b.count; i++)
            {
                ref Vec3d p = ref b.points[i];
                low = new Vec3d(Math.Min(low.x, p.x), Math.Min(low.y, p.y), Math.Min(low.z, p.z));
                high = new Vec3d(Math.Max(high.x, p.x), Math.Max(high.y, p.y), Math.Max(high.z, p.z));
                p -= b.middle;
            }

            Vec3d size = high - low + new Vec3d(0.15, 0.15, 0.15);
            double twelfth = b.mass / 12;
            b.ease = new Vec3d(1 / (twelfth * (size.y * size.y + size.z * size.z)), 1 / (twelfth * (size.x * size.x + size.z * size.z)),
                1 / (twelfth * (size.x * size.x + size.y * size.y)));
            // Half the density of the air times its mean face, for a piece that tumbles.
            b.drag = 0.6 * 0.3 * (size.x * size.y + size.y * size.z + size.x * size.z) / b.mass;
            b.reach = 0.5 * size.Magnitude;
        }

        public void Update(IGroundModel ground, in Vec3d wind, double dt)
        {
            int steps = Math.Min(MostSteps, (int)Math.Ceiling(dt / StepSize));
            if (steps <= 0)
            {
                return;
            }

            double h = dt / steps;
            foreach (Body b in _bodies)
            {
                if (b.piece.id == 0)
                {
                    continue;
                }

                b.piece.fire = Math.Max(0, b.piece.fire - dt);
                b.piece.scorch = Math.Min(1, b.piece.scorch + (b.piece.fire > 0 ? 0.9 * dt : 0));
                b.sinceHit += dt;
                if (b.asleep)
                {
                    continue;
                }

                LookAround(b, ground, dt);
                for (int i = 0; i < steps && b.piece.id != 0 && !b.asleep; i++)
                {
                    Move(b, ground, wind, h);
                }

                b.piece.centre = b.at;
                b.piece.position = b.at - b.piece.attitude.Rotate(b.middle);
            }
        }

        private void LookAround(Body b, IGroundModel ground, double dt)
        {
            _near.Clear();
            double speed = b.piece.velocity.Magnitude;
            if (Obstacles != null && speed > 2 && -b.at.z - ground.Elevation(b.at.x, b.at.y) < Obstacles.Tallest + 5)
            {
                Obstacles.Gather(b.at.x, b.at.y, b.reach + speed * dt, _near);
            }
        }

        private void Move(Body b, IGroundModel ground, in Vec3d wind, double h)
        {
            ref Vec3d v = ref b.piece.velocity;
            ground.Sample(b.at.x, b.at.y, out GroundSample g);
            bool sea = g.surface == SurfaceKind.Water;
            double under = g.elevation + b.at.z;
            v.z += SimMath.StandardGravity * h;
            Vec3d air = v - wind;
            v -= air * Math.Min(1, b.drag * air.Magnitude * h);
            b.spin *= Math.Exp(-0.1 * h);
            for (int k = 0; k < _near.Count; k++)
            {
                Bump(b, _near[k]);
            }

            bool touching = false;
            if (under > -b.reach)
            {
                if (sea)
                {
                    Swim(b, g, under, h);
                }
                else
                {
                    touching = Land(b, g, under);
                }
            }

            b.at += v * h;
            b.piece.attitude = b.piece.attitude.Integrate(b.spin, h);
            b.still = touching && v.SqrMagnitude < Still * Still && b.spin.SqrMagnitude < 0.2 ? b.still + h : 0;
            if (b.still > 0.5)
            {
                b.asleep = true;
                v = b.spin = Vec3d.Zero;
            }

            if (sea && under > OutOfSight || !(b.at.SqrMagnitude < 1e12))
            {
                b.piece = default;
            }
        }

        // Every corner that is in the ground pushes itself out and rubs.
        private bool Land(Body b, in GroundSample g, double under)
        {
            ref Vec3d v = ref b.piece.velocity;
            Quatd attitude = b.piece.attitude;
            Vec3d n = g.normal, up = attitude.InverseRotate(n);
            double deepest = 0, hardest = 0;
            Vec3d where = b.at;
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < b.count; i++)
                {
                    Vec3d r = b.points[i];
                    double depth = -(Vec3d.Dot(up, r) + n.z * under);
                    if (depth <= 0)
                    {
                        continue;
                    }

                    Vec3d speed = v + attitude.Rotate(Vec3d.Cross(b.spin, r));
                    double closing = -Vec3d.Dot(speed, n);
                    if (depth > deepest)
                    {
                        deepest = depth;
                        where = b.at + attitude.Rotate(r);
                    }

                    if (closing <= 0)
                    {
                        continue;
                    }

                    hardest = Math.Max(hardest, closing);
                    double back = closing > 1 ? Bounce * Math.Min(1, SoftBlow / closing) : 0;
                    double push = (1 + back) * closing / Ease(b, r, up);
                    Hammer(b, r, n, up, push);

                    Vec3d slide = v + attitude.Rotate(Vec3d.Cross(b.spin, r));
                    slide -= n * Vec3d.Dot(slide, n);
                    double sliding = slide.Magnitude;
                    if (sliding > 1e-3)
                    {
                        Vec3d against = slide / -sliding, inside = attitude.InverseRotate(against);
                        Hammer(b, r, against, inside, Math.Min(Friction * push, sliding / Ease(b, r, inside)));
                    }
                }
            }

            b.at += n * (0.3 * Math.Max(0, deepest - 0.02));
            Report(b, where, hardest, water: false);
            return deepest > 0;
        }

        // How easily a push at this corner changes its speed, per N s.
        private static double Ease(Body b, in Vec3d r, in Vec3d direction)
        {
            Vec3d arm = Vec3d.Cross(r, direction);
            return 1 / b.mass + arm.x * arm.x * b.ease.x + arm.y * arm.y * b.ease.y + arm.z * arm.z * b.ease.z;
        }

        private static void Hammer(Body b, in Vec3d r, in Vec3d world, in Vec3d inside, double impulse)
        {
            Vec3d arm = Vec3d.Cross(r, inside);
            b.piece.velocity += world * (impulse / b.mass);
            b.spin += new Vec3d(arm.x * b.ease.x, arm.y * b.ease.y, arm.z * b.ease.z) * impulse;
        }

        // Water is hard at first and then holds back. After a while everything goes down.
        private void Swim(Body b, in GroundSample g, double under, double h)
        {
            ref Vec3d v = ref b.piece.velocity;
            if (!b.wet)
            {
                if (under < -0.5 * b.reach && v.z < 0)
                {
                    return;
                }

                b.wet = true;
                Report(b, new Vec3d(b.at.x, b.at.y, -g.elevation), Math.Max(1, v.z), water: true);
                v = new Vec3d(v.x * 0.72, v.y * 0.72, v.z * 0.2);
                b.spin *= 0.6;
                b.piece.fire = 0;
            }

            b.floats -= h;
            double share = SimMath.Clamp01((under + 0.8) / 1.2), carried = b.floats > 0 ? 1.25 : 0.86;
            v.z -= SimMath.StandardGravity * carried * share * h;
            v *= Math.Exp(-(0.5 + 0.06 * v.Magnitude) * share * h);
            b.spin *= Math.Exp(-1.6 * share * h);
            if (b.floats > 0)
            {
                // Afloat it lies flat.
                Vec3d down = b.piece.attitude.InverseRotate(new Vec3d(0, 0, 1));
                b.spin += new Vec3d(down.y, -down.x, 0) * (1.5 * h);
            }
            else
            {
                b.spin.y -= 0.05 * h;
            }
        }

        // A wall or a trunk: the piece goes no further that way.
        private void Bump(Body b, in Obstacle o)
        {
            ref Vec3d v = ref b.piece.velocity;
            Vec3d half = b.piece.attitude.Rotate(b.along) * 0.5;
            ObstacleTouch touch = o.Meets(b.at - half, b.at + half, 0.4, 0.3, out Vec3d at, out Vec3d outwards);
            if (touch == ObstacleTouch.Leaves)
            {
                v *= 0.985;
                return;
            }

            double closing = -Vec3d.Dot(v, outwards);
            if (touch == ObstacleTouch.None || closing <= 0)
            {
                return;
            }

            double kept = o.kind == ObstacleKind.Tree || o.kind == ObstacleKind.Mast ? 0.45 : -0.12;
            v += outwards * (closing * (1 - kept));
            v *= 0.8;
            b.spin = b.spin * 0.6 + Scatter(1.5);
            Report(b, at, closing, water: false);
        }

        private void Report(Body b, in Vec3d at, double closing, bool water)
        {
            if (closing < 3 && !water || b.sinceHit < 0.25)
            {
                return;
            }

            b.sinceHit = 0;
            Hit?.Invoke(new DebrisHit { position = at, velocity = b.piece.velocity, closing = closing, massKg = b.mass, water = water });
        }
    }
}
