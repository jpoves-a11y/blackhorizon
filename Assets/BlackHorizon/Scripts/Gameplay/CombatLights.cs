using System;
using BlackHorizon.Combat;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    /// <summary>
    /// Everything of the fight that shines, in the same form as the lamps of the region: engines of missiles and fighters, flares, the
    /// flash of the cannon, the heads of the streaks and the red light of whoever is about to send a missile.
    /// </summary>
    public sealed class CombatLights
    {
        public const int Most = AirframeWounds.Most + Battle.MostRockets + Battle.MostSparks + 6 + 3 * FighterSet.Most + MostHeads + 5 * MissionCast.Most
            + CombatEffects.MostFires;
        /// <summary>Streaks that glow at their head. Seen from behind there is little more of them to see.</summary>
        private const int MostHeads = 30;
        private const float AllAround = -10;
        private const double FlashSeconds = 0.045;
        /// <summary>The nozzles of a fighter: metres behind its middle, to each side and below.</summary>
        private const double NozzleBack = 8.3;
        private const double NozzleSide = 1.95;
        private const double NozzleDown = 0.15;

        public LampInstance[] Lamps { get; } = new LampInstance[Most];
        /// <summary>How many of them burn.</summary>
        public int Count { get; private set; }

        /// <param name="wounds">What burns on the aircraft of the player.</param>
        /// <param name="effects">What burns on the ground.</param>
        /// <param name="sinceShot">Seconds since the last shot of the cannon.</param>
        /// <param name="muzzle">Where that shot left the aircraft.</param>
        /// <param name="player">Where the player is.</param>
        /// <param name="eye">From where one looks at the others: those far from there are drawn bigger than they are, and their lights with them.</param>
        /// <param name="cast">Everybody else in a flight of the story, or nothing.</param>
        public void Update(Battle battle, AirframeWounds wounds, CombatEffects effects, double time, double sinceShot, in Vec3d muzzle, in Vec3d player, in Quatd attitude,
            in Vec3d eye, MissionCast cast)
        {
            Count = 0;
            for (int i = 0; i < AirframeWounds.Most; i++)
            {
                double fire = wounds.Fire(i) * (0.78 + 0.22 * Math.Sin(time * 47 + 1.9 * i));
                if (fire > 0.02)
                {
                    Add(player + attitude.Rotate(wounds[i].place), 0.2 + 0.2 * fire, 15 * fire, 5.5 * fire, 1.3 * fire);
                }
            }

            for (int i = 0; i < CombatEffects.MostFires; i++)
            {
                double fire = effects.Fire(i, out Vec3d at) * (0.82 + 0.18 * Math.Sin(time * 23 + 2.1 * i));
                if (fire > 0.02)
                {
                    Add(at + new Vec3d(0, 0, -2 * fire), 2.2 * fire, 48, 20, 5.5);
                }
            }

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

            for (int i = 0; i < FighterSet.Most; i++)
            {
                Shine(battle, i, time, eye);
            }

            for (int i = 0; cast != null && i < MissionCast.Most; i++)
            {
                Shine(cast[i], i, time, eye);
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

        // Two engines that glow, a red light on the nose while it aims, and fire once it has been shot down.
        private void Shine(Battle battle, int index, double time, in Vec3d eye)
        {
            Fighter f = battle.Fighters[index];
            if (!f.There)
            {
                return;
            }

            double flicker = 0.85 + 0.15 * Math.Sin(time * 61 + 2 * index), size = CombatModels.Enlarged(Vec3d.Distance(f.position, eye));
            if (!f.Flies)
            {
                Add(f.position, 2.4 * size, 52 * flicker, 22 * flicker, 6 * flicker);
                return;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Add(f.At(-NozzleBack * size, side * NozzleSide * size, NozzleDown * size), 0.62 * size, 34 * flicker, 15 * flicker, 6 * flicker);
            }

            if (battle.Warning(battle.Foes.OfFighter(index)) > 0 && time * 3.5 % 1 < 0.5)
            {
                Add(f.At(9 * size, 0, 0), size, 70, 5, 2);
            }
        }

        // Red on the left wing, green on the right one, a white flash on the tail, and the engine. A searchlight shines even if all of these are off.
        private void Shine(in CastMember m, int index, double time, in Vec3d eye)
        {
            if (!m.there || m.ghost)
            {
                return;
            }

            if (m.order == CastOrder.Fall)
            {
                double flicker = 0.85 + 0.15 * Math.Sin(time * 57 + index);
                Add(m.position, 2.6, 52 * flicker, 22 * flicker, 6 * flicker);
                return;
            }

            if (m.Swims || m.order == CastOrder.Still)
            {
                if (m.model == CombatModel.Raft && time * 0.8 % 1 < 0.16)
                {
                    Add(m.position + new Vec3d(0, 0, -1.6), 0.9, 60, 58, 50);
                }

                return;
            }

            double size = CombatModels.Enlarged(Vec3d.Distance(m.position, eye)), c = Math.Cos(m.heading), s = Math.Sin(m.heading);
            if (m.bright)
            {
                Add(m.position + m.Forward * ((m.Heavy ? 11.5 : 7.6) * size), 2.1 * size, 92, 88, 74);
            }

            if (m.dark)
            {
                return;
            }

            double half = (m.Heavy ? 14.5 : 4.7) * size * Math.Cos(m.bank), tail = (m.Heavy ? 11.8 : 6.6) * size;
            double dip = (m.Heavy ? 14.5 : 4.7) * size * Math.Sin(m.bank), wing = m.Heavy ? 2.3 * size : 0;
            Add(m.position + new Vec3d(s * half, -c * half, -dip - wing), 0.34 * size, 26, 2, 1);
            Add(m.position + new Vec3d(-s * half, c * half, dip - wing), 0.34 * size, 2, 24, 7);
            if ((time + 0.31 * index) % 1.15 < 0.09)
            {
                // On top of the fin.
                Add(m.position - m.Forward * tail + new Vec3d(0, 0, (m.Heavy ? -6.2 : -1.4) * size), 0.6 * size, 60, 60, 62);
            }

            if (!m.Heavy)
            {
                Add(m.position - m.Forward * (tail + 0.7 * size), 0.55 * size, 26, 13, 7);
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
