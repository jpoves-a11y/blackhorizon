using BlackHorizon.Gameplay;
using UnityEngine;
using Screen = UnityEngine.Device.Screen;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace BlackHorizon.Game.Performance
{
    /// <summary>Facts about the phone that only the operating system knows. On a computer everything is calm and cool.</summary>
    internal static class Device
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int BHThermalState();
        [DllImport("__Internal")] private static extern int BHSavingPower();
        [DllImport("__Internal")] private static extern float BHPixelsPerPoint();
        [DllImport("__Internal")] private static extern void BHTap(int weight, float strength);

        public static ThermalState Heat => (ThermalState)BHThermalState();
        public static bool SavingPower => BHSavingPower() != 0;
        public static float PixelsPerPoint => BHPixelsPerPoint();
        public static void Tap(TapWeight weight, float strength) => BHTap((int)weight, strength);
#else
        public static ThermalState Heat => ThermalState.Nominal;
        public static bool SavingPower => false;

        /// <summary>Shows a window of any size the way a phone would look, just larger.</summary>
        public static float PixelsPerPoint => Mathf.Max(1, Mathf.Min(Screen.width / 900f, Screen.height / 420f));

        public static void Tap(TapWeight weight, float strength)
        {
        }
#endif
    }

    internal enum TapWeight
    {
        Light,
        Medium,
        Heavy,
    }
}
