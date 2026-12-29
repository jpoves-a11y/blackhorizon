using System;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The numbers of the invented weapons, from Data/Combat/weapons.json. All of them are chosen for play: how quick a thing
    /// feels and how much a hit matters. None of them describes anything real. Metres, seconds and degrees throughout.
    /// </summary>
    [Serializable]
    public sealed class WeaponsConfig
    {
        public AimConfig aim;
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
            if (aim == null || cannon == null || missile == null || bomb == null || flares == null || guns == null || launchers == null
                || targets == null)
            {
                return "a section is missing";
            }

            foreach (TargetKind kind in (TargetKind[])Enum.GetValues(typeof(TargetKind)))
            {
                TargetConfig t = Target(kind);
                if (t == null || !(t.radius > 0) || !(t.length > 0) || !(t.width > 0) || !(t.height > 0) || !(t.strength > 0))
                {
                    return $"target {kind} is missing or incomplete";
                }
            }

            return !(aim.range > 0 && aim.deg > 0) ? "nothing can be aimed at"
                : !(cannon.ammunition > 0 && cannon.roundsPerSecond > 0 && cannon.reloadPerSecond > 0 && cannon.speed > 0
                    && cannon.life > 0 && cannon.near > 0 && cannon.strength > 0) ? "the cannon is incomplete"
                : !(missile.count > 0 && missile.reloadSeconds > 0 && missile.lockSeconds > 0 && missile.lockRange > 0 && missile.lockDeg > 0
                    && missile.keepDeg >= missile.lockDeg && missile.topSpeed > 0 && missile.turnDegPerSecond > 0 && missile.life > 0
                    && missile.fuse > 0 && missile.strength > 0) ? "the missile is incomplete"
                : !(bomb.count > 0 && bomb.reloadSeconds > 0 && bomb.gravity > 0 && bomb.drag >= 0 && bomb.blast > 0 && bomb.strength > 0)
                    ? "the bomb is incomplete"
                : !(flares.count > 0 && flares.reloadSeconds > 0 && flares.perDrop > 0 && flares.burnSeconds > 0 && flares.decoy >= 0
                    && flares.decoy <= 1 && flares.reach > 0) ? "the flares are incomplete"
                : !(guns.range > 0 && guns.roundsPerSecond > 0 && guns.speed > 0 && guns.burstSeconds > 0 && guns.near > 0 && guns.share > 0)
                    ? "the guns are incomplete"
                : !(launchers.range > launchers.nearest && launchers.lockSeconds > 0 && launchers.pauseSeconds > 0 && launchers.most > 0
                    && launchers.topSpeed > 0 && launchers.turnDegPerSecond > 0 && launchers.life > 0 && launchers.fuse > 0
                    && launchers.share > 0) ? "the launchers are incomplete"
                : null;
        }
    }

    /// <summary>What the game picks out by itself: the target ahead.</summary>
    [Serializable]
    public sealed class AimConfig
    {
        public double range;
        /// <summary>How far beside the flight path it may be.</summary>
        public double deg;
    }

    [Serializable]
    public sealed class CannonConfig
    {
        public int ammunition;
        public double roundsPerSecond;
        /// <summary>Rounds that come back in a second in which the cannon is silent.</summary>
        public double reloadPerSecond;
        /// <summary>Metres per second on top of the aircraft's own.</summary>
        public double speed;
        public double life;
        public double spreadDeg;
        /// <summary>Rounds go to the lead point when the flight path is this close to it.</summary>
        public double helpDeg;
        /// <summary>A round that passes a target this closely hits it.</summary>
        public double near;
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
        /// <summary>A locked target stays locked while it is within this angle.</summary>
        public double keepDeg;
        /// <summary>Metres per second on top of the aircraft's own.</summary>
        public double launchSpeed;
        public double acceleration;
        public double topSpeed;
        public double turnDegPerSecond;
        public double life;
        /// <summary>Metres from a target at which it goes off.</summary>
        public double fuse;
        public double strength;
    }

    [Serializable]
    public sealed class BombConfig
    {
        public int count;
        public double reloadSeconds;
        /// <summary>How fast it falls, m/s^2, and what the air takes from its speed, share per second.</summary>
        public double gravity;
        public double drag;
        /// <summary>Everything this close to where it lands is hit, the nearer the harder.</summary>
        public double blast;
        public double strength;
        /// <summary>A bomb that would land this close to a target falls onto it.</summary>
        public double helpRange;
    }

    [Serializable]
    public sealed class FlareConfig
    {
        /// <summary>Drops, not single flares.</summary>
        public int count;
        public double reloadSeconds;
        public int perDrop;
        public double burnSeconds;
        /// <summary>Chance that a missile goes after a drop instead of the player.</summary>
        public double decoy;
        /// <summary>Missiles further away than this do not notice the drop.</summary>
        public double reach;
    }

    /// <summary>The guns that shoot back, on land and on the boats.</summary>
    [Serializable]
    public sealed class GunSiteConfig
    {
        public double range;
        public double roundsPerSecond;
        public double speed;
        public double spreadDeg;
        public double burstSeconds;
        public double pauseSeconds;
        /// <summary>A round that passes the aircraft this closely hits it.</summary>
        public double near;
        /// <summary>Share of the strength of a part that one hit takes.</summary>
        public double share;
        /// <summary>Metres above the ground below which they leave an aircraft alone.</summary>
        public double lowest;
    }

    /// <summary>The missile launchers on the ground.</summary>
    [Serializable]
    public sealed class LauncherConfig
    {
        public double range;
        /// <summary>Share of the range that is left to them once the radar on their island is gone.</summary>
        public double blind;
        public double nearest;
        public double lockSeconds;
        public double pauseSeconds;
        /// <summary>No more missiles than this are after the player at the same time.</summary>
        public int most;
        public double launchSpeed;
        public double acceleration;
        public double topSpeed;
        public double turnDegPerSecond;
        /// <summary>A missile that has the player further off its nose than this has lost them.</summary>
        public double keepDeg;
        public double life;
        public double fuse;
        /// <summary>Share of its strength that the part nearest to the explosion loses.</summary>
        public double share;
        public double lowest;
    }

    [Serializable]
    public sealed class TargetConfig
    {
        public string kind;
        /// <summary>What counts as a hit: a ball around its middle.</summary>
        public double radius;
        /// <summary>What an aircraft can fly into: a box.</summary>
        public double length;
        public double width;
        public double height;
        public double strength;
        /// <summary>Metres per second, for what moves.</summary>
        public double speed;
        /// <summary>Points for destroying it.</summary>
        public int score;
    }
}
