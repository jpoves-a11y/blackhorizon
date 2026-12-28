using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>Axes from a game controller or keyboard. All zero when nothing is connected.</summary>
    public struct HardwareInput
    {
        public double pitch;
        public double roll;
        public double yaw;
        /// <summary>-1..1, how fast the lever moves.</summary>
        public double throttleRate;
        public bool brake;

        public bool Steering => Math.Abs(pitch) > 0.02 || Math.Abs(roll) > 0.02 || Math.Abs(yaw) > 0.02;
    }

    /// <summary>Everything the control schemes need to know about the current frame.</summary>
    public struct ControlFrame
    {
        public RigidState state;
        public FlightTelemetry telemetry;
        public IGroundModel ground;
        /// <summary>Gravity in the screen frame, or zero without a motion sensor.</summary>
        public Vec3d gravity;
        /// <summary>World direction under the finger. Only read while the aim touch is held.</summary>
        public Vec3d aimDirection;
        public HardwareInput hardware;
    }

    /// <summary>
    /// Turns the active control scheme, touches, tilt and hardware into one <see cref="PilotInput"/>.
    /// </summary>
    public sealed class PilotControls
    {
        private readonly ControlSettings _settings;
        private bool _wasHardware;
        private bool _wasAssisted;

        public ControlSettings Settings => _settings;
        public TouchControls Touch { get; }
        public GyroSteering Gyro { get; } = new GyroSteering();
        public FlightAssist Assist { get; }
        public ApproachPower ApproachPower { get; }
        public bool GearDown { get; set; } = true;
        /// <summary>What was sent to the aircraft last frame. The cockpit stick and throttle follow it.</summary>
        public PilotInput Last { get; private set; }
        public bool AssistActive => _wasAssisted;

        public PilotControls(ControlSettings settings, AircraftConfig aircraft)
        {
            settings.Sanitise();
            _settings = settings;
            Touch = new TouchControls(settings, aircraft.engine.militaryDetent);
            Assist = new FlightAssist(aircraft);
            ApproachPower = new ApproachPower(aircraft);
        }

        public void Reset(in RigidState state, bool onGround, bool gearDown, double throttle)
        {
            Touch.CancelAll();
            Touch.Throttle.Set(throttle);
            GearDown = gearDown;
            Gyro.Recentre();
            Assist.Reset(state, onGround);
            ApproachPower.Reset();
            _wasHardware = _wasAssisted = false;
            Last = new PilotInput { throttle = throttle, gearDown = gearDown };
        }

        public PilotInput Update(in ControlFrame f, double dt)
        {
            FlightTelemetry t = f.telemetry;
            bool onGround = t.weightOnWheels;
            Touch.SetContext(onGround, GearDown);
            Gyro.Update(f.gravity, _settings, dt);

            if (f.hardware.throttleRate != 0)
            {
                Touch.Throttle.Set(Touch.Throttle.Value + f.hardware.throttleRate * 0.55 * dt);
            }

            bool leverHeld = Touch.ThrottleHeld || f.hardware.throttleRate != 0;
            ApproachPower.Update(Touch.Throttle, t,
                _settings.automaticApproachPower && _settings.scheme != ControlScheme.Advanced, leverHeld, dt);

            var input = new PilotInput
            {
                throttle = Touch.Throttle.Value,
                gearDown = GearDown,
                turnCompensation = 1,
                runwayAssist = true,
            };

            bool assisted = _settings.scheme == ControlScheme.TouchAssisted && !f.hardware.Steering;
            if (assisted)
            {
                if (_wasHardware)
                {
                    Assist.Hold(f.state, onGround);
                }

                Assist.Update(f.state, t, f.ground, Touch.AimHeld, f.aimDirection, ref input, dt);
            }
            else
            {
                Steer(f, onGround, ref input);
            }

            _wasHardware = f.hardware.Steering;
            _wasAssisted = assisted;
            Brakes(f, onGround, ref input);
            Last = input;
            return input;
        }

        private void Steer(in ControlFrame f, bool onGround, ref PilotInput input)
        {
            bool advanced = _settings.scheme == ControlScheme.Advanced;
            if (f.hardware.Steering)
            {
                input.pitch = SimMath.Expo(SimMath.Clamp(f.hardware.pitch, -1, 1), 0.4);
                input.roll = SimMath.Expo(SimMath.Clamp(f.hardware.roll, -1, 1), 0.4);
                input.yaw = SimMath.Clamp(f.hardware.yaw, -1, 1);
            }
            else if (_settings.scheme == ControlScheme.Gyroscope)
            {
                input.pitch = Gyro.Pitch;
                input.roll = Gyro.Roll;
            }
            else
            {
                input.pitch = Touch.StickPitch;
                input.roll = Touch.StickRoll;
                input.yaw = Touch.RudderPedal;
            }

            if (advanced)
            {
                input.turnCompensation = 0;
                input.runwayAssist = false;
            }
            else if (onGround && input.yaw == 0)
            {
                // Without a rudder control the stick steers the nosewheel.
                input.yaw = input.roll * 0.8;
            }
        }

        private void Brakes(in ControlFrame f, bool onGround, ref PilotInput input)
        {
            bool combined = Touch.BrakeHeld || f.hardware.brake;
            bool wheels = Touch.WheelBrakeHeld || combined && onGround;
            input.speedBrake = combined || Touch.SpeedBrakeOn ? 1 : ApproachPower.SpeedBrake;
            if (!wheels)
            {
                return;
            }

            // Pedal position biases the brakes, for turning on the spot at taxi speed.
            double differential = SimMath.Clamp(input.yaw, -1, 1) * (1 - SimMath.SmoothStep(10, 40, f.telemetry.groundSpeedKnots));
            input.brakeLeft = SimMath.Clamp01(1 + Math.Min(0, -differential));
            input.brakeRight = SimMath.Clamp01(1 + Math.Min(0, differential));
        }
    }
}
