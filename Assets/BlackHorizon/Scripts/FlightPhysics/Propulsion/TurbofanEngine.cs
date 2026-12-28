using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>
    /// Afterburning turbofan using the thrust tables and spool response published with
    /// NASA TP-1538. "Power" runs 0 to 100: 50 is military power and anything above is
    /// afterburner. The response is deliberately asymmetric: large demands from idle are slow
    /// because the core has to accelerate, small changes near a steady setting are quick.
    /// </summary>
    public sealed class TurbofanEngine
    {
        private readonly EngineConfig _c;
        private double _nozzle = 0.8;

        public double Power { get; private set; }
        public double PowerCommand { get; private set; }
        public bool Running { get; private set; }
        /// <summary>Newtons along body x.</summary>
        public double Thrust { get; private set; }
        /// <summary>kg/s</summary>
        public double FuelFlow { get; private set; }

        /// <summary>0..1 share of the afterburner range currently lit.</summary>
        public double Afterburner => Running ? SimMath.Clamp01((Power - 50) / 50) : 0;

        /// <summary>Core speed in percent: about 70 at idle, 100 at military power.</summary>
        public double Rpm => Running ? 70 + 30 * SimMath.Clamp01(Power / 50) + 2 * Afterburner : _windmill;

        /// <summary>Turbine temperature in Celsius for the cockpit gauge.</summary>
        public double TurbineTemperature => Running ? 430 + 470 * SimMath.Clamp01(Power / 50) + 35 * Afterburner : 120;

        /// <summary>Nozzle area: 0 closed at military power, 1 fully open in afterburner or at idle.</summary>
        public double Nozzle => _nozzle;

        private double _windmill;

        public TurbofanEngine(EngineConfig config)
        {
            _c = config;
            Running = true;
        }

        public void Reset(double throttle, bool running)
        {
            Running = running;
            PowerCommand = running ? CommandedPower(throttle) : 0;
            Power = PowerCommand;
            _nozzle = TargetNozzle();
        }

        public double CommandedPower(double throttle)
        {
            // Identical to the published gearing when the detent is at 0.77.
            double t = SimMath.Clamp01(throttle);
            double detent = _c.militaryDetent;
            return t <= detent ? 50.0 * t / detent : 50.0 + 50.0 * (t - detent) / (1 - detent);
        }

        public static double PowerRate(double actual, double commanded)
        {
            double rate, target;
            if (commanded >= 50)
            {
                if (actual >= 50)
                {
                    rate = 5;
                    target = commanded;
                }
                else
                {
                    target = 60;
                    rate = InverseTimeConstant(target - actual);
                }
            }
            else if (actual >= 50)
            {
                rate = 5;
                target = 40;
            }
            else
            {
                target = commanded;
                rate = InverseTimeConstant(target - actual);
            }

            return rate * (target - actual);
        }

        private static double InverseTimeConstant(double dp)
            => dp <= 25 ? 1.0 : dp >= 50 ? 0.1 : 1.9 - 0.036 * dp;

        public double ThrustAt(double power, double altitudeMetres, double mach)
        {
            double altFt = altitudeMetres * SimMath.MetresToFeet;
            int row = LookupTable.Locate(_c.altitudeFt, altFt, out double rt);
            int col = LookupTable.Locate(_c.mach, mach, out double ct);
            int columns = _c.mach.Length;
            double mil = LookupTable.Bilinear(_c.military, columns, row, rt, col, ct);
            double pounds;
            if (power < 50)
            {
                double idle = LookupTable.Bilinear(_c.idle, columns, row, rt, col, ct);
                pounds = idle + (mil - idle) * power * 0.02;
            }
            else
            {
                double max = LookupTable.Bilinear(_c.maximum, columns, row, rt, col, ct);
                pounds = mil + (max - mil) * (power - 50) * 0.02;
            }

            return pounds * SimMath.PoundForceToNewton * _c.thrustScale;
        }

        public void Step(double throttle, double altitudeMetres, double mach, bool fuelAvailable, double dt)
        {
            if (!fuelAvailable)
            {
                Running = false;
            }

            if (!Running)
            {
                Power = SimMath.Damp(Power, 0, 1.2, dt);
                Thrust = 0;
                FuelFlow = 0;
                _windmill = SimMath.Damp(Math.Max(_windmill, 0), SimMath.Clamp(mach * 40, 0, 35), 0.5, dt);
                _nozzle = SimMath.Damp(_nozzle, 0.9, 1.5, dt);
                return;
            }

            PowerCommand = CommandedPower(throttle);
            Power = SimMath.Clamp(Power + PowerRate(Power, PowerCommand) * dt, 0, 100);
            Thrust = ThrustAt(Power, altitudeMetres, mach);
            FuelFlow = ComputeFuelFlow(altitudeMetres, mach);
            _windmill = Rpm;
            _nozzle = SimMath.Damp(_nozzle, TargetNozzle(), 3.0, dt);
        }

        private double ComputeFuelFlow(double altitudeMetres, double mach)
        {
            double militaryFlow = ThrustAt(50, altitudeMetres, mach) * _c.tsfcMilitary;
            if (Power <= 50)
            {
                double share = Power / 50;
                return Math.Max(SimMath.Lerp(_c.idleFuelFlow, militaryFlow, share * share), _c.idleFuelFlow * 0.5);
            }

            double maximumFlow = ThrustAt(100, altitudeMetres, mach) * _c.tsfcAfterburner;
            return SimMath.Lerp(militaryFlow, maximumFlow, (Power - 50) / 50);
        }

        private double TargetNozzle()
        {
            double dry = SimMath.Clamp01(Power / 50);
            return Power > 50 ? 0.35 + 0.65 * Afterburner : 0.85 * (1 - SimMath.SmoothStep(0.05, 0.75, dry)) + 0.05;
        }
    }
}
