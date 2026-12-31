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
        public bool cannon;
        /// <summary>Like the button on the glass it works when it is let go.</summary>
        public bool bomb;

        public bool Steering => Math.Abs(pitch) > 0.02 || Math.Abs(roll) > 0.02 || Math.Abs(yaw) > 0.02;
    }

    /// <summary>Everything the control schemes need to know about the current frame.</summary>
    public struct ControlFrame
    {
        public RigidState state;
        public FlightTelemetry telemetry;
        public IGroundModel ground;
        public RunwayAhead runway;
        /// <summary>What the aircraft has lost, or nothing while it cannot lose anything.</summary>
        public AirframeDamage damage;
        /// <summary>Gravity in the screen frame, or zero without a motion sensor.</summary>
        public Vec3d gravity;
        public HardwareInput hardware;
        /// <summary>The player looks down through the view of the bomb. Meanwhile the aircraft flies on level by itself, in every scheme.</summary>
        public bool aiming;
        /// <summary>-1..1, where it turns meanwhile.</summary>
        public double aimTurn;
    }

    /// <summary>
    /// Turns the active control scheme, touches, tilt and hardware into one <see cref="PilotInput"/>.
    /// </summary>
    public sealed class PilotControls
    {
        /// <summary>The button for the wheels is there this close to the runway, metres, and wherever the aircraft is this slow, knots.</summary>
        private const double WheelsNear = 15000;
        private const double WheelsSlow = 260;
        /// <summary>The least speed to fly away with once the wheels are up again, knots.</summary>
        private const double AwayKnots = 230;
        /// <summary>Seconds until the joystick steers with full strength again after it has pushed the mark of the bomb about.</summary>
        private const double BackInHand = 0.6;
        /// <summary>
        /// What a useless tail does to the stick, and what a missing fin does. Below this height, feet, the aircraft steadies, or nobody
        /// could land it. The arcade scheme has rules of its own for that.
        /// </summary>
        private const double NoseSinks = 0.045;
        private const double Sways = 0.3;
        private const double SteadyFeet = 200;

        private readonly ControlSettings _settings;
        private readonly CruiseControl _cruise;
        private readonly double _wheelsKnots;
        private bool _wasArcade;
        private bool _hadWheels;
        private bool _onGround;
        private bool _stopping;
        private bool _wasAiming;
        private double _inHand = 1;
        private double _swaying;

        public ControlSettings Settings => _settings;
        public TouchControls Touch { get; }
        public GyroSteering Gyro { get; } = new GyroSteering();
        public ArcadePilot Arcade { get; }
        public ApproachPower ApproachPower { get; }
        public LandingHelp Landing { get; } = new LandingHelp();
        public bool GearDown { get; set; } = true;
        /// <summary>The arcade scheme slows down first when the wheels are called for too fast, and then lets them out.</summary>
        public bool GearWaiting { get; set; }
        /// <summary>What was sent to the aircraft last frame. The cockpit stick and throttle follow it.</summary>
        public PilotInput Last { get; private set; }
        public bool ArcadeActive => _settings.scheme == ControlScheme.Arcade;
        /// <summary>The player holds the brake.</summary>
        public bool Braking { get; private set; }
        /// <summary>The engine is silent, and nothing but height gives speed.</summary>
        public bool Gliding
        {
            get => _cruise.Gliding;
            set => _cruise.Gliding = value;
        }
        /// <summary>-1..1, onward and to the right: how joystick, keys or tilt push something over a map with the way ahead at the top.</summary>
        public double PushAhead { get; private set; }
        public double PushRight { get; private set; }
        /// <summary>The landing speed is looked after, until the player takes hold of the throttle.</summary>
        public bool AutomaticPower => ApproachPower.Active || ArcadeActive && _cruise.Landing;
        /// <summary>Left alone from here, the aircraft lands and comes to a stop by itself.</summary>
        public bool LandsItself => ArcadeActive && (_onGround ? _stopping : Landing.Descending);
        /// <summary>The speed the throttle stands for in the arcade scheme, calibrated knots. Less than nothing where it stands for power.</summary>
        public double CruiseKnots => ArcadeActive ? _cruise.Wanted : -1;

        public PilotControls(ControlSettings settings, AircraftConfig aircraft)
        {
            settings.Sanitise();
            _settings = settings;
            Touch = new TouchControls(settings, aircraft.engine.militaryDetent);
            Arcade = new ArcadePilot(aircraft);
            ApproachPower = new ApproachPower(aircraft);
            _cruise = new CruiseControl(aircraft);
            _wheelsKnots = aircraft.gear.maxExtendSpeedKnots - 5;
        }

        /// <param name="t">The flight as it begins; the throttle starts where it keeps that speed.</param>
        public void Reset(in RigidState state, in FlightTelemetry t, bool gearDown)
        {
            Touch.CancelAll();
            Touch.SetContext(t.weightOnWheels, gearDown);
            // In the arcade scheme the throttle stands for a speed in the air, everywhere else for power.
            Touch.Throttle.Set(!ArcadeActive || t.weightOnWheels ? t.throttle
                : gearDown ? 0 : CruiseControl.Lever(Math.Max(t.calibratedKnots, CruiseControl.Slowest), Touch.Throttle.Gate));
            GearDown = _hadWheels = gearDown;
            GearWaiting = _stopping = false;
            Gyro.Recentre();
            Arcade.Reset(state, t.weightOnWheels);
            Landing.Reset();
            ApproachPower.Reset();
            _cruise.Reset(t.throttle);
            _wasArcade = ArcadeActive;
            _wasAiming = false;
            _inHand = 1;
            _swaying = PushAhead = PushRight = 0;
            _onGround = t.weightOnWheels;
            Last = new PilotInput { throttle = t.throttle, gearDown = gearDown };
        }

        public PilotInput Update(in ControlFrame f, double dt)
        {
            FlightTelemetry t = f.telemetry;
            bool onGround = _onGround = t.weightOnWheels;
            bool near = f.runway.valid && Vec3d.Distance(f.runway.aim, f.state.position) < WheelsNear;
            Touch.SetContext(onGround, GearDown || GearWaiting, near || t.calibratedKnots < WheelsSlow);
            Gyro.Update(f.gravity, _settings, dt);
            ReadPush(f.hardware);
            _inHand = f.aiming ? 0 : Math.Min(1, _inHand + dt / BackInHand);

            if (f.hardware.throttleRate != 0)
            {
                Touch.Throttle.Set(Touch.Throttle.Value + f.hardware.throttleRate * 0.55 * dt);
            }

            bool leverHeld = Touch.ThrottleHeld || f.hardware.throttleRate != 0;
            ApproachPower.Update(Touch.Throttle, t,
                _settings.landingHelp && !ArcadeActive && _settings.scheme != ControlScheme.Advanced, leverHeld, dt);

            var input = new PilotInput
            {
                throttle = Touch.Throttle.Value,
                gearDown = GearDown,
                turnCompensation = 1,
                runwayAssist = true,
            };

            if (ArcadeActive)
            {
                FlyArcade(f, leverHeld, ref input, dt);
            }
            else if (f.aiming)
            {
                if (!_wasAiming)
                {
                    Arcade.Hold(f.state, onGround);
                    Landing.Reset();
                }

                Arcade.Update(f, Landing, Onward(f), guarded: true, ref input, dt);
            }
            else
            {
                Steer(f, onGround, ref input);
                Suffer(f, onGround, ref input, dt);
                double hand = SimMath.SmoothStep(0, 1, _inHand);
                input.pitch *= hand;
                input.roll *= hand;
            }

            _wasArcade = ArcadeActive;
            _wasAiming = f.aiming;
            input.throttle = Gliding ? 0 : input.throttle;
            Brakes(f, onGround, ref input);
            Last = input;
            return input;
        }

        // The thumb up the glass, the key for "nose down" and the far edge of the phone tilted away all mean onward.
        private void ReadPush(in HardwareInput h)
        {
            int flip = _settings.invertPitch ? -1 : 1;
            bool tilt = _settings.scheme == ControlScheme.Gyroscope;
            double right = h.Steering ? SimMath.Clamp(h.roll + h.yaw, -1, 1) : tilt ? Gyro.Roll : Touch.ThumbRight;
            double ahead = -flip * (h.Steering ? h.pitch : tilt ? Gyro.Pitch : Touch.ThumbPull);
            double far = Math.Sqrt(right * right + ahead * ahead);
            // The way is free in every direction, so only how far out the thumb is gets shaped.
            double shaped = far < 1e-6 ? 0 : tilt && !h.Steering ? 1
                : SimMath.Expo(SimMath.DeadZone(Math.Min(1, far), _settings.stickDeadZone), _settings.stickCurve) / far;
            PushAhead = ahead * shaped;
            PushRight = right * shaped;
        }

        private static ArcadeDemand Onward(in ControlFrame f) => new ArcadeDemand { turn = f.aimTurn, agility = 1, level = true };

        private void FlyArcade(in ControlFrame f, bool leverHeld, ref PilotInput input, double dt)
        {
            FlightTelemetry t = f.telemetry;
            if (!_wasArcade)
            {
                Arcade.Hold(f.state, t.weightOnWheels);
                Landing.Reset();
                _cruise.Reset(t.throttle);
            }

            if (GearWaiting && t.calibratedKnots < _wheelsKnots)
            {
                GearWaiting = false;
                GearDown = input.gearDown = true;
            }

            // Whichever joystick the player holds, on the glass or in the hand, says the same thing.
            ArcadeDemand demand = f.aiming ? Onward(f) : f.hardware.Steering
                ? ArcadeDemand.From(SimMath.Clamp(f.hardware.roll + f.hardware.yaw, -1, 1), f.hardware.pitch, _settings, Landing.Share)
                : ArcadeDemand.From(Touch.ThumbRight, Touch.ThumbPull, _settings, Landing.Share);
            if (!f.aiming)
            {
                double hand = SimMath.SmoothStep(0, 1, _inHand);
                demand.turn *= hand;
                demand.climb *= hand;
            }

            bool wheels = GearDown || GearWaiting;
            if (_hadWheels && !wheels && !leverHeld && Touch.Throttle.Value < CruiseControl.Lever(AwayKnots, Touch.Throttle.Gate))
            {
                // The help on the way in has closed the throttle, and closed it would stop the aircraft with the wheels up.
                Touch.Throttle.Set(CruiseControl.Lever(AwayKnots, Touch.Throttle.Gate));
            }

            _hadWheels = wheels;
            Landing.Update(f.state, t, f.runway, wheels, _settings.landingHelp && !_cruise.ClimbingAway, demand.Steering, dt);
            if (t.weightOnWheels)
            {
                // Whoever was brought down to the runway is also brought to a stop, unless they reach for the throttle.
                _stopping &= !leverHeld;
                if (_stopping)
                {
                    Touch.Throttle.Set(0);
                    input.throttle = 0;
                }

                _cruise.OnGround(input.throttle, _stopping);
            }
            else if (t.onHull && _stopping && !leverHeld)
            {
                // It came down to land, but without its wheels. Nothing is left to do but to slide to a stop.
                Touch.Throttle.Set(0);
                input.throttle = 0;
            }
            else
            {
                demand.braking = Touch.BrakeHeld || f.hardware.brake;
                demand.acceleration = _cruise.Update(t, Touch.Throttle, leverHeld, wheels, _settings.landingHelp ? Landing.ToGo : null,
                    demand.braking, _settings.groundGuard, Arcade.Falling, f.damage?.Thrust ?? 1, f.damage?.Pace ?? 1, dt, out input.throttle);
                _stopping = _cruise.Landing;
            }

            Arcade.Update(f, Landing, demand, _settings.groundGuard || f.aiming, ref input, dt);
        }

        // Without a whole tail the nose sinks, and without a fin the aircraft sways. The wings see to the rest themselves, see AirframeDamage.
        private void Suffer(in ControlFrame f, bool onGround, ref PilotInput input, double dt)
        {
            if (onGround || f.damage == null || !f.damage.Any)
            {
                return;
            }

            _swaying += dt;
            double steady = SimMath.SmoothStep(0, SteadyFeet, f.telemetry.radarAltitudeFt);
            input.pitch = SimMath.Clamp(input.pitch - NoseSinks * f.damage.Droop, -1, 1);
            input.roll = SimMath.Clamp(input.roll + Sways * steady * f.damage.Wander * Math.Cos(1.9 * _swaying), -1, 1);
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
            Braking = Touch.BrakeHeld || f.hardware.brake;
            bool combined = Braking || ArcadeActive && _stopping && onGround;
            bool wheels = Touch.WheelBrakeHeld || combined && onGround;
            input.speedBrake = combined || Touch.SpeedBrakeOn ? 1 : ArcadeActive ? _cruise.SpeedBrake : ApproachPower.SpeedBrake;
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
