using System;

namespace BlackHorizon.Combat
{
    /// <summary>
    /// The numbers of the arcade fight, from Data/Combat/weapons.json. It is a game of circles, clocks and dice: what is inside
    /// the aim circle can be hit, a ring fills up, a clock runs out, a chance is drawn. Whatever flies is a picture that moves
    /// along a drawn curve and arrives when its clock says so. All values are chosen for play. Metres, seconds and degrees.
    /// </summary>
    [Serializable]
    public sealed class WeaponsConfig
    {
        public AimConfig aim;
        public CannonConfig cannon;
        public MissileConfig missile;
        public BombConfig bomb;
        public FlareConfig flares;
        public GunConfig guns;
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
                if (t == null || !(t.health > 0) || !(t.length > 0) || !(t.width > 0) || !(t.height > 0))
                {
                    return $"target {kind} is missing or incomplete";
                }
            }

            return !(aim.circleDeg > 0 && aim.reach > 0) ? "the aim circle is incomplete"
                : !(cannon.shots > 0 && cannon.perSecond > 0 && cannon.backPerSecond > 0 && cannon.reach > 0 && cannon.damage > 0
                    && cannon.pace > 0) ? "the cannon is incomplete"
                : !(missile.count > 0 && missile.backSeconds > 0 && missile.fillSeconds > 0 && missile.reach > 0 && missile.damage > 0
                    && missile.pace > 0 && missile.shortest > 0 && missile.longest >= missile.shortest) ? "the missile is incomplete"
                : !(bomb.count > 0 && bomb.backSeconds > 0 && bomb.fallSeconds > 0 && bomb.ahead >= 0 && bomb.circle > 0 && bomb.damage > 0)
                    ? "the bomb is incomplete"
                : !(flares.count > 0 && flares.backSeconds > 0 && flares.sparks > 0 && flares.seconds > 0 && IsChance(flares.chance))
                    ? "the flares are incomplete"
                : !(guns.reach > 0 && guns.burstSeconds > 0 && guns.restSeconds > 0 && guns.share > 0 && IsChance(guns.steady)
                    && IsChance(guns.turning)) ? "the guns are incomplete"
                : !(launchers.reach > 0 && launchers.warnSeconds > 0 && launchers.restSeconds > 0 && launchers.pace > 0
                    && launchers.shortest > launchers.dodgeSeconds && launchers.longest >= launchers.shortest && launchers.dodgeDeg > 0
                    && launchers.share > 0 && launchers.withoutRadar >= 1) ? "the launchers are incomplete"
                : null;
        }

        private static bool IsChance(double p) => p >= 0 && p <= 1;
    }

    [Serializable]
    public sealed class AimConfig
    {
        /// <summary>Half the width of the aim circle around the flight path marker.</summary>
        public double circleDeg;
        /// <summary>Targets further away than this are not picked.</summary>
        public double reach;
    }

    [Serializable]
    public sealed class CannonConfig
    {
        public int shots;
        public double perSecond;
        /// <summary>Shots that come back in a second in which the button is not held.</summary>
        public double backPerSecond;
        public double reach;
        /// <summary>Health that one shot takes.</summary>
        public double damage;
        /// <summary>How fast the streaks look, metres per second.</summary>
        public double pace;
    }

    [Serializable]
    public sealed class MissileConfig
    {
        public int count;
        public double backSeconds;
        /// <summary>The ring is full after a target has been in the circle for this long.</summary>
        public double fillSeconds;
        public double reach;
        public double damage;
        /// <summary>How fast it looks, and the shortest and the longest time it is on its way.</summary>
        public double pace;
        public double shortest;
        public double longest;
    }

    [Serializable]
    public sealed class BombConfig
    {
        public int count;
        public double backSeconds;
        /// <summary>Seconds that a drop from 100 metres takes.</summary>
        public double fallSeconds;
        /// <summary>
        /// Metres per second by which it is faster than the aircraft. It flies ahead in an arc, so the player sees it, and its mark
        /// stays inside the picture.
        /// </summary>
        public double ahead;
        /// <summary>Everything inside this circle around the mark is hit, the middle hardest.</summary>
        public double circle;
        /// <summary>A mark this close to a target jumps onto it.</summary>
        public double magnet;
        public double damage;
    }

    [Serializable]
    public sealed class FlareConfig
    {
        public int count;
        public double backSeconds;
        /// <summary>Lights in one drop, and how long they shine.</summary>
        public int sparks;
        public double seconds;
        /// <summary>Chance that a missile on its way to the player goes for the lights instead.</summary>
        public double chance;
    }

    /// <summary>What the guns on land and on the boats do: a burst of streaks, and a dice at the end of it.</summary>
    [Serializable]
    public sealed class GunConfig
    {
        public double reach;
        /// <summary>Metres above the ground below which they do not notice an aircraft.</summary>
        public double lowest;
        public double burstSeconds;
        public double restSeconds;
        /// <summary>Chance that a burst hits someone who flies straight on, and someone who turns.</summary>
        public double steady;
        public double turning;
        /// <summary>Share of the strength of a part that a hit takes.</summary>
        public double share;
    }

    /// <summary>What the launchers do: a warning, a missile with a clock, and a moment in which a turn dodges it.</summary>
    [Serializable]
    public sealed class LauncherConfig
    {
        public double reach;
        public double lowest;
        public double warnSeconds;
        /// <summary>The warning takes so many times longer once the radar on their island is gone.</summary>
        public double withoutRadar;
        public double restSeconds;
        public double pace;
        public double shortest;
        public double longest;
        /// <summary>Whoever turns this far in the last seconds has dodged it.</summary>
        public double dodgeSeconds;
        public double dodgeDeg;
        public double share;
    }

    [Serializable]
    public sealed class TargetConfig
    {
        public string kind;
        public double health;
        /// <summary>The box that an aircraft can fly into.</summary>
        public double length;
        public double width;
        public double height;
        /// <summary>Metres per second, for what moves.</summary>
        public double speed;
        /// <summary>Points for destroying it.</summary>
        public int score;
    }
}
