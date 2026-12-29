using System;
using UnityEngine;

namespace BlackHorizon.Game.Data
{
    /// <summary>
    /// Every sound of the prototype. All of them are synthesised placeholders; docs/ASSET_REQUIREMENTS.md says what should replace them.
    /// </summary>
    [Serializable]
    public sealed class SoundSet
    {
        [Header("Seamless loops, in the order of Audio/SoundLayer")]
        public AudioClip[] loops;

        [Header("Single moments")]
        public AudioClip click;
        public AudioClip throttleGate;
        public AudioClip throttleGateThrough;
        public AudioClip gearMoving;
        public AudioClip gearLocked;
        public AudioClip gearBlocked;
        public AudioClip liftoff;
        public AudioClip touchdown;
        public AudioClip scrape;
        public AudioClip overStress;
        public AudioClip crash;
        public AudioClip splash;
        public AudioClip tear;
        public AudioClip debris;
        public AudioClip repaired;
        public AudioClip landed;
        public AudioClip guideStep;
        public AudioClip caution;
        public AudioClip pullUp;
        public AudioClip cannon;
        public AudioClip missileLaunch;
        public AudioClip bombRelease;
        public AudioClip flares;
        public AudioClip lockOn;
        public AudioClip explosion;
        public AudioClip targetDestroyed;
        public AudioClip targeted;
        public AudioClip missileComing;
        public AudioClip dodged;
        public AudioClip aircraftHit;
        public AudioClip fightersComing;
        public AudioClip flyBy;
        public AudioClip skyClear;

        [Header("Music")]
        public AudioClip theme;
    }
}
