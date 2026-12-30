using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    /// <summary>A place where something hit the aircraft, or where a part of it used to be.</summary>
    public struct Wound
    {
        public AirframePart part;
        /// <summary>On the aircraft as it was built, body axes, metres.</summary>
        public Vec3d place;
        /// <summary>How far the burnt skin reaches around it, metres. Zero: nothing here.</summary>
        public double reach;
        /// <summary>Smoke comes out of it. Every part has one such wound, the first one; the others are only burnt skin.</summary>
        public bool open;
        /// <summary>Something came off here.</summary>
        public bool stump;
        /// <summary>Seconds since then.</summary>
        public double clock;
    }

    /// <summary>
    /// What damage looks like: burnt skin with holes where something hit, scraps that fly off, smoke that gets thicker and darker with every
    /// blow, and flames once a part is about to give up. It only watches the books of <see cref="AirframeDamage"/>, so every blow leaves its
    /// mark, whoever dealt it, and a repair wipes them all away.
    /// </summary>
    public sealed class AirframeWounds
    {
        /// <summary>The shaders have room for this many; see Shaders/Library/Surface.hlsl.</summary>
        public const int Most = 8;
        public const int SmokePoints = 64;
        /// <summary>Less than this, as a share of the strength of a part, is a scratch that nobody sees.</summary>
        private const double Scratch = 0.02;
        /// <summary>Less than this wears a part down. More is a blow: it makes a hole of its own and scraps fly.</summary>
        private const double Blow = 0.05;
        /// <summary>What a part has lost of its strength when its smoke is as thick as it gets, and between which the flames grow.</summary>
        private const double ThickFrom = 0.55;
        private const double BurnsFrom = 0.38;
        private const double BurnsMost = 0.75;
        /// <summary>A stump burns for some seconds and smokes on.</summary>
        private const double StumpBurns = 9;
        private const double StumpCools = 24;
        private const double FlamesPerSecond = 70;
        private const double FumesPerSecond = 30;
        /// <summary>Closer to the middle line than this, metres, there is less smoke and fire: they would hide the aircraft from the camera behind it.</summary>
        private const double Aside = 0.9;
        private const double LessSmoke = 0.25;
        private const double LessFire = 0.75;
        /// <summary>Share of the speed of the aircraft that smoke and flames start with.</summary>
        private const double Carried = 0.94;

        private readonly Wound[] _wounds = new Wound[Most];
        private readonly RibbonTrail[] _smoke = new RibbonTrail[Most];
        private readonly double[] _flameClock = new double[Most];
        private readonly double[] _fumeClock = new double[Most];
        /// <summary>The strength of every part when it was last looked at, and what had come off by then.</summary>
        private readonly double[] _seen = new double[AirframeDamage.Structural];
        private readonly DeterministicRandom _random = new DeterministicRandom(6421);
        private uint _missing;
        private AirframeDamage _damage;

        /// <summary>What the shaders need: right, up and forward of the centre of the aircraft and the reach, for every wound.</summary>
        public float[] Marks { get; } = new float[4 * Most];

        public ref readonly Wound this[int index] => ref _wounds[index];

        public AirframeWounds()
        {
            for (int i = 0; i < Most; i++)
            {
                _smoke[i] = new RibbonTrail(SmokePoints, 9, 2.8, 0.9, 6, 0.5) { GoneAt = 6 };
            }

            Forget();
        }

        public void Clear()
        {
            Forget();
            foreach (RibbonTrail trail in _smoke)
            {
                trail.Clear();
            }
        }

        // The smoke that is already in the air stays there.
        private void Forget()
        {
            Array.Clear(_wounds, 0, Most);
            Array.Clear(Marks, 0, Marks.Length);
            for (int i = 0; i < _seen.Length; i++)
            {
                _seen[i] = 1;
            }

            _missing = 0;
        }

        /// <summary>0..1: how thick the smoke is that comes out of a wound.</summary>
        public double Smoke(int index)
        {
            ref readonly Wound w = ref _wounds[index];
            return !w.open || _damage == null ? 0
                : w.stump ? 1 - 0.55 * SimMath.SmoothStep(StumpBurns, 2 * StumpCools, w.clock)
                : SimMath.Lerp(0.34, 1, SimMath.SmoothStep(0, ThickFrom, 1 - _damage.Health(w.part)));
        }

        /// <summary>0..1: how much of it burns.</summary>
        public double Fire(int index)
        {
            ref readonly Wound w = ref _wounds[index];
            return !w.open || _damage == null ? 0
                : w.stump ? 1 - SimMath.SmoothStep(StumpBurns, StumpCools, w.clock)
                : SimMath.SmoothStep(BurnsFrom, BurnsMost, 1 - _damage.Health(w.part));
        }

        public void Update(in EffectsFrame f, PuffField puffs, double dt)
        {
            // An aircraft that is no more has burning pieces instead. They keep their marks.
            _damage = f.crashed ? null : f.damage;
            if (_damage != null)
            {
                Look(f, puffs);
            }

            for (int i = 0; i < Most; i++)
            {
                ref Wound w = ref _wounds[i];
                w.clock += dt;
                double smoke = Smoke(i), fire = Fire(i);
                Vec3d at = f.position + f.attitude.Rotate(w.place);
                _smoke[i].Shade = (float)SimMath.Lerp(0.62, 0.05, SimMath.SmoothStep(0.2, 0.8, smoke));
                _smoke[i].Update(at, 0.8 * smoke, f.wind, dt);
                // The puffs move on before anybody sees them.
                at -= f.velocity * (Carried * dt);
                bool middle = Math.Abs(w.place.y) <= Aside;
                double thick = SimMath.SmoothStep(0.1, 0.75, smoke) * (middle ? LessSmoke : 1);
                // Fire turns into smoke some way behind the place where it burns.
                Emit(ref _fumeClock[i], puffs, PuffKind.Fume, at - f.attitude.Rotate(new Vec3d(3.5 * fire, 0, 0)), f.velocity, thick, FumesPerSecond, dt);
                Emit(ref _flameClock[i], puffs, PuffKind.Flame, at, f.velocity, fire, middle ? LessFire * FlamesPerSecond : FlamesPerSecond, dt);
            }
        }

        private static void Emit(ref double clock, PuffField puffs, PuffKind kind, in Vec3d at, in Vec3d velocity, double strength, double rate, double dt)
        {
            clock = strength > 0.02 ? clock + rate * (0.5 + 0.5 * strength) * dt : 0;
            for (int i = 0; clock >= 1 && i < 4; i++)
            {
                clock -= 1;
                puffs.Emit(kind, at + puffs.Scatter(0.2), velocity * Carried + puffs.Scatter(1.8), 0.6 + 0.5 * strength);
            }
        }

        // Compares what is left of every part with what was there before.
        private void Look(in EffectsFrame f, PuffField puffs)
        {
            for (int i = 0; i < _seen.Length; i++)
            {
                if (_damage.Health((AirframePart)i) > _seen[i] + 1e-9)
                {
                    Forget();
                    break;
                }
            }

            uint fresh = _damage.Missing & ~_missing;
            _missing = _damage.Missing;
            for (int i = 0; i < (int)AirframePart.NoseGear; i++)
            {
                var part = (AirframePart)i;
                double health = _damage.Health(part), blow = _seen[i] - health;
                if ((fresh & AirframeDamage.Bit(part)) != 0)
                {
                    _seen[i] = 0;
                    ComeOff(part);
                }
                else if (blow > Scratch && health > 0)
                {
                    _seen[i] = health;
                    Mark(part, blow, 1 - health, f, puffs);
                }
            }
        }

        private void ComeOff(AirframePart part)
        {
            for (int i = 0; i < Most; i++)
            {
                _wounds[i].open &= _wounds[i].part != part;
            }

            AirframePart carrier = _damage.Carrier(part);
            if (_damage.Has(carrier))
            {
                int index = Free(carrier);
                _wounds[index] = new Wound { part = carrier, place = _damage.Config(part).from, open = true, stump = true };
                Reach(index, 0.75);
            }
        }

        private void Mark(AirframePart part, double blow, double lost, in EffectsFrame f, PuffField puffs)
        {
            int first = -1;
            for (int i = 0; i < Most && first < 0; i++)
            {
                first = _wounds[i].open && !_wounds[i].stump && _wounds[i].part == part ? i : -1;
            }

            PartConfig config = _damage.Config(part);
            double reach = (0.4 + 1.1 * Math.Sqrt(lost)) * SimMath.Clamp(config.halfWidth / 1.1, 0.55, 1);
            int index = first;
            if (first < 0 || blow > Blow)
            {
                index = Free(part);
                _wounds[index] = new Wound { part = part, place = Somewhere(part, config), open = first < 0 };
                Reach(index, 0.8 * reach);
            }

            if (first >= 0)
            {
                Reach(first, Math.Max(_wounds[first].reach, reach));
            }

            if (blow > Blow)
            {
                Burst(f.position + f.attitude.Rotate(_wounds[index].place), f.velocity, blow, puffs);
            }
        }

        // An empty place, or that of the smallest wound that is only burnt skin, or simply the last one.
        private int Free(AirframePart part)
        {
            int best = Most - 1;
            double least = double.MaxValue;
            for (int i = 0; i < Most; i++)
            {
                ref readonly Wound w = ref _wounds[i];
                double rank = w.reach <= 0 ? -1 : w.reach + (w.open ? 10 : 0) + (w.part == part ? 1 : 0);
                if (rank < least)
                {
                    least = rank;
                    best = i;
                }
            }

            _smoke[best].Clear();
            return best;
        }

        private void Reach(int index, double reach)
        {
            _wounds[index].reach = reach;
            FrameConversion.ToUnity(_wounds[index].place, out Marks[4 * index], out Marks[4 * index + 1], out Marks[4 * index + 2]);
            Marks[4 * index + 3] = (float)reach;
        }

        private double Random(double from, double to) => SimMath.Lerp(from, to, _random.NextDouble());

        // On the skin of a part: anywhere across a wing or a fin, on the upper half of a body, and not on the canopy.
        private Vec3d Somewhere(AirframePart part, PartConfig config)
        {
            Vec3d line = config.to - config.from;
            double along = part == AirframePart.Fuselage ? Random(0.4, 0.8) : part == AirframePart.Engine ? Random(0.55, 0.9) : Random(0.2, 0.75);
            Vec3d at = config.from + line * along;
            if (config.halfHeight > 0.3)
            {
                double angle = Random(-1.3, 1.3);
                return at + new Vec3d(0, config.halfWidth * Math.Sin(angle), -config.halfHeight * Math.Cos(angle));
            }

            return at + new Vec3d(config.halfWidth * Random(-0.55, 0.55), 0, 0);
        }

        /// <summary>Something hit it hard: sparks, scraps of metal and a cloud of soot.</summary>
        private static void Burst(in Vec3d at, in Vec3d velocity, double blow, PuffField puffs)
        {
            double size = SimMath.Clamp01(blow / 0.4);
            int scraps = 4 + (int)(10 * size);
            for (int i = 0; i < scraps; i++)
            {
                puffs.Emit(PuffKind.Spark, at, velocity * 0.8 + puffs.Scatter(9 + 5 * size) + new Vec3d(0, 0, -2), 0.7 + 0.5 * size);
                puffs.Emit(PuffKind.Scrap, at, velocity * 0.86 + puffs.Scatter(6 + 5 * size) + new Vec3d(0, 0, -3), 0.6 + size * i / scraps);
            }

            for (int i = 0; i < 3; i++)
            {
                puffs.Emit(PuffKind.Flame, at, velocity * 0.96 + puffs.Scatter(3), 1.1 + 1.2 * size);
                puffs.Emit(PuffKind.Fume, at, velocity * 0.9 + puffs.Scatter(4), 0.9 + 0.7 * size);
            }
        }

        /// <summary>Writes the smoke, one strip for every wound.</summary>
        internal int Write(RibbonVertex[] target, int start, int[] counts, int first, in Vec3d origin, in Vec3d camera)
        {
            int total = 0;
            for (int i = 0; i < Most; i++)
            {
                counts[first + i] = _smoke[i].Write(target, start + total, origin, camera);
                total += counts[first + i];
            }

            return total;
        }
    }
}
