namespace BlackHorizon.FlightPhysics
{
    /// <summary>Flow conditions and body rates seen by the airframe.</summary>
    public struct AeroState
    {
        /// <summary>Radians.</summary>
        public double alpha;
        public double beta;
        public double airspeed;
        public double mach;
        public double dynamicPressure;
        /// <summary>Body rates, rad/s.</summary>
        public double p;
        public double q;
        public double r;
        /// <summary>Centre of gravity, fraction of mean chord.</summary>
        public double cg;
        /// <summary>Wing height above the surface, metres.</summary>
        public double wingHeight;
    }

    /// <summary>
    /// Control surface positions. Angles are in degrees and keep the sign convention of the
    /// wind-tunnel data: negative elevator pitches up, negative aileron rolls right and
    /// negative rudder yaws right.
    /// </summary>
    public struct SurfacePositions
    {
        public double elevator;
        public double aileron;
        public double rudder;
        public double leadingEdge;
        /// <summary>0 retracted, 1 fully deployed.</summary>
        public double flap;
        public double speedBrake;
        public double gear;
    }

    /// <summary>Body-axis force and moment coefficients about the current centre of gravity.</summary>
    public struct AeroCoefficients
    {
        public double cx;
        public double cy;
        public double cz;
        public double cl;
        public double cm;
        public double cn;
    }

    /// <summary>Rolling and yawing moment coefficients per degree of surface deflection.</summary>
    public struct LateralControlPower
    {
        public double clAileron;
        public double clRudder;
        public double cnAileron;
        public double cnRudder;
    }

    /// <summary>
    /// One implementation per class of airframe. A tabulated fighter, a component build-up
    /// transport and a rotorcraft share this contract and nothing else.
    /// </summary>
    public interface IAeroModel
    {
        void Evaluate(in AeroState state, in SurfacePositions surfaces, out AeroCoefficients c);

        void EvaluateLateralControlPower(in AeroState state, out LateralControlPower power);

        /// <summary>
        /// Angle of attack (radians) at which the airframe would produce the requested normal
        /// force coefficient, holding everything else as it is now. Used by the flight control
        /// computer to turn a load factor demand into an angle of attack demand.
        /// </summary>
        double SolveAlpha(double normalForceCoefficient, in AeroState state, in SurfacePositions surfaces);
    }
}
