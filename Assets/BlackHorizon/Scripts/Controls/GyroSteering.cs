using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    /// <summary>
    /// Turns the direction of gravity in the phone's screen frame into stick commands.
    ///
    /// Gravity is enough to know both tilt angles, does not drift, and works in any seat or lying down
    /// because the first reading becomes the neutral position. Screen frame: x right, y up, z out of
    /// the glass towards the player, already corrected for landscape orientation by the platform layer.
    /// </summary>
    public sealed class GyroSteering
    {
        private const double SmoothingRate = 18;

        private double _neutralLateral;
        private double _neutralFore;
        private double _lateral;
        private double _fore;
        private bool _captured;
        private bool _hasReading;

        /// <summary>True once the sensor has delivered a usable sample.</summary>
        public bool Available => _hasReading;
        public double Pitch { get; private set; }
        public double Roll { get; private set; }

        /// <summary>Makes the current position of the phone the neutral one.</summary>
        public void Recentre()
        {
            _captured = false;
        }

        public void Update(in Vec3d gravity, ControlSettings settings, double dt)
        {
            double m = gravity.Magnitude;
            if (!gravity.IsFinite || m < 1e-3)
            {
                Pitch = SimMath.Damp(Pitch, 0, 6, dt);
                Roll = SimMath.Damp(Roll, 0, 6, dt);
                return;
            }

            // Right edge down gives gravity a positive x. Rotation of the top edge away from the player
            // moves gravity from -y towards -z.
            double lateral = Math.Asin(SimMath.Clamp(gravity.x / m, -1, 1));
            double fore = Math.Atan2(-gravity.z, -gravity.y);
            if (!_hasReading || !_captured)
            {
                _lateral = lateral;
                _fore = fore;
            }

            _hasReading = true;
            if (!_captured)
            {
                _captured = true;
                _neutralLateral = lateral;
                _neutralFore = fore;
            }

            double blend = 1 - Math.Exp(-SmoothingRate * dt);
            _lateral += (lateral - _lateral) * blend;
            _fore += SimMath.WrapPi(fore - _fore) * blend;

            double roll = (_lateral - _neutralLateral) * SimMath.Rad2Deg / settings.gyroRollRangeDeg;
            // Tilting the top edge away is pushing the nose down.
            double pitch = -SimMath.WrapPi(_fore - _neutralFore) * SimMath.Rad2Deg / settings.gyroPitchRangeDeg;
            Roll = Shape(roll, settings);
            Pitch = Shape(pitch, settings) * (settings.invertPitch ? -1 : 1);
        }

        private static double Shape(double v, ControlSettings s)
            => SimMath.Expo(SimMath.DeadZone(SimMath.Clamp(v, -1, 1), s.gyroDeadZone), s.gyroCurve);
    }
}
