using UnityEngine;

namespace BlackHorizon.Game.Audio
{
    /// <summary>One loop at a time, such as the music of a scene or the rain outside: the last one fades out while the next one begins.</summary>
    internal sealed class LoopChannel
    {
        private readonly AudioSource[] _sources;
        private readonly float[] _levels;
        private readonly float _rise;
        private readonly float _fall;
        private int _now;

        /// <param name="rise">Seconds until a loop is as loud as it gets.</param>
        /// <param name="fall">Seconds until nothing is left of the last one.</param>
        public LoopChannel(AudioSource first, AudioSource second, float rise, float fall)
        {
            _sources = new[] { first, second };
            _levels = new float[_sources.Length];
            _rise = rise;
            _fall = fall;
        }

        /// <summary>What is to be heard from now on, or null for nothing.</summary>
        public AudioClip Loop
        {
            set
            {
                if (_sources[_now].clip == value)
                {
                    return;
                }

                _now = 1 - _now;
                AudioSource source = _sources[_now];
                source.Stop();
                source.clip = value;
                source.loop = true;
                source.volume = _levels[_now] = 0;
                if (value != null)
                {
                    source.Play();
                }
            }
        }

        /// <summary>Call once per frame.</summary>
        public void Update(float dt, float volume)
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                bool now = i == _now;
                _levels[i] = Mathf.MoveTowards(_levels[i], now ? 1 : 0, dt / (now ? _rise : _fall));
                _sources[i].volume = volume * _levels[i];
                if (!now && _levels[i] <= 0 && _sources[i].clip != null)
                {
                    _sources[i].Stop();
                    _sources[i].clip = null;
                }
            }
        }
    }
}
