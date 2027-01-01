using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    /// <summary>
    /// What the arcade fight looks like: streaks of light, smoke behind missiles, fighters and flares, explosions and burning wrecks.
    /// The puffs go into the pool that all effects share.
    /// </summary>
    public sealed class CombatEffects
    {
        /// <summary>Seconds that a destroyed target burns.</summary>
        public const double WreckBurns = 45;
        private const int SmokePoints = 64;
        private const int StreakVertices = 6;
        /// <summary>Metres from the head of a streak to its tail.</summary>
        private const double StreakLength = 42;
        /// <summary>Half the width of a streak, metres, and per metre of distance, so that a far one does not disappear.</summary>
        private const double StreakHalf = 0.13;
        private const double StreakHalfAway = 0.0021;
        /// <summary>In place of a shade: light instead of smoke, yellow for the player's shots and red for the others. See BHRibbon.</summary>
        private const float Yellow = 2;
        private const float Red = 3;
        private const double BetweenFlarePuffs = 0.17;
        /// <summary>Seconds in which the smoke of a missile grows out of nothing. It would start with a cut edge otherwise.</summary>
        private const double SmokeGrows = 0.35;
        /// <summary>A bomb draws a white line from the aircraft down to where it lands.</summary>
        private const double BombLine = 0.75;

        /// <summary>So many places can burn at the same time because the story wants it.</summary>
        public const int MostFires = 4;
        private const double BetweenFires = 0.16;

        private struct Blaze
        {
            /// <summary>Counted from 1, over all fires of a flight.</summary>
            public int number;
            public Vec3d at;
            public double size;
            public double left;
            public double clock;
            public int count;
        }

        /// <summary>Where the smoke of a fighter begins, metres behind its middle. Its engines smoke, which gives it away from afar.</summary>
        private const double Nozzles = 8;
        private const double BetweenFlames = 0.045;

        /// <summary>The smoke of every missile, of every fighter and of every bomb, then all streaks together.</summary>
        private const int Lines = Battle.MostRockets + FighterSet.Most + Battle.MostDrops;
        public const int TrailCount = Lines + 1;
        public const int MaxTrailVertices = 2 * SmokePoints * Lines + StreakVertices * Battle.MostStreaks;

        private readonly PuffField _puffs;
        private readonly Battle _battle;
        private readonly RibbonTrail[] _smoke = new RibbonTrail[Lines];
        private readonly double[] _wrecks;
        private readonly Blaze[] _blazes = new Blaze[MostFires];
        private int _kindled;
        private double _flareClock;
        private double _flameClock;

        public CombatEffects(PuffField puffs, Battle battle)
        {
            _puffs = puffs;
            _battle = battle;
            _wrecks = new double[battle.Targets.Count];
            for (int i = 0; i < _smoke.Length; i++)
            {
                _smoke[i] = i < Battle.MostRockets ? new RibbonTrail(SmokePoints, 28, 2.4, 0.5, 5, 0.95)
                    : i < Battle.MostRockets + FighterSet.Most ? new RibbonTrail(SmokePoints, 24, 3.2, 1.6, 8, 0.14)
                    : new RibbonTrail(SmokePoints, 20, 1.8, 1.2, 5, 1);
            }
        }

        public void Clear()
        {
            _flareClock = _flameClock = 0;
            Array.Clear(_wrecks, 0, _wrecks.Length);
            Array.Clear(_blazes, 0, _blazes.Length);
            foreach (RibbonTrail trail in _smoke)
            {
                trail.Clear();
            }
        }

        public void Update(in Vec3d wind, double dt)
        {
            for (int i = 0; i < Battle.MostRockets; i++)
            {
                ref readonly Rocket r = ref _battle.Rockets[i];
                _smoke[i].Update(r.position - r.heading * 1.7, r.Live ? 0.85 * SimMath.Clamp01(r.clock / SmokeGrows) : 0, wind, dt);
            }

            for (int i = 0; i < Battle.MostDrops; i++)
            {
                ref readonly Drop d = ref _battle.Drops[i];
                _smoke[Battle.MostRockets + FighterSet.Most + i].Update(d.Live ? d.Position : d.to, d.Live ? BombLine * SimMath.Clamp01(d.clock / SmokeGrows) : 0, wind, dt);
            }

            Burn(dt);
            Blazes(dt);
            Smoke(wind, dt);
            _flareClock += dt;
            if (_flareClock < BetweenFlarePuffs)
            {
                return;
            }

            _flareClock = 0;
            for (int i = 0; i < _battle.Sparks.Length; i++)
            {
                ref readonly Spark s = ref _battle.Sparks[i];
                if (s.left > 0)
                {
                    _puffs.Emit(PuffKind.TyreSmoke, s.position, s.velocity * 0.1, 0.55);
                }
            }
        }

        // A thin dark band behind every fighter. It gets thicker with every hit, and whoever was shot down burns.
        private void Smoke(in Vec3d wind, double dt)
        {
            _flameClock += dt;
            bool flames = _flameClock > BetweenFlames;
            _flameClock = flames ? 0 : _flameClock;
            for (int i = 0; i < FighterSet.Most; i++)
            {
                Fighter f = _battle.Fighters[i];
                bool falls = f.mood == FighterMood.Falling;
                double strength = !f.There ? 0 : falls ? 0.9 : SimMath.Lerp(0.95, 0.55, SimMath.SmoothStep(0.2, 0.95, f.Share));
                _smoke[Battle.MostRockets + i].Update(f.position - f.Forward * Nozzles, strength, wind, dt);
                if (falls && flames)
                {
                    Vec3d along = f.Velocity * 0.6;
                    _puffs.Emit(PuffKind.Fire, f.position + _puffs.Scatter(1.5), along + _puffs.Scatter(3), 0.6);
                    _puffs.Emit(PuffKind.Smoke, f.position + _puffs.Scatter(1.5), f.Velocity * 0.15 + _puffs.Scatter(3), 0.45);
                }
            }
        }

        // A column of smoke over every wreck, thick at first, with flames under it.
        private void Burn(double dt)
        {
            for (int i = 0; i < _wrecks.Length; i++)
            {
                ref readonly GroundTarget t = ref _battle.Targets[i];
                if (!t.destroyed || t.since > WreckBurns)
                {
                    continue;
                }

                _wrecks[i] -= dt;
                if (_wrecks[i] > 0)
                {
                    continue;
                }

                double left = 1 - t.since / WreckBurns;
                _wrecks[i] = SimMath.Lerp(1.2, 0.38, left);
                _puffs.Emit(PuffKind.Smoke, t.Middle + _puffs.Scatter(1.5), new Vec3d(0, 0, -5) + _puffs.Scatter(1.2), 0.5 + 0.5 * left);
                if (left > 0.45)
                {
                    _puffs.Emit(PuffKind.Fire, t.Middle + _puffs.Scatter(2.5), new Vec3d(0, 0, -2) + _puffs.Scatter(1), 0.25 + 0.35 * left);
                }
            }
        }

        /// <summary>Something burns for a while: flames under a column of smoke. When too much burns already, the fire that is nearly out goes out.</summary>
        /// <param name="size">1 for a small building.</param>
        /// <returns>The number of the fire, for <see cref="Carry"/>.</returns>
        public int Kindle(in Vec3d at, double size, double seconds)
        {
            int free = 0;
            for (int i = 1; i < MostFires; i++)
            {
                free = _blazes[i].left < _blazes[free].left ? i : free;
            }

            _blazes[free] = new Blaze { number = ++_kindled, at = at, size = size, left = seconds };
            return _kindled;
        }

        /// <summary>What burns is on its way.</summary>
        public void Carry(int fire, in Vec3d at)
        {
            for (int i = 0; i < MostFires; i++)
            {
                if (_blazes[i].number == fire)
                {
                    _blazes[i].at = at;
                }
            }
        }

        /// <summary>How strongly one of these fires burns, 0..1 and a little more for a big one, and where.</summary>
        public double Fire(int index, out Vec3d at)
        {
            at = _blazes[index].at;
            return _blazes[index].left > 0 ? _blazes[index].size * SimMath.Clamp01(0.25 + _blazes[index].left / 12) : 0;
        }

        private void Blazes(double dt)
        {
            for (int i = 0; i < MostFires; i++)
            {
                ref Blaze b = ref _blazes[i];
                if (b.left <= 0)
                {
                    continue;
                }

                b.left -= dt;
                b.clock -= dt;
                if (b.clock > 0)
                {
                    continue;
                }

                // It gets smaller before it goes out. The smoke lasts longer than the flames, so there are fewer puffs of it.
                double strong = Fire(i, out Vec3d at);
                b.clock = BetweenFires;
                b.count++;
                _puffs.Emit(PuffKind.Fire, at + _puffs.Scatter(1.8 * strong), new Vec3d(0, 0, -3 * strong) + _puffs.Scatter(1), 0.42 * strong);
                if (b.count % 3 == 0)
                {
                    _puffs.Emit(PuffKind.Reek, at + _puffs.Scatter(1.5 * strong) + new Vec3d(0, 0, -3 * strong), new Vec3d(0, 0, -6) + _puffs.Scatter(1.2), 0.6 * strong);
                }
            }
        }

        /// <summary>A missile leaves its rail, or its launcher on the ground.</summary>
        public void Leave(in Vec3d at, in Vec3d velocity, bool fromGround)
        {
            for (int i = 0; i < (fromGround ? 8 : 3); i++)
            {
                Vec3d blown = velocity * 0.4 + _puffs.Scatter(fromGround ? 9 : 4);
                blown.z = fromGround ? -Math.Abs(blown.z) * 0.4 : blown.z;
                _puffs.Emit(fromGround ? PuffKind.Dust : PuffKind.TyreSmoke, at, blown, fromGround ? 0.7 : 0.5);
            }
        }

        /// <summary>A shot of the cannon ends: sparks on a target, dust on the ground, a little water at sea.</summary>
        public void Land(in Vec3d at, bool onTarget, bool water)
        {
            if (onTarget)
            {
                for (int i = 0; i < 3; i++)
                {
                    _puffs.Emit(PuffKind.Spark, at, _puffs.Scatter(16) + new Vec3d(0, 0, -6), 2.4);
                }

                _puffs.Emit(PuffKind.Fire, at, _puffs.Scatter(2), 0.16);
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                Vec3d up = _puffs.Scatter(2.5);
                up.z = -(water ? 9 : 4) - Math.Abs(up.z);
                _puffs.Emit(water ? PuffKind.Splash : i == 0 ? PuffKind.Dust : PuffKind.Clod, at, up, water ? 0.4 : 0.35);
            }
        }

        /// <summary>A parcel lands: white smoke that can be seen from afar, and nothing else.</summary>
        public void Unpack(in Vec3d at, bool water)
        {
            for (int i = 0; i < 14; i++)
            {
                Vec3d up = _puffs.Scatter(3);
                up.z = -3 - 0.45 * i;
                _puffs.Emit(PuffKind.TyreSmoke, at + _puffs.Scatter(0.8), up, 1.6 + 0.12 * i);
            }

            for (int i = 0; i < 6; i++)
            {
                _puffs.Emit(water ? PuffKind.Splash : PuffKind.Dust, at, _puffs.Scatter(5) + new Vec3d(0, 0, -3), 0.7);
            }
        }

        /// <summary>Somebody trails smoke, and flames when it is bad.</summary>
        /// <param name="how">0..1</param>
        public void Trail(in Vec3d at, in Vec3d velocity, double how)
        {
            _puffs.Emit(PuffKind.Smoke, at + _puffs.Scatter(0.8), velocity * 0.25 + _puffs.Scatter(2), 0.12 + 0.24 * how);
            if (how > 0.65)
            {
                _puffs.Emit(PuffKind.Fire, at + _puffs.Scatter(0.6), velocity * 0.75 + _puffs.Scatter(2), 0.22 * how);
            }
        }

        /// <summary>A missile or a bomb arrives, or a target blows up.</summary>
        /// <param name="size">1 for a missile.</param>
        /// <param name="water">What is thrown up is water, not soil.</param>
        /// <param name="high">Too high above both for anything to be thrown up.</param>
        public void Boom(in Vec3d at, double size, bool water, bool high = false)
        {
            int balls = (int)(9 + 6 * size);
            for (int i = 0; i < balls; i++)
            {
                Vec3d burst = _puffs.Scatter(12 * size);
                burst.z = -Math.Abs(burst.z) * 1.2;
                _puffs.Emit(PuffKind.Fire, at + _puffs.Scatter(1.6 * size), burst, 0.65 * size);
                if (i % 3 == 0)
                {
                    _puffs.Emit(PuffKind.Smoke, at + _puffs.Scatter(2 * size), burst * 0.6 + new Vec3d(0, 0, -3), 0.5 * size);
                }
            }

            for (int i = 0; i < balls; i++)
            {
                _puffs.Emit(PuffKind.Spark, at, _puffs.Scatter(30) + new Vec3d(0, 0, -10), 2.6);
                if (high)
                {
                    continue;
                }

                Vec3d thrown = _puffs.Scatter(13) + new Vec3d(0, 0, -11 - 6 * size);
                _puffs.Emit(water ? PuffKind.Splash : PuffKind.Clod, at, thrown, water ? 0.7 * size : 0.5 + 0.5 * size);
            }

            for (int i = 0; i < 6 && !high; i++)
            {
                Vec3d skirt = _puffs.Scatter(13 * size);
                skirt.z = -1 - 0.2 * Math.Abs(skirt.z);
                _puffs.Emit(water ? PuffKind.Spray : PuffKind.Dust, at, skirt, 1.1 * size);
            }
        }

        /// <summary>Writes all smoke and all streaks, and how many vertices each strip has.</summary>
        internal int Write(RibbonVertex[] target, int start, int[] counts, int firstCount, in Vec3d origin, in Vec3d camera)
        {
            int total = start;
            for (int i = 0; i < _smoke.Length; i++)
            {
                total += counts[firstCount + i] = _smoke[i].Write(target, total, origin, camera);
            }

            total += counts[firstCount + _smoke.Length] = WriteStreaks(target, total, origin, camera);
            return total - start;
        }

        // All of them in one strip. The first and the last corner of each are there twice, which hides what joins it to the next.
        private int WriteStreaks(RibbonVertex[] target, int start, in Vec3d origin, in Vec3d camera)
        {
            int v = start;
            for (int i = 0; i < _battle.Streaks.Length; i++)
            {
                ref readonly Streak s = ref _battle.Streaks[i];
                Vec3d way = s.to - s.from;
                double far = way.Magnitude;
                if (!s.Live || s.clock <= 0 || far < 1)
                {
                    continue;
                }

                Vec3d along = way / far, head = s.Position, tail = head - along * Math.Min(StreakLength, far * s.clock / s.seconds);
                Vec3d across = Vec3d.Cross(along, head - camera).Normalized;
                Vec3d atHead = across * Half(head, camera), atTail = across * Half(tail, camera);
                float shade = s.atPlayer ? Red : Yellow;
                RibbonTrail.Put(ref target[v++], tail - atTail - origin, -1, 0, shade);
                RibbonTrail.Put(ref target[v++], tail - atTail - origin, -1, 0, shade);
                RibbonTrail.Put(ref target[v++], tail + atTail - origin, 1, 0, shade);
                RibbonTrail.Put(ref target[v++], head - atHead - origin, -1, 1, shade);
                RibbonTrail.Put(ref target[v++], head + atHead - origin, 1, 1, shade);
                RibbonTrail.Put(ref target[v++], head + atHead - origin, 1, 1, shade);
            }

            return v - start;
        }

        private static double Half(in Vec3d place, in Vec3d camera) => Math.Max(StreakHalf, StreakHalfAway * Vec3d.Distance(place, camera));
    }
}
