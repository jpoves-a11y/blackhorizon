using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class ControlTests
    {
        private const double Gate = 0.77;

        private static TouchControls Create(ControlScheme scheme, Action<ControlSettings> change = null)
        {
            var settings = new ControlSettings { scheme = scheme };
            change?.Invoke(settings);
            var touch = new TouchControls(settings, Gate);
            touch.SetLayout(ScreenLayout.Phone);
            touch.SetContext(onGround: false, gearDown: false);
            return touch;
        }

        // Landscape phone held at an angle, then tilted. Angles in degrees; positive roll is right edge down.
        private static Vec3d Gravity(double recline, double topTowardsPlayer, double roll)
        {
            double fore = (recline - topTowardsPlayer) * SimMath.Deg2Rad, side = roll * SimMath.Deg2Rad;
            return new Vec3d(Math.Sin(side), -Math.Cos(side) * Math.Cos(fore), -Math.Cos(side) * Math.Sin(fore)) * 9.81;
        }

        private static GyroSteering Settle(GyroSteering gyro, ControlSettings settings, Vec3d gravity)
        {
            for (int i = 0; i < 120; i++)
            {
                gyro.Update(gravity, settings, 1 / 60.0);
            }

            return gyro;
        }

        [TestCase(0)]
        [TestCase(35)]
        [TestCase(80)]
        public void First_position_of_the_phone_is_neutral(double recline)
        {
            var settings = new ControlSettings();
            GyroSteering gyro = Settle(new GyroSteering(), settings, Gravity(recline, 0, 0));
            Assert.That(gyro.Pitch, Is.EqualTo(0).Within(1e-9));
            Assert.That(gyro.Roll, Is.EqualTo(0).Within(1e-9));

            Settle(gyro, settings, Gravity(recline, 15, 0));
            Assert.That(gyro.Pitch, Is.GreaterThan(0.4), "top edge towards the player pulls");
            Assert.That(gyro.Roll, Is.EqualTo(0).Within(0.02));

            Settle(gyro, settings, Gravity(recline, 0, 20));
            Assert.That(gyro.Roll, Is.GreaterThan(0.4), "right edge down rolls right");
        }

        [Test]
        public void Recentre_takes_the_current_position_as_neutral()
        {
            var settings = new ControlSettings();
            GyroSteering gyro = Settle(new GyroSteering(), settings, Gravity(30, 0, 0));
            Settle(gyro, settings, Gravity(30, 12, 18));
            gyro.Recentre();
            Settle(gyro, settings, Gravity(30, 12, 18));
            Assert.That(gyro.Pitch, Is.EqualTo(0).Within(1e-9));
            Assert.That(gyro.Roll, Is.EqualTo(0).Within(1e-9));
        }

        [Test]
        public void Missing_sensor_gives_neutral_controls()
        {
            var gyro = new GyroSteering();
            Settle(gyro, new ControlSettings(), Vec3d.Zero);
            Assert.That(gyro.Available, Is.False);
            Assert.That(gyro.Pitch, Is.Zero);
            Settle(gyro, new ControlSettings(), new Vec3d(double.NaN, 0, 0));
            Assert.That(gyro.Pitch, Is.Zero);
        }

        [Test]
        public void Throttle_stops_at_the_gate_and_needs_a_push_to_light_the_burner()
        {
            var lever = new ThrottleLever(Gate);
            int felt = 0, through = 0;
            lever.GateFelt += t => { if (t) through++; else felt++; };
            for (int i = 0; i < 100; i++)
            {
                lever.Drag(2, 200);
                if (lever.Value >= Gate)
                {
                    break;
                }
            }

            Assert.That(lever.Value, Is.EqualTo(Gate));
            Assert.That(lever.InAfterburner, Is.False);
            lever.Drag(10, 200);
            Assert.That(lever.InAfterburner, Is.False, "a small nudge is not enough");
            lever.Release();
            lever.Drag(20, 200);
            Assert.That(lever.InAfterburner, Is.False, "pressure does not add up across touches");
            lever.Drag(10, 200);
            Assert.That(lever.InAfterburner, Is.True);
            Assert.That((felt, through), Is.EqualTo((1, 1)));
            lever.Drag(400, 200);
            Assert.That(lever.Value, Is.EqualTo(1));
            lever.Drag(-400, 200);
            Assert.That(lever.Value, Is.EqualTo(Gate), "the gate also catches the lever on the way back");
        }

        [Test]
        public void Two_thumbs_work_at_the_same_time()
        {
            TouchControls touch = Create(ControlScheme.VirtualStick);
            ControlWidget throttle = touch.Find(WidgetId.Throttle);
            touch.TouchDown(1, 200, 120);
            touch.TouchDown(2, throttle.X, throttle.Y);
            touch.TouchMove(1, 200, 60);
            touch.TouchMove(2, throttle.X, throttle.Y + 60);
            Assert.That(touch.StickPitch, Is.EqualTo(1).Within(1e-6), "thumb down pulls");
            Assert.That(touch.StickRoll, Is.EqualTo(0).Within(1e-6));
            Assert.That(touch.Throttle.Value, Is.GreaterThan(0.2));

            touch.TouchUp(1);
            Assert.That(touch.StickPitch, Is.Zero, "the stick springs back");
            Assert.That(touch.ThrottleHeld, Is.True, "the other thumb is not affected");
            double kept = touch.Throttle.Value;
            touch.TouchUp(2);
            Assert.That(touch.Throttle.Value, Is.EqualTo(kept), "the throttle stays where it is put");
        }

        [Test]
        public void Stick_can_be_inverted_and_moved_to_the_other_hand()
        {
            TouchControls touch = Create(ControlScheme.VirtualStick, s => { s.invertPitch = true; s.leftHanded = true; });
            Assert.That(touch.Find(WidgetId.Throttle).X, Is.LessThan(200), "throttle on the left");
            touch.TouchDown(1, 700, 150);
            Assert.That(touch.StickHeld, Is.True);
            touch.TouchMove(1, 700, 90);
            Assert.That(touch.StickPitch, Is.EqualTo(-1).Within(1e-6));
        }

        [Test]
        public void Buttons_raise_commands_once_per_press()
        {
            TouchControls touch = Create(ControlScheme.Arcade);
            int gear = 0;
            touch.CommandRaised += c => gear += c == ControlCommand.ToggleGear ? 1 : 0;
            ControlWidget button = touch.Find(WidgetId.Gear);
            touch.TouchDown(5, button.X + 10, button.Y - 8);
            touch.TouchMove(5, button.X + 12, button.Y);
            touch.TouchUp(5);
            Assert.That(gear, Is.EqualTo(1));
            Assert.That(touch.StickHeld || touch.LookHeld, Is.False, "a button press neither steers nor turns the view");
        }

        [Test]
        public void Only_the_joystick_steers_and_the_rest_of_the_screen_looks_around([Values] bool leftHanded)
        {
            TouchControls touch = Create(ControlScheme.Arcade, s => s.leftHanded = leftHanded);
            double Side(double x) => leftHanded ? ScreenLayout.Phone.width - x : x;
            touch.TouchDown(1, Side(480), 250);
            touch.TouchMove(1, Side(480) + 30, 240);
            Assert.That(touch.StickHeld, Is.False);
            Assert.That((touch.ThumbRight, touch.ThumbPull), Is.EqualTo((0.0, 0.0)));
            touch.ConsumeLook(out double dx, out double dy);
            Assert.That((dx, dy), Is.EqualTo((30.0, -10.0)));
            touch.ConsumeLook(out dx, out _);
            Assert.That(dx, Is.Zero, "consumed only once");

            touch.TouchDown(2, Side(200), 140);
            touch.TouchMove(2, Side(200) + 30, 140);
            Assert.That(touch.ThumbRight, Is.EqualTo(0.5).Within(1e-9));
            touch.ConsumeLook(out dx, out _);
            Assert.That(dx, Is.Zero, "the joystick does not turn the view");
            touch.CancelAll();
            Assert.That(touch.StickHeld || touch.LookHeld, Is.False, "an incoming call lets go of everything");
        }

        [Test]
        public void The_joystick_comes_to_the_thumb_and_follows_it([Values] bool leftHanded)
        {
            TouchControls touch = Create(ControlScheme.Arcade, s => s.leftHanded = leftHanded);
            ControlWidget stick = touch.Find(WidgetId.Stick);
            double x = stick.X, y = stick.Y;
            Assert.That(stick.Visible, Is.True);
            Assert.That(x, leftHanded ? Is.GreaterThan(600) : Is.LessThan(250), "under the thumb that does not hold the throttle");

            double thumb = x + (leftHanded ? -90 : 90);
            touch.TouchDown(1, thumb, y + 40);
            Assert.That((stick.X, stick.Y), Is.EqualTo((thumb, y + 40)), "it comes to wherever the thumb lands");
            Assert.That((touch.ThumbRight, touch.ThumbPull), Is.EqualTo((0.0, 0.0)), "without a jolt");
            touch.TouchMove(1, thumb + 100, y + 40);
            Assert.That(touch.ThumbRight, Is.EqualTo(1).Within(1e-9));
            Assert.That(stick.X, Is.EqualTo(thumb + 40).Within(1e-9), "a thumb that slides past the rim takes it along");
            touch.TouchMove(1, thumb + 70, y + 40);
            Assert.That(touch.ThumbRight, Is.EqualTo(0.5).Within(1e-9), "so that the way back counts from the first point");
            touch.TouchMove(1, thumb + 40, y + 10);
            Assert.That((touch.ThumbRight, touch.ThumbPull), Is.EqualTo((0.0, 0.5)), "thumb down climbs");
            touch.TouchUp(1);
            Assert.That((stick.X, stick.Y), Is.EqualTo((x, y)), "it goes back to its place");
            Assert.That((touch.ThumbRight, touch.ThumbPull), Is.EqualTo((0.0, 0.0)));
        }

        [Test]
        public void A_joystick_that_stays_in_place_only_meets_the_thumb()
        {
            TouchControls touch = Create(ControlScheme.Arcade, s => s.floatingStick = false);
            ControlWidget stick = touch.Find(WidgetId.Stick);
            double x = stick.X, y = stick.Y;
            touch.TouchDown(1, x + 12, y - 9);
            Assert.That((touch.ThumbRight, touch.ThumbPull), Is.EqualTo((0.0, 0.0)), "a thumb beside the middle does not jolt the aircraft");
            touch.TouchUp(1);
            touch.TouchDown(1, x - 55, y);
            Assert.That(touch.ThumbRight, Is.LessThan(-0.5), "a touch on the rim means: go there");
            touch.TouchMove(1, x - 90, y);
            Assert.That(stick.X, Is.EqualTo(x).Within(21.01), "it is not dragged along");
            touch.TouchUp(1);
            touch.TouchDown(1, x + 130, y + 60);
            Assert.That(touch.StickHeld, Is.False);
            Assert.That(touch.LookHeld, Is.True, "beside it is the view");
        }

        // Browsers on the iPhone number fingers with huge values that also come out negative. Unity counts from zero.
        [Test]
        public void Any_number_a_platform_gives_a_finger_works(
            [Values(0, 7, -1, -2, -1290283417, int.MaxValue)] int finger, [Values] ControlScheme scheme)
        {
            TouchControls touch = Create(scheme);
            touch.TouchDown(finger, 430, 300);
            Assert.That(touch.LookHeld, Is.True);
            touch.TouchMove(finger, 440, 290);
            touch.TouchUp(finger);
            Assert.That(touch.LookHeld, Is.False);

            ControlWidget throttle = touch.Find(WidgetId.Throttle), stick = touch.Find(WidgetId.Stick);
            touch.TouchDown(finger, throttle.X, throttle.Y);
            touch.TouchMove(finger, throttle.X, throttle.Y + 60);
            Assert.That(touch.ThrottleHeld, Is.True);
            Assert.That(touch.Throttle.Value, Is.GreaterThan(0.2));
            touch.CancelAll();
            Assert.That(touch.ThrottleHeld, Is.False, "an interruption lets go of it");
            if (!stick.Visible)
            {
                return;
            }

            touch.TouchDown(finger, stick.X, stick.Y);
            touch.TouchDown(finger + (finger == int.MaxValue ? -1 : 1), stick.X, stick.Y);
            touch.TouchMove(finger, stick.X + 60, stick.Y);
            Assert.That(touch.StickRoll, Is.EqualTo(1).Within(1e-6), "a second finger does not take the stick away");
            touch.TouchUp(finger);
            Assert.That(touch.StickHeld, Is.False);
            Assert.That(touch.StickRoll, Is.Zero);
        }

        // iPhone SE, 13 mini, 15, 16 Pro Max, and an iPad for later.
        private static readonly ScreenLayout[] Screens =
        {
            new ScreenLayout { width = 667, height = 375 },
            new ScreenLayout { width = 812, height = 375, insetLeft = 50, insetRight = 50, insetBottom = 21 },
            ScreenLayout.Phone,
            new ScreenLayout { width = 956, height = 440, insetLeft = 62, insetRight = 62, insetBottom = 21 },
            new ScreenLayout { width = 1180, height = 820, insetTop = 24, insetBottom = 20 },
        };

        [Test]
        public void Controls_fit_every_screen_without_overlapping(
            [ValueSource(nameof(Screens))] ScreenLayout screen, [Values] ControlScheme scheme, [Values] bool leftHanded,
            [Values] bool onGround, [Values] bool armed)
        {
            // The ends of the slider for the size of the joystick, and its middle.
            foreach (double size in new[] { 0.75, 1, 1.35 })
            {
                CheckLayout(screen, new ControlSettings
                {
                    scheme = scheme, leftHanded = leftHanded, stickRadius = size * ControlSettings.StandardStickRadius,
                }, onGround, armed);
            }
        }

        private static void CheckLayout(in ScreenLayout screen, ControlSettings settings, bool onGround, bool armed)
        {
            var touch = new TouchControls(settings, Gate) { Armed = armed };
            touch.SetLayout(screen);
            touch.SetContext(onGround, gearDown: true);
            ControlWidget[] shown = touch.Widgets.Where(w => w.Visible).ToArray();
            Assert.That(shown.Count(w => Weapons.Contains(w.Id)), Is.EqualTo(armed && !onGround ? Weapons.Length : 0));
            foreach (ControlWidget w in shown)
            {
                Assert.That(w.X - w.Width / 2, Is.GreaterThanOrEqualTo(screen.Left - 0.01), $"{w.Id} left");
                Assert.That(w.X + w.Width / 2, Is.LessThanOrEqualTo(screen.Right + 0.01), $"{w.Id} right");
                Assert.That(w.Y - w.Height / 2, Is.GreaterThanOrEqualTo(screen.Bottom - 0.01), $"{w.Id} bottom");
                Assert.That(w.Y + w.Height / 2, Is.LessThanOrEqualTo(screen.Top + 0.01), $"{w.Id} top");
                Assert.That(Math.Min(w.Width, w.Height), Is.GreaterThanOrEqualTo(44), $"{w.Id} is big enough for a thumb");
                foreach (ControlWidget other in shown)
                {
                    if (other == w)
                    {
                        continue;
                    }

                    bool apart = Math.Abs(w.X - other.X) * 2 >= w.Width + other.Width - 0.01
                        || Math.Abs(w.Y - other.Y) * 2 >= w.Height + other.Height - 0.01;
                    Assert.That(apart, Is.True, $"{w.Id} overlaps {other.Id}");
                }
            }
        }

        private static readonly WidgetId[] Weapons = { WidgetId.Cannon, WidgetId.Missile, WidgetId.Bomb, WidgetId.Flares };

        private static TouchControls Arm(ControlScheme scheme)
        {
            TouchControls touch = Create(scheme);
            touch.Armed = true;
            touch.SetContext(onGround: false, gearDown: false);
            return touch;
        }

        [Test]
        public void The_cannon_works_while_it_is_held_the_bomb_when_it_is_let_go_and_the_others_at_once()
        {
            TouchControls touch = Arm(ControlScheme.Arcade);
            var raised = new List<ControlCommand>();
            touch.CommandRaised += raised.Add;
            for (int i = 0; i < Weapons.Length; i++)
            {
                ControlWidget button = touch.Find(Weapons[i]);
                touch.TouchDown(i, button.X + 6, button.Y - 6);
                Assert.That(button.Pressed, Is.True, $"{Weapons[i]}");
            }

            Assert.That(touch.CannonHeld && touch.BombHeld, Is.True);
            Assert.That(raised, Is.EqualTo(new[] { ControlCommand.LaunchMissile, ControlCommand.DropFlares }));
            touch.TouchMove(0, 500, 300);
            Assert.That(touch.CannonHeld, Is.True, "a thumb that slips keeps hold of it");
            touch.TouchUp(0);
            Assert.That(touch.CannonHeld, Is.False);
            Assert.That(raised.Count, Is.EqualTo(2));
            touch.TouchUp(2);
            Assert.That(touch.BombHeld, Is.False);
            Assert.That(raised.Skip(2), Is.EqualTo(new[] { ControlCommand.DropBomb }));
            Assert.That(touch.StickHeld || touch.LookHeld, Is.False);

            touch.TouchDown(7, touch.Find(WidgetId.Cannon).X, touch.Find(WidgetId.Cannon).Y);
            touch.CancelAll();
            Assert.That(touch.CannonHeld, Is.False, "an incoming call lets go of it");
        }

        [Test]
        public void A_finger_that_slides_away_from_the_bomb_has_changed_its_mind()
        {
            TouchControls touch = Arm(ControlScheme.Arcade);
            var raised = new List<ControlCommand>();
            touch.CommandRaised += raised.Add;
            ControlWidget bomb = touch.Find(WidgetId.Bomb);
            touch.TouchDown(5, bomb.X, bomb.Y);
            touch.TouchMove(5, bomb.X - 0.9 * touch.BombReach, bomb.Y);
            Assert.That(touch.BombHeld, Is.True);
            Assert.That(touch.BombSlide, Is.InRange(0.5, 0.99));
            touch.TouchMove(5, bomb.X, bomb.Y + 5);
            Assert.That(touch.BombSlide, Is.Zero, "back on the button, and nothing has happened");
            touch.TouchMove(5, bomb.X, bomb.Y + touch.BombReach + 1);
            Assert.That(raised, Is.EqualTo(new[] { ControlCommand.CancelBomb }));
            Assert.That(touch.BombHeld, Is.False);
            touch.TouchMove(5, bomb.X, bomb.Y);
            touch.TouchUp(5);
            Assert.That(raised.Count, Is.EqualTo(1), "coming back does not help");
            touch.TouchDown(6, bomb.X, bomb.Y);
            Assert.That(touch.BombSlide, Is.Zero);
            touch.TouchUp(6);
            Assert.That(raised.Last(), Is.EqualTo(ControlCommand.DropBomb));
        }

        [Test]
        public void Only_a_finger_that_is_lifted_drops_a_bomb()
        {
            TouchControls touch = Arm(ControlScheme.Arcade);
            ControlWidget bomb = touch.Find(WidgetId.Bomb);
            int raised = 0;
            touch.CommandRaised += _ => raised++;
            foreach (Action taken in new Action[]
            {
                touch.CancelAll, touch.ForgetBomb, () => touch.TouchLost(5), () => touch.SetContext(onGround: true, gearDown: true), touch.BeginEditing,
            })
            {
                touch.EndEditing();
                touch.SetContext(onGround: false, gearDown: false);
                touch.TouchDown(5, bomb.X, bomb.Y);
                Assert.That(touch.BombHeld, Is.True);
                taken();
                Assert.That(touch.BombHeld, Is.False);
                touch.TouchUp(5);
                Assert.That(raised, Is.Zero);
            }
        }

        [Test]
        public void One_thumb_steers_while_the_other_holds_the_cannon(
            [Values(ControlScheme.Arcade, ControlScheme.VirtualStick, ControlScheme.Advanced)] ControlScheme scheme)
        {
            TouchControls touch = Arm(scheme);
            ControlWidget cannon = touch.Find(WidgetId.Cannon), missile = touch.Find(WidgetId.Missile);
            touch.TouchDown(1, 190, 150);
            touch.TouchDown(2, cannon.X, cannon.Y);
            touch.TouchMove(1, 250, 150);
            Assert.That((touch.StickHeld, touch.CannonHeld), Is.EqualTo((true, true)));
            Assert.That(touch.ThumbRight, Is.EqualTo(1).Within(1e-6));
            int launched = 0;
            touch.CommandRaised += c => launched += c == ControlCommand.LaunchMissile ? 1 : 0;
            touch.TouchDown(3, missile.X, missile.Y);
            touch.TouchUp(3);
            Assert.That((launched, touch.StickHeld, touch.CannonHeld), Is.EqualTo((1, true, true)), "a third finger disturbs neither");
            touch.TouchUp(1);
            Assert.That((touch.ThumbRight, touch.CannonHeld), Is.EqualTo((0.0, true)));
        }

        [Test]
        public void Weapons_cannot_be_reached_on_the_ground_nor_without_any([Values] bool armed)
        {
            TouchControls touch = Arm(ControlScheme.Arcade);
            ControlWidget cannon = touch.Find(WidgetId.Cannon), missile = touch.Find(WidgetId.Missile);
            touch.TouchDown(1, cannon.X, cannon.Y);
            touch.Armed = armed;
            touch.SetContext(onGround: armed, gearDown: true);
            Assert.That(touch.CannonHeld, Is.False, "it goes out of reach under the thumb");
            touch.TouchUp(1);
            int raised = 0;
            touch.CommandRaised += _ => raised++;
            touch.TouchDown(2, cannon.X, cannon.Y);
            touch.TouchDown(3, missile.X, missile.Y);
            Assert.That(touch.CannonHeld, Is.False);
            Assert.That(raised, Is.Zero);
            Assert.That(touch.LookHeld, Is.True, "it is empty sky now");
        }

        [Test]
        public void Layout_editor_moves_a_control_and_keeps_it_on_screen()
        {
            var settings = new ControlSettings { scheme = ControlScheme.VirtualStick };
            var touch = new TouchControls(settings, Gate);
            touch.SetLayout(ScreenLayout.Phone);
            touch.BeginEditing();
            touch.SetContext(false, true);
            ControlWidget gear = touch.Find(WidgetId.Gear);
            double x = gear.X, y = gear.Y;
            touch.TouchDown(1, x, y);
            touch.TouchMove(1, x - 100, y + 20);
            touch.TouchUp(1);
            touch.EndEditing();
            Assert.That(gear.X, Is.EqualTo(x - 100).Within(0.01));
            Assert.That(gear.Y, Is.EqualTo(y + 20).Within(0.01));

            touch.SetLayout(Screens[0]);
            Assert.That(gear.X, Is.InRange(0, Screens[0].width));
            settings.placements[0] = new WidgetPlacement { widget = WidgetId.Gear, offsetX = 9, offsetY = -9, scale = 50 };
            touch.SetLayout(ScreenLayout.Phone);
            Assert.That(gear.X + gear.Width / 2, Is.LessThanOrEqualTo(ScreenLayout.Phone.width + 0.01));
            Assert.That(gear.Y - gear.Height / 2, Is.GreaterThanOrEqualTo(-0.01));
            touch.ResetPlacements();
            Assert.That(gear.X, Is.EqualTo(x).Within(0.01));
        }

        [Test]
        public void Arranging_shows_every_control_of_the_scheme_even_on_the_ground([Values] ControlScheme scheme, [Values] bool armed)
        {
            var touch = new TouchControls(new ControlSettings { scheme = scheme }, Gate) { Armed = armed };
            touch.SetContext(onGround: true, gearDown: true);
            Assert.That(touch.Find(WidgetId.Gear).Visible, Is.False);
            Assert.That(Weapons.Any(id => touch.Find(id).Visible), Is.False);
            touch.BeginEditing();
            Assert.That(touch.Find(WidgetId.Gear).Visible, Is.True);
            Assert.That(Weapons.Count(id => touch.Find(id).Visible), Is.EqualTo(armed ? 4 : 0));
            Assert.That(touch.Find(WidgetId.Stick).Visible, Is.EqualTo(scheme != ControlScheme.Gyroscope));
            touch.EndEditing();
            Assert.That(touch.Find(WidgetId.Gear).Visible, Is.False);
        }

        [Test]
        public void Damaged_settings_are_repaired()
        {
            var settings = new ControlSettings
            {
                scheme = (ControlScheme)42, stickRadius = double.NaN, buttonScale = 900, gyroRollRangeDeg = 0, placements = null,
            };
            settings.Sanitise();
            Assert.That(settings.scheme, Is.EqualTo(ControlScheme.Arcade));
            Assert.That(settings.stickRadius, Is.EqualTo(60));
            Assert.That(settings.buttonScale, Is.EqualTo(1.5));
            Assert.That(settings.gyroRollRangeDeg, Is.EqualTo(10));
            Assert.That(settings.placements, Is.Not.Null);
        }
    }
}
