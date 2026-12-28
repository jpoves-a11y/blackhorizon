using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.AircraftSystems
{
    /// <summary>
    /// How strongly each visual effect of the aircraft shows, 0..1. Physics in, plain numbers out:
    /// the renderers only draw them.
    /// </summary>
    public sealed class AirframeEffects
    {
        private double _time;

        /// <summary>Afterburner flame, with a flicker that is never quite periodic.</summary>
        public double Burner { get; private set; }
        /// <summary>Hot gas behind the nozzle.</summary>
        public double HeatHaze { get; private set; }
        /// <summary>Condensation above the wing in hard turns.</summary>
        public double WingVapour { get; private set; }
        public double TipTrails { get; private set; }
        /// <summary>Condensation trail in cold air.</summary>
        public double Contrail { get; private set; }
        public double TyreSmoke { get; private set; }
        /// <summary>Navigation lights: steady share and strobe flash.</summary>
        public double Strobe { get; private set; }

        public void Reset()
        {
            Burner = HeatHaze = WingVapour = TipTrails = Contrail = TyreSmoke = Strobe = 0;
        }

        /// <summary>Rubber burns when a wheel spins up, so a touchdown counts as much as a skid.</summary>
        public void Touchdown(double sinkRate)
        {
            TyreSmoke = Math.Max(TyreSmoke, SimMath.Clamp(0.45 + 0.25 * sinkRate, 0, 1));
        }

        public void Update(in FlightTelemetry t, double humidity, double dt)
        {
            _time += dt;
            double flicker = 1 + 0.05 * Math.Sin(_time * 61.7) + 0.04 * Math.Sin(_time * 97.3 + 1.1);
            Burner = SimMath.Clamp01(t.afterburner * flicker);
            HeatHaze = t.engineRunning ? 0.25 + 0.75 * SimMath.Clamp01(t.enginePower / 50) : 0;

            // Pressure drop over the wing follows wing loading, which follows load factor.
            double wet = SimMath.Lerp(0.55, 1.25, SimMath.Clamp01(humidity)) * (1 - SimMath.SmoothStep(3000, 7000, t.altitudeFt * SimMath.FeetToMetres));
            double pressure = SimMath.SmoothStep(4000, 14000, t.dynamicPressure);
            double transonic = 0.5 * SimMath.SmoothStep(0.93, 0.98, t.mach) * (1 - SimMath.SmoothStep(1.02, 1.06, t.mach));
            double vapour = Math.Max(SimMath.SmoothStep(4.2, 7.6, t.loadFactor * wet) * pressure, transonic * wet);
            WingVapour = SimMath.Damp(WingVapour, vapour, vapour > WingVapour ? 14 : 7, dt);
            double tips = SimMath.SmoothStep(2.6, 5.2, t.loadFactor * wet) * pressure;
            TipTrails = SimMath.Damp(TipTrails, tips, tips > TipTrails ? 10 : 5, dt);

            double cold = SimMath.SmoothStep(8200, 9400, t.altitudeFt * SimMath.FeetToMetres);
            Contrail = t.engineRunning ? cold * SimMath.SmoothStep(12, 40, t.enginePower) : 0;

            double skid = SimMath.SmoothStep(0.55, 1.0, t.skid) * SimMath.SmoothStep(25, 80, t.groundSpeedKnots);
            TyreSmoke = Math.Max(skid * 0.8, SimMath.Damp(TyreSmoke, 0, 2.6, dt));
            Strobe = _time % 1.2 < 0.07 ? 1 : 0;
        }
    }
}
