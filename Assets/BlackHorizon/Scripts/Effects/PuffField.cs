using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    public enum PuffKind
    {
        TyreSmoke,
        Spray,
        Dust,
        Fire,
        Smoke,
        Spark,
        /// <summary>Water thrown up by something heavy.</summary>
        Splash,
        /// <summary>Soil and scraps that fly out of a crash and fall back.</summary>
        Clod,
        /// <summary>Dark smoke out of a damaged aircraft, close behind it.</summary>
        Fume,
        /// <summary>A tongue of fire on it.</summary>
        Flame,
        /// <summary>A bit of its skin that a hit has torn off.</summary>
        Scrap,
        /// <summary>Smoke that rises out of flames. They light it from below, which one sees at night.</summary>
        Reek,
    }

    /// <summary>One soft sprite as the GPU reads it: 32 bytes, position east-up-north from the render origin.</summary>
    public struct PuffInstance
    {
        public float x;
        public float y;
        public float z;
        public float size;
        public float spin;
        /// <summary>Glow, 0 for cold smoke.</summary>
        public float heat;
        public float alpha;
        /// <summary>0 black, 1 white.</summary>
        public float shade;
    }

    /// <summary>
    /// A fixed pool of drifting sprites: smoke, spray, dust, fire and sparks. Never allocates after construction;
    /// when it is full the oldest puff makes room.
    /// </summary>
    public sealed class PuffField
    {
        public const int Capacity = 512;

        private struct Behaviour
        {
            public double life, startSize, endSize, drag, rise, alpha, shade, heat;
        }

        private static readonly Behaviour[] Behaviours =
        {
            new Behaviour { life = 2.6, startSize = 0.7, endSize = 5.5, drag = 2.2, rise = 0.7, alpha = 0.42, shade = 0.86 },
            new Behaviour { life = 1.5, startSize = 0.8, endSize = 5.0, drag = 1.8, rise = -2.0, alpha = 0.34, shade = 1.00 },
            new Behaviour { life = 3.4, startSize = 1.0, endSize = 8.5, drag = 1.8, rise = 0.3, alpha = 0.38, shade = 0.62 },
            new Behaviour { life = 1.7, startSize = 3.0, endSize = 15.0, drag = 1.6, rise = 7.0, alpha = 0.90, shade = 0.16, heat = 1.0 },
            new Behaviour { life = 9.0, startSize = 5.0, endSize = 30.0, drag = 0.7, rise = 7.5, alpha = 0.72, shade = 0.10 },
            new Behaviour { life = 0.8, startSize = 0.10, endSize = 0.05, drag = 0.4, rise = -9.8, alpha = 1.00, shade = 1.00, heat = 3.0 },
            new Behaviour { life = 3.6, startSize = 1.6, endSize = 7.0, drag = 0.55, rise = -9.8, alpha = 0.55, shade = 0.95 },
            new Behaviour { life = 2.8, startSize = 0.55, endSize = 0.45, drag = 0.25, rise = -9.8, alpha = 1.00, shade = 0.13 },
            new Behaviour { life = 0.75, startSize = 0.8, endSize = 4.2, drag = 1.3, rise = 0.8, alpha = 0.52, shade = 0.07 },
            new Behaviour { life = 0.33, startSize = 0.60, endSize = 1.35, drag = 1.6, rise = 0.8, alpha = 0.85, shade = 0.06, heat = 0.70 },
            new Behaviour { life = 1.8, startSize = 0.24, endSize = 0.16, drag = 0.35, rise = -9.8, alpha = 1.00, shade = 0.16 },
            new Behaviour { life = 9.0, startSize = 5.0, endSize = 26.0, drag = 0.7, rise = 8.5, alpha = 0.70, shade = 0.10, heat = 0.34 },
        };

        /// <summary>What comes out of the aircraft itself fades before it reaches the camera behind it: nobody wants to fly blind.</summary>
        private const double GoneAt = 3;
        private const double ThereAt = 11;
        /// <summary>Flames are brighter, so they fade earlier by as many metres.</summary>
        private const double Bright = 4;
        /// <summary>How much of it is left right in front of whoever flies, and how many of its radii beside the way it is all there.</summary>
        private const double InTheWay = 0.08;
        private const double Beside = 1.5;

        private struct Puff
        {
            public Vec3d position;
            public Vec3d velocity;
            public double age;
            public double life;
            public double scale;
            public float spin;
            public float turn;
            public PuffKind kind;
        }

        private readonly Puff[] _puffs = new Puff[Capacity];
        private readonly float[] _depth = new float[Capacity];
        private readonly int[] _order = new int[Capacity];
        private readonly DeterministicRandom _random = new DeterministicRandom(7919);
        private int _next;

        public int Count { get; private set; }

        public void Clear()
        {
            Array.Clear(_puffs, 0, Capacity);
            Count = 0;
        }

        /// <summary>Scale multiplies size and lifetime a little, so one kind serves small and large events.</summary>
        public void Emit(PuffKind kind, in Vec3d position, in Vec3d velocity, double scale = 1)
        {
            ref Puff p = ref _puffs[_next];
            _next = (_next + 1) % Capacity;
            p.kind = kind;
            p.position = position;
            p.velocity = velocity;
            p.age = 0;
            p.scale = scale * (0.8 + 0.4 * _random.NextDouble());
            p.life = Behaviours[(int)kind].life * (0.75 + 0.5 * _random.NextDouble()) * (0.6 + 0.4 * scale);
            p.spin = (float)(_random.NextDouble() * 2 * Math.PI);
            p.turn = (float)((_random.NextDouble() - 0.5) * 0.9);
        }

        /// <summary>Random velocity inside a sphere, for bursts.</summary>
        public Vec3d Scatter(double speed) => new Vec3d(
            (_random.NextDouble() * 2 - 1) * speed, (_random.NextDouble() * 2 - 1) * speed, (_random.NextDouble() * 2 - 1) * speed);

        public void Update(in Vec3d wind, double dt)
        {
            for (int i = 0; i < Capacity; i++)
            {
                ref Puff p = ref _puffs[i];
                if (p.life <= 0)
                {
                    continue;
                }

                p.age += dt;
                if (p.age >= p.life)
                {
                    p.life = 0;
                    continue;
                }

                Behaviour b = Behaviours[(int)p.kind];
                if (b.rise < 0)
                {
                    p.velocity.z -= b.rise * dt;
                }

                Vec3d drift = wind;
                if (b.rise > 0)
                {
                    drift.z -= b.rise * (1 - 0.6 * p.age / p.life);
                }

                p.velocity = drift + (p.velocity - drift) * Math.Exp(-b.drag * dt);
                p.position += p.velocity * dt;
                p.spin += p.turn * (float)dt;
            }
        }

        /// <summary>
        /// Fills the instance array from far to near and returns how many are alive. What comes out of the aircraft stays out of the way that
        /// it flies, as seen from the camera; without a way it is all shown.
        /// </summary>
        public int Write(PuffInstance[] target, in Vec3d origin, in Vec3d camera, in Vec3d way = default)
        {
            int count = 0;
            for (int i = 0; i < Capacity; i++)
            {
                if (_puffs[i].life > 0)
                {
                    Vec3d d = _puffs[i].position - camera;
                    _order[count] = i;
                    _depth[count++] = -(float)d.SqrMagnitude;
                }
            }

            Array.Sort(_depth, _order, 0, count);
            for (int k = 0; k < count; k++)
            {
                ref Puff p = ref _puffs[_order[k]];
                Behaviour b = Behaviours[(int)p.kind];
                double t = p.age / p.life;
                double fade = SimMath.SmoothStep(0, 0.06, t) * (1 - SimMath.SmoothStep(0.35, 1, t));
                Vec3d r = p.position - origin;
                ref PuffInstance o = ref target[k];
                o.x = (float)r.y;
                o.y = (float)-r.z;
                o.z = (float)r.x;
                double size = p.scale * SimMath.Lerp(b.startSize, b.endSize, Math.Sqrt(t));
                o.size = (float)size;
                o.spin = p.spin;
                o.heat = (float)(b.heat * (1 - SimMath.SmoothStep(0.05, 0.75, t)));
                o.alpha = (float)(b.alpha * fade * (p.kind >= PuffKind.Fume && p.kind <= PuffKind.Scrap ? Shown(p, size, camera, way) : 1));
                o.shade = (float)b.shade;
            }

            Count = count;
            return count;
        }

        private static double Shown(in Puff p, double size, in Vec3d camera, in Vec3d way)
        {
            Vec3d d = p.position - camera;
            double earlier = p.kind == PuffKind.Flame ? Bright : 0, near = SimMath.SmoothStep(GoneAt + earlier, ThereAt + earlier, d.Magnitude);
            if (way.SqrMagnitude < 0.5)
            {
                return near;
            }

            double beside = (d - way * Vec3d.Dot(d, way)).Magnitude;
            return near * SimMath.Lerp(InTheWay, 1, SimMath.SmoothStep(0.3 * size, Beside * size, beside));
        }
    }
}
