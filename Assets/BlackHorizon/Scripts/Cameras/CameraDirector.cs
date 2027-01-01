using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Cameras
{
    public enum CameraMode
    {
        Chase,
        Cockpit,
        Flyby,
        /// <summary>Around the standing aircraft, for menus.</summary>
        Orbit,
        /// <summary>After losing the aircraft.</summary>
        Wreck,
        /// <summary>Down on the fence for the bombs, for as long as the player aims, and on the bomb that lands. Never chosen, and never remembered.</summary>
        Bomb,
        /// <summary>A scene of the story: the camera stands where the scene wants it.</summary>
        Scene,
    }

    /// <summary>Owns the rigs, the active mode and the player's look-around.</summary>
    public sealed class CameraDirector
    {
        private const double RadiansPerPoint = 0.0062;
        private const double ReturnDelay = 1.1;
        /// <summary>
        /// Seconds from the view in flight down to the fence for the bombs, and back. It is a glide and no cut: that way one knows where
        /// the place is.
        /// </summary>
        public const double GlideSeconds = 0.38;

        private readonly ChaseCamera _chase = new ChaseCamera();
        private readonly CockpitCamera _cockpit = new CockpitCamera();
        private readonly FlybyCamera _flyby = new FlybyCamera();
        private readonly OrbitCamera _orbit = new OrbitCamera();
        private readonly WreckCamera _wreck = new WreckCamera();
        private readonly BombCamera _bomb = new BombCamera();
        private readonly SceneCamera _scene = new SceneCamera();
        private CameraMode _inFlight = CameraMode.Chase;
        private ICameraRig _rig;
        private LookOffset _look;
        private double _sinceLook = 10;
        private bool _needsReset = true;
        private CameraPose _from;
        private double _glide;

        public CameraMode Mode { get; private set; } = CameraMode.Chase;
        public CameraPose Pose { get; private set; }
        /// <summary>Where the view will be after the glide, so that ground and trees can get ready there. Without one the same as <see cref="Pose"/>.</summary>
        public CameraPose Goal { get; private set; }
        /// <summary>One of the views in which the player flies, or the one in which a bomb is aimed.</summary>
        public bool InFlight => Mode < CameraMode.Orbit || Mode == CameraMode.Bomb;
        public OrbitCamera Orbit => _orbit;
        public CockpitCamera Cockpit => _cockpit;
        /// <summary>True for one frame when the view jumps, so motion effects can be skipped.</summary>
        public bool Cut { get; private set; }

        public CameraDirector()
        {
            _rig = _chase;
        }

        public void SetMode(CameraMode mode)
        {
            if (mode == Mode && !_needsReset)
            {
                return;
            }

            bool aimed = Mode == CameraMode.Bomb, away = aimed || Mode == CameraMode.Scene, seen = Pose.fovDeg > 0;
            // Nobody glides in through the canopy: back into the cockpit it is a cut. Whoever turns back halfway has only half the way.
            _glide = seen && (mode == CameraMode.Bomb || aimed && (mode == CameraMode.Chase || mode == CameraMode.Flyby)) ? GlideSeconds - _glide : 0;
            _from = Pose;
            Mode = mode;
            _look = default;
            _needsReset = true;
            if (mode < CameraMode.Orbit)
            {
                _inFlight = mode;
            }

            switch (mode)
            {
                case CameraMode.Wreck:
                    // From the mark of a bomb, or from what the story was showing, it would be a long way to the wreck.
                    _wreck.From = away ? default : Pose;
                    _rig = _wreck;
                    break;
                case CameraMode.Bomb: _rig = _bomb; break;
                case CameraMode.Scene: _rig = _scene; break;
                case CameraMode.Cockpit: _rig = _cockpit; break;
                case CameraMode.Flyby: _rig = _flyby; break;
                case CameraMode.Orbit: _rig = _orbit; break;
                default: _rig = _chase; break;
            }
        }

        /// <summary>Cycles through the views available in flight.</summary>
        public void Next()
        {
            switch (Mode)
            {
                case CameraMode.Chase: SetMode(CameraMode.Cockpit); break;
                case CameraMode.Cockpit: SetMode(CameraMode.Flyby); break;
                default: SetMode(CameraMode.Chase); break;
            }
        }

        /// <summary>For a new flight: the view the player flew with last.</summary>
        public void Restart()
        {
            SetMode(_inFlight);
            _needsReset = true;
            _look = default;
            _glide = 0;
        }

        /// <summary>Cuts to a view for a scene.</summary>
        /// <param name="drift">Metres per second to the right.</param>
        public void Stage(in Vec3d from, in Vec3d at, double fovDeg, double drift)
        {
            _scene.From = from;
            _scene.At = at;
            _scene.Fov = fovDeg;
            _scene.Drift = drift;
            SetMode(CameraMode.Scene);
            _needsReset = true;
            _glide = 0;
        }

        /// <summary>The camera of a scene goes along with somebody, without a cut.</summary>
        public void Carry(in Vec3d from, in Vec3d at)
        {
            _scene.From = from;
            _scene.At = at;
        }

        /// <summary>From the mark of the bomb, or from what the story has shown, back to the view the player flies with.</summary>
        public void Return() => SetMode(_inFlight);

        /// <summary>Finger travel in points. Dragging right looks right.</summary>
        public void Look(double dx, double dy, bool held)
        {
            if (dx != 0 || dy != 0 || held)
            {
                _sinceLook = 0;
            }

            bool around = Mode >= CameraMode.Orbit;
            double direction = around ? -1 : 1;
            double yawLimit = Mode == CameraMode.Cockpit ? 2.5 : Math.PI;
            _look.yaw += direction * dx * RadiansPerPoint;
            _look.yaw = around ? _look.yaw : SimMath.Clamp(_look.yaw, -yawLimit, yawLimit);
            _look.pitch = SimMath.Clamp(_look.pitch + dy * RadiansPerPoint, -1.1, 1.2);
        }

        public void Update(in CameraSubject subject, double dt)
        {
            _sinceLook += dt;
            if (Mode < CameraMode.Orbit && _sinceLook > ReturnDelay)
            {
                _look.yaw = SimMath.Damp(_look.yaw, 0, 5, dt);
                _look.pitch = SimMath.Damp(_look.pitch, 0, 5, dt);
            }

            Cut = _needsReset;
            if (_needsReset)
            {
                _needsReset = false;
                _rig.Reset(subject);
            }

            Goal = _rig.Update(subject, _look, dt);
            Pose = _glide > 0 ? Glide(subject, dt) : Goal;
        }

        // The place it comes from flies on with the aircraft, or the first step would go backwards.
        private CameraPose Glide(in CameraSubject subject, double dt)
        {
            _glide = Math.Max(0, _glide - dt);
            _from.position += subject.velocity * dt;
            double s = 1 - _glide / GlideSeconds;
            s = s * s * (3 - 2 * s);
            return new CameraPose
            {
                position = ChaseCamera.AboveGround(Vec3d.Lerp(_from.position, Goal.position, s), subject.ground, 2),
                attitude = Quatd.Slerp(_from.attitude, Goal.attitude, s),
                fovDeg = SimMath.Lerp(_from.fovDeg, Goal.fovDeg, s),
            };
        }
    }
}
