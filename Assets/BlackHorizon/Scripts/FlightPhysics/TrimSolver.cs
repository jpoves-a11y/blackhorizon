using System;

namespace BlackHorizon.FlightPhysics
{
    public struct TrimResult
    {
        public bool converged;
        /// <summary>Radians.</summary>
        public double alpha;
        public double throttle;
        public SurfacePositions surfaces;
    }

    /// <summary>Finds steady wings-level flight at a given speed, altitude and flight path angle.</summary>
    public static class TrimSolver
    {
        public static TrimResult Solve(AircraftSimulation sim, double altitude, double trueAirspeed, double gamma, bool gearDown)
        {
            AircraftConfig config = sim.Config;
            var atmosphere = new StandardAtmosphere();
            atmosphere.Sample(altitude, out AtmosphereSample air);
            double mach = trueAirspeed / air.speedOfSound;
            double qbar = 0.5 * air.density * trueAirspeed * trueAirspeed;
            double calibrated = StandardAtmosphere.CalibratedAirspeed(
                StandardAtmosphere.ImpactPressure(air.pressure, mach)) * SimMath.MsToKnots;

            var surfaces = new SurfacePositions
            {
                gear = gearDown ? 1 : 0,
                flap = gearDown ? 1 - SimMath.SmoothStep(240, 370, calibrated) : 0,
            };
            return Solve(sim.Aero, sim.Engine, config, sim.Mass, altitude, trueAirspeed, mach, qbar, gamma, surfaces);
        }

        public static TrimResult Solve(IAeroModel aero, TurbofanEngine engine, AircraftConfig config, in MassProperties mass,
            double altitude, double trueAirspeed, double mach, double qbar, double gamma, SurfacePositions surfaces)
        {
            double qs = qbar * config.geometry.wingArea;
            double weight = mass.mass * SimMath.StandardGravity;
            double cg = mass.cg;
            double alpha = 0.05, elevator = 0, thrust = 0.1 * weight;
            bool converged = false;

            for (int iteration = 0; iteration < 60 && !converged; iteration++)
            {
                Residuals(alpha, elevator, thrust, surfaces, out double fx, out double fz, out double m);
                converged = Math.Abs(fx) < 1e-9 && Math.Abs(fz) < 1e-9 && Math.Abs(m) < 1e-10;

                const double Da = 1e-5, De = 1e-3;
                Residuals(alpha + Da, elevator, thrust, surfaces, out double fxA, out double fzA, out double mA);
                Residuals(alpha, elevator + De, thrust, surfaces, out double fxE, out double fzE, out double mE);

                // Thrust only appears in the axial equation, so eliminate it and solve the other two for alpha and elevator.
                double a11 = (fzA - fz) / Da, a12 = (fzE - fz) / De;
                double a21 = (mA - m) / Da, a22 = (mE - m) / De;
                double determinant = a11 * a22 - a12 * a21;
                if (Math.Abs(determinant) < 1e-14)
                {
                    break;
                }

                alpha += SimMath.Clamp((-fz * a22 + m * a12) / determinant, -0.1, 0.1);
                elevator += SimMath.Clamp((-m * a11 + fz * a21) / determinant, -8, 8);
                alpha = SimMath.Clamp(alpha, -0.17, 0.6);
                elevator = SimMath.Clamp(elevator, -config.actuators.elevatorLimit, config.actuators.elevatorLimit);
                Residuals(alpha, elevator, 0, surfaces, out double drag, out _, out _);
                thrust = -drag * weight;
            }

            surfaces.elevator = elevator;
            return new TrimResult
            {
                converged = converged,
                alpha = alpha,
                throttle = ThrottleFor(engine, thrust, altitude, mach),
                surfaces = surfaces,
            };

            // Forces per unit weight along body x and z, and the pitching moment coefficient.
            void Residuals(double a, double e, double t, SurfacePositions s, out double fx, out double fz, out double m)
            {
                s.elevator = e;
                var state = new AeroState
                {
                    alpha = a,
                    airspeed = trueAirspeed,
                    mach = mach,
                    dynamicPressure = qbar,
                    cg = cg,
                    wingHeight = 1000,
                };
                aero.Evaluate(state, s, out AeroCoefficients c);
                double theta = gamma + a;
                fx = (c.cx * qs + t) / weight - Math.Sin(theta);
                fz = c.cz * qs / weight + Math.Cos(theta);
                m = c.cm + t * config.engine.thrustLineOffset / (qs * config.geometry.meanChord);
            }
        }

        private static double ThrottleFor(TurbofanEngine engine, double thrust, double altitude, double mach)
        {
            double lo = 0, hi = 1;
            for (int i = 0; i < 48; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (engine.ThrustAt(engine.CommandedPower(mid), altitude, mach) < thrust)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return 0.5 * (lo + hi);
        }
    }
}
