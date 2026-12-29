using System;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The numbers of the invented weapons, from Data/Combat/weapons.json. All of them are chosen for play: how quick a thing
    /// feels and how much a hit matters. None of them describes anything real.
    /// </summary>
    [Serializable]
    public sealed class WeaponsConfig
    {
        public CannonConfig cannon;
        public MissileConfig missile;
        public BombConfig bomb;
        public FlareConfig flares;
        public GunSiteConfig guns;
        public LauncherConfig launchers;
        public TargetConfig[] targets;

        public TargetConfig Target(TargetKind kind)
        {
            foreach (TargetConfig t in targets)
            {
                if (t.kind == kind.ToString())
                {
                    return t;
                }
            }

            return null;
        }

        /// <summary>What is wrong with the file, or null.</summary>
        public string Validate()
        {
            if (cannon == null || missile == null || bomb == null || flares == null || guns == null || launchers == null || targets == null)
            {
                return "a section is missing";
            }

            foreach (TargetKind kind in (TargetKind[])Enum.GetValues(typeof(TargetKind)))
            {
                TargetConfig t = Target(kind);
                if (t == null || !(t.radius > 0) || !(t.height > 0) || !(t.strength > 0))
                {
                    return $"target {kind} is missing or incomplete";
                }
            }

            return cannon.ammunition > 0 && cannon.roundsPerSecond > 0 && cannon.speed > 0 && missile.count > 0 && missile.topSpeed > 0
                && bomb.count > 0 && flares.count > 0 ? null : "a weapon has no ammunition or no speed";
        }
    }

    [Serializable]
    public sealed class CannonConfig
    {
        public int ammunition;
        public double roundsPerSecond;
        public double reloadPerSecond;
        /// <summary>Metres per second on top of the aircraft's own.</summary>
        public double speed;
        public double life;
        public double spreadDeg;
        /// <summary>Rounds go to the lead point when the nose is this close to it.</summary>
        public double helpDeg;
        /// <summary>Share of a part's strength that one hit takes from another aircraft.</summary>
        public double share;
        /// <summary>Strength that one hit takes from a target on the ground.</summary>
        public double strength;
    }

    [Serializable]
    public sealed class MissileConfig
    {
        public int count;
        public double reloadSeconds;
        public double lockSeconds;
        public double lockRange;
        public double lockDeg;
        /// <summary>A locked target stays chosen while it is within this angle.</summary>
        public double keepDeg;
        public double launchSpeed;
        public double acceleration;
        public double topSpeed;
        public double turnDegPerSecond;
        public double life;
        /// <summary>Metres from a target at which it goes off.</summary>
        public double fuse;
        public double share;
        public double strength;
    }

    [Serializable]
    public sealed class BombConfig
    {
        public int count;
        public double reloadSeconds;
        public double blast;
        public double share;
        public double strength;
        /// <summary>A bomb released this close to a target, metres, is nudged onto it.</summary>
        public double helpRange;
        public double helpAcceleration;
        public double drag;
    }

    [Serializable]
    public sealed class FlareConfig
    {
        /// <summary>Drops, not single flares.</summary>
        public int count;
        public double reloadSeconds;
        public int perDrop;
        public double burnSeconds;
        /// <summary>Chance that a missile behind goes after a drop.</summary>
        public double decoy;
        public double reach;
    }

    /// <summary>The guns that shoot back.</summary>
    [Serializable]
    public sealed class GunSiteConfig
    {
        public double range;
        public double roundsPerSecond;
        public double speed;
        public double spreadDeg;
        public double burstSeconds;
        public double pauseSeconds;
        public double share;
        /// <summary>Metres above the ground below which they leave an aircraft alone.</summary>
        public double lowest;
    }

    /// <summary>The missile launchers on the ground.</summary>
    [Serializable]
    public sealed class LauncherConfig
    {
        public double range;
        public double nearest;
        public double lockSeconds;
        public double pauseSeconds;
        public double launchSpeed;
        public double acceleration;
        public double topSpeed;
        public double turnDegPerSecond;
        public double life;
        public double fuse;
        public double share;
        public double lowest;
    }

    [Serializable]
    public sealed class TargetConfig
    {
        public string kind;
        public double radius;
        public double height;
        public double strength;
        /// <summary>Points for destroying it.</summary>
        public int score;
    }
}
