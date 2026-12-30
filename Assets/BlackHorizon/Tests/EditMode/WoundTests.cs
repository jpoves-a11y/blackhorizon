using System;
using System.Linq;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>What damage looks like: burnt skin, smoke, flames and what is left where something came off.</summary>
    public sealed class WoundTests
    {
        private const double Frame = 1.0 / 60;
        /// <summary>Everything that has a skin to burn, from the fuselage to the engine.</summary>
        private static readonly AirframePart[] Skin = Enumerable.Range(0, (int)AirframePart.NoseGear).Select(i => (AirframePart)i).ToArray();

        private readonly PuffInstance[] _seen = new PuffInstance[PuffField.Capacity];
        private AirframeDamage _damage;
        private AirframeWounds _wounds;
        private PuffField _puffs;
        private EffectsFrame _frame;

        [SetUp]
        public void SetUp()
        {
            _damage = new AirframeDamage(TestData.LoadAircraft("kestrel"));
            _wounds = new AirframeWounds();
            _puffs = new PuffField();
            _frame = new EffectsFrame { attitude = Quatd.Identity, velocity = new Vec3d(180, 0, 0), damage = _damage };
        }

        private void Fly(double seconds)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                _frame.position += _frame.velocity * Frame;
                _wounds.Update(_frame, _puffs, Frame);
                _puffs.Update(Vec3d.Zero, Frame);
            }
        }

        private Wound[] All() => Enumerable.Range(0, AirframeWounds.Most).Select(i => _wounds[i]).Where(w => w.reach > 0).ToArray();

        private int Smoking(AirframePart part) => Enumerable.Range(0, AirframeWounds.Most).Single(i => _wounds[i].open && _wounds[i].part == part);

        /// <summary>How many puffs are in the air, all of them or only what glows.</summary>
        private int Puffs(bool glowing = false)
        {
            // From far away, where nothing is faded out for the sake of the view.
            int count = _puffs.Write(_seen, _frame.position, _frame.position + new Vec3d(0, 200, 0));
            return _seen.Take(count).Count(p => !glowing || p.heat > 0.05f);
        }

        [Test]
        public void A_blow_leaves_its_mark_on_the_part_that_was_hit()
        {
            foreach (AirframePart part in Skin)
            {
                for (int again = 0; again < 20; again++)
                {
                    SetUp();
                    _damage.Hurt(part, 0.1 + 0.005 * again);
                    Fly(Frame);
                    Wound wound = All().Single();
                    PartConfig bar = _damage.Config(part);
                    Vec3d along = bar.to - bar.from;
                    double share = Vec3d.Dot(wound.place - bar.from, along) / along.SqrMagnitude;
                    Assert.That(wound.part, Is.EqualTo(part));
                    Assert.That(wound.open, Is.True, "smoke comes out of it");
                    Assert.That(share, Is.InRange(0, 1), $"{part} at {wound.place}");
                    Assert.That((wound.place - bar.from - along * share).Magnitude, Is.LessThanOrEqualTo(Math.Max(bar.halfWidth, bar.halfHeight) + 1e-9), $"{part}");
                    Assert.That(wound.reach, Is.InRange(0.3, 1.5));
                    // Right, up, forward, as the shaders want it.
                    Assert.That(_wounds.Marks.Take(4), Is.EqualTo(new[] { (float)wound.place.y, (float)-wound.place.z, (float)wound.place.x, (float)wound.reach }));
                    Assert.That(_wounds.Marks.Skip(4), Is.All.Zero);
                }
            }
        }

        [Test]
        public void Smoke_gets_thicker_with_every_blow_and_in_the_end_it_burns()
        {
            double smoke = 0, fire = 0, reach = 0;
            for (int blow = 1; blow <= 9; blow++)
            {
                _damage.Hurt(AirframePart.LeftWing, 0.1);
                Fly(1.5);
                int i = Smoking(AirframePart.LeftWing);
                double lost = 0.1 * blow;
                Assert.That(_wounds.Smoke(i), Is.GreaterThan(smoke).Or.EqualTo(1).Within(1e-9));
                Assert.That(_wounds.Fire(i), Is.GreaterThanOrEqualTo(fire));
                Assert.That(_wounds[i].reach, Is.GreaterThan(reach), "the burnt skin spreads");
                Assert.That(Puffs(glowing: true), lost < 0.35 ? Is.Zero : lost > 0.45 ? Is.GreaterThan(5) : Is.AtLeast(0), $"flames with {lost:P0} lost");
                Assert.That(All().Length, Is.EqualTo(Math.Min(blow, AirframeWounds.Most)), "every blow tears a hole of its own");
                (smoke, fire, reach) = (_wounds.Smoke(i), _wounds.Fire(i), _wounds[i].reach);
            }

            Assert.That(smoke, Is.EqualTo(1).Within(1e-9));
            Assert.That(fire, Is.EqualTo(1).Within(1e-9));
        }

        // What scrapes along a runway or shakes itself apart loses a little with every frame. That is no row of holes.
        [Test]
        public void Wear_makes_one_burnt_spot_that_grows()
        {
            for (int i = 0; i < 60; i++)
            {
                _damage.Hurt(AirframePart.Engine, 0.01);
                Fly(Frame);
            }

            Assert.That(All().Length, Is.EqualTo(1));
            Assert.That(_wounds.Smoke(0), Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void Where_a_part_came_off_a_stump_burns_for_a_while()
        {
            _damage.Hurt(AirframePart.RightTip, 1);
            Fly(1);
            Wound stump = All().Single();
            Assert.That((stump.part, stump.stump, stump.open), Is.EqualTo((AirframePart.RightWing, true, true)), "it is on what is left of the wing");
            Assert.That(stump.place, Is.EqualTo(_damage.Config(AirframePart.RightTip).from));
            Assert.That(_wounds.Fire(0), Is.EqualTo(1));
            Assert.That(Puffs(glowing: true), Is.GreaterThan(10));
            Fly(25);
            Assert.That(_wounds.Fire(0), Is.Zero);
            Assert.That(Puffs(glowing: true), Is.Zero, "it goes out by itself");
            Assert.That(_wounds.Smoke(0), Is.InRange(0.3, 0.9), "and smokes on");

            // With the whole wing goes everything that burned on it.
            _damage.Hurt(AirframePart.RightWing, 1);
            Fly(Frame);
            Assert.That(Enumerable.Range(0, AirframeWounds.Most).Where(i => _wounds.Smoke(i) > 0).Select(i => _wounds[i].part), Is.EqualTo(new[] { AirframePart.Fuselage }));
        }

        [Test]
        public void A_repair_wipes_it_all_away()
        {
            foreach (AirframePart part in Skin)
            {
                _damage.Hurt(part, 0.6);
            }

            Fly(2);
            Assert.That(All().Length, Is.EqualTo(AirframeWounds.Most), "there is never more than the shaders have room for");
            Assert.That(Puffs(), Is.GreaterThan(60));
            _damage.Repair();
            Fly(4);
            Assert.That(All(), Is.Empty);
            Assert.That(_wounds.Marks, Is.All.Zero);
            Assert.That(Puffs(), Is.Zero);
            _damage.Hurt(AirframePart.Nose, 0.2);
            Fly(Frame);
            Assert.That(All().Single().part, Is.EqualTo(AirframePart.Nose), "and the next blow leaves its mark again");
        }

        // From then on the pieces burn. They keep the marks they have.
        [Test]
        public void Nothing_more_comes_out_of_a_wreck()
        {
            _damage.Hurt(AirframePart.Fuselage, 0.7);
            Fly(1);
            float[] marks = _wounds.Marks.ToArray();
            Assert.That(Puffs(glowing: true), Is.GreaterThan(5));
            _frame.crashed = true;
            _damage.Hurt(AirframePart.Fuselage, 1);
            Fly(10);
            Assert.That(Puffs(), Is.Zero);
            Assert.That(_wounds.Marks, Is.EqualTo(marks));
        }

        // A blow dazzles for a moment. After that, however badly it burns, whoever flies it from behind sees where it goes.
        [Test]
        public void The_smoke_does_not_hide_the_way([ValueSource(nameof(Skin))] AirframePart part)
        {
            var session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), new CalderCoast());
            session.SetLayout(ScreenLayout.Phone);
            session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            session.Aircraft.ResetInFlight(new Vec3d(-9000, -14000, -1500), Math.PI, 180, 0, 0.5, false);
            session.Controls.Reset(session.Aircraft.State, session.Aircraft.Telemetry, false);
            var pilot = new SyntheticPilot(session);
            pilot.FlyUntil(() => false, 2, null);
            session.Aircraft.Hit(part, 0.75, CrashCause.Gunfire, session.Position);
            pilot.FlyUntil(() => false, 0.3, null);
            double worst = 1;
            pilot.FlyUntil(() => false, 5, () =>
            {
                // Around the place where the nose points, so that a small scrap that flies past covers only a part of it.
                double through = 0;
                for (int i = 0; i < 25; i++)
                {
                    Vec3d eye = session.Camera.Pose.position, ray = new Vec3d(400, 10 * (i % 5 - 2), 10 * (i / 5 - 2));
                    through += Through(session, eye, eye + session.Attitude.Rotate(ray)) / 25;
                }

                worst = Math.Min(worst, through);
            });
            TestContext.WriteLine($"{part}: {worst:P0} of the light ahead gets through");
            Assert.That(session.Camera.Mode, Is.EqualTo(CameraMode.Chase));
            Assert.That(session.Trails.Puffs.Count, Is.GreaterThan(10), "it burns all the time");
            Assert.That(worst, Is.GreaterThan(0.8));
        }

        /// <summary>Share of the light that comes through the puffs between two places.</summary>
        private double Through(FlightSession session, in Vec3d eye, in Vec3d target)
        {
            Vec3d line = target - eye;
            double length = line.Magnitude, through = 1;
            int count = session.Trails.WritePuffs(_seen, Vec3d.Zero, eye);
            for (int i = 0; i < count; i++)
            {
                PuffInstance puff = _seen[i];
                Vec3d to = new Vec3d(puff.z, puff.x, -puff.y) - eye;
                double ahead = Vec3d.Dot(to, line) / length, aside = (to - line * (ahead / length)).Magnitude;
                if (ahead > 0 && ahead < length && aside < puff.size)
                {
                    through *= 1 - puff.alpha * (1 - aside / puff.size);
                }
            }

            return through;
        }
    }
}
