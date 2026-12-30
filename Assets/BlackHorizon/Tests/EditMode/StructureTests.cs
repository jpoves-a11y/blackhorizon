using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>What an aircraft is made of: which parts come off together, and how it flies without them.</summary>
    public sealed class StructureTests
    {
        private static readonly AirframePart[] Loose =
        {
            AirframePart.Nose, AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTip, AirframePart.RightTip, AirframePart.LeftTail,
            AirframePart.RightTail, AirframePart.Fin, AirframePart.NoseGear, AirframePart.LeftGear, AirframePart.RightGear,
        };

        private AircraftConfig _config;
        private AirframeDamage _damage;

        [SetUp]
        public void SetUp()
        {
            _config = TestData.LoadAircraft("kestrel");
            _damage = new AirframeDamage(_config);
        }

        private static uint Bits(params AirframePart[] parts) => parts.Aggregate(0u, (bits, part) => bits | AirframeDamage.Bit(part));

        [Test]
        public void Whole_it_is_whole()
        {
            Assert.That(_damage.Any, Is.False);
            Assert.That(_damage.Controllable, Is.True);
            Assert.That((_damage.Authority, _damage.Pull, _damage.Wander, _damage.Thrust, _damage.WingStrength), Is.EqualTo((1.0, 0.0, 0.0, 1.0, 1.0)));
            foreach (AirframePart part in Enum.GetValues(typeof(AirframePart)))
            {
                Assert.That(_damage.Has(part), Is.True, $"{part}");
                Assert.That(_damage.Health(part), Is.EqualTo(1), $"{part}");
            }
        }

        [Test]
        public void A_wing_takes_along_what_hangs_on_it_and_a_tip_nothing_else()
        {
            Assert.That(_damage.Hurt(AirframePart.LeftTip, 1), Is.EqualTo(Bits(AirframePart.LeftTip)));
            Assert.That(_damage.Controllable, Is.True);
            Assert.That(_damage.Hurt(AirframePart.LeftWing, 1), Is.EqualTo(Bits(AirframePart.LeftWing, AirframePart.LeftFlap, AirframePart.LeftSlat)),
                "the tip was gone already");
            Assert.That(_damage.Hurt(AirframePart.RightWing, 1), Is.EqualTo(_damage.With(AirframePart.RightWing)));
            Assert.That(_damage.With(AirframePart.RightWing),
                Is.EqualTo(Bits(AirframePart.RightWing, AirframePart.RightTip, AirframePart.RightFlap, AirframePart.RightSlat)));
            Assert.That(_damage.Controllable, Is.False);
            Assert.That(_damage.Hurt(AirframePart.RightTip, 1), Is.Zero, "nothing comes off twice");
        }

        // One sees that a part suffers before it gives up, and the aircraft flies on without what falls off it.
        [Test]
        public void Panels_fall_off_before_the_part_that_carries_them()
        {
            foreach (AirframePart panel in Enum.GetValues(typeof(AirframePart)))
            {
                if ((Bits(panel) & AirframeDamage.Panels) == 0)
                {
                    continue;
                }

                _damage.Repair();
                AirframePart carrier = _damage.Carrier(panel);
                double holds = _damage.Config(panel).holdsTo;
                Assert.That(_damage.Hurt(carrier, 1 - holds - 0.001) & Bits(panel), Is.Zero, $"{panel} holds on");
                Assert.That(_damage.Hurt(carrier, 0.002) & Bits(panel), Is.EqualTo(Bits(panel)), $"{panel} falls off");
                Assert.That(_damage.Has(panel), Is.False);
                Assert.That(_damage.Has(carrier) && _damage.Controllable, Is.True, $"without its {panel} it still flies");
                Assert.That(_damage.Hurt(carrier, 0.001) & Bits(panel), Is.Zero, "nothing comes off twice");
            }
        }

        [Test]
        public void Blows_add_up_and_a_repair_undoes_them()
        {
            Assert.That(_damage.Hurt(AirframePart.Fin, 0.2), Is.Zero);
            Assert.That(_damage.Any, Is.True);
            Assert.That(_damage.Hurt(AirframePart.Fin, 0.4), Is.EqualTo(Bits(AirframePart.Rudder)));
            Assert.That(_damage.Has(AirframePart.Fin), Is.True);
            Assert.That(_damage.Hurt(AirframePart.Fin, 0.6), Is.EqualTo(Bits(AirframePart.Fin)));
            Assert.That(_damage.Hurt(AirframePart.Engine, 2), Is.EqualTo(Bits(AirframePart.LeftBrake, AirframePart.RightBrake)),
                "the engine stays where it is");
            Assert.That(_damage.Thrust, Is.Zero);
            _damage.Repair();
            Whole_it_is_whole();
        }

        [Test]
        public void Without_a_fuselage_there_is_no_aircraft()
        {
            Assert.That(_damage.Hurt(AirframePart.Fuselage, 0.99), Is.Zero);
            Assert.That(_damage.Destroyed, Is.False);
            _damage.Hurt(AirframePart.Fuselage, 0.02);
            Assert.That(_damage.Destroyed, Is.True);
            Assert.That(_damage.Controllable, Is.False);
        }

        [Test]
        public void One_can_do_without_any_single_part_but_a_wing()
        {
            foreach (AirframePart part in Loose)
            {
                _damage.Repair();
                _damage.Hurt(part, 1);
                bool wing = part == AirframePart.LeftWing || part == AirframePart.RightWing;
                Assert.That(_damage.Controllable, Is.EqualTo(!wing), $"{part}");
                Assert.That(_damage.Authority, wing ? Is.Zero : Is.InRange(0.5, 1), $"{part}");
            }

            _damage.Repair();
            _damage.Hurt(AirframePart.LeftTail, 1);
            _damage.Hurt(AirframePart.RightTail, 1);
            Assert.That(_damage.Controllable, Is.False, "and not without the whole tail");
        }

        // Aerodynamic coefficients at 350 kt with whatever is broken now.
        private AeroCoefficients Air(double beta, double aileron = 0)
        {
            var aero = new TabulatedAeroModel(_config.aero, _config.geometry);
            var flow = new AeroState { airspeed = 180, alpha = 0.05, beta = beta, mach = 0.53, dynamicPressure = 19800, cg = 0.35, wingHeight = 500 };
            var surfaces = new SurfacePositions { elevator = -1.5, aileron = aileron };
            aero.Evaluate(flow, surfaces, out AeroCoefficients c);
            if (_damage.Any)
            {
                _damage.Disturb(ref c, flow, surfaces, aero);
            }

            return c;
        }

        // Left and right of an aircraft are the same thing the other way round.
        [TestCase(AirframePart.LeftWing, AirframePart.RightWing)]
        [TestCase(AirframePart.LeftTip, AirframePart.RightTip)]
        [TestCase(AirframePart.LeftTail, AirframePart.RightTail)]
        public void Left_and_right_mirror_each_other(AirframePart left, AirframePart right)
        {
            AeroCoefficients whole = Air(0);
            _damage.Hurt(left, 1);
            AeroCoefficients l = Air(0);
            double pullLeft = _damage.Pull, authority = _damage.Authority;
            _damage.Repair();
            _damage.Hurt(right, 1);
            AeroCoefficients r = Air(0);
            Assert.That(r.cl, Is.EqualTo(-l.cl).Within(1e-9));
            Assert.That(r.cn, Is.EqualTo(-l.cn).Within(1e-9));
            Assert.That((r.cz, r.cm, r.cx), Is.EqualTo((l.cz, l.cm, l.cx)));
            Assert.That(_damage.Pull, Is.EqualTo(-pullLeft).Within(1e-12));
            Assert.That(_damage.Pull, Is.GreaterThan(0), "it pulls to the side of the damage");
            Assert.That(_damage.Authority, Is.EqualTo(authority));
            Assert.That(r.cx, Is.LessThan(whole.cx), "torn edges cost speed");
            if (left != AirframePart.LeftTail)
            {
                Assert.That(r.cl, Is.GreaterThan(0), "without its right wing or tip it rolls to the right");
                Assert.That(-r.cz, Is.LessThan(-whole.cz), "and carries less");
            }
        }

        [Test]
        public void Without_the_fin_the_nose_no_longer_follows_the_wind()
        {
            double whole = Air(0.1).cn - Air(0).cn;
            _damage.Hurt(AirframePart.Fin, 1);
            double without = Air(0.1).cn - Air(0).cn;
            Assert.That(whole, Is.GreaterThan(0));
            Assert.That(without, Is.LessThan(0.25 * whole));
        }

        // Every number that describes a part has to make sense beside the others.
        [Test]
        public void The_parts_fit_together()
        {
            double carried = 0, heavy = 0;
            foreach (AirframePart part in Enum.GetValues(typeof(AirframePart)))
            {
                PartConfig p = _damage.Config(part);
                Assert.That(p, Is.Not.Null, $"{part}");
                Assert.That(p.massKg, Is.GreaterThan(0), $"{part}");
                Assert.That(p.breakSpeed, Is.InRange(2, 20), $"{part}");
                Assert.That(p.halfWidth, Is.InRange(0.05, 2), $"{part}");
                heavy += p.massKg;
                carried += p.lift;
            }

            Assert.That(heavy, Is.EqualTo(_config.mass.emptyKg).Within(1), "together they weigh what the empty aircraft weighs");
            Assert.That(carried, Is.InRange(0.4, 0.7), "wings and tips carry the larger half, the body between them the rest");
            Assert.That(_damage.Config(AirframePart.LeftTip).breakSpeed, Is.LessThan(_damage.Config(AirframePart.LeftWing).breakSpeed));
            foreach (ContactPointConfig point in _config.hullPoints)
            {
                PartConfig owner = _damage.Config(AirframeDamage.Parse(point.part));
                double lowX = Math.Min(owner.from.x, owner.to.x) - owner.halfWidth - 0.6, highX = Math.Max(owner.from.x, owner.to.x) + owner.halfWidth + 0.6;
                Assert.That(point.position.x, Is.InRange(lowX, highX), $"{point.name} belongs to {point.part}");
            }
        }

        [Test]
        public void A_broken_leg_carries_nothing_and_the_others_go_on()
        {
            var gear = new LandingGearSystem(_config.gear);
            gear.Reset(down: true);
            var body = new RigidState { position = new Vec3d(0, 0, -1.6), attitude = Quatd.Identity };
            var ground = new FlatGround();
            GearForces whole = gear.Step(body, ground, 0, 0, 0, AircraftSimulation.StepSize);
            Assert.That(gear.Struts.All(s => s.onGround), Is.True);
            Assert.That(whole.moment.x, Is.EqualTo(0).Within(1));
            int left = Array.FindIndex(_config.gear.struts, s => s.side < 0);
            gear.Break(left);
            Assert.That(gear.Collapsed, Is.True);
            GearForces limping = gear.Step(body, ground, 0, 0, 0, AircraftSimulation.StepSize);
            Assert.That(gear.Struts[left].load, Is.Zero);
            Assert.That(gear.Struts.Count(s => s.onGround), Is.EqualTo(2));
            Assert.That(limping.moment.x, Is.LessThan(-1000), "it falls over to the left");
            gear.Repair();
            Assert.That(gear.Collapsed, Is.False);
            Assert.That(gear.Step(body, ground, 0, 0, 0, AircraftSimulation.StepSize).moment.x, Is.EqualTo(0).Within(1));
        }

        // The same accident twice is the same accident.
        [Test]
        public void An_accident_is_deterministic()
        {
            string Fly()
            {
                var log = new List<string>();
                var aircraft = new AircraftSimulation(TestData.LoadAircraft("kestrel"), new FlatGround(), new WindField(new WindSettings { surfaceSpeedKnots = 12, aloftSpeedKnots = 20, turbulenceRms = 1 }, 3));
                aircraft.EventRaised += e => log.Add($"{e.kind} {e.cause} {e.parts:X} {e.severity:R}");
                aircraft.ResetInFlight(new Vec3d(0, 0, -60), 0.3, 120, -0.35, 0.4, gearDown: false);
                for (int i = 0; i < 240 * 20; i++)
                {
                    aircraft.Step(new PilotInput { throttle = 0.4, roll = i < 200 ? 0.3 : -0.2 });
                }

                log.Add(aircraft.State.position.ToString());
                return string.Join("\n", log);
            }

            string first = Fly();
            Assert.That(first, Does.Contain("PartLost"));
            Assert.That(Fly(), Is.EqualTo(first));
        }

        // The help of the arcade scheme does not break a sound aircraft, whatever the thumb does.
        [Test]
        public void No_manoeuvre_breaks_a_whole_wing([Values] ControlScheme scheme, [Values(300, 450, 600)] double knots)
        {
            var aircraft = new AircraftSimulation(_config, new FlatGround(), new WindField(new WindSettings(), 1));
            var controls = new PilotControls(new ControlSettings { scheme = scheme }, _config);
            aircraft.ResetInFlight(new Vec3d(0, 0, -4000), 0, knots * SimMath.KnotsToMs * 1.2, 0, 0.5, gearDown: false);
            controls.Reset(aircraft.State, aircraft.Telemetry, false);
            var random = new Random(7);
            HardwareInput hands = default;
            for (int i = 0; i < 60 * 40; i++)
            {
                if (i % 40 == 0)
                {
                    hands = new HardwareInput { pitch = random.Next(3) - 1, roll = random.Next(3) - 1 };
                }

                var frame = new ControlFrame { state = aircraft.State, telemetry = aircraft.Telemetry, ground = aircraft.Ground, damage = aircraft.Damage, hardware = hands };
                aircraft.Advance(1 / 60.0, controls.Update(frame, 1 / 60.0));
                Assert.That(aircraft.Damage.Missing, Is.Zero, $"after {i / 60.0:F1} s at {aircraft.Telemetry.loadFactor:F1} g");
                if (aircraft.State.position.z > -1500)
                {
                    return;
                }
            }
        }

        [Test]
        public void The_picture_marks_what_is_broken_and_stays_on_its_place()
        {
            var canvas = new VectorCanvas(16384);
            var display = new FlightDisplay { Words = new HudWords(TestData.Texts("en")) };
            int Draw(ScreenLayout layout)
            {
                canvas.Clear();
                display.Draw(canvas, new HudFrame { damage = _damage, layout = layout, opacity = 1, attitude = Quatd.Identity, time = 0.1 });
                for (int i = 0; i < canvas.VertexCount; i++)
                {
                    CanvasVertex v = canvas.Vertices[i];
                    Assert.That(!double.IsNaN(v.x) && !double.IsNaN(v.y), Is.True);
                }

                return canvas.VertexCount;
            }

            int whole = Draw(ScreenLayout.Phone);
            _damage.Hurt(AirframePart.RightTip, 1);
            int broken = Draw(ScreenLayout.Phone);
            Assert.That(broken, Is.GreaterThan(whole + 20));
        }
    }
}
