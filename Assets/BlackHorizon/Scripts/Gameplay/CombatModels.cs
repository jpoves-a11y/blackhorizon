using System;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Gameplay
{
    /// <summary>Models of the fight. The names are those of the objects in CombatKit.fbx.</summary>
    public enum CombatModel
    {
        Missile,
        Bomb,
        // In the order of TargetKind, first whole and then destroyed.
        Radar,
        Launcher,
        Gun,
        Depot,
        Boat,
        RadarWreck,
        LauncherWreck,
        GunWreck,
        DepotWreck,
        BoatWreck,
    }

    /// <summary>One model in the world.</summary>
    public struct ModelPlace
    {
        public CombatModel model;
        /// <summary>North-east-down.</summary>
        public Vec3d position;
        /// <summary>Radians, clockwise from north, and upwards from level.</summary>
        public double heading;
        public double pitch;
    }

    /// <summary>What of the fight has to be drawn as a solid thing: targets, missiles and bombs, sorted by model.</summary>
    public sealed class CombatModels
    {
        public const int Most = 32;
        public const int Kinds = (int)CombatModel.BoatWreck + 1;

        private readonly ModelPlace[] _found = new ModelPlace[Most];
        private readonly int[] _counts = new int[Kinds];

        /// <summary>All of the first model, then all of the second, and so on.</summary>
        public ModelPlace[] Places { get; } = new ModelPlace[Most];
        public int Count { get; private set; }

        public int CountOf(CombatModel model) => _counts[(int)model];

        /// <summary>Things that stay where they are, so that their shadows only have to be drawn once.</summary>
        public static bool Stands(CombatModel model) => model >= CombatModel.Radar && model != CombatModel.Boat && model != CombatModel.BoatWreck;

        internal void Update(Battle battle)
        {
            Count = 0;
            Array.Clear(_counts, 0, Kinds);
            for (int i = 0; i < battle.Targets.Count; i++)
            {
                ref readonly GroundTarget t = ref battle.Targets[i];
                int model = (int)(t.destroyed ? CombatModel.RadarWreck : CombatModel.Radar) + (int)t.kind;
                Add((CombatModel)model, t.position, t.heading, 0);
            }

            foreach (ref readonly Rocket r in battle.Rockets.AsSpan())
            {
                if (r.Live)
                {
                    Along(CombatModel.Missile, r.position, r.heading);
                }
            }

            foreach (ref readonly Drop d in battle.Drops.AsSpan())
            {
                if (d.Live)
                {
                    Along(CombatModel.Bomb, d.Position, d.Heading);
                }
            }

            int next = 0;
            for (int kind = 0; kind < Kinds; kind++)
            {
                for (int i = 0; i < Count; i++)
                {
                    if ((int)_found[i].model == kind)
                    {
                        Places[next++] = _found[i];
                    }
                }
            }
        }

        private void Along(CombatModel model, in Vec3d position, in Vec3d heading)
            => Add(model, position, Math.Atan2(heading.y, heading.x), Math.Asin(SimMath.Clamp(-heading.z, -1, 1)));

        private void Add(CombatModel model, in Vec3d position, double heading, double pitch)
        {
            if (Count < Most)
            {
                _found[Count++] = new ModelPlace { model = model, position = position, heading = heading, pitch = pitch };
                _counts[(int)model]++;
            }
        }
    }
}
