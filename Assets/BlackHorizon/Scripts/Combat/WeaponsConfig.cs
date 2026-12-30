using System;

namespace BlackHorizon.Combat
{
    /// <summary>How hard the opponents make it. The player chooses it in the settings. The names are used by the data and the texts.</summary>
    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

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
        public FighterConfig fighters;
        public WaveConfig waves;
        public LevelConfig[] levels;

        public LevelConfig Level(Difficulty difficulty)
        {
            foreach (LevelConfig l in levels)
            {
                if (l.level == difficulty.ToString())
                {
                    return l;
                }
            }

            return null;
        }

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
                || targets == null || fighters == null || waves == null || waves.sizes == null || levels == null)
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

            foreach (Difficulty difficulty in (Difficulty[])Enum.GetValues(typeof(Difficulty)))
            {
                LevelConfig l = Level(difficulty);
                if (l == null || !(l.tough > 0) || !(l.hurt > 0) || !(l.luck > 0) || !(l.rest > 0) || !(l.turn > 0) || !IsChance(l.flares)
                    || !IsChance(l.wits) || !(l.pause > 0) || l.atOnce < 1 || l.least < 1 || l.most < l.least || l.most > FighterSet.Most)
                {
                    return $"level {difficulty} is missing or incomplete";
                }
            }

            foreach (int size in waves.sizes)
            {
                if (size < 1 || size > FighterSet.Most)
                {
                    return "a wave has an impossible size";
                }
            }

            return !(aim.circleDeg > 0 && aim.reach > 0) ? "the aim circle is incomplete"
                : !(cannon.shots > 0 && cannon.perSecond > 0 && cannon.backPerSecond > 0 && cannon.reach > 0 && cannon.damage > 0
                    && cannon.pace > 0) ? "the cannon is incomplete"
                : !(missile.count > 0 && missile.backSeconds > 0 && missile.fillSeconds > 0 && missile.reach > 0 && missile.damage > 0
                    && missile.pace > 0 && missile.shortest > 0 && missile.longest >= missile.shortest) ? "the missile is incomplete"
                : !(bomb.count > 0 && bomb.backSeconds > 0 && bomb.fallSeconds > 0 && bomb.ahead >= 0 && bomb.circle > 0 && bomb.damage > 0
                    && bomb.holdSeconds > 0 && bomb.near > 0 && bomb.far > bomb.near && bomb.wide > 0 && bomb.pushPace > 0)
                    ? "the bomb is incomplete"
                : !(flares.count > 0 && flares.backSeconds > 0 && flares.sparks > 0 && flares.seconds > 0 && IsChance(flares.chance))
                    ? "the flares are incomplete"
                : !(guns.reach > 0 && guns.burstSeconds > 0 && guns.restSeconds > 0 && guns.share > 0 && IsChance(guns.steady)
                    && IsChance(guns.turning)) ? "the guns are incomplete"
                : !(launchers.reach > 0 && launchers.warnSeconds > 0 && launchers.restSeconds > 0 && launchers.pace > 0
                    && launchers.shortest > launchers.dodgeSeconds && launchers.longest >= launchers.shortest && launchers.dodgeDeg > 0
                    && launchers.share > 0 && launchers.withoutRadar >= 1) ? "the launchers are incomplete"
                : !(fighters.health > 0 && fighters.size > 0 && fighters.ringReach > 0 && fighters.slowest > 0 && fighters.fastest > fighters.slowest && fighters.ahead > 0
                    && fighters.turnDeg > 0 && fighters.hardDeg >= fighters.turnDeg && fighters.climbDeg > 0 && fighters.lowest > 0
                    && fighters.highest > fighters.lowest && fighters.noseDeg > 0 && fighters.gunReach > 0
                    && fighters.missileReach > fighters.gunReach && IsChance(fighters.missileChance) && fighters.warnSeconds > 0 && fighters.showSeconds > 0
                    && fighters.attackSeconds > fighters.warnSeconds && fighters.nerveSeconds > 0 && fighters.breakSeconds > 0
                    && fighters.huntSeconds > 0 && fighters.huntWarnSeconds > 0 && fighters.huntPause > 0 && fighters.huntMissileSeconds > 0
                    && fighters.shakeDeg > 0 && fighters.shakeSeconds > 0 && IsChance(fighters.steady) && IsChance(fighters.turning)
                    && fighters.share > 0 && fighters.crashShare > 0) ? "the fighters are incomplete"
                : !(waves.sizes.Length > 0 && waves.firstSeconds > 0 && waves.pauseSeconds > 0 && waves.staySeconds > 0
                    && IsChance(waves.behind) && waves.far > 0 && waves.near > 0 && waves.sideDeg >= 0) ? "the waves are incomplete"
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
        /// <summary>Holding the button for this long opens the view of the bomb. A shorter tap drops at once.</summary>
        public double holdSeconds;
        /// <summary>
        /// The field in which the player pushes the mark about, in shares of how far ahead it runs by itself: from here to there, and so
        /// far to each side.
        /// </summary>
        public double near;
        public double far;
        public double wide;
        /// <summary>How much of that distance the thumb moves it in a second.</summary>
        public double pushPace;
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

    /// <summary>
    /// The fighters in the air. They are actors on a stage: each has a mood, a goal and a clock, and turns towards its goal no tighter than
    /// this file allows. What they shoot follows the rules of the guns and the launchers.
    /// </summary>
    [Serializable]
    public sealed class FighterConfig
    {
        public double health;
        /// <summary>Metres, for the signs around it and for where the streaks end.</summary>
        public double size;
        public int score;
        /// <summary>The ring of the player's missile only fills this close to it, so that one can see what one shoots at.</summary>
        public double ringReach;
        /// <summary>Metres per second. In between it is as fast as it takes to stay near the player.</summary>
        public double slowest;
        public double fastest;
        /// <summary>It likes to be this far ahead of the player.</summary>
        public double ahead;
        /// <summary>Degrees per second in an ordinary turn, and in an attack or when it turns away.</summary>
        public double turnDeg;
        public double hardDeg;
        public double climbDeg;
        /// <summary>Metres above the ground, and above the sea.</summary>
        public double lowest;
        public double highest;
        /// <summary>It can shoot at what is this close to its nose.</summary>
        public double noseDeg;
        public double gunReach;
        public double missileReach;
        /// <summary>Chance that an attack is one with a missile. The others are bursts.</summary>
        public double missileChance;
        public double warnSeconds;
        /// <summary>
        /// The player has a turn as well: before a fighter attacks, it has been ahead of the player for so long, where one can see it. This
        /// does not count for a clever one that gets behind the player.
        /// </summary>
        public double showSeconds;
        /// <summary>An attack that comes to nothing ends after this time.</summary>
        public double attackSeconds;
        /// <summary>After so long in the circle of the player it turns away hard, and for how long.</summary>
        public double nerveSeconds;
        public double breakSeconds;
        /// <summary>
        /// One that has got behind the player stays there for so long at most. Its first burst comes after huntWarnSeconds, and huntPause
        /// lies between two bursts.
        /// </summary>
        public double huntSeconds;
        public double huntWarnSeconds;
        public double huntPause;
        /// <summary>Whoever has not shaken it off after so long gets a missile from it as well, by the chance above.</summary>
        public double huntMissileSeconds;
        /// <summary>Whoever turns this far in one go has shaken it off, and so has whoever brakes for this long.</summary>
        public double shakeDeg;
        public double shakeSeconds;
        /// <summary>
        /// Like those of the guns: the chance that a burst hits someone who flies straight on, and someone who turns, and the share of the
        /// strength of a part that a hit takes.
        /// </summary>
        public double steady;
        public double turning;
        public double share;
        /// <summary>Share of the strength of a part that is gone when the two aircraft touch.</summary>
        public double crashShare;
    }

    /// <summary>When fighters come, and how many.</summary>
    [Serializable]
    public sealed class WaveConfig
    {
        /// <summary>How many there are in the first wave, the second and so on. The last number stays.</summary>
        public int[] sizes;
        /// <summary>Seconds of flight before the first one, and between two.</summary>
        public double firstSeconds;
        public double pauseSeconds;
        /// <summary>Whoever is still there after this time flies home.</summary>
        public double staySeconds;
        /// <summary>Chance that they come from behind and overtake the player. The others come from ahead.</summary>
        public double behind;
        /// <summary>How far away they appear ahead of the player and behind, and how far to the side at most.</summary>
        public double far;
        public double near;
        public double sideDeg;
    }

    /// <summary>What a level of difficulty changes. The numbers of all other sections are those of the middle one.</summary>
    [Serializable]
    public sealed class LevelConfig
    {
        public string level;
        /// <summary>Times the health of a fighter.</summary>
        public double tough;
        /// <summary>Times what a hit on the player takes.</summary>
        public double hurt;
        /// <summary>
        /// The luck of the opponents: times the chance that a burst hits, and times how far one has to turn to dodge a missile or to shake
        /// off a fighter.
        /// </summary>
        public double luck;
        /// <summary>Times the pauses between attacks and between waves.</summary>
        public double rest;
        /// <summary>Times how tight the fighters turn.</summary>
        public double turn;
        /// <summary>Chance that a missile of the player goes for the flares of a fighter.</summary>
        public double flares;
        /// <summary>Fighters in one wave at least and at most.</summary>
        public int least;
        public int most;
        /// <summary>
        /// How clever the fighters are: the chance that one gets behind the player and stays there, that one which was chased turns the
        /// tables, and how quickly another one comes to its help. With 0 they do none of it.
        /// </summary>
        public double wits;
        /// <summary>So many of them attack at the same time.</summary>
        public int atOnce;
        /// <summary>Seconds of peace between two attacks of fighters.</summary>
        public double pause;
    }
}
