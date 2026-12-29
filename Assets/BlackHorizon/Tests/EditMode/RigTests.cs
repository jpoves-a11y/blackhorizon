using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The skeleton written by the art pipeline has to agree with the simulation that drives it.</summary>
    public sealed class RigTests
    {
        private RigDefinition _definition;
        private AirframeRig _rig;
        private AircraftConfig _config;

        [SetUp]
        public void SetUp()
        {
            _definition = TestData.LoadRig("kestrel");
            _rig = new AirframeRig(_definition);
            _config = TestData.LoadAircraft("kestrel");
        }

        private static AirframePose GearDown() => new AirframePose { gearDoors = 1, gearStruts = 1 };

        private Vec3d Moved(string bone, in Vec3d rest) => _rig.Bones[_rig.IndexOf(bone)].Apply(rest);

        [Test]
        public void At_rest_with_the_gear_down_nothing_moves()
        {
            AirframePose pose = GearDown();
            pose.gearDoors = 0;
            _rig.Evaluate(pose);
            var probe = new Vec3d(1.3, -0.7, 0.4);
            for (int i = 0; i < _rig.Bones.Length; i++)
            {
                Assert.That(Vec3d.Distance(_rig.Bones[i].Apply(probe), probe), Is.LessThan(1e-3), _definition.bones[i].name);
            }
        }

        [TestCase("NoseWheel", 0)]
        [TestCase("MainWheelL", 1)]
        [TestCase("MainWheelR", 2)]
        public void Wheels_stand_where_the_simulation_has_them(string bone, int strut)
        {
            StrutConfig s = _config.gear.struts[strut];
            Vec3d axle = _definition.bones[_rig.IndexOf(bone)].pivot;
            _rig.Evaluate(GearDown());
            Vec3d foot = Moved(bone, axle) + new Vec3d(0, 0, s.tyreRadius);
            Assert.That(Vec3d.Distance(foot, s.contact), Is.LessThan(0.02));

            AirframePose loaded = GearDown();
            loaded.noseCompression = loaded.leftCompression = loaded.rightCompression = 0.12;
            _rig.Evaluate(loaded);
            Assert.That(Moved(bone, axle).z, Is.EqualTo(axle.z - 0.12).Within(1e-6));
        }

        [TestCase("NoseWheel")]
        [TestCase("MainWheelL")]
        [TestCase("MainWheelR")]
        public void Wheels_fold_into_the_body(string bone)
        {
            _rig.Evaluate(new AirframePose());
            Vec3d wheel = Moved(bone, _definition.bones[_rig.IndexOf(bone)].pivot);
            Assert.That(wheel.z, Is.LessThan(0.95));
            Assert.That(Math.Abs(wheel.y), Is.LessThan(0.75));
        }

        [Test]
        public void Surfaces_move_the_way_the_simulation_means_it()
        {
            AirframePose pose = GearDown();
            pose.flaperonRight = 15;
            pose.stabilatorLeft = -10;
            pose.leadingEdge = 20;
            pose.rudder = 12;
            pose.speedBrake = 40;
            _rig.Evaluate(pose);
            var flaperonEdge = new Vec3d(-2.1, 2.2, -0.05);
            Assert.That(Moved("FlaperonR", flaperonEdge).z, Is.GreaterThan(flaperonEdge.z + 0.1), "trailing edge goes down");
            var tailEdge = new Vec3d(-5.6, -1.9, 0);
            Assert.That(Moved("StabilatorL", tailEdge).z, Is.LessThan(tailEdge.z - 0.1), "negative elevator raises the trailing edge");
            var slatEdge = new Vec3d(0.9, 1.9, -0.07);
            Assert.That(Moved("SlatR", slatEdge).z, Is.GreaterThan(slatEdge.z), "leading edge goes down");
            var rudderEdge = new Vec3d(-5.3, 0, -2);
            Assert.That(Moved("Rudder", rudderEdge).y, Is.GreaterThan(0.05), "trailing edge goes right");
            var brakeEdge = new Vec3d(-5.4, 0.9, -0.1);
            Assert.That(Moved("BrakeUpR", brakeEdge).z, Is.LessThan(brakeEdge.z - 0.3), "upper petal opens upwards");
            Assert.That(Moved("BrakeLowR", brakeEdge).z, Is.GreaterThan(brakeEdge.z + 0.3), "lower petal opens downwards");
        }

        [Test]
        public void Cockpit_controls_follow_the_hands()
        {
            AirframePose pose = GearDown();
            _rig.Evaluate(pose);
            Vec3d grip = _definition.bones[_rig.IndexOf("Stick")].pivot + new Vec3d(0, 0, -0.2);
            Vec3d lever = _definition.bones[_rig.IndexOf("Throttle")].pivot;
            pose.stickPitch = 1;
            pose.stickRoll = 1;
            pose.throttle = 1;
            _rig.Evaluate(pose);
            Assert.That(Moved("Stick", grip).x, Is.LessThan(grip.x), "pulling brings the stick to the pilot");
            Assert.That(Moved("Stick", grip).y, Is.GreaterThan(grip.y), "rolling right moves it right");
            Assert.That(Moved("Throttle", lever).x, Is.GreaterThan(lever.x + 0.1), "more power is forward");
        }

        [Test]
        public void Every_part_that_can_break_off_has_bones_of_its_own()
        {
            var parts = new HashSet<AirframePart>(_config.parts.Select(p => AirframeDamage.Parse(p.part)));
            var boned = new HashSet<AirframePart>(_definition.bones.Where(b => !string.IsNullOrEmpty(b.part)).Select(b => AirframeDamage.Parse(b.part)));
            Assert.That(boned.Except(parts), Is.Empty, "the model has parts that the simulation does not know");
            // Without these two there is nothing left to see.
            Assert.That(parts.Except(boned), Is.EquivalentTo(new[] { AirframePart.Fuselage, AirframePart.Engine }));
            Assert.That(_definition.bones.Length, Is.LessThanOrEqualTo(AirframeRig.MostBones));
        }

        [Test]
        public void Missing_parts_shrink_to_nothing_and_leave_the_others_alone([Values] AirframePart part)
        {
            AirframePose pose = GearDown();
            pose.flaperonLeft = pose.flaperonRight = 12;
            pose.stabilatorLeft = pose.rudder = -8;
            _rig.Evaluate(pose);
            var whole = (RigTransform[])_rig.Bones.Clone();
            _rig.Evaluate(pose, ~AirframeDamage.Bit(part));
            var probe = new Vec3d(2.1, -1.4, 0.3);
            for (int i = 0; i < whole.Length; i++)
            {
                string name = _definition.bones[i].part;
                bool gone = (string.IsNullOrEmpty(name) ? AirframePart.Fuselage : AirframeDamage.Parse(name)) == part;
                Vec3d now = _rig.Bones[i].Apply(probe);
                Assert.That(Vec3d.Distance(now, gone ? Vec3d.Zero : whole[i].Apply(probe)), Is.LessThan(1e-9), _definition.bones[i].name);
            }
        }

        [Test]
        public void Evaluating_allocates_nothing()
        {
            AirframePose pose = GearDown();
            _rig.Evaluate(pose);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
            {
                pose.noseWheel = i;
                _rig.Evaluate(pose);
            }

            long used = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(used, Is.Zero);
        }

        [Test]
        public void The_pilot_sees_displays_and_glass_from_the_seat()
        {
            var camera = new CockpitCamera();
            var subject = new CameraSubject
            {
                position = new Vec3d(0, 0, -1000), attitude = Quatd.Identity, loadFactor = 1, pilotEye = _config.geometry.pilotEye,
            };
            camera.Reset(subject);
            var view = new CameraView(camera.Update(subject, default, 0.016), 852, 393);
            foreach (string name in new[] { "Left", "Right" })
            {
                RigScreen s = _definition.Screen(name);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vec3d p = s.center + s.right * (s.size * ((corner & 1) - 0.5)) + s.up * (s.size * ((corner >> 1) - 0.5));
                    Assert.That(view.ProjectPoint(subject.position + p, out double x, out double y), Is.True);
                    Assert.That(x, Is.InRange(0, 852), name);
                    Assert.That(y, Is.InRange(0, 393), name);
                }
            }

            Assert.That(_definition.glass.Length, Is.EqualTo(4));
            // The horizon has to lie on the glass in level flight.
            view.ProjectPoint(subject.position + new Vec3d(20000, 0, 0), out _, out double horizon);
            view.ProjectPoint(subject.position + _definition.glass[0], out double left, out double bottom);
            view.ProjectPoint(subject.position + _definition.glass[2], out double right, out double top);
            Assert.That(horizon, Is.InRange(bottom + 20, top - 20));
            Assert.That(left, Is.LessThan(right));
        }

        [Test]
        public void Bad_rig_data_is_refused()
        {
            var unknown = new RigDefinition
            {
                bones = new[]
                {
                    new RigBone { name = "Body", parent = "", motions = new[] { new RigMotion { kind = "turn", channel = "wingSweep", axis = new Vec3d(0, 1, 0) } } },
                },
            };
            Assert.Throws<ArgumentException>(() => new AirframeRig(unknown));
            var orphan = new RigDefinition { bones = new[] { new RigBone { name = "Wheel", parent = "Strut", motions = new RigMotion[0] } } };
            Assert.Throws<ArgumentException>(() => new AirframeRig(orphan));
        }
    }
}
