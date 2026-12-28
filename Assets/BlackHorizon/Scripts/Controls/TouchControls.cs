using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    public enum ControlCommand
    {
        ToggleGear,
        NextCamera,
        Pause,
        RecentreGyro,
    }

    public enum HapticCue
    {
        Tick,
        Gate,
        GateThrough,
    }

    /// <summary>
    /// The on-screen controls: layout, multi-touch tracking and the values the fingers produce.
    /// Knows nothing about rendering or about the platform that reports the touches.
    /// </summary>
    public sealed class TouchControls
    {
        /// <summary>Extra reach around a button, in points. Thumbs are not precise.</summary>
        private const double Slop = 12;

        private readonly ControlSettings _settings;
        private readonly List<ControlWidget> _widgets = new List<ControlWidget>();
        private readonly ControlWidget _stick;
        private readonly ControlWidget _throttle;
        private readonly ControlWidget _rudder;
        private readonly ControlWidget _brake;
        private readonly ControlWidget _speedBrake;
        private readonly ControlWidget _wheelBrake;
        private readonly ControlWidget _gear;
        private readonly ControlWidget _recentre;

        private ScreenLayout _layout;
        private double _stickHomeX;
        private double _stickHomeY;
        private double _throttleTouchY;
        private double _rudderTouchX;
        private int _lookTouch = -1;
        private double _lookX;
        private double _lookY;
        private int _aimTouch = -1;
        private ControlWidget _dragged;
        private int _dragTouch = -1;
        private double _dragX;
        private double _dragY;
        private bool _onGround = true;
        private bool _gearDown = true;

        public IReadOnlyList<ControlWidget> Widgets => _widgets;
        public ThrottleLever Throttle { get; }
        public ScreenLayout Layout => _layout;

        /// <summary>-1..1 after dead zone and curve. Positive pitch pulls.</summary>
        public double StickPitch { get; private set; }
        public double StickRoll { get; private set; }
        public double RudderPedal { get; private set; }
        public bool StickHeld => _stick.Pressed;
        public bool BrakeHeld => _brake.Pressed;
        public bool SpeedBrakeOn { get; private set; }
        public bool WheelBrakeHeld => _wheelBrake.Pressed;
        public bool ThrottleHeld => _throttle.Pressed;

        /// <summary>Finger position for the touch-assisted scheme.</summary>
        public bool AimHeld => _aimTouch >= 0;
        public double AimX { get; private set; }
        public double AimY { get; private set; }

        public bool LookHeld => _lookTouch >= 0;

        /// <summary>While true, touches move the controls instead of operating them.</summary>
        public bool Editing { get; private set; }

        public event Action<ControlCommand> CommandRaised;
        public event Action<HapticCue> HapticRequested;

        private double _lookDeltaX;
        private double _lookDeltaY;

        public TouchControls(ControlSettings settings, double afterburnerGate)
        {
            _settings = settings;
            Throttle = new ThrottleLever(afterburnerGate);
            Throttle.GateFelt += through => HapticRequested?.Invoke(through ? HapticCue.GateThrough : HapticCue.Gate);

            _stick = Add(WidgetId.Stick, WidgetShape.Round, 120, 120);
            _throttle = Add(WidgetId.Throttle, WidgetShape.VerticalTrack, 56, 216);
            _rudder = Add(WidgetId.Rudder, WidgetShape.HorizontalTrack, 180, 44);
            _brake = Add(WidgetId.Brake, WidgetShape.Round, 62, 62);
            _speedBrake = Add(WidgetId.SpeedBrake, WidgetShape.Round, 54, 54);
            _wheelBrake = Add(WidgetId.WheelBrake, WidgetShape.Round, 54, 54);
            _gear = Add(WidgetId.Gear, WidgetShape.Round, 54, 54);
            _recentre = Add(WidgetId.Recentre, WidgetShape.Round, 46, 46);
            Add(WidgetId.Camera, WidgetShape.Round, 46, 46);
            Add(WidgetId.Pause, WidgetShape.Round, 46, 46);
            SetLayout(ScreenLayout.Phone);
            SetContext(onGround: true, gearDown: true);
        }

        private ControlWidget Add(WidgetId id, WidgetShape shape, double width, double height)
        {
            var w = new ControlWidget(id, shape, width, height);
            _widgets.Add(w);
            return w;
        }

        public ControlWidget Find(WidgetId id)
        {
            foreach (ControlWidget w in _widgets)
            {
                if (w.Id == id)
                {
                    return w;
                }
            }

            return null;
        }

        /// <summary>Recomputes positions. Call when the screen, the scheme or a layout setting changes.</summary>
        public void SetLayout(in ScreenLayout layout)
        {
            _layout = layout;
            double s = _settings.buttonScale;
            double l = layout.Left, r = layout.Right, t = layout.Top, b = layout.Bottom;
            double trackHeight = Math.Min(216 * s, (t - b) * 0.62);

            Place(_stick, l + 30 + _settings.stickRadius, b + 34 + _settings.stickRadius, 2 * _settings.stickRadius, 2 * _settings.stickRadius);
            Place(_throttle, r - 30 * s, b + 18 + trackHeight / 2, 56 * s, trackHeight);
            Place(_brake, r - 104 * s, b + 48 * s, 62 * s, 62 * s);
            Place(_wheelBrake, r - 104 * s, b + 44 * s, 54 * s, 54 * s);
            Place(_speedBrake, r - 170 * s, b + 44 * s, 54 * s, 54 * s);
            Place(_gear, r - 104 * s, b + 118 * s, 54 * s, 54 * s);
            Place(_rudder, layout.CentreX, b + 50 * s, 180 * s, 44 * s);
            Place(Find(WidgetId.Pause), r - 24 * s, t - 30 * s, 46 * s, 46 * s);
            Place(Find(WidgetId.Camera), r - 82 * s, t - 30 * s, 46 * s, 46 * s);
            Place(_recentre, l + 24 * s, t - 30 * s, 46 * s, 46 * s);
            _stickHomeX = _stick.X;
            _stickHomeY = _stick.Y;
        }

        private void Place(ControlWidget w, double x, double y, double width, double height)
        {
            if (_settings.leftHanded)
            {
                x = _layout.Left + _layout.Right - x;
            }

            double scale = 1;
            foreach (WidgetPlacement p in _settings.placements)
            {
                if (p.widget == w.Id)
                {
                    x += p.offsetX * _layout.width;
                    y += p.offsetY * _layout.height;
                    scale = SimMath.Clamp(p.scale, 0.7, 1.6);
                }
            }

            w.Width = width * scale;
            w.Height = height * scale;
            // Never let a control leave the screen, whatever the settings file says.
            w.X = SimMath.Clamp(x, w.Width / 2, Math.Max(w.Width / 2, _layout.width - w.Width / 2));
            w.Y = SimMath.Clamp(y, w.Height / 2, Math.Max(w.Height / 2, _layout.height - w.Height / 2));
        }

        /// <summary>Shows only the controls that do something in the current situation.</summary>
        public void SetContext(bool onGround, bool gearDown)
        {
            _onGround = onGround;
            _gearDown = gearDown;
            bool advanced = _settings.scheme == ControlScheme.Advanced;
            _stick.Visible = _settings.scheme == ControlScheme.VirtualStick || advanced;
            _rudder.Visible = advanced;
            _brake.Visible = !advanced;
            _speedBrake.Visible = advanced;
            _wheelBrake.Visible = advanced && (onGround || gearDown || Editing);
            _recentre.Visible = _settings.scheme == ControlScheme.Gyroscope;
            _gear.Visible = !onGround || Editing;
            _gear.Lit = gearDown;
            _throttle.Visible = true;
            Find(WidgetId.Camera).Visible = true;
            Find(WidgetId.Pause).Visible = true;
            _throttle.ValueY = Throttle.Value;
            _speedBrake.Lit = SpeedBrakeOn;
            foreach (ControlWidget w in _widgets)
            {
                if (!w.Visible && w.Touch >= 0)
                {
                    ReleaseWidget(w);
                }
            }
        }

        public void TouchDown(int id, double x, double y)
        {
            ControlWidget hit = HitTest(x, y);
            if (Editing)
            {
                if (hit != null)
                {
                    _dragged = hit;
                    _dragTouch = id;
                    _dragX = x;
                    _dragY = y;
                }

                return;
            }

            if (hit != null)
            {
                Press(hit, id, x, y);
                return;
            }

            if (_stick.Visible && _stick.Touch < 0 && InStickZone(x, y))
            {
                Press(_stick, id, x, y);
                return;
            }

            if (_settings.scheme == ControlScheme.TouchAssisted && _aimTouch < 0)
            {
                _aimTouch = id;
                AimX = x;
                AimY = y;
                return;
            }

            if (_lookTouch < 0)
            {
                _lookTouch = id;
                _lookX = x;
                _lookY = y;
            }
        }

        public void TouchMove(int id, double x, double y)
        {
            if (Editing)
            {
                DragWidget(id, x, y);
                return;
            }

            if (id == _aimTouch)
            {
                AimX = x;
                AimY = y;
            }
            else if (id == _lookTouch)
            {
                _lookDeltaX += x - _lookX;
                _lookDeltaY += y - _lookY;
                _lookX = x;
                _lookY = y;
            }
            else if (id == _stick.Touch)
            {
                MoveStick(x, y);
            }
            else if (id == _throttle.Touch)
            {
                Throttle.Drag(y - _throttleTouchY, _throttle.Height * 0.86);
                _throttleTouchY = y;
                _throttle.ValueY = Throttle.Value;
            }
            else if (id == _rudder.Touch)
            {
                double v = SimMath.Clamp((x - _rudderTouchX) / (_rudder.Width * 0.42), -1, 1);
                _rudder.ValueX = v;
                RudderPedal = SimMath.Expo(SimMath.DeadZone(v, 0.05), 0.4);
            }
        }

        public void TouchUp(int id)
        {
            if (id == _dragTouch)
            {
                _dragTouch = -1;
                _dragged = null;
            }

            if (id == _aimTouch)
            {
                _aimTouch = -1;
            }

            if (id == _lookTouch)
            {
                _lookTouch = -1;
            }

            foreach (ControlWidget w in _widgets)
            {
                if (w.Touch == id)
                {
                    ReleaseWidget(w);
                }
            }
        }

        /// <summary>Drops every finger. Needed when a call, a notification or the pause screen interrupts.</summary>
        public void CancelAll()
        {
            _aimTouch = _lookTouch = _dragTouch = -1;
            _dragged = null;
            _lookDeltaX = _lookDeltaY = 0;
            foreach (ControlWidget w in _widgets)
            {
                if (w.Touch >= 0)
                {
                    ReleaseWidget(w);
                }
            }
        }

        /// <summary>Finger travel over empty sky since the last call, in points.</summary>
        public void ConsumeLook(out double dx, out double dy)
        {
            dx = _lookDeltaX;
            dy = _lookDeltaY;
            _lookDeltaX = _lookDeltaY = 0;
        }

        public void BeginEditing()
        {
            CancelAll();
            Editing = true;
            SetContext(_onGround, _gearDown);
        }

        public void EndEditing()
        {
            Editing = false;
            _dragged = null;
            SetContext(_onGround, _gearDown);
        }

        public void ResetPlacements()
        {
            _settings.placements.Clear();
            SetLayout(_layout);
        }

        private ControlWidget HitTest(double x, double y)
        {
            ControlWidget best = null;
            double nearest = Slop;
            foreach (ControlWidget w in _widgets)
            {
                if (!w.Visible || (w == _stick && !Editing) || (w.Touch >= 0 && !Editing))
                {
                    continue;
                }

                double d = w.DistanceTo(x, y);
                if (d < nearest)
                {
                    nearest = d;
                    best = w;
                }
            }

            return best;
        }

        private bool InStickZone(double x, double y)
        {
            if (!_settings.floatingStick)
            {
                return _stick.DistanceTo(x, y) < 24;
            }

            double u = _settings.leftHanded ? _layout.width - x : x;
            return u < _layout.width * 0.44 && y < _layout.height * 0.80;
        }

        private void Press(ControlWidget w, int id, double x, double y)
        {
            w.Touch = id;
            w.Pressed = true;
            switch (w.Id)
            {
                case WidgetId.Stick:
                    if (_settings.floatingStick)
                    {
                        double r = _settings.stickRadius;
                        w.X = SimMath.Clamp(x, r * 0.8, _layout.width - r * 0.8);
                        w.Y = SimMath.Clamp(y, r * 0.8, _layout.height - r * 0.8);
                    }

                    MoveStick(x, y);
                    break;
                case WidgetId.Throttle:
                    _throttleTouchY = y;
                    break;
                case WidgetId.Rudder:
                    _rudderTouchX = x;
                    break;
                case WidgetId.Gear:
                    Raise(ControlCommand.ToggleGear);
                    break;
                case WidgetId.SpeedBrake:
                    SpeedBrakeOn = !SpeedBrakeOn;
                    HapticRequested?.Invoke(HapticCue.Tick);
                    break;
                case WidgetId.Camera:
                    Raise(ControlCommand.NextCamera);
                    break;
                case WidgetId.Pause:
                    Raise(ControlCommand.Pause);
                    break;
                case WidgetId.Recentre:
                    Raise(ControlCommand.RecentreGyro);
                    break;
                default:
                    HapticRequested?.Invoke(HapticCue.Tick);
                    break;
            }
        }

        private void Raise(ControlCommand command)
        {
            HapticRequested?.Invoke(HapticCue.Tick);
            CommandRaised?.Invoke(command);
        }

        private void MoveStick(double x, double y)
        {
            double dx = (x - _stick.X) / _settings.stickRadius;
            double dy = (y - _stick.Y) / _settings.stickRadius;
            double m = Math.Sqrt(dx * dx + dy * dy);
            if (m > 1)
            {
                dx /= m;
                dy /= m;
            }

            _stick.ValueX = dx;
            _stick.ValueY = dy;
            StickRoll = Shape(dx);
            // Thumb down the screen is stick towards the pilot: nose up.
            StickPitch = Shape(-dy) * (_settings.invertPitch ? -1 : 1);
        }

        private double Shape(double v) => SimMath.Clamp(
            SimMath.Expo(SimMath.DeadZone(SimMath.Clamp(v, -1, 1), _settings.stickDeadZone), _settings.stickCurve)
            * _settings.stickSensitivity, -1, 1);

        private void ReleaseWidget(ControlWidget w)
        {
            w.Touch = -1;
            w.Pressed = false;
            switch (w.Id)
            {
                case WidgetId.Stick:
                    w.ValueX = w.ValueY = 0;
                    StickPitch = StickRoll = 0;
                    w.X = _stickHomeX;
                    w.Y = _stickHomeY;
                    break;
                case WidgetId.Rudder:
                    w.ValueX = 0;
                    RudderPedal = 0;
                    break;
                case WidgetId.Throttle:
                    Throttle.Release();
                    break;
            }
        }

        private void DragWidget(int id, double x, double y)
        {
            if (id != _dragTouch || _dragged == null)
            {
                return;
            }

            double dx = (x - _dragX) / _layout.width, dy = (y - _dragY) / _layout.height;
            _dragX = x;
            _dragY = y;
            int index = _settings.placements.FindIndex(p => p.widget == _dragged.Id);
            WidgetPlacement placement = index >= 0
                ? _settings.placements[index]
                : new WidgetPlacement { widget = _dragged.Id, scale = 1 };
            placement.offsetX = SimMath.Clamp(placement.offsetX + dx, -1, 1);
            placement.offsetY = SimMath.Clamp(placement.offsetY + dy, -1, 1);
            if (index >= 0)
            {
                _settings.placements[index] = placement;
            }
            else
            {
                _settings.placements.Add(placement);
            }

            SetLayout(_layout);
        }
    }
}
