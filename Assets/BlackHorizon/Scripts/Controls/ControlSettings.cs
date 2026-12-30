using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Controls
{
    public enum ControlScheme
    {
        /// <summary>Tilt the phone.</summary>
        Gyroscope,
        /// <summary>A joystick that moves the aircraft's own stick.</summary>
        VirtualStick,
        /// <summary>A joystick moves where the aircraft points, and it flies on that way. Quick, with help beyond physics.</summary>
        Arcade,
        /// <summary>Joystick, rudder and no steering help.</summary>
        Advanced,
    }

    /// <summary>A control moved or resized by the player, relative to its default place.</summary>
    [Serializable]
    public struct WidgetPlacement
    {
        public WidgetId widget;
        /// <summary>Offset as a fraction of the screen, so layouts survive a change of device.</summary>
        public double offsetX;
        public double offsetY;
        public double scale;
    }

    /// <summary>Everything the player can adjust about steering. Saved as part of the settings file.</summary>
    [Serializable]
    public sealed class ControlSettings
    {
        public const double StandardStickRadius = 60;

        public ControlScheme scheme = ControlScheme.Arcade;
        public bool leftHanded;
        /// <summary>False: pull back (down on the screen) to climb, as in an aircraft.</summary>
        public bool invertPitch;

        /// <summary>In the arcade scheme, how quick the aircraft turns. Elsewhere, how much a movement of the thumb does.</summary>
        public double stickSensitivity = 1.0;
        public double stickCurve = 0.4;
        public double stickDeadZone = 0.06;
        /// <summary>Points of thumb travel for full deflection.</summary>
        public double stickRadius = StandardStickRadius;
        /// <summary>True: the joystick comes to wherever the thumb lands and follows it. False: it stays in place.</summary>
        public bool floatingStick = true;

        public double gyroPitchRangeDeg = 20;
        public double gyroRollRangeDeg = 26;
        public double gyroDeadZone = 0.05;
        public double gyroCurve = 0.35;

        public double buttonScale = 1.0;
        /// <summary>
        /// Holds the approach speed by itself while the gear is down; touching the throttle cancels it. The arcade scheme also
        /// lines up with the runway, lands and brakes while the joystick is let go.
        /// </summary>
        public bool landingHelp = true;
        /// <summary>The arcade scheme keeps the aircraft clear of the ground, whatever the joystick says.</summary>
        public bool groundGuard;
        /// <summary>
        /// In the arcade scheme a turn goes on when the joystick is let go, until it is steered out of. Otherwise the wings come level
        /// and the aircraft flies straight on. It keeps on climbing or diving either way.
        /// </summary>
        public bool keepTurning;
        public bool haptics = true;

        public List<WidgetPlacement> placements = new List<WidgetPlacement>();

        /// <summary>Repairs values from an old or damaged settings file.</summary>
        public void Sanitise()
        {
            if (!Enum.IsDefined(typeof(ControlScheme), scheme))
            {
                scheme = ControlScheme.Arcade;
            }

            stickSensitivity = Within(stickSensitivity, 0.4, 1.6, 1.0);
            stickCurve = Within(stickCurve, 0, 1, 0.4);
            stickDeadZone = Within(stickDeadZone, 0, 0.3, 0.06);
            stickRadius = Within(stickRadius, 36, 110, StandardStickRadius);
            gyroPitchRangeDeg = Within(gyroPitchRangeDeg, 8, 45, 20);
            gyroRollRangeDeg = Within(gyroRollRangeDeg, 10, 60, 26);
            gyroDeadZone = Within(gyroDeadZone, 0, 0.3, 0.05);
            gyroCurve = Within(gyroCurve, 0, 1, 0.35);
            buttonScale = Within(buttonScale, 0.8, 1.5, 1.0);
            placements ??= new List<WidgetPlacement>();
        }

        private static double Within(double v, double lo, double hi, double fallback)
            => double.IsNaN(v) || double.IsInfinity(v) ? fallback : SimMath.Clamp(v, lo, hi);
    }
}
