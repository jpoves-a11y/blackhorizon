using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Everything the simulation needs to fly one aircraft type. Plain serialisable data with
    /// public fields, so the same JSON file loads through Unity's JsonUtility on device and
    /// through System.Text.Json in the headless test harness.
    /// </summary>
    [Serializable]
    public sealed class AircraftConfig
    {
        public string id;
        public string displayName;
        /// <summary>Which aerodynamic model class interprets <see cref="aero"/>.</summary>
        public string aeroModel = "tabulated";
        public string[] sources;

        public MassConfig mass = new MassConfig();
        public GeometryConfig geometry = new GeometryConfig();
        public AeroConfig aero = new AeroConfig();
        public EngineConfig engine = new EngineConfig();
        public GearConfig gear = new GearConfig();
        public ActuatorConfig actuators = new ActuatorConfig();
        public FlightControlConfig control = new FlightControlConfig();
        public LimitConfig limits = new LimitConfig();
        public ContactPointConfig[] hullPoints = Array.Empty<ContactPointConfig>();
        public PartConfig[] parts = Array.Empty<PartConfig>();

        /// <summary>Returns null when the configuration is usable, otherwise the first problem found.</summary>
        public string Validate()
        {
            if (string.IsNullOrEmpty(id)) return "id is missing";
            if (mass.emptyKg <= 0) return "mass.emptyKg must be positive";
            if (geometry.wingArea <= 0 || geometry.wingSpan <= 0 || geometry.meanChord <= 0) return "geometry is incomplete";
            string aeroProblem = aero.Validate();
            if (aeroProblem != null) return aeroProblem;
            string engineProblem = engine.Validate();
            if (engineProblem != null) return engineProblem;
            if (gear.struts == null || gear.struts.Length < 3) return "gear needs at least three struts";
            return ValidateParts();
        }

        private string ValidateParts()
        {
            if (parts == null || parts.Length == 0 || parts[0].part != nameof(AirframePart.Fuselage)) return "parts have to begin with the fuselage";
            foreach (PartConfig p in parts)
            {
                if (!Enum.IsDefined(typeof(AirframePart), p.part ?? "")) return $"parts: unknown part '{p.part}'";
                if (!string.IsNullOrEmpty(p.on) && Array.FindIndex(parts, q => q.part == p.on) < 0) return $"parts: '{p.part}' hangs on the missing part '{p.on}'";
                if (p.breakSpeed <= 0 || p.toughness <= 0 || p.massKg <= 0) return $"parts: '{p.part}' needs strength and mass";
                bool panel = AirframeDamage.Parse(p.part) >= (AirframePart)AirframeDamage.Structural;
                if (panel != (p.holdsTo > 0 && p.holdsTo < 1)) return $"parts: '{p.part}': only a panel falls off by itself, and it needs holdsTo";
            }

            foreach (AirframePart needed in new[] { AirframePart.LeftWing, AirframePart.RightWing, AirframePart.NoseGear, AirframePart.LeftGear, AirframePart.RightGear })
            {
                if (Array.FindIndex(parts, q => q.part == needed.ToString()) < 0) return $"parts: '{needed}' is missing";
            }

            foreach (ContactPointConfig c in hullPoints)
            {
                if (Array.FindIndex(parts, q => q.part == c.part) < 0) return $"hullPoints: '{c.name}' belongs to no part";
            }

            return null;
        }
    }

    [Serializable]
    public sealed class MassConfig
    {
        /// <summary>Ready to fly without fuel: structure, pilot, fixed equipment and wingtip missiles.</summary>
        public double emptyKg;
        public double fuelCapacityKg;

        /// <summary>Inertia with empty tanks, kg m^2.</summary>
        public double ixx;
        public double iyy;
        public double izz;
        public double ixz;

        /// <summary>Added inertia with full tanks, kg m^2.</summary>
        public double fuelIxx;
        public double fuelIyy;
        public double fuelIzz;

        /// <summary>Centre of gravity as a fraction of mean chord, tanks empty and full.</summary>
        public double cgEmpty;
        public double cgFull;
    }

    [Serializable]
    public sealed class GeometryConfig
    {
        public double wingArea;
        public double wingSpan;
        public double meanChord;
        /// <summary>Moment reference for the aerodynamic data, fraction of mean chord.</summary>
        public double referenceCg;
        /// <summary>Height of the wing above the tyre contact plane when standing, metres.</summary>
        public double wingHeight;
        public double oswaldEfficiency = 0.85;
        /// <summary>Pilot's eye relative to the centre of gravity, body axes, metres.</summary>
        public Vec3d pilotEye;
    }

    /// <summary>
    /// Wind-tunnel tables in the layout used by NASA TP-1538: body-axis coefficients against
    /// angle of attack, sideslip and control deflection. All angles in degrees.
    /// </summary>
    [Serializable]
    public sealed class AeroConfig
    {
        public double[] alpha;
        public double[] elevator;
        public double[] betaAbs;
        public double[] beta;

        /// <summary>Axial force [elevator, alpha].</summary>
        public double[] cx;
        /// <summary>Normal force at zero sideslip and elevator [alpha].</summary>
        public double[] cz;
        /// <summary>Pitching moment [elevator, alpha].</summary>
        public double[] cm;
        /// <summary>Rolling and yawing moment due to sideslip [|beta|, alpha].</summary>
        public double[] cl;
        public double[] cn;
        /// <summary>Control power for full aileron and rudder [beta, alpha].</summary>
        public double[] clAileron;
        public double[] clRudder;
        public double[] cnAileron;
        public double[] cnRudder;

        /// <summary>Damping derivatives against alpha.</summary>
        public double[] cxq;
        public double[] cyr;
        public double[] cyp;
        public double[] czq;
        public double[] clr;
        public double[] clp;
        public double[] cmq;
        public double[] cnr;
        public double[] cnp;

        public double cyBetaPerDeg;
        public double cyAileronFull;
        public double cyRudderFull;
        public double czElevatorFull;

        /// <summary>Deflections at which the "full" control-power values were measured.</summary>
        public double elevatorFullDeg;
        public double aileronFullDeg;
        public double rudderFullDeg;

        public CompressibilityConfig compressibility = new CompressibilityConfig();
        public ConfigurationIncrements increments = new ConfigurationIncrements();

        public string Validate()
        {
            string axis = LookupTable.ValidateAxis(alpha, "aero.alpha")
                ?? LookupTable.ValidateAxis(elevator, "aero.elevator")
                ?? LookupTable.ValidateAxis(betaAbs, "aero.betaAbs")
                ?? LookupTable.ValidateAxis(beta, "aero.beta");
            if (axis != null) return axis;

            int a = alpha.Length;
            return Size(cx, elevator.Length * a, nameof(cx))
                ?? Size(cz, a, nameof(cz))
                ?? Size(cm, elevator.Length * a, nameof(cm))
                ?? Size(cl, betaAbs.Length * a, nameof(cl))
                ?? Size(cn, betaAbs.Length * a, nameof(cn))
                ?? Size(clAileron, beta.Length * a, nameof(clAileron))
                ?? Size(clRudder, beta.Length * a, nameof(clRudder))
                ?? Size(cnAileron, beta.Length * a, nameof(cnAileron))
                ?? Size(cnRudder, beta.Length * a, nameof(cnRudder))
                ?? Size(cxq, a, nameof(cxq)) ?? Size(cyr, a, nameof(cyr)) ?? Size(cyp, a, nameof(cyp))
                ?? Size(czq, a, nameof(czq)) ?? Size(clr, a, nameof(clr)) ?? Size(clp, a, nameof(clp))
                ?? Size(cmq, a, nameof(cmq)) ?? Size(cnr, a, nameof(cnr)) ?? Size(cnp, a, nameof(cnp))
                ?? compressibility.Validate();
        }

        private static string Size(double[] table, int expected, string name)
            => table != null && table.Length == expected ? null : $"aero.{name}: expected {expected} values, found {table?.Length ?? 0}";
    }

    /// <summary>
    /// Mach corrections applied on top of the low-speed tables. The wind-tunnel data stops at
    /// Mach 0.6, so everything here is an engineering estimate rather than measured data.
    /// </summary>
    [Serializable]
    public sealed class CompressibilityConfig
    {
        public double[] mach;
        /// <summary>Zero-lift drag added to the low-speed value.</summary>
        public double[] waveDrag;
        /// <summary>Multiplier on normal force.</summary>
        public double[] liftFactor;
        /// <summary>Rearward shift of the aerodynamic centre, fraction of chord.</summary>
        public double[] acShift;
        /// <summary>Multiplier on control power.</summary>
        public double[] controlFactor;
        /// <summary>Multiplier on damping derivatives.</summary>
        public double[] dampingFactor;

        public string Validate()
        {
            string axis = LookupTable.ValidateAxis(mach, "aero.compressibility.mach");
            if (axis != null) return axis;
            int n = mach.Length;
            bool ok = waveDrag?.Length == n && liftFactor?.Length == n && acShift?.Length == n
                && controlFactor?.Length == n && dampingFactor?.Length == n;
            return ok ? null : "aero.compressibility: every column needs one value per Mach breakpoint";
        }
    }

    [Serializable]
    public sealed class ConfigurationIncrements
    {
        public double gearDrag;
        public double gearPitch;
        public double flapLift;
        public double flapDrag;
        public double flapPitch;
        public double speedBrakeDrag;
        public double speedBrakePitch;
        public double storesDrag;
    }

    /// <summary>Installed thrust and response of one afterburning turbofan.</summary>
    [Serializable]
    public sealed class EngineConfig
    {
        /// <summary>Breakpoints in feet, matching the published thrust tables.</summary>
        public double[] altitudeFt;
        public double[] mach;
        /// <summary>Thrust in pounds-force [altitude, mach], converted on load.</summary>
        public double[] idle;
        public double[] military;
        public double[] maximum;

        /// <summary>Throttle lever position at the military power detent.</summary>
        public double militaryDetent = 0.77;
        /// <summary>Angular momentum of the spool about body x, kg m^2/s.</summary>
        public double angularMomentum;
        /// <summary>Thrust line below the centre of gravity (positive pitches the nose up), metres.</summary>
        public double thrustLineOffset;
        /// <summary>Thrust-specific fuel consumption, kg per newton per second.</summary>
        public double tsfcMilitary;
        public double tsfcAfterburner;
        public double idleFuelFlow;
        /// <summary>Fuel and thrust multiplier for tuning a type against its data sheet.</summary>
        public double thrustScale = 1.0;

        public string Validate()
        {
            string axis = LookupTable.ValidateAxis(altitudeFt, "engine.altitudeFt")
                ?? LookupTable.ValidateAxis(mach, "engine.mach");
            if (axis != null) return axis;
            int n = altitudeFt.Length * mach.Length;
            bool ok = idle?.Length == n && military?.Length == n && maximum?.Length == n;
            return ok ? null : $"engine: thrust tables need {n} values";
        }
    }

    [Serializable]
    public sealed class GearConfig
    {
        public StrutConfig[] struts = Array.Empty<StrutConfig>();
        public double extendSeconds = 5.0;
        public double maxExtendSpeedKnots = 300.0;
        /// <summary>Sink rate the structure absorbs without damage, and the rate that collapses it, m/s.</summary>
        public double limitSinkRate = 3.0;
        public double ultimateSinkRate = 5.5;
        public double steeringMaxDeg = 32.0;
        public double steeringHighSpeedDeg = 4.0;
    }

    [Serializable]
    public sealed class StrutConfig
    {
        public string name;
        /// <summary>Tyre contact point with the strut fully extended, body axes relative to the CG.</summary>
        public Vec3d contact;
        public double stroke;
        /// <summary>N/m</summary>
        public double spring;
        /// <summary>N s/m in compression and rebound.</summary>
        public double damperCompression;
        public double damperRebound;
        public double brakeFactor;
        public bool steerable;
        /// <summary>-1 left, 0 centre, +1 right: which brake pedal acts on this wheel.</summary>
        public int side;
        public double tyreRadius;
    }

    [Serializable]
    public sealed class ActuatorConfig
    {
        public double elevatorLimit = 25.0;
        public double elevatorRate = 60.0;
        public double aileronLimit = 21.5;
        public double aileronRate = 80.0;
        public double rudderLimit = 30.0;
        public double rudderRate = 120.0;
        public double bandwidth = 20.2;
        public double leadingEdgeLimit = 25.0;
        public double leadingEdgeRate = 25.0;
        public double flapLimit = 20.0;
        public double flapSeconds = 3.0;
        public double speedBrakeSeconds = 1.6;
    }

    /// <summary>Handling qualities the flight control computer tries to deliver.</summary>
    [Serializable]
    public sealed class FlightControlConfig
    {
        public double maxLoadFactor = 9.0;
        public double minLoadFactor = -3.0;
        /// <summary>
        /// Gear-down stick range. Kept narrow on purpose: at approach speed a wide load factor range
        /// turns small corrections into large flight path changes and invites pilot-induced oscillation.
        /// </summary>
        public double maxLoadFactorGearDown = 1.9;
        public double minLoadFactorGearDown = 0.4;
        public double alphaLimitDeg = 25.0;
        public double alphaLimitGearDownDeg = 18.0;
        public double negativeAlphaLimitDeg = -8.0;
        public double alphaBandwidth = 3.2;
        public double pitchRateBandwidth = 9.0;
        public double maxPitchRateDeg = 45.0;
        public double maxRollRateDeg = 280.0;
        public double maxRollRateGearDownDeg = 110.0;
        public double rollBandwidth = 4.5;
        public double maxSideslipDeg = 10.0;
        public double sideslipBandwidth = 1.6;
        public double yawRateBandwidth = 4.5;
        /// <summary>Pitch attitude the ground law will not exceed, to keep the nozzle off the runway.</summary>
        public double tailStrikePitchDeg = 13.0;
    }

    [Serializable]
    public sealed class LimitConfig
    {
        public double maxCalibratedKnots = 800.0;
        public double maxMach = 2.0;
        public double structuralLoadFactor = 11.5;
        public double serviceCeilingFt = 50000.0;
        public double approachAlphaDeg = 13.0;
    }

    /// <summary>A place on the airframe that should not touch the ground.</summary>
    [Serializable]
    public sealed class ContactPointConfig
    {
        public string name;
        /// <summary>The <see cref="AirframePart"/> that suffers.</summary>
        public string part;
        public Vec3d position;
        /// <summary>Contact here is only a scrape below this closing speed, m/s.</summary>
        public double toleranceSpeed;
    }

    /// <summary>A part that can be damaged or lost: where it is, how strong it is and what goes with it.</summary>
    [Serializable]
    public sealed class PartConfig
    {
        /// <summary>Name of an <see cref="AirframePart"/>.</summary>
        public string part;
        /// <summary>The part it hangs on and goes along with. Empty: the fuselage.</summary>
        public string on;
        /// <summary>A panel falls off when what it hangs on has less of its strength left than this, 0..1. Nothing else uses it.</summary>
        public double holdsTo;
        /// <summary>Its middle line, body axes relative to the centre of gravity, and how far it reaches around that line, metres.</summary>
        public Vec3d from;
        public Vec3d to;
        public double halfWidth;
        public double halfHeight;
        public double massKg;
        /// <summary>Meeting firm ground at this closing speed breaks it, m/s.</summary>
        public double breakSpeed;
        /// <summary>Share of its strength that a second of sliding over grass at 70 m/s takes away.</summary>
        public double wear;
        /// <summary>Hits of a cannon that it survives.</summary>
        public double toughness;
        /// <summary>Share of the lift that goes with it, and how far from the middle that share acts, metres.</summary>
        public double lift;
        public double arm;
        /// <summary>Drag of the torn end, as a drag coefficient of the wing area.</summary>
        public double tornDrag;
    }
}
