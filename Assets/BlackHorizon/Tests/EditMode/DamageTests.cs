using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>Damage changes how the aircraft flies, every zone in its own way: nothing after one burst, and more and more after that.</summary>
    public sealed class DamageTests
    {
        private const double Frame = 1 / 60.0;
        private static readonly CalderCoast Terrain = new CalderCoast();
        /// <summary>The part that stands for each zone.</summary>
        private static readonly AirframePart[] Zones =
        {
            AirframePart.LeftWing, AirframePart.RightWing, AirframePart.Engine, AirframePart.LeftTail, AirframePart.Fin, AirframePart.Nose,
        };

        private FlightSession _session;
        private double _turned;
        private double _track;

        private FlightTelemetry See => _session.Aircraft.Telemetry;
        private AirframeDamage Damage => _session.Aircraft.Damage;

        private void Begin(ControlScheme scheme = ControlScheme.Arcade)
        {
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = scheme }, new PilotLog(), Terrain);
            _session.SetLayout(ScreenLayout.Phone);
            _session.Begin(new FlightPlan { start = StartPoint.OverTheIslands, hour = 9 });
            _session.Aircraft.ResetInFlight(new Vec3d(-9000, -14000, -2500), Math.PI, 190, 0, 0.5, false);
            _session.Controls.Reset(_session.Aircraft.State, See, false);
            Fly(15);
            _turned = 0;
        }

        /// <summary>Nobody steers. The phone is held the way it was when the flight began.</summary>
        private void Fly(double seconds, Action everyFrame = null)
        {
            double held = 40 * SimMath.Deg2Rad;
            var input = new SessionInput { gravity = new Vec3d(0, -Math.Cos(held), -Math.Sin(held)) * 9.81 };
            _track = See.track;
            for (int i = 0; i < seconds * 60; i++)
            {
                _session.Update(input, Frame);
                _turned += SimMath.WrapPi(See.track - _track);
                _track = See.track;
                everyFrame?.Invoke();
            }
        }

        private void Hurt(AirframePart part, double share) => _session.Aircraft.Hit(part, share, CrashCause.Gunfire, _session.Position);

        [Test]
        public void Nobody_feels_a_single_burst([Values] Difficulty difficulty)
        {
            WeaponsConfig weapons = TestData.LoadWeapons();
            double burst = Math.Max(weapons.guns.share, weapons.fighters.share) * weapons.Level(difficulty).hurt;
            Assert.That(burst, Is.GreaterThan(0.03));
            var damage = new AirframeDamage(TestData.LoadAircraft("kestrel"));
            for (int i = 0; i < AirframeDamage.Structural; i++)
            {
                damage.Repair();
                damage.Hurt((AirframePart)i, burst);
                Assert.That(damage.Any, Is.True);
                Assert.That((damage.Authority, damage.Pull, damage.Wander, damage.Droop, damage.Thrust, damage.Pace), Is.EqualTo((1.0, 0.0, 0.0, 0.0, 1.0, 1.0)),
                    $"{(AirframePart)i}");
                Assert.That(Enumerable.Range(0, AirframeDamage.ZoneCount).Sum(z => damage.Felt((AirframeZone)z)), Is.Zero);
            }
        }

        [Test]
        public void The_more_damage_the_more_one_feels_it()
        {
            var damage = new AirframeDamage(TestData.LoadAircraft("kestrel"));
            foreach (AirframePart part in Zones)
            {
                AirframeZone zone = AirframeDamage.ZoneOf(part).Value;
                Assert.That((int)zone, Is.EqualTo(Array.IndexOf(Zones, part)));
                double felt = 0, pace = 1, able = 1;
                for (int step = 1; step <= 20; step++)
                {
                    damage.Repair();
                    damage.Hurt(part, 0.05 * step);
                    Assert.That(damage.Felt(zone), Is.InRange(felt, 1), $"{zone} {step}");
                    Assert.That(damage.Pace, Is.InRange(0.3, pace), $"{zone} {step}");
                    Assert.That(damage.Authority, Is.InRange(0, able), $"{zone} {step}");
                    (felt, pace, able) = (damage.Felt(zone), damage.Pace, damage.Authority);
                    Assert.That(felt, step == 8 ? Is.InRange(0.25, 0.55) : Is.InRange(0, 1), "moderate damage is felt, but not in full");
                    Assert.That(Enumerable.Range(0, AirframeDamage.ZoneCount).Count(z => damage.Felt((AirframeZone)z) > 0), Is.LessThanOrEqualTo(1),
                        "and no other zone suffers with it");
                }

                Assert.That(felt, Is.EqualTo(1), $"{zone}");
            }
        }

        [Test]
        public void Both_wings_and_the_tip_of_one_add_up()
        {
            var damage = new AirframeDamage(TestData.LoadAircraft("kestrel"));
            damage.Hurt(AirframePart.LeftWing, 0.4);
            double one = damage.Pull, slower = damage.Pace;
            damage.Hurt(AirframePart.LeftTip, 0.3);
            Assert.That(damage.Pull, Is.LessThan(one - 0.03));
            damage.Hurt(AirframePart.RightWing, 0.4);
            damage.Hurt(AirframePart.RightTip, 0.3);
            Assert.That(damage.Pull, Is.EqualTo(0).Within(1e-9), "as bad on both sides it flies straight, but slowly");
            Assert.That(damage.Pace, Is.LessThan(slower - 0.1));
        }

        // Shot in one wing it loses power and goes to that side by itself, in every scheme.
        [Test]
        public void It_goes_to_the_side_of_the_damaged_wing_and_loses_power([Values] ControlScheme scheme,
            [Values(AirframePart.LeftWing, AirframePart.RightWing)] AirframePart wing)
        {
            Begin(scheme);
            int side = wing == AirframePart.LeftWing ? -1 : 1;
            Hurt(wing, 0.15);
            Fly(4);
            Assert.That(Math.Abs(_turned) * SimMath.Rad2Deg, Is.LessThan(0.2), "nobody feels a single burst");
            Assert.That(Damage.Thrust, Is.EqualTo(1));
            Hurt(wing, 0.27);
            Fly(4);
            Assert.That(side * See.roll * SimMath.Rad2Deg, Is.InRange(10, 45), "it leans over");
            Assert.That(side * _turned * SimMath.Rad2Deg, Is.InRange(2, 40), "and turns");
            Assert.That(Damage.Thrust, Is.InRange(0.7, 0.9));
        }

        [Test]
        public void The_same_throttle_no_longer_makes_the_same_speed(
            [Values(AirframePart.LeftWing, AirframePart.Engine, AirframePart.Fuselage)] AirframePart part, [Values(0.42, 0.6)] double lost)
        {
            Begin();
            double before = See.calibratedKnots;
            Hurt(part, lost);
            Fly(30, () => Assert.That(See.surfaces.speedBrake, Is.Zero, "it gets slower by itself, nobody opens the speed brakes"));
            double share = part == AirframePart.Fuselage ? 0.07 : 0.13;
            Assert.That(See.calibratedKnots, Is.InRange(CruiseControl.Slowest - 8, (1 - share * lost / 0.42) * before));
            Assert.That(_session.Controls.CruiseKnots, Is.EqualTo(Damage.Pace * before).Within(6), "the display says what it still makes");
        }

        [Test]
        public void With_a_damaged_tail_the_nose_sinks([Values] ControlScheme scheme)
        {
            Begin(scheme);
            double height = _session.Aircraft.State.Altitude;
            Hurt(AirframePart.LeftTail, 0.45);
            Fly(4);
            double soon = See.gamma * SimMath.Rad2Deg;
            Fly(16);
            Assert.That(soon, Is.InRange(-5, -0.3), "little by little");
            Assert.That(See.gamma * SimMath.Rad2Deg, Is.InRange(-12, soon - 0.5));
            Assert.That(_session.Aircraft.State.Altitude, Is.LessThan(height - 60));
        }

        [Test]
        public void Without_a_whole_fin_it_sways_from_side_to_side([Values] ControlScheme scheme)
        {
            Begin(scheme);
            Hurt(AirframePart.Fin, 0.45);
            double left = 0, right = 0;
            Fly(12, () => (left, right) = (Math.Min(left, See.roll), Math.Max(right, See.roll)));
            Assert.That(left * SimMath.Rad2Deg, Is.InRange(-30, -4));
            Assert.That(right * SimMath.Rad2Deg, Is.InRange(4, 30));
            Assert.That(Math.Abs(_turned) * SimMath.Rad2Deg, Is.LessThan(8), "but on the whole it goes straight on");
        }

        // A hand on the joystick keeps it where it is to go, however badly it pulls.
        [Test]
        public void The_joystick_holds_against_it([Values(AirframePart.LeftWing, AirframePart.RightWing, AirframePart.RightTail, AirframePart.Fin)] AirframePart part,
            [Values(0.42, 0.9)] double lost)
        {
            Begin();
            var pilot = new SyntheticPilot(_session);
            double course = See.track, height = _session.Aircraft.State.Altitude, off = 0;
            Hurt(part, lost);
            pilot.FlyUntil(() => false, 12, () => pilot.HoldPath(0, SimMath.WrapPi(course - See.track)));
            pilot.FlyUntil(() => false, 10, () =>
            {
                pilot.HoldPath(0, SimMath.WrapPi(course - See.track));
                off = Math.Max(off, Math.Abs(SimMath.WrapPi(course - See.track)));
            });
            Assert.That(off * SimMath.Rad2Deg, Is.LessThan(part == AirframePart.Fin ? 9 : 4));
            Assert.That(_session.Aircraft.State.Altitude, Is.EqualTo(height).Within(100));
        }

        // Once for every zone, when one begins to feel it, and again only after a repair.
        [Test]
        public void The_display_says_once_what_is_damaged_and_what_that_does()
        {
            Begin();
            foreach (AirframePart part in Zones)
            {
                HudNotice word = HudNotice.LeftWing + (int)AirframeDamage.ZoneOf(part).Value;
                Hurt(part, 0.15);
                Fly(0.2);
                Assert.That(_session.Says, Is.EqualTo(HudNotice.None), $"{part}");
                Hurt(part, 0.2);
                Fly(0.2);
                Assert.That(_session.Says, Is.EqualTo(word), $"{part}");
                Fly(3.5);
                Assert.That(_session.Says, Is.EqualTo(HudNotice.None), $"{part}");
                Hurt(part, 0.1);
                Fly(0.2);
                Assert.That(_session.Says, Is.EqualTo(HudNotice.None), $"{part} is no news any more");
            }

            Damage.Repair();
            Fly(0.2);
            Hurt(AirframePart.Fin, 0.4);
            Hurt(AirframePart.LeftWing, 0.6);
            Fly(0.2);
            Assert.That(_session.Says, Is.EqualTo(HudNotice.LeftWing), "the worst first");
            Fly(3);
            Assert.That(_session.Says, Is.EqualTo(HudNotice.Rudder), "and then the other");
        }

        // Whoever comes from the left hits the left wing, and whoever is behind the engine and the tail.
        [TestCase(0, -700, AirframeZone.LeftWing, AirframeZone.RightWing)]
        [TestCase(0, 700, AirframeZone.RightWing, AirframeZone.LeftWing)]
        [TestCase(700, 0, AirframeZone.Nose, AirframeZone.Engine)]
        [TestCase(-700, 0, AirframeZone.Engine, AirframeZone.Nose)]
        public void The_side_that_is_shot_at_suffers_most(double ahead, double right, AirframeZone most, AirframeZone least)
        {
            Dictionary<AirframeZone, int> hits = Shoot(ahead, right, out int again);
            int all = hits.Values.Sum();
            Assert.That(all, Is.GreaterThan(60));
            Assert.That(hits[most], Is.GreaterThan(3 * hits.GetValueOrDefault(least) + 3), string.Join(", ", hits));
            Assert.That(hits[most], Is.GreaterThan(all / 5), string.Join(", ", hits));
            Assert.That(again, Is.GreaterThan(all / 4), "and what has been hit is likely to be hit again");
            Assert.That(hits.Count, Is.GreaterThan(3), "but one never knows");
        }

        private static Dictionary<AirframeZone, int> Shoot(double ahead, double right, out int again)
        {
            var battle = new Battle(TestData.LoadWeapons(), new[] { new TargetSite(TargetKind.Gun, right, ahead, 0, 0) }, new FlatGround());
            battle.Reset(3);
            var player = new PlayerState { position = new Vec3d(0, 0, -300), velocity = new Vec3d(60, 0, 0), attitude = Quatd.Identity, height = 300, flying = true, landing = true };
            var hits = new Dictionary<AirframeZone, int>();
            AirframePart last = AirframePart.Fuselage;
            again = 0;
            for (int i = 0; i < 60 * 1500; i++)
            {
                battle.Update(player, Frame);
                for (int n = 0; n < battle.EventCount; n++)
                {
                    BattleEvent e = battle.Event(n);
                    if (e.kind == BattleEventKind.PlayerHit)
                    {
                        AirframeZone zone = AirframeDamage.ZoneOf(e.part).Value;
                        hits[zone] = hits.GetValueOrDefault(zone) + 1;
                        again += e.part == last ? 1 : 0;
                        last = e.part;
                    }
                }
            }

            return hits;
        }

        [Test]
        public void With_a_damaged_nose_the_ring_takes_longer()
        {
            double Fill(double dazed)
            {
                var battle = new Battle(TestData.LoadWeapons(), new[] { new TargetSite(TargetKind.Radar, 0, 2500, 0, 0) }, new FlatGround());
                battle.Reset(3);
                var player = new PlayerState
                {
                    position = new Vec3d(0, 0, -200), velocity = new Vec3d(60, 0, 4), attitude = Quatd.Identity, height = 200, flying = true, peaceful = true, dazed = dazed,
                };
                int frames = 0;
                while (!battle.Aim.Full && frames < 1200)
                {
                    battle.Update(player, Frame);
                    frames++;
                }

                return frames * Frame;
            }

            double whole = Fill(0), dazed = Fill(1);
            Assert.That(whole, Is.EqualTo(TestData.LoadWeapons().missile.fillSeconds).Within(0.1));
            Assert.That(dazed, Is.InRange(1.7 * whole, 3 * whole));
        }
    }
}
