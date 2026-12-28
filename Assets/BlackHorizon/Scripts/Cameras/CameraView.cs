using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Cameras
{
    /// <summary>Where a camera is and where it looks. Attitude uses the aircraft convention: x forward, y right, z down.</summary>
    public struct CameraPose
    {
        public Vec3d position;
        public Quatd attitude;
        /// <summary>Vertical field of view, degrees.</summary>
        public double fovDeg;

        public Vec3d Forward => attitude.Rotate(new Vec3d(1, 0, 0));
    }

    /// <summary>A camera pose combined with a screen: converts between world directions and points on the glass.</summary>
    public readonly struct CameraView
    {
        public readonly CameraPose Pose;
        public readonly double Width;
        public readonly double Height;
        private readonly double _focal;

        public CameraView(in CameraPose pose, double width, double height)
        {
            Pose = pose;
            Width = width;
            Height = height;
            _focal = 0.5 * height / Math.Tan(0.5 * pose.fovDeg * SimMath.Deg2Rad);
        }

        /// <summary>Points on screen per radian at the centre.</summary>
        public double Focal => _focal;

        /// <summary>Screen position of something infinitely far away. False when it is behind the camera.</summary>
        public bool ProjectDirection(in Vec3d world, out double x, out double y)
        {
            Vec3d c = Pose.attitude.InverseRotate(world);
            if (c.x < 1e-3 * (Math.Abs(c.y) + Math.Abs(c.z)) || c.x <= 0)
            {
                x = y = 0;
                return false;
            }

            x = 0.5 * Width + _focal * c.y / c.x;
            y = 0.5 * Height - _focal * c.z / c.x;
            return true;
        }

        public bool ProjectPoint(in Vec3d world, out double x, out double y)
            => ProjectDirection(world - Pose.position, out x, out y);

        /// <summary>World direction through a point of the screen.</summary>
        public Vec3d Ray(double x, double y)
        {
            var c = new Vec3d(_focal, x - 0.5 * Width, 0.5 * Height - y);
            return Pose.attitude.Rotate(c).Normalized;
        }
    }
}
