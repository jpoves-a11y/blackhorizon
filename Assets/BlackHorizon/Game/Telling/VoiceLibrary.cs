using System;
using BlackHorizon.Game.Data;
using BlackHorizon.Story;
using UnityEngine;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// Everything that is spoken in the language of the player. The sound of a chapter is only in memory while that chapter is being told, and
    /// for a while after it.
    /// </summary>
    internal sealed class VoiceLibrary
    {
        private readonly VoiceSet[] _sets;
        private VoiceSet _set;
        private VoiceIndex _index;
        private AudioClip _open;
        private AudioClip _before;

        public VoiceLibrary(StorySet content) => _sets = content.voices;

        /// <summary>What has been spoken, or null when there is nothing in this language. Then the story is only read.</summary>
        public Voices Voices { get; private set; }

        public void Use(string language)
        {
            if (_set?.language == language)
            {
                return;
            }

            Close(ref _open);
            Close(ref _before);
            _set = Array.Find(_sets, s => s.language == language && s.index != null);
            _index = _set == null ? null : JsonUtility.FromJson<VoiceIndex>(_set.index.text);
            Voices = _index == null ? null : new Voices(_index);
        }

        /// <summary>Fetches the sound in which these lines are. Returns whether it is still on its way.</summary>
        public bool Expect(string[] ids)
        {
            foreach (string id in ids)
            {
                AudioClip clip = ClipOf(Voices?.Find(id));
                if (clip != null)
                {
                    Open(clip);
                    return clip.loadState == AudioDataLoadState.Loading;
                }
            }

            return false;
        }

        /// <summary>Where a line is: in which sound, from which second on, and how long it is. Returns false when it cannot be heard.</summary>
        public bool Find(string id, out AudioClip clip, out double from, out double seconds)
        {
            VoiceLine line = Voices?.Find(id);
            clip = ClipOf(line);
            from = line == null ? 0 : (double)line.at * _index.frame / _index.rate;
            seconds = Voices?.Seconds(id) ?? 0;
            return clip != null && clip.loadState == AudioDataLoadState.Loaded;
        }

        private AudioClip ClipOf(VoiceLine line) => line == null ? null : Array.Find(_set.chapters, c => c != null && c.name == line.pack);

        private void Open(AudioClip clip)
        {
            if (clip == _open)
            {
                return;
            }

            if (clip != _before)
            {
                Close(ref _before);
            }

            _before = _open;
            _open = clip;
            clip.LoadAudioData();
        }

        private static void Close(ref AudioClip clip)
        {
            if (clip != null)
            {
                clip.UnloadAudioData();
                clip = null;
            }
        }
    }
}
