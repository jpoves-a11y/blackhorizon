using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Combat
{
    /// <summary>A drawn curve between two places. The longer the swing at an end, the wider the bend there.</summary>
    public struct Curve
    {
        public Vec3d from;
        public Vec3d to;
        /// <summary>Which way it leaves and which way it arrives.</summary>
        public Vec3d leaving;
        public Vec3d arriving;

        public Curve(in Vec3d from, in Vec3d to, in Vec3d leaving, in Vec3d arriving)
        {
            this.from = from;
            this.to = to;
            this.leaving = leaving;
            this.arriving = arriving;
        }

        /// <param name="s">0 at the beginning to 1 at the end.</param>
        public Vec3d At(double s)
        {
            double r = 1 - s;
            return from * (r * r * (1 + 2 * s)) + leaving * (s * r * r) + to * (s * s * (3 - 2 * s)) - arriving * (s * s * r);
        }

        /// <summary>The direction of travel there, of length 1.</summary>
        public Vec3d Heading(double s)
        {
            double r = 1 - s;
            return ((to - from) * (6 * s * r) + leaving * (r * (1 - 3 * s)) + arriving * (s * (3 * s - 2))).Normalized;
        }
    }

    /// <summary>A streak of light that shows a shot. What it does was settled when it was fired.</summary>
    public struct Streak
    {
        public Vec3d from;
        public Vec3d to;
        public double clock;
        /// <summary>Seconds it takes. Zero for a free place in the list.</summary>
        public double seconds;
        /// <summary>The target that it hits, a place in <see cref="FoeList"/>, or -1.</summary>
        public int target;
        /// <summary>From an opponent towards the player.</summary>
        public bool atPlayer;
        /// <summary>It ends this far beside the middle of what it is meant for.</summary>
        public Vec3d beside;

        public bool Live => seconds > 0;
        public Vec3d Position => Vec3d.Lerp(from, to, Math.Min(1, clock / seconds));
    }

    public enum RocketFate
    {
        OnItsWay,
        /// <summary>The player turned in time. It flies past.</summary>
        Dodged,
        /// <summary>It goes for the flares.</summary>
        Fooled,
    }

    /// <summary>A missile as a picture: it follows its curve and arrives when its clock runs out.</summary>
    public struct Rocket
    {
        public Curve curve;
        public double clock;
        /// <summary>Seconds it takes. Zero for a free place in the list.</summary>
        public double seconds;
        /// <summary>Seconds since this place in the list became free, so that its smoke can fade.</summary>
        public double gone;
        /// <summary>The target it is meant for, or whoever sent it: a place in <see cref="FoeList"/>, or -1 when that one has gone.</summary>
        public int target;
        public bool atPlayer;
        /// <summary>For the lesson: flares always beat it, and it never hits.</summary>
        public bool gentle;
        public RocketFate fate;
        /// <summary>Degrees that the player has turned since the moment to dodge began.</summary>
        public double turned;
        public Vec3d position;
        public Vec3d heading;

        public bool Live => seconds > 0;
        public double Left => seconds - clock;
    }

    /// <summary>A bomb on the way to its mark.</summary>
    public struct Drop
    {
        public Vec3d from;
        public Vec3d to;
        /// <summary>Metres per second downwards at the beginning.</summary>
        public double sinking;
        public double clock;
        public double seconds;
        public int target;

        public bool Live => seconds > 0;

        public Vec3d At(double s)
        {
            Vec3d p = Vec3d.Lerp(from, to, s);
            p.z = from.z + sinking * seconds * s * (1 - s) + (to.z - from.z) * s * s;
            return p;
        }

        public Vec3d Position => At(Math.Min(1, clock / seconds));
        public Vec3d Heading => (At(Math.Min(1, clock / seconds + 0.01)) - At(Math.Min(1, clock / seconds) - 0.01)).Normalized;
    }

    /// <summary>One of the lights of a flare drop.</summary>
    public struct Spark
    {
        public Vec3d position;
        public Vec3d velocity;
        /// <summary>Seconds it still shines.</summary>
        public double left;
    }
}
