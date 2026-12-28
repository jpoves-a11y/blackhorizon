using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>
    /// Keeps the numbers a graphics chip works with small. Everything is drawn relative to this point, which jumps
    /// after the aircraft in steps of <see cref="Step"/>, so geometry stays precise far away from the airfield.
    /// </summary>
    public sealed class RenderOrigin
    {
        public const double Step = 512;
        private const double Reach = 1024;

        /// <summary>North-east-down; always at sea level.</summary>
        public Vec3d Value { get; private set; }

        /// <summary>Returns true when the origin moved and everything already placed must be placed again.</summary>
        public bool Follow(in Vec3d position)
        {
            if (Math.Abs(position.x - Value.x) <= Reach && Math.Abs(position.y - Value.y) <= Reach)
            {
                return false;
            }

            Value = new Vec3d(Math.Round(position.x / Step) * Step, Math.Round(position.y / Step) * Step, 0);
            return true;
        }
    }
}
