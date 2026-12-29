using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// In the arcade scheme the throttle sets a speed. This class says how hard to change the speed to get there, and what
    /// the engine does meanwhile, so that it looks and sounds right. <see cref="PathHelp"/> covers what the engine lacks:
    /// neither a turn nor a climb slows the aircraft down. On the way in to land it can look after the speed by itself.
    /// </summary>
    public sealed class CruiseControl
    {
        /// <summary>Calibrated knots with the throttle closed, at the gate, just beyond it and all the way up.</summary>
        private const double Slowest = 190;
        private const double AtGate = 460;
        private const double BeyondGate = 500;
        private const double Fastest = 700;
        private const double Braked = 165;
        /// <summary>With the wheels out there is no hurry.</summary>
        private const double WheelsOut = 240;
        /// <summary>Approach speed at a landing weight, a little faster than the book for margin in gusts.</summary>
        private const double ApproachKnots = 140;
        private const double ApproachMass = 9585;
        /// <summary>Faster than that while the runway is still far away, and slower for the touchdown.</summary>
        private const double Hurry = 45;
        private const double Settle = 7;
        private const double FlareFeet = 30;
        /// <summary>Above this lever position the player wants to climb away.</summary>
        private const double MostLeverToLand = 0.62;

        private readonly double _emptyMass;
        private double _power;
        private bool _slowing;

        /// <summary>The speed being flown, in calibrated knots.</summary>
        public double Wanted { get; private set; }
        /// <summary>It flies the approach speed by itself, until the player pushes the throttle up.</summary>
        public bool Landing { get; private set; }
        /// <summary>
        /// The aircraft has just taken off, or the player has pushed the throttle up on the way in to land. Raising the wheels
        /// or pulling the throttle back ends it.
        /// </summary>
        public bool ClimbingAway { get; private set; }
        public double SpeedBrake => _slowing ? 1 : 0;

        public CruiseControl(AircraftConfig aircraft)
        {
            _emptyMass = aircraft.mass.emptyKg;
        }

        public void Reset(double power)
        {
            _power = power;
            _slowing = ClimbingAway = Landing = false;
            Wanted = 0;
        }

        /// <param name="stopping">After a landing. Coming off the ground is then a bounce and not a take-off.</param>
        public void OnGround(double power, bool stopping)
        {
            Reset(power);
            ClimbingAway = !stopping;
        }

        /// <summary>The speed a throttle position stands for with the wheels up.</summary>
        public static double Knots(double lever, double gate) => lever <= gate
            ? SimMath.Lerp(Slowest, AtGate, lever / gate)
            : SimMath.Lerp(BeyondGate, Fastest, (lever - gate) / (1 - gate));

        /// <summary>The throttle position for a speed. The gate stands for everything between its two sides.</summary>
        public static double Lever(double knots, double gate) => knots <= BeyondGate
            ? gate * SimMath.Clamp01((knots - Slowest) / (AtGate - Slowest))
            : gate + (1 - gate) * SimMath.Clamp01((knots - BeyondGate) / (Fastest - BeyondGate));

        /// <summary>Returns the change of speed to fly, m/s^2, and sets the power that goes with it.</summary>
        /// <param name="wheels">The wheels are out, or waiting for the aircraft to slow down.</param>
        /// <param name="toGo">Metres to the runway when it may look after the landing speed by itself, or nothing.</param>
        public double Update(in FlightTelemetry t, ThrottleLever lever, bool leverHeld, bool wheels, double? toGo, bool brake,
            double dt, out double power)
        {
            double knots = Math.Max(80, t.calibratedKnots), gate = lever.Gate;
            double approach = ApproachKnots * Math.Sqrt((_emptyMass + t.fuelKg) / ApproachMass);
            ClimbingAway = wheels && (leverHeld ? lever.Value > MostLeverToLand : ClimbingAway);
            Landing = toGo.HasValue && wheels && !leverHeld && !ClimbingAway;
            if (Landing)
            {
                lever.Set(Math.Max(0, lever.Value - 0.5 * dt));
                Wanted = approach + Hurry * SimMath.SmoothStep(1800, 3600, toGo.Value)
                    - Settle * (1 - SimMath.SmoothStep(0, FlareFeet, t.radarAltitudeFt));
            }
            else
            {
                Wanted = wheels ? SimMath.Lerp(approach, WheelsOut, Math.Min(1, lever.Value / gate)) : Knots(lever.Value, gate);
            }

            bool burning = lever.Value > gate;
            Wanted = brake ? Math.Min(Wanted, wheels ? approach : Braked) : Wanted;
            // High up the same knots mean a much higher Mach number than the engine has to offer.
            Wanted = Math.Min(Wanted, knots * (burning ? 1.35 : 0.9) / Math.Max(0.15, t.mach));

            // A climb may cost a little and a dive may give a little: it would feel dead otherwise.
            double wanted = Wanted * (1 - (wheels ? 0 : 0.08 * Math.Sin(t.gamma)));
            double error = (wanted - knots) * SimMath.KnotsToMs * Math.Max(1, t.trueKnots / knots);
            double change = SimMath.Clamp(0.4 * error, brake ? -18 : wheels ? -12 : -9, burning ? 13 : 9);
            _slowing = change < (_slowing ? -2 : -4);

            double given = SimMath.StandardGravity * (t.axialG * Math.Cos(t.alpha) - t.loadFactor * Math.Sin(t.alpha) - Math.Sin(t.gamma));
            double lacking = change - given;
            _power = SimMath.Clamp(_power + SimMath.Clamp(0.04 * lacking, -0.4, 0.4) * dt, 0, gate);
            power = burning ? lever.Value : SimMath.Clamp(_power + 0.05 * lacking, 0, gate);
            return change;
        }
    }
}
