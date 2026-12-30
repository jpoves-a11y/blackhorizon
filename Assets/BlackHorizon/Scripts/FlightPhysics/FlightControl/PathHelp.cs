using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// What the arcade scheme wants the flight path to do. Wings and engine deliver what they can, and the simulation adds
    /// what is missing as a push that no real aircraft gets, while the nose follows the path without the lag of the tail.
    /// The load on the structure, the instruments and the sounds know nothing of that push. Left at its default, the
    /// aircraft flies on physics alone.
    /// </summary>
    [Serializable]
    public struct PathHelp
    {
        public bool active;
        /// <summary>How the flight path turns: a rotation in world axes, radians per second.</summary>
        public Vec3d turning;
        /// <summary>How fast the aircraft rolls about its flight path, radians per second, positive to the right.</summary>
        public double rolling;
        /// <summary>Change of speed along the path, m/s^2, whatever engine and drag say.</summary>
        public double acceleration;
        /// <summary>
        /// Too slow for the wings: the aircraft falls, and its nose follows. The turn then is one about the vertical, and the
        /// acceleration comes on top of the weight and points where the nose does.
        /// </summary>
        public bool falling;
    }
}
