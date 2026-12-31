using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>What a fighter has in mind. Every mood is a goal to fly to and a clock.</summary>
    public enum FighterMood
    {
        /// <summary>A free place in the list.</summary>
        Gone,
        /// <summary>It weaves ahead of the player, where it can be seen.</summary>
        Roaming,
        /// <summary>It turns towards the player and shoots once: a burst or a missile.</summary>
        Attacking,
        /// <summary>It flies on past the player.</summary>
        Passing,
        /// <summary>It has been in the circle for too long, or a missile is coming: it turns away hard.</summary>
        Breaking,
        /// <summary>It flies home.</summary>
        Leaving,
        /// <summary>Shot down: it burns and tumbles to the ground.</summary>
        Falling,
        /// <summary>It gets behind the player and stays there, burst after burst, until it is shaken off. Never two at a time.</summary>
        Hunting,
        /// <summary>Shaken off: it shoots past the player, and then it is right ahead for a moment and minds nothing.</summary>
        Overtaking,
        /// <summary>It flies to a place and minds nothing else, and there it is gone. A story sends them.</summary>
        Errand,
    }

    /// <summary>Which model is drawn. The rules are the same for all of them.</summary>
    public enum FighterLook
    {
        Korshun,
        Wraith,
        Drone,
        /// <summary>One of the player's own side.</summary>
        Kestrel,
    }

    /// <summary>
    /// An opponent in the air. It is an actor and not a simulated aircraft: it turns towards a goal and leans into the turn, because that
    /// looks right and is easy to follow.
    /// </summary>
    public struct Fighter
    {
        public FighterMood mood;
        /// <summary>North-east-down.</summary>
        public Vec3d position;
        /// <summary>Radians: clockwise from north, upwards, and right wing down.</summary>
        public double heading;
        public double climb;
        public double bank;
        /// <summary>Metres per second. For one that falls only the part along the ground.</summary>
        public double speed;
        public double sinking;
        /// <summary>Radians per second to the right.</summary>
        public double turning;
        public double health;
        public double whole;
        /// <summary>Seconds in this mood, and after how many it ends.</summary>
        public double clock;
        public double until;
        /// <summary>Seconds it has been in the circle of the player. Below zero it does not mind yet.</summary>
        public double nerves;
        /// <summary>Seconds it has been ahead of the player, in the picture, since it came or attacked last.</summary>
        public double shown;
        /// <summary>The side of the player it prefers, 1 for right and -1 for left, and where it is in its weaving, radians.</summary>
        public int side;
        public double weave;
        /// <summary>It wants to be this far ahead of the player, metres.</summary>
        public double ahead;
        /// <summary>In this attack it uses a missile and not its gun.</summary>
        public bool missile;
        /// <summary>
        /// It is behind the player now, close enough to shoot; for how long all in all; and 0..1, how much the player has done to get rid
        /// of it.
        /// </summary>
        public bool behind;
        public double sits;
        public double shaken;
        /// <summary>Shaken off and on its way past the player, but not ahead yet.</summary>
        public bool rushes;
        /// <summary>It has just flown past or turned away, and means to get behind the player next.</summary>
        public bool eager;
        /// <summary>Seconds in which it leaves the player alone.</summary>
        public double peace;
        /// <summary>How often it has turned away. Every second time it swings back halfway.</summary>
        public int breaks;
        /// <summary>Where it was shot down and how fast it was then. One of its wings goes its own way from there.</summary>
        public Vec3d torn;
        public Vec3d tornSpeed;
        /// <summary>For the lesson: it neither shoots nor turns away, and it may lead the player towards a place.</summary>
        public bool tame;
        public bool leads;
        public Vec3d place;
        // What a story asks for.
        /// <summary>Somebody with a name, or nothing. For one on an errand it is whom it wants to reach.</summary>
        public string name;
        public FighterLook look;
        /// <summary>Whom it is after: 0 for the player, or else one of <see cref="Battle.Wards"/>, counted from 1.</summary>
        public int chases;
        /// <summary>It only wants to stay behind the player and does not shoot.</summary>
        public bool harmless;
        /// <summary>With this share of its health left it flies home instead of being shot down, 0 for never.</summary>
        public double givesUp;
        /// <summary>Seconds it has been near the one it is after, without the player minding.</summary>
        public double raids;

        public bool There => mood != FighterMood.Gone;
        /// <summary>It is after the player just now.</summary>
        public bool Attacks => mood == FighterMood.Attacking || mood == FighterMood.Hunting;
        /// <summary>In one piece, so that it can be aimed at.</summary>
        public bool Flies => mood != FighterMood.Gone && mood != FighterMood.Falling;
        /// <summary>1 whole to 0 destroyed.</summary>
        public double Share => Flies ? health / whole : 0;

        public Vec3d Velocity => mood == FighterMood.Falling
            ? new Vec3d(Math.Cos(heading) * speed, Math.Sin(heading) * speed, sinking)
            : Forward * speed;

        /// <summary>The way it flies, of length 1.</summary>
        public Vec3d Forward => new Vec3d(Math.Cos(climb) * Math.Cos(heading), Math.Cos(climb) * Math.Sin(heading), -Math.Sin(climb));

        /// <summary>A place on the aircraft: metres ahead, to the right and downwards.</summary>
        public Vec3d At(double ahead, double right, double down)
            => position + Quatd.FromEuler(bank, climb, heading).Rotate(new Vec3d(ahead, right, down));
    }
}
