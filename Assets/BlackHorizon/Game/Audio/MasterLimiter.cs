using BlackHorizon.Audio;
using UnityEngine;

namespace BlackHorizon.Game.Audio
{
    /// <summary>
    /// Sits next to the audio listener, where Unity hands over the finished mix, and keeps it from clipping.
    /// Unity calls the filter on its audio thread.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    internal sealed class MasterLimiter : MonoBehaviour
    {
        private readonly PeakLimiter _limiter = new PeakLimiter();
        private int _sampleRate;

        private void OnEnable()
        {
            OnAudioConfigurationChanged(false);
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;

        // Headphones can change the sample rate.
        private void OnAudioConfigurationChanged(bool deviceWasChanged) => _sampleRate = AudioSettings.outputSampleRate;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_sampleRate > 0)
            {
                _limiter.Process(data, channels, _sampleRate);
            }
        }
    }
}
