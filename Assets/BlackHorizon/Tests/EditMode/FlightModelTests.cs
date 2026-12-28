using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// Flies the complete simulation and checks that it stays inside the envelope expected of a
    /// light single-engine fighter. Ranges come from publicly quoted figures for this class.
    /// </summary>
    public sealed class FlightModelTests
    {
        private const double Dt = AircraftSimulation.StepSize;

        private static AircraftSimulation Create(WindSettings wind = null, FlatGround ground = null)
            => new AircraftSimulation(TestData.LoadAircraft("kestrel"), ground ?? new FlatGround(), new WindField(wind, 5));

        private static AircraftSimulation Airborne(double altitudeFt, double knots, bool gear = false, WindSettings wind = null)
        {
            AircraftSimulation sim = Create(wind);
            double h = altitudeFt * SimMath.FeetToMetres;
            new StandardAtmosphere().Sample(h, out AtmosphereSample air);
            sim.ResetInFlight(new Vec3d(0, 0, -h), 0, StandardAtmosphere.TrueFromCalibrated(knots * SimMath.KnotsToMs, air), 0, 0.5, gear);
            return sim;
        }

        private static void Run(AircraftSimulation sim, PilotInput input, double seconds)
        {
            for (double t = 0; t < seconds; t += Dt)
            {
                sim.Step(input);
            }
        }

        [Test]
        public void Parked_StaysWhereItWasLeft()
        {
            AircraftSimulation sim = Create();
            sim.ResetOnGround(100, 200, 1, 1);
            double height = sim.State.Altitude;
            Run(sim, new PilotInput { gearDown = true, brakeLeft = 1, brakeRight = 1 }, 20);
            Vec3d p = sim.State.position;
            Assert.That(Math.Sqrt(Math.Pow(p.x - 100, 2) + Math.Pow(p.y - 200, 2)), Is.LessThan(0.03), "creep, m");
            Assert.That(sim.State.Altitude, Is.EqualTo(height).Within(0.01), "strut settlement, m");
            Assert.That(sim.Telemetry.loadFactor, Is.EqualTo(1).Within(0.02));
        }

        [Test]
        public void Takeoff_LeavesTheRunwayInARealisticDistance()
        {
            AircraftSimulation sim = Create();
            sim.ResetOnGround(0, 0, 0, 0.6);
            bool airborne = false;
            sim.EventRaised += e => airborne |= e.kind == FlightEventKind.Liftoff;
            var input = new PilotInput { gearDown = true, throttle = 1, turnCompensation = 1, runwayAssist = true };
            double peakPitch = 0;
            for (double t = 0; t < 40 && !airborne; t += Dt)
            {
                input.pitch = sim.Telemetry.calibratedKnots > 140 ? 0.6 : 0;
                sim.Step(input);
                peakPitch = Math.Max(peakPitch, sim.Telemetry.pitch * SimMath.Rad2Deg);
            }

            Assert.That(airborne, Is.True);
            Assert.That(sim.State.position.x, Is.InRange(350, 750), "ground roll, m");
            Assert.That(sim.Telemetry.calibratedKnots, Is.InRange(145, 190), "lift-off speed, kt");
            Assert.That(Math.Abs(sim.State.position.y), Is.LessThan(1), "drift off centreline, m");
            Assert.That(peakPitch, Is.LessThan(13.5), "tail strike margin, deg");
        }

        [TestCase(500, 1.10, 1.25)]
        [TestCase(30000, 1.75, 2.05)]
        [TestCase(40000, 1.85, 2.10)]
        public void TopSpeed_IsInClass(double altitudeFt, double low, double high)
        {
            AircraftSimulation sim = Airborne(altitudeFt, altitudeFt > 25000 ? 480 : 700);
            sim.InfiniteFuel = true;
            var input = new PilotInput { throttle = 1, turnCompensation = 1 };
            for (double t = 0; t < 240; t += Dt)
            {
                double gamma = SimMath.Clamp((altitudeFt - sim.Telemetry.altitudeFt) * 0.0004, -0.1, 0.1);
                input.pitch = SimMath.Clamp((gamma - sim.Telemetry.gamma) * 2, -0.25, 0.25);
                sim.Step(input);
            }

            Assert.That(sim.Telemetry.mach, Is.InRange(low, high));
        }

        [TestCase(5000, 220)]
        [TestCase(5000, 300)]
        [TestCase(5000, 400)]
        [TestCase(5000, 550)]
        [TestCase(25000, 350)]
        public void FullAftStick_RespectsAlphaAndLoadLimits(double altitudeFt, double knots)
        {
            AircraftSimulation sim = Airborne(altitudeFt, knots);
            var input = new PilotInput { throttle = 1, pitch = 1 };
            double alpha = 0, load = 0;
            for (double t = 0; t < 4; t += Dt)
            {
                sim.Step(input);
                alpha = Math.Max(alpha, sim.Telemetry.alpha * SimMath.Rad2Deg);
                load = Math.Max(load, sim.Telemetry.loadFactor);
            }

            Assert.That(alpha, Is.LessThan(27), "alpha, deg");
            Assert.That(load, Is.LessThan(9.4), "load factor, g");
            Assert.That(Math.Max(alpha / 25, load / 9), Is.GreaterThan(0.9), "should reach one of the limits");
        }

        [TestCase(200)]
        [TestCase(350)]
        [TestCase(550)]
        public void FullRoll_IsFastAndCoordinated(double knots)
        {
            AircraftSimulation sim = Airborne(10000, knots);
            double turned = 0, to90 = double.PositiveInfinity, sideslip = 0;
            for (double t = 0; t < 1.5; t += Dt)
            {
                sim.Step(new PilotInput { throttle = 0.5, roll = 1 });
                turned += sim.State.angularVelocity.x * Dt;
                sideslip = Math.Max(sideslip, Math.Abs(sim.Telemetry.beta) * SimMath.Rad2Deg);
                if (turned > Math.PI / 2)
                {
                    to90 = Math.Min(to90, t);
                }
            }

            Assert.That(to90, Is.LessThan(1.3), "seconds to 90 degrees");
            Assert.That(sideslip, Is.LessThan(4), "sideslip, deg");
        }

        [Test]
        public void HandsOff_HoldsAnApproachWithoutOscillating()
        {
            // Regression: with fixed control bandwidth the stabilator hit both stops at approach speed.
            AircraftSimulation sim = Airborne(3000, 145, gear: true);
            var input = new PilotInput { throttle = sim.Telemetry.throttle, gearDown = true, turnCompensation = 1, pitch = 0.15 };
            Run(sim, input, 1);
            input.pitch = 0;
            Run(sim, input, 4);
            double low = double.MaxValue, high = double.MinValue;
            for (double t = 0; t < 10; t += Dt)
            {
                sim.Step(input);
                low = Math.Min(low, sim.Telemetry.surfaces.elevator);
                high = Math.Max(high, sim.Telemetry.surfaces.elevator);
            }

            Assert.That(high - low, Is.LessThan(3), "stabilator activity with the stick centred, deg");
        }

        [Test]
        public void SlowingDown_MushesInsteadOfDeparting()
        {
            AircraftSimulation sim = Airborne(15000, 180);
            var input = new PilotInput { throttle = 0, pitch = 1 };
            double worstRoll = 0;
            for (double t = 0; t < 25; t += Dt)
            {
                sim.Step(input);
                worstRoll = Math.Max(worstRoll, Math.Abs(sim.Telemetry.roll) * SimMath.Rad2Deg);
            }

            Assert.That(sim.Telemetry.alpha * SimMath.Rad2Deg, Is.InRange(20, 30));
            Assert.That(sim.Telemetry.verticalSpeedFpm, Is.LessThan(-1500), "it should be sinking");
            Assert.That(worstRoll, Is.LessThan(15));
        }

        [Test]
        public void Drag_FromGearAndSpeedBrakeSlowsTheAircraft()
        {
            double clean = SpeedAfter(new PilotInput());
            double brake = SpeedAfter(new PilotInput { speedBrake = 1 });
            double gear = SpeedAfter(new PilotInput { gearDown = true });
            Assert.That(brake, Is.LessThan(clean - 25));
            Assert.That(gear, Is.LessThan(clean - 10));

            double SpeedAfter(PilotInput input)
            {
                AircraftSimulation sim = Airborne(10000, 300);
                input.turnCompensation = 1;
                Run(sim, input, 12);
                return sim.Telemetry.calibratedKnots;
            }
        }

        [Test]
        public void HardLanding_CollapsesTheGear()
        {
            AircraftSimulation sim = Create();
            sim.ResetInFlight(new Vec3d(0, 0, -25), 0, 72, -7 * SimMath.Deg2Rad, 0.3, true);
            var events = new List<FlightEventKind>();
            sim.EventRaised += e => events.Add(e.kind);
            Run(sim, new PilotInput { gearDown = true }, 6);
            Assert.That(events, Does.Contain(FlightEventKind.GearCollapse));
        }

        [Test]
        public void Water_IsAlwaysFatal()
        {
            var sea = new FlatGround { Surface = SurfaceKind.Water };
            AircraftSimulation sim = Create(ground: sea);
            sim.ResetInFlight(new Vec3d(0, 0, -40), 0, 120, -5 * SimMath.Deg2Rad, 0.3, false);
            CrashCause cause = CrashCause.None;
            sim.EventRaised += e => cause = e.kind == FlightEventKind.Crash ? e.cause : cause;
            Run(sim, new PilotInput(), 10);
            Assert.That(sim.Crashed, Is.True);
            Assert.That(cause, Is.EqualTo(CrashCause.Water));
        }

        [Test]
        public void EmptyTanks_StopTheEngine()
        {
            AircraftSimulation sim = Create();
            sim.ResetInFlight(new Vec3d(0, 0, -6000), 0, 200, 0, 0.002, false);
            bool reported = false;
            sim.EventRaised += e => reported |= e.kind == FlightEventKind.FuelExhausted;
            Run(sim, new PilotInput { throttle = 1, turnCompensation = 1 }, 20);
            Assert.That(reported, Is.True);
            Assert.That(sim.Telemetry.engineRunning, Is.False);
            Assert.That(sim.Telemetry.thrust, Is.Zero);
        }

        [Test]
        public void SameInputs_GiveBitIdenticalFlights()
        {
            Vec3d a = Fly(), b = Fly();
            Assert.That(a, Is.EqualTo(b));

            Vec3d Fly()
            {
                AircraftSimulation sim = Airborne(8000, 320, wind: new WindSettings { turbulenceRms = 2, surfaceSpeedKnots = 12 });
                for (int i = 0; i < 6000; i++)
                {
                    sim.Step(new PilotInput { throttle = 0.8, roll = Math.Sin(i * 0.004), pitch = 0.3 * Math.Cos(i * 0.003) });
                }

                return sim.State.position;
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void DisplayRate_DoesNotChangeTheFlight(int framesPerSecond)
        {
            AircraftSimulation reference = Airborne(8000, 320);
            AircraftSimulation sim = Airborne(8000, 320);
            var input = new PilotInput { throttle = 0.7, roll = 0.2, pitch = 0.2 };
            Run(reference, input, 5 - Dt / 2);
            for (int i = 0; i < 5 * framesPerSecond; i++)
            {
                sim.Advance(1.0 / framesPerSecond, input);
            }

            Assert.That(Vec3d.Distance(sim.State.position, reference.State.position), Is.LessThan(2.5), "at most a step or two apart");
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            AircraftSimulation sim = Airborne(15000, 350, wind: new WindSettings { turbulenceRms = 1 });
            var input = new PilotInput { turnCompensation = 1, throttle = 0.4 };
            Run(sim, input, 1);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run(sim, input, 2);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero, "garbage would cause hitches on device");
        }
    }
}
