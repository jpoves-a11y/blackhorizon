using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.AircraftSystems
{
    /// <summary>Position of every moving part of the model for one frame. Angles are in degrees.</summary>
    public struct AirframePose
    {
        /// <summary>Trailing edge down is positive for flaperons and stabilators, leading edge down for the slats.</summary>
        public double flaperonLeft;
        public double flaperonRight;
        public double stabilatorLeft;
        public double stabilatorRight;
        public double leadingEdge;
        /// <summary>Trailing edge to the right is positive.</summary>
        public double rudder;
        /// <summary>Opening of each speed brake petal.</summary>
        public double speedBrake;

        /// <summary>0 closed, 1 open.</summary>
        public double gearDoors;
        /// <summary>0 stowed, 1 down.</summary>
        public double gearStruts;
        /// <summary>Oleo travel used, metres.</summary>
        public double noseCompression;
        public double leftCompression;
        public double rightCompression;
        /// <summary>Positive right.</summary>
        public double noseSteer;
        /// <summary>Rolled angle, wrapped to one turn.</summary>
        public double noseWheel;
        public double leftWheel;
        public double rightWheel;

        /// <summary>0 closed, 1 fully open.</summary>
        public double nozzle;

        /// <summary>Cockpit controls, -1..1, throttle 0..1.</summary>
        public double stickPitch;
        public double stickRoll;
        public double pedals;
        public double throttle;

        private const double SpeedBrakeOpenDeg = 58;
        /// <summary>Part of the roll command that the tail takes over.</summary>
        private const double DifferentialTail = 0.25;

        public static AirframePose From(AircraftSimulation sim, in PilotInput input)
        {
            FlightTelemetry t = sim.Telemetry;
            SurfacePositions s = t.surfaces;
            StrutState[] struts = sim.Gear.Struts;
            double flap = s.flap * sim.Config.actuators.flapLimit;
            AirframePose p;
            p.flaperonLeft = flap - s.aileron;
            p.flaperonRight = flap + s.aileron;
            p.stabilatorLeft = s.elevator - DifferentialTail * s.aileron;
            p.stabilatorRight = s.elevator + DifferentialTail * s.aileron;
            p.leadingEdge = s.leadingEdge;
            p.rudder = -s.rudder;
            p.speedBrake = s.speedBrake * SpeedBrakeOpenDeg;
            // The doors lead on the way down and follow on the way up.
            p.gearDoors = SimMath.SmoothStep(0, 0.35, t.gear);
            p.gearStruts = SimMath.SmoothStep(0.2, 1, t.gear);
            p.noseCompression = struts[0].compression;
            p.leftCompression = struts[1].compression;
            p.rightCompression = struts[2].compression;
            p.noseSteer = struts[0].steerDeg;
            p.noseWheel = Turn(struts[0].wheelAngle);
            p.leftWheel = Turn(struts[1].wheelAngle);
            p.rightWheel = Turn(struts[2].wheelAngle);
            p.nozzle = t.nozzle;
            p.stickPitch = input.pitch;
            p.stickRoll = input.roll;
            p.pedals = input.yaw;
            p.throttle = input.throttle;
            return p;
        }

        private static double Turn(double radians) => radians * SimMath.Rad2Deg % 360.0;
    }
}
