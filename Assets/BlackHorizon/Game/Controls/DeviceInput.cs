using System;
using System.Collections.Generic;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace BlackHorizon.Game.Controls
{
    internal enum KeyCommand
    {
        Gear,
        View,
        Pause,
        Recentre,
        Missile,
        Flares,
    }

    /// <summary>
    /// Reads fingers, tilt, keyboard and game controller. In flight every finger goes to the touch controls of the session; in the menus
    /// a finger looks around the aircraft. What the controls mean is decided in the core, so they can be tested without a phone.
    /// </summary>
    internal sealed class DeviceInput : IDisposable
    {
        // Fingers are numbered from zero.
        private const int MouseId = 100;
        private const float KeyAttack = 3.2f;
        private const float KeyRelease = 7;

        private readonly FlightSession _session;
        private readonly ScreenPoints _screen;
        private readonly Func<Vector2, bool> _covered;
        private readonly Dictionary<int, Vector2> _held = new Dictionary<int, Vector2>();
        private Vector3 _keys;

        /// <param name="covered">True for a point, in points from the bottom left, where a menu lies on top of the game.</param>
        public DeviceInput(FlightSession session, ScreenPoints screen, Func<Vector2, bool> covered)
        {
            _session = session;
            _screen = screen;
            _covered = covered;
            InputSystem.settings.compensateForScreenOrientation = true;
            EnhancedTouchSupport.Enable();
            Touch.onFingerDown += OnFingerDown;
            Touch.onFingerMove += OnFingerMove;
            Touch.onFingerUp += OnFingerUp;
        }

        public event Action<KeyCommand> CommandRaised;

        /// <summary>True: fingers move the controls. False: they look around.</summary>
        public bool Steering { get; set; }
        public bool Touching => _held.Count > 0;

        /// <summary>False on a computer, and on a phone whose motion sensor cannot be used.</summary>
        public static bool CanTilt => GravitySensor.current != null;

        public SessionInput Read(ControlSettings settings, bool flying, float dt)
        {
            ReadMouse();
            var input = new SessionInput { gravity = ReadGravity(settings.scheme == ControlScheme.Gyroscope) };
            HardwareInput hardware = ReadKeyboard(dt);
            ReadGamepad(ref hardware);
            if (flying)
            {
                hardware.pitch *= settings.invertPitch ? -1 : 1;
                input.hardware = hardware;
            }

            return input;
        }

        /// <summary>Forgets every finger, for example when another app comes to the front.</summary>
        public void Release()
        {
            _held.Clear();
            _session.Release();
        }

        public void Dispose()
        {
            Touch.onFingerDown -= OnFingerDown;
            Touch.onFingerMove -= OnFingerMove;
            Touch.onFingerUp -= OnFingerUp;
            EnhancedTouchSupport.Disable();
        }

        // --- Fingers -------------------------------------------------------------------------------------------------------

        private void OnFingerDown(Finger finger) => Down(finger.index, finger.screenPosition);

        private void OnFingerMove(Finger finger) => Move(finger.index, finger.screenPosition);

        private void OnFingerUp(Finger finger) => Up(finger.index, finger.lastTouch.phase == UnityEngine.InputSystem.TouchPhase.Canceled);

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Down(MouseId, position);
            }
            else if (mouse.leftButton.isPressed)
            {
                Move(MouseId, position);
            }
            else
            {
                Up(MouseId, lost: false);
            }
        }

        private void Down(int id, Vector2 pixels)
        {
            Vector2 p = pixels / _screen.PixelsPerPoint;
            if (_covered(p))
            {
                return;
            }

            _held[id] = p;
            if (Steering)
            {
                _session.Controls.Touch.TouchDown(id, p.x, p.y);
            }
        }

        private void Move(int id, Vector2 pixels)
        {
            if (!_held.TryGetValue(id, out Vector2 from))
            {
                return;
            }

            Vector2 p = pixels / _screen.PixelsPerPoint;
            if (p == from)
            {
                return;
            }

            _held[id] = p;
            if (Steering)
            {
                _session.Controls.Touch.TouchMove(id, p.x, p.y);
            }
            else
            {
                _session.Camera.Look(p.x - from.x, p.y - from.y, true);
            }
        }

        /// <param name="lost">The system has taken the finger away.</param>
        private void Up(int id, bool lost)
        {
            if (!_held.Remove(id))
            {
                return;
            }

            if (lost)
            {
                _session.Controls.Touch.TouchLost(id);
            }
            else
            {
                _session.Controls.Touch.TouchUp(id);
            }
        }

        // --- Tilt ------------------------------------------------------------------------------------------------------------

        private static Vec3d ReadGravity(bool wanted)
        {
            GravitySensor sensor = GravitySensor.current;
            if (sensor == null)
            {
                return default;
            }

            if (sensor.enabled != wanted)
            {
                if (wanted)
                {
                    InputSystem.EnableDevice(sensor);
                    sensor.samplingFrequency = 60;
                }
                else
                {
                    InputSystem.DisableDevice(sensor);
                }
            }

            // Already in the axes of the screen: right, up, out of the glass.
            Vector3 g = wanted ? sensor.gravity.ReadValue() : Vector3.zero;
            return new Vec3d(g.x, g.y, g.z);
        }

        // --- Keyboard and game controller -------------------------------------------------------------------------------------

        private HardwareInput ReadKeyboard(float dt)
        {
            Keyboard k = Keyboard.current;
            if (k == null)
            {
                return default;
            }

            Report(k.gKey.wasPressedThisFrame, KeyCommand.Gear);
            Report(k.cKey.wasPressedThisFrame, KeyCommand.View);
            Report(k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame, KeyCommand.Pause);
            Report(k.rKey.wasPressedThisFrame, KeyCommand.Recentre);
            Report(k.vKey.wasPressedThisFrame, KeyCommand.Missile);
            Report(k.tKey.wasPressedThisFrame, KeyCommand.Flares);

            // Keys move the stick gradually, so that a tap is a small correction.
            _keys.x = Approach(_keys.x, Axis(k.wKey.isPressed || k.upArrowKey.isPressed, k.sKey.isPressed || k.downArrowKey.isPressed), dt);
            _keys.y = Approach(_keys.y, Axis(k.aKey.isPressed || k.leftArrowKey.isPressed, k.dKey.isPressed || k.rightArrowKey.isPressed), dt);
            _keys.z = Approach(_keys.z, Axis(k.qKey.isPressed, k.eKey.isPressed), dt);
            return new HardwareInput
            {
                pitch = _keys.x,
                roll = _keys.y,
                yaw = _keys.z,
                throttleRate = Axis(k.zKey.isPressed, k.shiftKey.isPressed),
                brake = k.spaceKey.isPressed || k.bKey.isPressed,
                cannon = k.fKey.isPressed,
                bomb = k.xKey.isPressed,
            };
        }

        private void ReadGamepad(ref HardwareInput h)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                return;
            }

            Report(pad.buttonSouth.wasPressedThisFrame, KeyCommand.Gear);
            Report(pad.buttonNorth.wasPressedThisFrame, KeyCommand.View);
            Report(pad.startButton.wasPressedThisFrame, KeyCommand.Pause);
            Report(pad.rightStickButton.wasPressedThisFrame, KeyCommand.Missile);
            Report(pad.leftStickButton.wasPressedThisFrame, KeyCommand.Flares);
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick != Vector2.zero)
            {
                h.roll = stick.x;
                h.pitch = -stick.y;
            }

            h.yaw = h.yaw != 0 ? h.yaw : pad.rightShoulder.ReadValue() - pad.leftShoulder.ReadValue();
            h.throttleRate = h.throttleRate != 0 ? h.throttleRate : pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            h.brake |= pad.buttonEast.isPressed;
            h.cannon |= pad.buttonWest.isPressed;
            h.bomb |= pad.dpad.down.isPressed;
        }

        private void Report(bool pressed, KeyCommand command)
        {
            if (pressed)
            {
                CommandRaised?.Invoke(command);
            }
        }

        private static float Axis(bool negative, bool positive) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private static float Approach(float from, float to, float dt) => Mathf.MoveTowards(from, to, (to != 0 ? KeyAttack : KeyRelease) * dt);
    }
}
