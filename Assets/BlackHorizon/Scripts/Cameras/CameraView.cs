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

        /// <summary>
        /// Where a point of the screen lies from <paramref name="ahead"/> when the view does not lean: sideways on the
        /// screen is along the horizon. Never goes over the top.
        /// </summary>
        public Vec3d LevelRay(in Vec3d ahead, double x, double y)
        {
            const double Steepest = 1.13;
            double across = Math.Atan2(x - 0.5 * Width, _focal);
            double track = Math.Atan2(ahead.y, ahead.x) + across;
            double gamma = Math.Atan2(-ahead.z, Math.Sqrt(ahead.x * ahead.x + ahead.y * ahead.y))
                + Math.Atan2((y - 0.5 * Height) * Math.Cos(across), _focal);
            gamma = SimMath.Clamp(gamma, -Steepest, Steepest);
            return new Vec3d(Math.Cos(gamma) * Math.Cos(track), Math.Cos(gamma) * Math.Sin(track), -Math.Sin(gamma));
        }
    }
}
