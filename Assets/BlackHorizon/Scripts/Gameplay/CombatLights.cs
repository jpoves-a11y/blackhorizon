using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Everything of the fight that shines, in the same form as the lamps of the region: engines of missiles, flares, the flash of
    /// the cannon, the heads of the streaks and the red light of a launcher that is about to fire.
    /// </summary>
    public sealed class CombatLights
    {
        public const int Most = Battle.MostRockets + Battle.MostSparks + 6 + MostHeads;
        /// <summary>Streaks that glow at their head. Seen from behind there is little more of them to see.</summary>
        private const int MostHeads = 30;
        private const float AllAround = -10;
        private const double FlashSeconds = 0.045;

        public LampInstance[] Lamps { get; } = new LampInstance[Most];
        /// <summary>How many of them burn.</summary>
        public int Count { get; private set; }

        /// <param name="sinceShot">Seconds since the last shot of the cannon.</param>
        /// <param name="muzzle">Where that shot left the aircraft.</param>
        public void Update(Battle battle, double time, double sinceShot, in Vec3d muzzle)
        {
            Count = 0;
            for (int i = 0; i < battle.Rockets.Length; i++)
            {
                ref readonly Rocket r = ref battle.Rockets[i];
                if (r.Live)
                {
                    double flicker = 0.85 + 0.15 * Math.Sin(time * 71 + i);
                    Add(r.position - r.heading * 1.9, 0.75, 62 * flicker, 34 * flicker, 13 * flicker);
                }
            }

            for (int i = 0; i < battle.Sparks.Length; i++)
            {
                ref readonly Spark s = ref battle.Sparks[i];
                if (s.left > 0)
                {
                    double power = Math.Min(1, s.left / 0.5) * (0.82 + 0.18 * Math.Sin(time * 53 + 2.4 * i));
                    Add(s.position, 0.42, 52 * power, 31 * power, 12 * power);
                }
            }

            if (sinceShot < FlashSeconds)
            {
                Add(muzzle, 0.55, 60, 36, 14);
            }

            for (int i = 0; i < battle.Targets.Count && Count < Most; i++)
            {
                if (battle.Warning(i) > 0 && time * 3.5 % 1 < 0.5)
                {
                    Add(battle.Targets[i].Top + new Vec3d(0, 0, -0.6), 1.1, 70, 5, 2);
                }
            }

            for (int i = 0, heads = 0; i < battle.Streaks.Length && heads < MostHeads; i++)
            {
                ref readonly Streak s = ref battle.Streaks[i];
                if (s.Live && s.clock > 0)
                {
                    heads++;
                    Add(s.Position, 0.42, s.atPlayer ? 58 : 44, s.atPlayer ? 11 : 28, s.atPlayer ? 5 : 9);
                }
            }
        }

        private void Add(in Vec3d at, double radius, double r, double g, double b)
        {
            if (Count < Most)
            {
                Lamps[Count++] = new LampInstance
                {
                    x = (float)at.y, y = (float)-at.z, z = (float)at.x, radius = (float)radius, r = (float)r, g = (float)g, b = (float)b,
                    heading = AllAround, always = 1,
                };
            }
        }
    }
}
