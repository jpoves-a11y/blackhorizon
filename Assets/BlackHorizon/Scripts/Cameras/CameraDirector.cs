using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Cameras
{
    public enum CameraMode
    {
        Chase,
        Cockpit,
        Flyby,
        Orbit,
    }

    /// <summary>Owns the rigs, the active mode and the player's look-around.</summary>
    public sealed class CameraDirector
    {
        private const double RadiansPerPoint = 0.0062;
        private const double ReturnDelay = 1.1;

        private readonly ChaseCamera _chase = new ChaseCamera();
        private readonly CockpitCamera _cockpit = new CockpitCamera();
        private readonly FlybyCamera _flyby = new FlybyCamera();
        private readonly OrbitCamera _orbit = new OrbitCamera();
        private ICameraRig _rig;
        private LookOffset _look;
        private double _sinceLook = 10;
        private bool _needsReset = true;

        public CameraMode Mode { get; private set; } = CameraMode.Chase;
        public CameraPose Pose { get; private set; }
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

            Mode = mode;
            _look = default;
            _needsReset = true;
            switch (mode)
            {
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

        public void Restart()
        {
            _needsReset = true;
            _look = default;
        }

        /// <summary>Finger travel in points. Dragging right looks right.</summary>
        public void Look(double dx, double dy, bool held)
        {
            if (dx != 0 || dy != 0 || held)
            {
                _sinceLook = 0;
            }

            double direction = Mode == CameraMode.Orbit ? -1 : 1;
            double yawLimit = Mode == CameraMode.Cockpit ? 2.5 : Math.PI;
            _look.yaw += direction * dx * RadiansPerPoint;
            _look.yaw = Mode == CameraMode.Orbit ? _look.yaw : SimMath.Clamp(_look.yaw, -yawLimit, yawLimit);
            _look.pitch = SimMath.Clamp(_look.pitch + dy * RadiansPerPoint, -1.1, 1.2);
        }

        public void Update(in CameraSubject subject, double dt)
        {
            _sinceLook += dt;
            if (Mode != CameraMode.Orbit && _sinceLook > ReturnDelay)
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

            Pose = _rig.Update(subject, _look, dt);
        }
    }
}
