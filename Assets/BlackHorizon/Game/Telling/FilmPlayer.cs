using System;
using System.Collections.Generic;
using BlackHorizon.Game.Data;
using BlackHorizon.Story;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace BlackHorizon.Game.Telling
{
    /// <summary>What a page has to leave room for.</summary>
    internal enum FilmPlace
    {
        None,
        /// <summary>A place with nobody in it: whoever speaks stands in front of it.</summary>
        Behind,
        /// <summary>A film that tells something itself: nobody stands in front of it, and the words lie under it as in a cinema.</summary>
        Alone,
    }

    /// <summary>
    /// The films of the story: moving pictures between the live view and the words. Every film has a beginning and then a part that goes round
    /// and round, so that people can go on talking over it for as long as they like. A film that is missing, or cannot be played, only leaves
    /// the live view.
    /// </summary>
    internal sealed class FilmPlayer : IDisposable
    {
        /// <summary>Seconds in which a film has to begin. After that the story goes on without it.</summary>
        private const float Patience = 5;
        /// <summary>What one still sees of the round before the story goes on.</summary>
        private const float After = 0.8f;
        private const float FadeSeconds = 0.35f;
        /// <summary>A film that does not move for so long has been stopped by something, such as a look at another app.</summary>
        private const float Asleep = 0.5f;
        /// <summary>A screen that is less wide than this shows all of a film, with bars above and below. A phone is filled by it.</summary>
        private const float WideEnough = 1.75f;

        private readonly Dictionary<string, (Film film, VideoClip clip)> _films = new Dictionary<string, (Film, VideoClip)>(StringComparer.Ordinal);
        private readonly Action<string, float> _play;
        private readonly Reel[] _reels;
        private readonly double _rate;
        private int _top;
        private Film _film;
        private string _ahead = "";
        private float _age;
        private float _seen;
        private float _still;
        private double _heard = -1;
        private bool _held;

        /// <param name="holder">The object that carries the players.</param>
        /// <param name="box">Where the films are to be seen.</param>
        /// <param name="play">Lets a sound be heard, with its name and its loudness. The films themselves are silent.</param>
        public FilmPlayer(StorySet content, GameObject holder, VisualElement box, Action<string, float> play)
        {
            var index = JsonUtility.FromJson<FilmIndex>(content.films.text);
            foreach (Film film in index.films)
            {
                VideoClip clip = Array.Find(content.clips, c => c != null && c.name == film.name);
                if (clip != null)
                {
                    _films[film.name] = (film, clip);
                }
            }

            _play = play;
            _rate = index.rate;
            // Two of them, so that one film can fade into the next.
            _reels = new[] { new Reel(holder, box, index), new Reel(holder, box, index) };
            box.RegisterCallback<GeometryChangedEvent>(e => Array.ForEach(_reels, r => r.Fit(e.newRect.width >= WideEnough * e.newRect.height)));
        }

        /// <summary>The film that is to be seen, even if it is still on its way.</summary>
        public string Name => _film?.name ?? "";
        /// <summary>What the place sounds like, or null where there is no film. Empty: what was to be heard before goes on.</summary>
        public string Air => _film?.air;
        /// <summary>Nothing can be seen of it yet, but it will come.</summary>
        public bool OnItsWay => _film != null && _seen <= 0 && _age <= Patience;
        /// <summary>Nothing of the live view can be seen any more.</summary>
        public bool Full => _film != null && _seen > FadeSeconds + 0.05f;
        public FilmPlace Place => _film == null || (_seen <= 0 && _age > Patience) ? FilmPlace.None : _film.stage ? FilmPlace.Behind : FilmPlace.Alone;

        /// <summary>The film has told what it has to tell, or there is nothing to wait for.</summary>
        public bool Over => _film == null || (_seen <= 0 ? _age > Patience : _age >= (_film.loop > 0 ? Math.Min(_film.seconds, _film.loop + After) : _film.seconds));

        /// <summary>The picture stands still, because somebody is introduced or a menu is open.</summary>
        public bool Held
        {
            set
            {
                if (_held != value)
                {
                    _held = value;
                    if (value)
                    {
                        Now.Player.Pause();
                    }
                    else if (_seen > 0)
                    {
                        Now.Player.Play();
                    }
                }
            }
        }

        private Reel Now => _reels[_top];
        private Reel Other => _reels[1 - _top];

        /// <summary>What is to be seen from now on, or nothing. The same film simply goes on, and the last one stays until the new one is there.</summary>
        public void Show(string name)
        {
            name = _films.ContainsKey(name) ? name : "";
            if (name == Name)
            {
                return;
            }

            // Nobody has seen anything yet of a film that is still on its way, so the new one takes its place.
            bool instead = _film != null && _seen <= 0;
            _film = name.Length > 0 ? _films[name].film : null;
            _age = _seen = _still = 0;
            _heard = -1;
            if (_film != null)
            {
                _top = instead ? _top : 1 - _top;
                Now.Load(name, _films[name].clip);
                Now.Screen.BringToFront();
            }
        }

        /// <summary>Films that may come next. The first of them is made ready, as soon as there is a player for it.</summary>
        public void Expect(string[] names) => _ahead = Array.Find(names, n => _films.ContainsKey(n) && n != Name) ?? "";

        /// <summary>Call once per frame.</summary>
        public void Update(float dt)
        {
            bool there = _film != null && _seen > 0;
            Now.Fade(there ? dt : -dt, FadeSeconds);
            if (!there || Now.Full)
            {
                // The last film stays under the new one until that covers it.
                if (_film == null || there)
                {
                    Other.Fade(there ? -FadeSeconds : -dt, FadeSeconds);
                }

                if (Other.Gone && _ahead.Length > 0 && _ahead != Name)
                {
                    Other.Load(_ahead, _films[_ahead].clip);
                }
            }

            if (_film == null || _held)
            {
                return;
            }

            _age += dt;
            if (Now.Lost)
            {
                _film = null;
            }
            else if (!there)
            {
                Begin();
            }
            else
            {
                _seen += dt;
                Hear(Now.Player.time);
                Round(dt);
            }
        }

        public void Dispose() => Array.ForEach(_reels, r => r.Dispose());

        // It moves: from now on it can be seen.
        private void Begin()
        {
            if (Now.Player.isPlaying && Now.Player.frame >= 1)
            {
                _seen = float.Epsilon;
                _age = (float)Now.Player.time;
            }
            else if (Now.Player.isPrepared && !Now.Player.isPlaying)
            {
                Now.Player.Play();
            }
        }

        // Back to where it goes round, once its last picture has been there as long as any other: into the middle of a picture, so that no rounding
        // shows the one before.
        private void Round(float dt)
        {
            VideoPlayer player = Now.Player;
            bool last = player.frame >= (long)player.frameCount - 1;
            _still = last || Now.Ended || !player.isPlaying ? _still + dt : 0;
            if (Now.Seeking ? _still > Asleep : Now.Ended || _still > (last ? 1 / _rate : Asleep))
            {
                _still = 0;
                if (last || Now.Ended)
                {
                    Now.Seek(_film.loop + 0.4 / _rate);
                }

                player.Play();
            }
        }

        // Everything between the last moment and this one. When the film has gone round, that is its end and the beginning of the part that goes round.
        private void Hear(double now)
        {
            double before = _heard;
            _heard = now;
            foreach (FilmSound sound in _film.sounds)
            {
                if (now >= before ? sound.at > before && sound.at <= now : sound.at > before || (sound.at >= _film.loop && sound.at <= now))
                {
                    _play(sound.name, (float)sound.loud);
                }
            }
        }

        /// <summary>A film, the picture it is drawn into, and the part of the screen that shows it.</summary>
        private sealed class Reel : IDisposable
        {
            private readonly RenderTexture _picture;
            private string _name = "";
            private float _opacity;

            public Reel(GameObject holder, VisualElement box, FilmIndex index)
            {
                _picture = new RenderTexture(index.wide, index.high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Film", hideFlags = HideFlags.HideAndDontSave };
                _picture.Create();
                Player = holder.AddComponent<VideoPlayer>();
                Player.playOnAwake = false;
                Player.source = VideoSource.VideoClip;
                Player.audioOutputMode = VideoAudioOutputMode.None;
                Player.renderMode = VideoRenderMode.RenderTexture;
                Player.targetTexture = _picture;
                Player.aspectRatio = VideoAspectRatio.Stretch;
                Player.isLooping = false;
                Player.waitForFirstFrame = true;
                Player.skipOnDrop = true;
                Player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                Player.seekCompleted += _ => Seeking = false;
                Player.loopPointReached += _ => Ended = true;
                Player.errorReceived += (_, message) =>
                {
                    Debug.LogWarning($"The film {_name} cannot be played: {message}");
                    Lost = true;
                };

                Screen = new VisualElement { pickingMode = PickingMode.Ignore };
                Screen.AddToClassList("film");
                Screen.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(_picture));
                Screen.style.display = DisplayStyle.None;
                box.Add(Screen);
            }

            public VideoPlayer Player { get; }
            public VisualElement Screen { get; }
            public bool Lost { get; private set; }
            public bool Seeking { get; private set; }
            /// <summary>It has come to its end, and stands still.</summary>
            public bool Ended { get; private set; }
            public bool Full => _opacity >= 1;
            public bool Gone => _opacity <= 0;

            /// <summary>Makes a film ready. Does nothing if it is.</summary>
            public void Load(string name, VideoClip clip)
            {
                if (_name != name)
                {
                    Rest();
                    _name = name;
                    Player.clip = clip;
                    Player.Prepare();
                }
            }

            public void Seek(double seconds)
            {
                Seeking = true;
                Ended = false;
                Player.time = seconds;
            }

            /// <param name="step">Seconds towards being there, or less than 0 towards being gone.</param>
            public void Fade(float step, float seconds)
            {
                float opacity = Mathf.Clamp01(_opacity + step / seconds);
                if (opacity == _opacity)
                {
                    return;
                }

                _opacity = opacity;
                Screen.style.opacity = opacity;
                Screen.style.display = opacity > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (opacity <= 0)
                {
                    Rest();
                }
            }

            public void Fit(bool fill)
            {
                Screen.style.backgroundSize = new BackgroundSize(fill ? BackgroundSizeType.Cover : BackgroundSizeType.Contain);
                Screen.style.backgroundPositionY = new BackgroundPosition(fill ? BackgroundPositionKeyword.Center : BackgroundPositionKeyword.Top, fill ? 0 : Length.Percent(40));
            }

            public void Dispose()
            {
                Player.targetTexture = null;
                Object.Destroy(_picture);
            }

            // What cannot be seen does not have to move either.
            private void Rest()
            {
                Player.Stop();
                Player.clip = null;
                _name = "";
                Lost = Seeking = Ended = false;
                _opacity = 0;
                Screen.style.display = DisplayStyle.None;
            }
        }
    }
}
