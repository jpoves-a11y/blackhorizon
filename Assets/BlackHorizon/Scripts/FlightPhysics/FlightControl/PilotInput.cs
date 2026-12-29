using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>What the pilot asks for this instant, already shaped by the active control scheme.</summary>
    [Serializable]
    public struct PilotInput
    {
        /// <summary>-1 push, +1 pull.</summary>
        public double pitch;
        /// <summary>-1 left, +1 right.</summary>
        public double roll;
        /// <summary>-1 left pedal, +1 right pedal.</summary>
        public double yaw;
        /// <summary>Lever position, 0 idle to 1 full afterburner.</summary>
        public double throttle;
        public double brakeLeft;
        public double brakeRight;
        public double speedBrake;
        public bool gearDown;

        /// <summary>
        /// 0: neutral stick commands one g, as in the real light-fighter control laws.
        /// 1: neutral stick holds the flight path, including the extra g needed in a turn.
        /// </summary>
        public double turnCompensation;

        /// <summary>
        /// Keeps the nose straight on the runway while the pedals are centred, and lets them turn it only as fast as the
        /// wheels can take at that speed.
        /// </summary>
        public bool runwayAssist;

        /// <summary>Help beyond physics. Only the arcade scheme asks for it.</summary>
        public PathHelp help;
    }
}
