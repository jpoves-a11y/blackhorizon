using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>Everything the player can aim at, in one list: first what stands on the ground or swims, then the places of the fighters.</summary>
    public sealed class FoeList
    {
        private readonly FighterConfig _fighter;

        public TargetSet Ground { get; }
        public FighterSet Air { get; }
        public int Count => Ground.Count + Air.Count;

        public FoeList(TargetSet ground, FighterSet air, FighterConfig fighter)
        {
            Ground = ground;
            Air = air;
            _fighter = fighter;
        }

        public bool InTheAir(int foe) => foe >= Ground.Count;

        /// <summary>The place of a foe in the list of the fighters, and the other way round.</summary>
        public int Fighter(int foe) => foe - Ground.Count;

        public int OfFighter(int index) => Ground.Count + index;

        /// <summary>It is there and in one piece.</summary>
        public bool Stands(int foe) => InTheAir(foe) ? Air[Fighter(foe)].Flies : !Ground[foe].destroyed;

        public Vec3d Middle(int foe) => InTheAir(foe) ? Air[Fighter(foe)].position : Ground[foe].Middle;

        /// <summary>The part of it that is seen first over a hill.</summary>
        public Vec3d Top(int foe) => InTheAir(foe) ? Air[Fighter(foe)].position : Ground[foe].Top;

        /// <summary>Metres from one side to the other, and from bottom to top.</summary>
        public double Size(int foe) => InTheAir(foe) ? _fighter.size : Math.Max(Ground.Config(foe).length, Ground[foe].height);

        public double Height(int foe) => InTheAir(foe) ? 0.4 * _fighter.size : Ground[foe].height;

        public double Health(int foe) => InTheAir(foe) ? Air[Fighter(foe)].health : Ground[foe].health;

        /// <summary>1 whole to 0 destroyed.</summary>
        public double Share(int foe) => InTheAir(foe) ? Air[Fighter(foe)].Share : Ground[foe].Share;
    }
}
