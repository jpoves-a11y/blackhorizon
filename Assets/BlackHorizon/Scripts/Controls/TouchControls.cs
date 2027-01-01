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
        LaunchMissile,
        DropBomb,
        DropFlares,
        /// <summary>The finger on the button of the bomb has slid away: no bomb after all.</summary>
        CancelBomb,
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
        private const int NoFinger = ControlWidget.NoFinger;
        /// <summary>Extra reach around a button, in points. Thumbs are not precise.</summary>
        private const double Slop = 12;
        private const double StickSlop = 20;
        /// <summary>How far the joystick comes to meet a thumb that lands beside its middle, as a share of its radius.</summary>
        private const double StickGive = 0.35;
        /// <summary>A finger this far outside the button of the bomb, in points, has slid away from it. A thumb that only rolls stays inside.</summary>
        private const double SlideAway = 42;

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
        private readonly ControlWidget _cannon;
        private readonly ControlWidget _missile;
        private readonly ControlWidget _bomb;
        private readonly ControlWidget _flares;

        private ScreenLayout _layout;
        private bool _resting;
        private double _stickHomeX;
        private double _stickHomeY;
        private double _throttleTouchY;
        private double _rudderTouchX;
        private int _lookTouch = NoFinger;
        private double _lookX;
        private double _lookY;
        private ControlWidget _dragged;
        private int _dragTouch = NoFinger;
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
        /// <summary>Where the thumb holds the joystick, untreated: right and pull, together at most 1.</summary>
        public double ThumbRight => _stick.ValueX;
        public double ThumbPull => -_stick.ValueY * (_settings.invertPitch ? -1 : 1);
        public double RudderPedal { get; private set; }
        public bool StickHeld => _stick.Pressed;
        public bool BrakeHeld => _brake.Pressed;
        public bool SpeedBrakeOn { get; private set; }
        public bool WheelBrakeHeld => _wheelBrake.Pressed;
        public bool ThrottleHeld => _throttle.Pressed;
        public bool CannonHeld => _cannon.Pressed;
        public bool BombHeld => _bomb.Pressed;
        /// <summary>0..1, how far the finger on the button of the bomb is on its way to where it would have slid away.</summary>
        public double BombSlide { get; private set; }
        /// <summary>Where that is, from the middle of the button.</summary>
        public double BombReach => 0.5 * _bomb.Width + SlideAway;

        /// <summary>The aircraft carries weapons. The buttons of an unarmed one are nowhere, not even while arranging.</summary>
        public bool Armed { get; set; }

        public bool LookHeld => _lookTouch != NoFinger;

        /// <summary>While true, touches move the controls instead of operating them.</summary>
        public bool Editing { get; private set; }

        /// <summary>
        /// There is nothing to do for a moment. No button reacts, and whoever holds one has let go of it. Only the thumb on the joystick is
        /// followed, so that it steers again as soon as this is over.
        /// </summary>
        public bool Resting
        {
            get => _resting;
            set
            {
                _resting = value;
                foreach (ControlWidget w in _widgets)
                {
                    if (value && w.Held && w != _stick)
                    {
                        ReleaseWidget(w);
                    }
                }
            }
        }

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
            _cannon = Add(WidgetId.Cannon, WidgetShape.Round, 76, 76);
            _missile = Add(WidgetId.Missile, WidgetShape.Round, 58, 58);
            _bomb = Add(WidgetId.Bomb, WidgetShape.Round, 54, 54);
            _flares = Add(WidgetId.Flares, WidgetShape.Round, 58, 58);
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

            double stick = _settings.stickRadius;
            Place(_stick, l + Math.Max(90, stick + 8), b + Math.Max(94, stick + 8), 2 * stick, 2 * stick);
            Place(_throttle, r - 30 * s, b + 18 + trackHeight / 2, 56 * s, trackHeight);
            Place(_brake, r - 104 * s, b + 48 * s, 62 * s, 62 * s);
            Place(_wheelBrake, r - 104 * s, b + 44 * s, 54 * s, 54 * s);
            Place(_speedBrake, r - 170 * s, b + 44 * s, 54 * s, 54 * s);
            Place(_gear, r - 104 * s, b + 118 * s, 54 * s, 54 * s);
            Place(_rudder, layout.CentreX, b + 50 * s, 180 * s, 44 * s);
            Place(Find(WidgetId.Pause), r - 24 * s, t - 30 * s, 46 * s, 46 * s);
            Place(Find(WidgetId.Camera), r - 82 * s, t - 30 * s, 46 * s, 46 * s);
            Place(_recentre, r - 140 * s, t - 30 * s, 46 * s, 46 * s);

            // The weapons lie around the largest of them, left of brake and gear and above what the advanced scheme has down there.
            double w = b + (_settings.scheme == ControlScheme.Advanced ? 66 * s : 0);
            Place(_cannon, r - 182 * s, w + 58 * s, 76 * s, 76 * s);
            Place(_missile, r - 176 * s, w + 132 * s, 58 * s, 58 * s);
            Place(_bomb, r - 247 * s, w + 118 * s, 54 * s, 54 * s);
            Place(_flares, r - 254 * s, w + 50 * s, 58 * s, 58 * s);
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
        /// <param name="wheelsWanted">Lowering the wheels makes sense here. Those that are down can always be raised.</param>
        public void SetContext(bool onGround, bool gearDown, bool wheelsWanted = true)
        {
            _onGround = onGround;
            _gearDown = gearDown;
            bool advanced = _settings.scheme == ControlScheme.Advanced;
            _stick.Visible = _settings.scheme != ControlScheme.Gyroscope;
            _rudder.Visible = advanced;
            _brake.Visible = !advanced;
            _speedBrake.Visible = advanced;
            _wheelBrake.Visible = advanced && (onGround || gearDown || Editing);
            _recentre.Visible = _settings.scheme == ControlScheme.Gyroscope;
            _gear.Visible = !onGround && (gearDown || wheelsWanted) || Editing;
            _gear.Lit = gearDown;
            _cannon.Visible = _missile.Visible = _bomb.Visible = _flares.Visible = Armed && (!onGround || Editing);
            _throttle.Visible = true;
            Find(WidgetId.Camera).Visible = true;
            Find(WidgetId.Pause).Visible = true;
            _throttle.ValueY = Throttle.Value;
            _speedBrake.Lit = SpeedBrakeOn;
            foreach (ControlWidget w in _widgets)
            {
                if (!w.Visible && w.Held)
                {
                    ReleaseWidget(w);
                }
            }
        }

        /// <summary>What the button of a weapon shows.</summary>
        /// <param name="refill">0..1, how much of what is missing has come back.</param>
        /// <param name="ready">It would hit something now.</param>
        public void ShowStock(WidgetId id, int left, double refill, bool ready = false)
        {
            ControlWidget w = Find(id);
            w.Left = left;
            w.Refill = SimMath.Clamp01(refill);
            w.Lit = ready;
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

            if (hit != null && _resting)
            {
                return;
            }

            if (hit != null)
            {
                Press(hit, id, x, y);
                return;
            }

            if (_stick.Visible && !_stick.Held && InStickZone(x, y))
            {
                Press(_stick, id, x, y);
                return;
            }

            // The rest of the screen never steers. It looks around.
            if (_lookTouch == NoFinger)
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

            if (id == _lookTouch)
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
            else if (id == _bomb.Touch)
            {
                BombSlide = SimMath.Clamp01(_bomb.DistanceTo(x, y) / SlideAway);
                if (BombSlide >= 1)
                {
                    ReleaseWidget(_bomb);
                    Raise(ControlCommand.CancelBomb);
                }
            }
        }

        public void TouchUp(int id)
        {
            bool bomb = id == _bomb.Touch;
            TouchLost(id);
            if (bomb)
            {
                Raise(ControlCommand.DropBomb);
            }
        }

        /// <summary>The system has taken a finger away, for a gesture or a message of its own. The player has not let go of anything.</summary>
        public void TouchLost(int id)
        {
            if (id == _dragTouch)
            {
                _dragTouch = NoFinger;
                _dragged = null;
            }

            if (id == _lookTouch)
            {
                _lookTouch = NoFinger;
            }

            foreach (ControlWidget w in _widgets)
            {
                if (w.Touch == id)
                {
                    ReleaseWidget(w);
                }
            }
        }

        /// <summary>Takes the finger off the button of the bomb without a bomb. It has to be pressed anew.</summary>
        public void ForgetBomb() => ReleaseWidget(_bomb);

        /// <summary>Drops every finger. Needed when a call, a notification or the pause screen interrupts.</summary>
        public void CancelAll()
        {
            _lookTouch = _dragTouch = NoFinger;
            _dragged = null;
            _lookDeltaX = _lookDeltaY = 0;
            foreach (ControlWidget w in _widgets)
            {
                if (w.Held)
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
                if (!w.Visible || (w == _stick && !Editing) || (w.Held && !Editing))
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
            if (_stick.DistanceTo(x, y) < StickSlop)
            {
                return true;
            }

            if (!_settings.floatingStick)
            {
                return false;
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
                    MeetThumb(x, y);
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
                case WidgetId.Missile:
                    Raise(ControlCommand.LaunchMissile);
                    break;
                case WidgetId.Flares:
                    Raise(ControlCommand.DropFlares);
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

        // A floating joystick goes wherever the thumb lands. A fixed one only comes to meet it: a thumb never lands exactly
        // on the middle and that must not jolt the aircraft, while a touch on the rim still means "go there".
        private void MeetThumb(double x, double y)
        {
            double dx = x - _stickHomeX, dy = y - _stickHomeY, distance = Math.Sqrt(dx * dx + dy * dy);
            double r = 0.5 * _stick.Width;
            double give = _settings.floatingStick ? distance : Math.Min(distance, StickGive * r);
            double part = distance > 0 ? give / distance : 0;
            _stick.X = OnScreen(_stickHomeX + dx * part, r, _layout.width);
            _stick.Y = OnScreen(_stickHomeY + dy * part, r, _layout.height);
        }

        private static double OnScreen(double v, double radius, double extent) => SimMath.Clamp(v, radius * 0.8, extent - radius * 0.8);

        private void MoveStick(double x, double y)
        {
            double r = 0.5 * _stick.Width;
            double dx = (x - _stick.X) / r;
            double dy = (y - _stick.Y) / r;
            double m = Math.Sqrt(dx * dx + dy * dy);
            if (m > 1)
            {
                if (_settings.floatingStick)
                {
                    // A thumb that slides on past the rim takes the joystick along. The way back then counts from the first
                    // point, instead of doing nothing until the rim is reached again.
                    _stick.X = OnScreen(_stick.X + (m - 1) / m * dx * r, r, _layout.width);
                    _stick.Y = OnScreen(_stick.Y + (m - 1) / m * dy * r, r, _layout.height);
                }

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
            w.Touch = NoFinger;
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
                case WidgetId.Bomb:
                    BombSlide = 0;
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
