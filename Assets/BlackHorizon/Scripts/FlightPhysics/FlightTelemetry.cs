namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Read-only snapshot of the flight in the units each consumer expects. HUD, audio, camera
    /// and scoring read this instead of reaching into the simulation.
    /// </summary>
    public struct FlightTelemetry
    {
        public double time;

        /// <summary>Radians.</summary>
        public double roll;
        public double pitch;
        public double heading;
        public double gamma;
        public double track;
        public double alpha;
        public double beta;

        /// <summary>What the pilot feels, in g, positive pressing into the seat.</summary>
        public double loadFactor;
        public double lateralG;
        public double axialG;
        public double maxLoadFactor;

        public double calibratedKnots;
        public double trueKnots;
        public double groundSpeedKnots;
        public double mach;
        public double altitudeFt;
        public double radarAltitudeFt;
        public double verticalSpeedFpm;
        public double dynamicPressure;

        public double throttle;
        public double enginePower;
        public double rpm;
        public double turbineTemperature;
        public double afterburner;
        public double nozzle;
        public double thrust;
        public double fuelFlowKgPerHour;
        public double fuelKg;
        public double fuelFraction;
        public bool engineRunning;

        public SurfacePositions surfaces;
        public double gear;
        public bool gearHandleDown;
        public bool weightOnWheels;
        /// <summary>The airframe itself lies on the ground or in the water.</summary>
        public bool onHull;
        public bool alphaLimiting;

        /// <summary>0..1 airframe shaking from separated flow, transonic shocks or the speed brake.</summary>
        public double buffet;
        /// <summary>0..1 worst tyre slide.</summary>
        public double skid;
        public SurfaceKind surfaceBelow;

        public Vec3d windNed;
    }

    public enum FlightEventKind
    {
        Liftoff,
        Touchdown,
        HullScrape,
        GearCollapse,
        OverStress,
        FuelExhausted,
        Crash,
        /// <summary>Something came off. <see cref="FlightEvent.parts"/> says what.</summary>
        PartLost,
    }

    /// <summary>What an aircraft or one of its parts was lost to. Names are used by the texts, so new ones go to the end.</summary>
    public enum CrashCause
    {
        None,
        Terrain,
        Water,
        GearCollapse,
        StructuralFailure,
        Tree,
        Building,
        Mast,
        Vehicle,
        Aircraft,
        /// <summary>Came to rest on the water, more or less in one piece.</summary>
        Ditched,
        /// <summary>Came to rest on its belly and will not fly again.</summary>
        Stranded,
        Ship,
        /// <summary>Hit by a missile or by a gun from the ground.</summary>
        Missile,
        Gunfire,
        /// <summary>Hit by the gun of an enemy fighter.</summary>
        Fighter,
    }

    public struct FlightEvent
    {
        public FlightEventKind kind;
        public CrashCause cause;
        /// <summary>Metres per second for contacts, g for overstress.</summary>
        public double severity;
        /// <summary>Hull point involved, when there is one.</summary>
        public string part;
        /// <summary>What came off: one bit per <see cref="AirframePart"/>.</summary>
        public uint parts;
        /// <summary>Where it happened. For a crash, where the aircraft was.</summary>
        public Vec3d position;
    }
}
