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
        // For the story.
        /// <summary>One of the player's own side.</summary>
        Kestrel,
        /// <summary>The transport of the relief flights.</summary>
        Drover,
        /// <summary>The fighter without marks.</summary>
        Wraith,
        Drone,
        Raft,
        Ferry,
        /// <summary>An old platform for gas, right on the line.</summary>
        Vesper,
        /// <summary>The airfield on piles at the end of the fjord, with its doors shut.</summary>
        Strip,
        /// <summary>What stands on it in the morning, before the open doors: the same aircraft twice, and two tins of paint.</summary>
        Twins,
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
        /// <summary>Times its real size.</summary>
        public double size;
    }

    /// <summary>What of the fight has to be drawn as a solid thing: targets, fighters, missiles and bombs, sorted by model.</summary>
    public sealed class CombatModels
    {
        public const int Most = 48;
        public const int Kinds = (int)CombatModel.Twins + 1;
        /// <summary>Seconds that a wing is seen after it has come off. It tumbles and falls faster and faster.</summary>
        private const double WingSeen = 9;
        /// <summary>Where its middle was when it was still on, metres to the left.</summary>
        private const double WingAside = 4.3;
        /// <summary>The nose of a fighter stands this much above its path, radians, and more in a turn.</summary>
        private const double NoseUp = 0.05;
        private const double NoseUpTurning = 0.35;
        /// <summary>Up to this distance a fighter is drawn as big as it is, metres, and never more than so many times as big.</summary>
        private const double AsItIs = 120;
        private const double Largest = 2.6;
        /// <summary>A bomb lands this many times larger than it left, less one.</summary>
        private const double BombGrows = 3;

        private readonly ModelPlace[] _found = new ModelPlace[Most];
        private readonly int[] _counts = new int[Kinds];

        /// <summary>All of the first model, then all of the second, and so on.</summary>
        public ModelPlace[] Places { get; } = new ModelPlace[Most];
        public int Count { get; private set; }

        public int CountOf(CombatModel model) => _counts[(int)model];

        /// <summary>Things that stay where they are, so that their shadows only have to be drawn once.</summary>
        public static bool Stands(CombatModel model)
            => model >= CombatModel.Radar && model <= CombatModel.DepotWreck && model != CombatModel.Boat || InTheSea(model);

        /// <summary>It was built into the water, and its model begins at the water line.</summary>
        internal static bool InTheSea(CombatModel model) => model == CombatModel.Vesper || model == CombatModel.Strip || model == CombatModel.Twins;

        /// <summary>
        /// How many times its size a fighter is drawn at this distance from whoever looks at it. Where one fights it, it would be a dot on the screen of a
        /// phone. It still gets smaller the farther away it is, only not as fast. The rules know nothing of this.
        /// </summary>
        public static double Enlarged(double away) => SimMath.Clamp(Math.Sqrt(away / AsItIs), 1, Largest);

        /// <summary>The model of an opponent in one piece.</summary>
        public static CombatModel Of(FighterLook look)
            => look == FighterLook.Wraith ? CombatModel.Wraith : look == FighterLook.Drone ? CombatModel.Drone
                : look == FighterLook.Kestrel ? CombatModel.Kestrel : CombatModel.Fighter;

        /// <param name="eye">Where the player is, or was last, or the camera of the story when it is somewhere else.</param>
        /// <param name="cast">Everybody else in a flight of the story, or nothing.</param>
        internal void Update(Battle battle, in Vec3d eye, MissionCast cast)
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
                double size = Enlarged(Vec3d.Distance(f.position, eye));
                if (f.Flies || f.There && f.look != FighterLook.Korshun)
                {
                    Add(Of(f.look), f.position, f.heading, f.climb + NoseUp + NoseUpTurning * Math.Abs(f.turning), f.bank, size);
                }
                else if (f.There)
                {
                    Add(CombatModel.FighterWreck, f.position, f.heading, f.climb, f.bank, size);
                    AddWing(f, size);
                }
            }

            for (int i = 0; cast != null && i < MissionCast.Most; i++)
            {
                ref readonly CastMember m = ref cast[i];
                if (m.there && !m.ghost)
                {
                    bool flies = m.Flies || m.order == CastOrder.Fall;
                    Add(m.model, m.position, m.heading, m.climb + (flies ? NoseUp + NoseUpTurning * Math.Abs(m.turning) : 0), m.bank,
                        flies || m.model == CombatModel.Raft ? Enlarged(Vec3d.Distance(m.position, eye)) : 1);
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
                    // As large as it is below the wing, and larger on the way down, so that one sees it come in from the view that stays with it.
                    Along(CombatModel.Bomb, d.Position, d.Heading, 1 + BombGrows * d.clock / d.seconds);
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
        private void AddWing(in Fighter f, double size)
        {
            double t = f.clock;
            if (t < WingSeen)
            {
                var left = new Vec3d(Math.Sin(f.heading), -Math.Cos(f.heading), 0);
                Vec3d at = f.torn + left * (WingAside * size) + (f.tornSpeed + left * 9) * ((1 - Math.Exp(-0.5 * t)) / 0.5) + new Vec3d(0, 0, 3.6 * t * t);
                Add(CombatModel.FighterWing, at, f.heading + 1.3 * t, 2.1 * t, 4.7 * t, size);
            }
        }

        private void Along(CombatModel model, in Vec3d position, in Vec3d heading, double size = 1)
            => Add(model, position, Math.Atan2(heading.y, heading.x), Math.Asin(SimMath.Clamp(-heading.z, -1, 1)), 0, size);

        private void Add(CombatModel model, in Vec3d position, double heading, double pitch, double roll, double size = 1)
        {
            if (Count < Most)
            {
                _found[Count++] = new ModelPlace { model = model, position = position, heading = heading, pitch = pitch, roll = roll, size = size };
                _counts[(int)model]++;
            }
        }
    }
}
