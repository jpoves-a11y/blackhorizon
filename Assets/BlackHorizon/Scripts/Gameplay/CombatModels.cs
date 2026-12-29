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
        Fighter,
        /// <summary>One that was shot down, burnt and without its left wing, and that wing.</summary>
        FighterWreck,
        FighterWing,
    }

    /// <summary>One model in the world.</summary>
    public struct ModelPlace
    {
        public CombatModel model;
        /// <summary>North-east-down.</summary>
        public Vec3d position;
        /// <summary>Radians: clockwise from north, upwards from level, and right side down.</summary>
        public double heading;
        public double pitch;
        public double roll;
    }

    /// <summary>What of the fight has to be drawn as a solid thing: targets, fighters, missiles and bombs, sorted by model.</summary>
    public sealed class CombatModels
    {
        public const int Most = 32;
        public const int Kinds = (int)CombatModel.FighterWing + 1;
        /// <summary>Seconds that a wing is seen after it has come off. It tumbles and falls faster and faster.</summary>
        private const double WingSeen = 9;
        /// <summary>Where its middle was when it was still on, metres to the left.</summary>
        private const double WingAside = 4.3;
        /// <summary>The nose of a fighter stands this much above its path, radians, and more in a turn.</summary>
        private const double NoseUp = 0.05;
        private const double NoseUpTurning = 0.35;

        private readonly ModelPlace[] _found = new ModelPlace[Most];
        private readonly int[] _counts = new int[Kinds];

        /// <summary>All of the first model, then all of the second, and so on.</summary>
        public ModelPlace[] Places { get; } = new ModelPlace[Most];
        public int Count { get; private set; }

        public int CountOf(CombatModel model) => _counts[(int)model];

        /// <summary>Things that stay where they are, so that their shadows only have to be drawn once.</summary>
        public static bool Stands(CombatModel model)
            => model >= CombatModel.Radar && model <= CombatModel.DepotWreck && model != CombatModel.Boat;

        internal void Update(Battle battle)
        {
            Count = 0;
            Array.Clear(_counts, 0, Kinds);
            for (int i = 0; i < battle.Targets.Count; i++)
            {
                ref readonly GroundTarget t = ref battle.Targets[i];
                int model = (int)(t.destroyed ? CombatModel.RadarWreck : CombatModel.Radar) + (int)t.kind;
                Add((CombatModel)model, t.position, t.heading, 0, 0);
            }

            for (int i = 0; i < FighterSet.Most; i++)
            {
                Fighter f = battle.Fighters[i];
                if (f.Flies)
                {
                    Add(CombatModel.Fighter, f.position, f.heading, f.climb + NoseUp + NoseUpTurning * Math.Abs(f.turning), f.bank);
                }
                else if (f.There)
                {
                    Add(CombatModel.FighterWreck, f.position, f.heading, f.climb, f.bank);
                    AddWing(f);
                }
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

        // Where the wing is by now follows from when it came off: it loses its speed, sinks and turns over.
        private void AddWing(in Fighter f)
        {
            double t = f.clock;
            if (t < WingSeen)
            {
                var left = new Vec3d(Math.Sin(f.heading), -Math.Cos(f.heading), 0);
                Vec3d at = f.torn + left * WingAside + (f.tornSpeed + left * 9) * ((1 - Math.Exp(-0.5 * t)) / 0.5) + new Vec3d(0, 0, 3.6 * t * t);
                Add(CombatModel.FighterWing, at, f.heading + 1.3 * t, 2.1 * t, 4.7 * t);
            }
        }

        private void Along(CombatModel model, in Vec3d position, in Vec3d heading)
            => Add(model, position, Math.Atan2(heading.y, heading.x), Math.Asin(SimMath.Clamp(-heading.z, -1, 1)), 0);

        private void Add(CombatModel model, in Vec3d position, double heading, double pitch, double roll)
        {
            if (Count < Most)
            {
                _found[Count++] = new ModelPlace { model = model, position = position, heading = heading, pitch = pitch, roll = roll };
                _counts[(int)model]++;
            }
        }
    }
}
