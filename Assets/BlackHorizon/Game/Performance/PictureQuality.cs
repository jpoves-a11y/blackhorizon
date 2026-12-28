using System;
using BlackHorizon.Game.Rendering;
using BlackHorizon.Gameplay;
using UnityEngine;
using SystemInfo = UnityEngine.Device.SystemInfo;

namespace BlackHorizon.Game.Performance
{
    /// <summary>
    /// Decides how the picture is drawn: detail and frame rate from the settings and the device, then resolution and effects from how
    /// well the device keeps up. Menus run at half the frame rate, because nothing in them needs more and the phone can cool down.
    /// </summary>
    internal sealed class PictureQuality
    {
        private const int MenuFrameRate = 30;
        private const float SecondsBetweenChecks = 2;

        private readonly GameSettings _settings;
        private readonly QualityGovernor _governor = new QualityGovernor();
        private QualityTier _tier;
        private int _frameRate;
        private bool _flying;
        private bool _savingPower;
        private float _nextCheck;

        public PictureQuality(GameSettings settings)
        {
            _settings = settings;
            Apply();
        }

        public RenderLevel Level => RenderLevel.For(_tier, _governor.Reduction);
        /// <summary>Share of the full resolution on each axis.</summary>
        public float Scale => (float)_governor.Scale;

        /// <summary>Takes over the settings. The governor starts again from the full resolution.</summary>
        public void Apply()
        {
            bool automatic = _settings.quality == QualityTier.Automatic;
            _savingPower = Device.SavingPower;
            _tier = automatic ? DeviceTiers.For(SystemInfo.deviceModel) : _settings.quality;
            _frameRate = _settings.frameRate > 0 ? _settings.frameRate : _savingPower ? 30 : DeviceTiers.FrameRate(_tier);
            // A quality that the player picked keeps more of its resolution.
            _governor.Configure(_frameRate, automatic ? 0.5 : 0.7, 1);
            SetFrameRate();
        }

        /// <summary>Call once per frame.</summary>
        public void Update(bool flying, float dt)
        {
            if (flying != _flying)
            {
                _flying = flying;
                _governor.Restart();
                SetFrameRate();
            }

            if (Time.unscaledTime > _nextCheck)
            {
                _nextCheck = Time.unscaledTime + SecondsBetweenChecks;
                if (Device.SavingPower != _savingPower)
                {
                    Apply();
                }
            }

            if (flying)
            {
                _governor.Report(dt * 1000, Device.Heat);
            }
        }

        private void SetFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = _flying ? _frameRate : Math.Min(_frameRate, MenuFrameRate);
        }
    }
}
