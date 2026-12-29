using System;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;

namespace BlackHorizon.Tests
{
    /// <summary>
    /// Flies the game the way a person does: looks at the screen, waits a reaction time, then moves two
    /// thumbs or tilts the phone. It has no access to the simulation's inputs.
    /// </summary>
    internal sealed class SyntheticPilot
    {
        private const int SteeringThumb = 1;
        private const int ThrottleThumb = 2;
        private const int ButtonThumb = 3;
        private const int RudderThumb = 4;
        private const double Frame = 1 / 60.0;
        /// <summary>Frames between seeing something and the hand having moved.</summary>
        private const int Reaction = 11;

        private readonly FlightSession _session;
        private readonly (double pitch, double roll)[] _delay = new (double, double)[Reaction];
        private (double pitch, double roll) _hand;
        private int _frame;
        private bool _steering;
        private bool _onThrottle;
        private double _throttleY;
        private bool _onRudder;
        private bool _braking;
        private double _stickX;
        private double _stickY;

        /// <summary>Flies the assisted scheme with the joystick only, never by touching the view.</summary>
        public bool Joystick { get; set; }
        public double Seconds => _frame * Frame;
        public FlightTelemetry See => _session.Aircraft.Telemetry;
        private TouchControls Glass => _session.Controls.Touch;
        private ControlScheme Scheme => _session.Controls.Settings.scheme;

        public SyntheticPilot(FlightSession session)
        {
            _session = session;
        }

        /// <summary>Runs frames until the condition holds. False when time runs out or the aircraft is lost.</summary>
        public bool FlyUntil(Func<bool> done, double seconds, Action everyFrame)
        {
            for (double end = Seconds + seconds; Seconds < end;)
            {
                everyFrame?.Invoke();
                Advance();
                if (_session.Phase == SessionPhase.Crashed)
                {
                    return false;
                }

                if (done())
                {
                    return true;
                }
            }

            return false;
        }

        private void Advance()
        {
            var input = new SessionInput();
            if (Scheme == ControlScheme.Gyroscope)
            {
                input.gravity = Tilt(_hand.pitch, _hand.roll);
            }

            _session.Update(input, Frame);
            _frame++;
        }

        private static Vec3d Tilt(double pitch, double roll)
        {
            double fore = (40 - 20 * pitch) * SimMath.Deg2Rad, side = 26 * roll * SimMath.Deg2Rad;
            return new Vec3d(Math.Sin(side), -Math.Cos(side) * Math.Cos(fore), -Math.Cos(side) * Math.Sin(fore)) * 9.81;
        }

        /// <summary>Moves stick thumb or phone to the wanted deflection, after the reaction time.</summary>
        public void Stick(double pitch, double roll)
        {
            // A hand feels for the point where something starts to happen.
            pitch = SimMath.Clamp(pitch + Edge(pitch), -1, 1);
            roll = SimMath.Clamp(roll + Edge(roll), -1, 1);
            _hand = _delay[_frame % Reaction];
            _delay[_frame % Reaction] = (pitch, roll);
            bool assisted = Scheme == ControlScheme.TouchAssisted;
            if (Scheme == ControlScheme.Gyroscope || assisted && !Joystick)
            {
                return;
            }

            if (!_steering)
            {
                // The assisted scheme has its joystick in one place, and no thumb ever lands on its exact middle.
                ControlWidget w = Glass.Find(WidgetId.Stick);
                _steering = true;
                _stickX = assisted ? Math.Round(w.X) + 8 : 190;
                _stickY = assisted ? Math.Round(w.Y) - 6 : 150;
                Glass.TouchDown(SteeringThumb, _stickX, _stickY);
            }

            // Thumbs move in whole points, and down the glass is stick towards the pilot.
            double r = _session.Controls.Settings.stickRadius;
            Glass.TouchMove(SteeringThumb, _stickX + Math.Round(_hand.roll * r), _stickY - Math.Round(_hand.pitch * r));
        }

        private static double Edge(double wanted) => 0.055 * SimMath.Clamp(wanted / 0.01, -1, 1);

        /// <summary>Keeps a finger on a place in the world, for the assisted scheme.</summary>
        public void PointAt(Vec3d world)
        {
            if (_frame % 6 != 0 || !_session.View.ProjectPoint(world, out double x, out double y))
            {
                return;
            }

            x = SimMath.Clamp(Math.Round(x), 90, 700);
            y = SimMath.Clamp(Math.Round(y), 40, 330);
            if (_steering)
            {
                Glass.TouchMove(SteeringThumb, x, y);
            }
            else
            {
                _steering = true;
                Glass.TouchDown(SteeringThumb, x, y);
            }
        }

        /// <summary>Makes for a place in the world: a finger on it, or the joystick until it lies ahead.</summary>
        public void HeadFor(Vec3d world)
        {
            if (!Joystick)
            {
                PointAt(world);
                return;
            }

            Vec3d to = world - _session.Position;
            double climb = Math.Atan2(-to.z, Math.Sqrt(to.x * to.x + to.y * to.y));
            HoldPath(SimMath.Clamp(climb, -0.3, 0.3), SimMath.WrapPi(Math.Atan2(to.y, to.x) - See.track));
        }

        /// <summary>Touches a place in the world for a moment.</summary>
        public void TapAt(Vec3d direction)
        {
            _session.View.ProjectDirection(direction, out double x, out double y);
            Glass.TouchDown(SteeringThumb, Math.Round(x), Math.Round(y));
            for (int i = 0; i < 7; i++)
            {
                Advance();
            }

            Glass.TouchUp(SteeringThumb);
            Advance();
        }

        public void LetGo()
        {
            if (_steering)
            {
                Glass.TouchUp(SteeringThumb);
                _steering = false;
            }
        }

        /// <summary>Drags the throttle at a human speed. Works through the gate when asked for more.</summary>
        public void Throttle(double wanted)
        {
            ControlWidget w = Glass.Find(WidgetId.Throttle);
            double error = wanted - Glass.Throttle.Value;
            if (Math.Abs(error) < 0.012)
            {
                if (_onThrottle)
                {
                    Glass.TouchUp(ThrottleThumb);
                    _onThrottle = false;
                }

                return;
            }

            if (!_onThrottle)
            {
                _onThrottle = true;
                _throttleY = w.Y;
                Glass.TouchDown(ThrottleThumb, w.X, w.Y);
            }

            _throttleY += SimMath.Clamp(error * w.Height, -4, 4);
            Glass.TouchMove(ThrottleThumb, w.X, _throttleY);
        }

        public void Rudder(double pedal)
        {
            ControlWidget w = Glass.Find(WidgetId.Rudder);
            if (!w.Visible)
            {
                return;
            }

            if (!_onRudder)
            {
                _onRudder = true;
                Glass.TouchDown(RudderThumb, w.X, w.Y);
            }

            Glass.TouchMove(RudderThumb, w.X + Math.Round(SimMath.Clamp(pedal, -1, 1) * w.Width * 0.42), w.Y);
        }

        public void Tap(WidgetId id)
        {
            ControlWidget w = Glass.Find(id);
            Glass.TouchDown(ButtonThumb, w.X + 6, w.Y - 5);
            Glass.TouchUp(ButtonThumb);
        }

        public void HoldBrake()
        {
            if (_braking)
            {
                return;
            }

            _braking = true;
            ControlWidget w = Glass.Find(Scheme == ControlScheme.Advanced ? WidgetId.WheelBrake : WidgetId.Brake);
            Glass.TouchDown(ButtonThumb, w.X, w.Y);
        }

        public void ReleaseBrake()
        {
            if (_braking)
            {
                Glass.TouchUp(ButtonThumb);
                _braking = false;
            }
        }

        /// <summary>
        /// Flight path marker on the ring, wings on the centreline. Below the last few metres the eyes go to the
        /// far end of the runway, the wings stay level and the aircraft is left to settle.
        /// </summary>
        public void FlyApproach(in RunwayGuide runway)
        {
            FlightTelemetry t = See;
            Vec3d to = runway.AimPoint - _session.Position;
            double along = Math.Max(300, Vec3d.Dot(to, runway.direction));
            double offset = to.x * -runway.direction.y + to.y * runway.direction.x;
            double course = Math.Atan2(runway.direction.y, runway.direction.x);
            bool flare = t.radarAltitudeFt < 45;
            double track = course + Math.Atan2(offset, Math.Min(along, 1400)) * (flare ? 0.4 : 1);
            double gamma = flare
                ? -SimMath.Lerp(0.5, 2.8, SimMath.Clamp01(t.radarAltitudeFt / 45)) * SimMath.Deg2Rad
                : Math.Max(Math.Atan2(-to.z, along), -5 * SimMath.Deg2Rad);
            HoldPath(gamma, SimMath.WrapPi(track - t.track));
        }

        public void HoldPath(double gamma, double trackError)
        {
            FlightTelemetry t = See;
            if (Scheme == ControlScheme.TouchAssisted)
            {
                // Sideways is how tight to turn, up and down how fast the path bends, and the middle keeps both.
                Stick((gamma - t.gamma) * 6, trackError * 2.5);
                return;
            }

            double bank = SimMath.Clamp(trackError * 2.2, -0.5, 0.5);
            double roll = (bank - t.roll) * 0.9;
            double pull = (gamma - t.gamma) * (t.gearHandleDown ? 5.5 : 3.0) + (1 / Math.Max(0.5, Math.Cos(t.roll)) - 1) * 0.3;
            Stick(pull, roll);
        }

        /// <summary>Hand-flown approach speed for the scheme without automatic power.</summary>
        public void HoldApproachSpeed()
        {
            FlightTelemetry t = See;
            double slow = t.alpha * SimMath.Rad2Deg - 11.5;
            Throttle(SimMath.Clamp(Glass.Throttle.Value + slow * 0.030 - (t.axialG - Math.Sin(t.pitch)) * 0.8, 0.05, 0.7));
        }
    }
}
