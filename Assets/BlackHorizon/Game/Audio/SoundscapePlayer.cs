using System;
using System.Collections.Generic;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Audio;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Data;
using BlackHorizon.Gameplay;
using UnityEngine;

namespace BlackHorizon.Game.Audio
{
    /// <summary>
    /// Plays what the flight asks for: loops whose volume, pitch and brightness follow the aircraft, one sound for each single moment,
    /// and music in the menus. The mix itself, with distance and Doppler shift, comes from <see cref="FlightSoundscape"/>. While the story is
    /// told there are also voices, music and the sound of the place, and everything else steps back while somebody speaks.
    /// </summary>
    internal sealed class SoundscapePlayer
    {
        private const float MusicVolume = 0.5f;
        private const float WhoopInterval = 1.25f;
        /// <summary>What is left of everything else while somebody speaks, and the seconds it takes to step back and to return.</summary>
        private const float EngineBehindVoice = 0.5f;
        private const float EffectsBehindVoice = 0.75f;
        private const float MusicBehindVoice = 0.5f;
        private const float StepBack = 0.15f;
        private const float Return = 0.5f;
        private const float PageLevel = 0.9f;

        private readonly SoundSet _sounds;
        private readonly GameSettings _settings;
        private readonly Dictionary<string, AudioClip> _ofStory = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly AudioSource[] _loops = new AudioSource[FlightSoundscape.LayerCount];
        private readonly AudioLowPassFilter[] _filters = new AudioLowPassFilter[FlightSoundscape.LayerCount];
        private readonly AudioSource _moments;
        private readonly AudioSource _music;
        private readonly AudioSource _voice;
        private readonly LoopChannel _song;
        private readonly LoopChannel _air;
        private float _musicLevel;
        private float _behind;
        private float _nextWhoop;

        /// <param name="parent">The object with the audio listener.</param>
        public SoundscapePlayer(SoundSet sounds, StorySet story, GameSettings settings, Transform parent)
        {
            _sounds = sounds;
            _settings = settings;
            foreach (AudioClip clip in story.sounds)
            {
                if (clip != null)
                {
                    _ofStory[clip.name] = clip;
                }
            }

            for (int i = 0; i < _loops.Length; i++)
            {
                _loops[i] = AddSource(((SoundLayer)i).ToString(), parent, sounds.loops[i]);
                _filters[i] = _loops[i].gameObject.AddComponent<AudioLowPassFilter>();
                _loops[i].Play();
            }

            _moments = AddSource("Moments", parent, null);
            _music = AddSource("Music", parent, sounds.theme);
            _music.Play();
            _voice = AddSource("Voice", parent, null);
            _song = new LoopChannel(AddSource("Song", parent, null), AddSource("Song", parent, null), 1, 1.8f);
            _air = new LoopChannel(AddSource("Place", parent, null), AddSource("Place", parent, null), 0.7f, 0.9f);
            parent.gameObject.AddComponent<MasterLimiter>();
        }

        /// <summary>The music of a scene: calm, dark, sad, hope or nothing.</summary>
        public string Song { set => _song.Loop = OfStory("Song", value); }

        /// <summary>What the place sounds like in which the story is just now: rain, an old fridge, nothing.</summary>
        public string Air { set => _air.Loop = OfStory("", value); }

        /// <summary>Call once per frame.</summary>
        /// <param name="inScene">A page of the story lies over the picture, so nothing is heard of the aircraft.</param>
        public void Update(FlightSession session, bool inMenu, bool inScene, float dt)
        {
            bool speaks = _voice.isPlaying && _settings.voiceVolume > 0;
            _behind = Mathf.MoveTowards(_behind, speaks ? 1 : 0, dt / (speaks ? StepBack : Return));
            float master = (float)_settings.masterVolume, effects = master * (float)_settings.effectsVolume * Mathf.Lerp(1, EffectsBehindVoice, _behind);
            float engine = session.Paused || inScene ? 0 : master * (float)_settings.engineVolume * Mathf.Lerp(1, EngineBehindVoice, _behind);
            LayerState[] layers = session.Sound.Layers;
            for (int i = 0; i < _loops.Length; i++)
            {
                _loops[i].volume = engine * (float)layers[i].gain;
                _loops[i].pitch = Mathf.Clamp((float)layers[i].pitch, 0.1f, 3);
                _filters[i].cutoffFrequency = Mathf.Clamp((float)layers[i].cutoff, 60, 20000);
            }

            _moments.volume = effects;
            _voice.volume = master * (float)_settings.voiceVolume;
            _song.Update(dt, MusicVolume * master * Mathf.Lerp(1, MusicBehindVoice, _behind));
            _air.Update(dt, effects);
            _musicLevel = Mathf.MoveTowards(_musicLevel, inMenu ? 1 : 0, dt * (inMenu ? 0.6f : 1.2f));
            _music.volume = _musicLevel * MusicVolume * master;
            if (_musicLevel > 0 != _music.isPlaying)
            {
                if (_music.isPlaying)
                {
                    _music.Pause();
                }
                else
                {
                    _music.UnPause();
                }
            }

            if (!session.Paused && !inMenu && !inScene && session.Warnings.Is(Warning.PullUp) && session.Phase == SessionPhase.Flying && Time.unscaledTime > _nextWhoop)
            {
                _nextWhoop = Time.unscaledTime + WhoopInterval;
                Play(_sounds.pullUp, 0.9f);
            }
        }

        /// <summary>Says a line that begins <paramref name="from"/> seconds into a sound and takes so many <paramref name="seconds"/>.</summary>
        public void Say(AudioClip clip, double from, double seconds)
        {
            _voice.Stop();
            _voice.clip = clip;
            _voice.timeSamples = (int)(from * clip.frequency);
            _voice.Play();
            _voice.SetScheduledEndTime(AudioSettings.dspTime + seconds);
        }

        /// <summary>Nobody goes on speaking.</summary>
        public void Hush() => _voice.Stop();

        /// <summary>The sound of a page of the story: title, card, meet, proof, remember or dark.</summary>
        public void Page(string name) => Play(OfStory("Page", name), PageLevel);

        /// <summary>A single sound of a film.</summary>
        public void Film(string name, float level) => Play(OfStory("", name), level);

        public void Play(in SessionEvent e)
        {
            AudioClip impact = e.cause == CrashCause.Water ? _sounds.splash : _sounds.debris;
            float level = (float)e.loudness;
            switch (e.cue)
            {
                case SessionCue.Click: Play(_sounds.click); break;
                case SessionCue.ThrottleGate: Play(_sounds.throttleGate); break;
                case SessionCue.ThrottleGateThrough: Play(_sounds.throttleGateThrough); break;
                case SessionCue.GearMoving: Play(_sounds.gearMoving); break;
                case SessionCue.GearLocked: Play(_sounds.gearLocked); break;
                case SessionCue.GearBlocked: Play(_sounds.gearBlocked); break;
                case SessionCue.Liftoff: Play(_sounds.liftoff); break;
                case SessionCue.Touchdown: Play(_sounds.touchdown, level); break;
                case SessionCue.Scrape: Play(_sounds.scrape, level); break;
                case SessionCue.OverStress: Play(_sounds.overStress); break;
                case SessionCue.PartLost: Play(_sounds.tear, level); break;
                case SessionCue.Debris: Play(impact, level); break;
                case SessionCue.Crash: Play(e.cause == CrashCause.Water ? _sounds.splash : _sounds.crash); break;
                case SessionCue.Repaired: case SessionCue.Rearmed: Play(_sounds.repaired); break;
                case SessionCue.Landed: Play(_sounds.landed); break;
                case SessionCue.GuideStep: Play(_sounds.guideStep); break;
                case SessionCue.CannonShot: Play(_sounds.cannon, level); break;
                case SessionCue.MissileAway: Play(_sounds.missileLaunch, level); break;
                case SessionCue.BombAway: Play(_sounds.bombRelease, level); break;
                case SessionCue.FlaresAway: Play(_sounds.flares, level); break;
                case SessionCue.LockedOn: Play(_sounds.lockOn, level); break;
                case SessionCue.WeaponRefused: Play(_sounds.gearBlocked, level); break;
                case SessionCue.Explosion: Play(_sounds.explosion, level); break;
                case SessionCue.TargetDestroyed: Play(_sounds.targetDestroyed, level); break;
                case SessionCue.Targeted: Play(_sounds.targeted, level); break;
                case SessionCue.MissileComing: Play(_sounds.missileComing, level); break;
                case SessionCue.Dodged: Play(_sounds.dodged, level); break;
                case SessionCue.AircraftHit: Play(_sounds.aircraftHit, level); break;
                case SessionCue.FightersComing: Play(_sounds.fightersComing, level); break;
                case SessionCue.FlyBy: Play(_sounds.flyBy, level); break;
                case SessionCue.SkyClear: Play(_sounds.skyClear, level); break;
                case SessionCue.Radio: Play(OfStory("", "Radio"), level); break;
                case SessionCue.Vanished: Play(OfStory("", "Vanished"), level); break;
                case SessionCue.Photo: Play(OfStory("", "Photo"), level); break;
                case SessionCue.Signal: Play(OfStory("", "Signal"), level); break;
                case SessionCue.ParcelLanded: Play(_sounds.touchdown, level); break;
                // "Pull up" has its own call, which repeats as long as it is true.
                case SessionCue.Warning when ((Warning)(int)e.value & Warning.PullUp) == 0: Play(_sounds.caution); break;
            }
        }

        private void Play(AudioClip clip, float level = 1)
        {
            if (clip != null)
            {
                _moments.PlayOneShot(clip, level);
            }
        }

        // The screenplay writes calm, and the file is called SongCalm.
        private AudioClip OfStory(string family, string name)
            => !string.IsNullOrEmpty(name) && _ofStory.TryGetValue(family + char.ToUpperInvariant(name[0]) + name.Substring(1), out AudioClip clip) ? clip : null;

        private static AudioSource AddSource(string name, Transform parent, AudioClip loop)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.dopplerLevel = 0;
            source.clip = loop;
            source.loop = loop != null;
            source.volume = loop != null ? 0 : 1;
            return source;
        }
    }
}
