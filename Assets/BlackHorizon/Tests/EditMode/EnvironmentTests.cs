using System;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class EnvironmentTests
    {
        // ISO 2533 table values: altitude m, temperature K, pressure Pa, density kg/m^3.
        [TestCase(0, 288.15, 101325, 1.2250)]
        [TestCase(5000, 255.65, 54020, 0.7361)]
        [TestCase(11000, 216.65, 22632, 0.3639)]
        [TestCase(15000, 216.65, 12044.6, 0.19367)]
        [TestCase(20000, 216.65, 5474.9, 0.08803)]
        [TestCase(25000, 221.65, 2511.0, 0.03946)]
        public void Atmosphere_MatchesStandardTables(double altitude, double temperature, double pressure, double density)
        {
            new StandardAtmosphere().Sample(altitude, out AtmosphereSample s);
            Assert.That(s.temperature, Is.EqualTo(temperature).Within(0.01));
            Assert.That(s.pressure, Is.EqualTo(pressure).Within(pressure * 0.001));
            Assert.That(s.density, Is.EqualTo(density).Within(density * 0.001));
        }

        [Test]
        public void CalibratedAirspeed_EqualsTrueAirspeedAtSeaLevel()
        {
            new StandardAtmosphere().Sample(0, out AtmosphereSample air);
            foreach (double speed in new[] { 50.0, 150.0, 300.0, 400.0 })
            {
                double qc = StandardAtmosphere.ImpactPressure(air.pressure, speed / air.speedOfSound);
                Assert.That(StandardAtmosphere.CalibratedAirspeed(qc), Is.EqualTo(speed).Within(0.1));
            }
        }

        [Test]
        public void CalibratedAirspeed_RoundTripsAtAltitude()
        {
            new StandardAtmosphere().Sample(10000, out AtmosphereSample air);
            double cas = 300 * SimMath.KnotsToMs;
            double tas = StandardAtmosphere.TrueFromCalibrated(cas, air);
            Assert.That(tas, Is.GreaterThan(cas * 1.4));
            double qc = StandardAtmosphere.ImpactPressure(air.pressure, tas / air.speedOfSound);
            Assert.That(StandardAtmosphere.CalibratedAirspeed(qc), Is.EqualTo(cas).Within(0.01));
        }

        [Test]
        public void MeanWind_BlowsFromTheReportedDirectionAndGrowsWithHeight()
        {
            var field = new WindField(new WindSettings { directionFromDeg = 270, surfaceSpeedKnots = 10, aloftSpeedKnots = 40 }, 1);
            Vec3d surface = field.MeanWind(10);
            Assert.That(surface.y, Is.EqualTo(10 * SimMath.KnotsToMs).Within(1e-6), "a westerly pushes air east");
            Assert.That(Math.Abs(surface.x), Is.LessThan(1e-6));
            Assert.That(field.MeanWind(5000).Magnitude, Is.EqualTo(40 * SimMath.KnotsToMs).Within(1e-6));
        }

        [TestCase(1.0 / 240)]
        [TestCase(1.0 / 60)]
        public void Turbulence_HasTheRequestedIntensityAtAnyStepSize(double dt)
        {
            var field = new WindField(new WindSettings { turbulenceRms = 2 }, 42);
            double sum = 0;
            int count = 0;
            for (double t = 0; t < 1500; t += dt)
            {
                field.Step(1000, 200, dt);
                sum += field.Gust.z * field.Gust.z;
                count++;
            }

            Assert.That(Math.Sqrt(sum / count), Is.EqualTo(2).Within(0.2));
        }

        [Test]
        public void Turbulence_IsReproducibleForTheSameSeed()
        {
            var settings = new WindSettings { turbulenceRms = 3 };
            var a = new WindField(settings, 9);
            var b = new WindField(settings, 9);
            for (int i = 0; i < 500; i++)
            {
                a.Step(200, 120, 1.0 / 240);
                b.Step(200, 120, 1.0 / 240);
            }

            Assert.That(a.Gust, Is.EqualTo(b.Gust));
        }
    }
}
