using System;
using BlackHorizon.Controls;
using BlackHorizon.Game.Audio;
using BlackHorizon.Game.Boot;
using BlackHorizon.Game.Data;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Telling
{
    /// <summary>
    /// The story on the screen: films and people behind the pages, what is said and wanted in flight, voices and music. What happens is decided by
    /// <see cref="Campaign"/>. This only shows its pages, lets them be heard, and says when the player wants to go on.
    /// </summary>
    internal sealed class StoryScreens : IDisposable
    {
        /// <summary>
        /// Everything is laid out for a phone that is so many units high, and grows with the screen, but less than that: a tablet is not held
        /// further away.
        /// </summary>
        private const float Height = 400;
        private const float SmallestScale = 0.83f;
        private const float LargestScale = 1.5f;
        /// <summary>The first pictures under a page that covers everything are still drawn, because the page takes one to appear.</summary>
        private const int Appearing = 2;

        private readonly GameFlow _flow;
        private readonly SoundscapePlayer _sound;
        private readonly VoiceLibrary _voices;
        private readonly FilmPlayer _films;
        private readonly PortraitStage _people;
        private readonly PageView _pages;
        private readonly FlightWords _words;
        private readonly SightFrame _frame = new SightFrame();
        private readonly VisualElement _telling;
        private readonly VisualElement _darkness;
        private readonly VisualElement _bar;
        private readonly Button _auto;
        private readonly Label _news;
        private StoryPage _page = new StoryPage();
        private int _revision = -1;
        private int _voice;
        private int _covered;
        private FilmPlace _place;

        /// <param name="holder">The object that carries the players of the films.</param>
        public StoryScreens(VisualElement document, GameFlow flow, StorySet content, PortraitLibrary faces, SoundscapePlayer sound, GameObject holder)
        {
            _flow = flow;
            _sound = sound;
            _voices = new VoiceLibrary(content);
            _telling = document.Q("telling");
            _films = new FilmPlayer(content, holder, _telling.Q("films"), sound.Film);
            _telling.Q("sight").Add(_frame);
            VisualElement people = _telling.Q("people");
            people.Add(Make.Fill(new Shade(true, (0, 0), (0.3f, 0), (0.66f, 0.55f), (0.96f, 0.9f), (1, 0.9f)), "people-shade"));
            _people = new PortraitStage(people, faces);
            _darkness = _telling.Q("darkness");
            _pages = new PageView(_telling.Q("page"), flow, faces, content.map);
            _words = new FlightWords(_telling.Q("wish-place"), _telling.Q("radio-place"), _telling.Q("asked-place"), flow, faces);
            _news = _telling.Q<Label>("news");
            _bar = _telling.Q("scene-bar");
            _auto = _bar.Q<Button>("story-auto");
            _auto.Insert(0, Facet.Arrow("auto-arrow"));
            _auto.clicked += () => flow.LetStoryGoOn(!flow.Settings.storyGoesOn);
            _bar.Q<Button>("story-menu").clicked += flow.Pause;
            flow.LanguageChanged += OnLanguageChanged;
            flow.ScreenChanged += OnScreenChanged;
            OnScreenChanged();
        }

        /// <summary>Nothing can be seen of the live picture, so it does not have to be drawn.</summary>
        public bool Covered => _flow.Telling && (_films.Full || _covered > Appearing);

        /// <summary>A page lies over the picture: nothing is heard of the aircraft.</summary>
        public bool InScene => _flow.Telling && !_flow.Flying;

        public void SetLayout(in ScreenLayout screen)
        {
            float scale = Mathf.Clamp((float)screen.height / Height, SmallestScale, LargestScale);
            var size = new Vector2((float)screen.width / scale, (float)screen.height / scale);
            _telling.style.width = size.x;
            _telling.style.height = size.y;
            _telling.style.scale = new Scale(new Vector2(scale, scale));
            float right = (float)screen.insetRight / scale, top = (float)screen.insetTop / scale;
            _bar.style.right = right + 6;
            _bar.style.top = top;
            _news.style.right = right + 0.03f * size.x;
            _news.style.top = top + 0.19f * size.y;
            _pages.Place(size, screen, scale);
            _words.Place(size, scale);
            _frame.Place(size.y);
        }

        /// <summary>Call once per frame, after the story has gone on.</summary>
        public void Update(float dt)
        {
            Campaign story = _flow.Story;
            if (_page.kind != (int)story.Page || _revision != story.Revision)
            {
                Turn(story.Show());
            }

            var kind = (PageKind)_page.kind;
            Narration told = story.Narration;
            told.Waits = _voices.Expect(_page.voices);
            Speak(told);
            char lips = told.Lips;
            // Whoever is introduced makes the picture stand still.
            _films.Held = _flow.Telling && (!_flow.Reading || kind == PageKind.Meet);
            _films.Update(dt);
            if (_films.Air != "")
            {
                _sound.Air = _films.Air ?? _page.air;
            }

            _covered = GameFlow.Covers(kind) ? _covered + 1 : 0;
            if (kind == PageKind.None)
            {
                return;
            }

            _people.Update(dt, lips);
            _pages.Update(dt, told.Letters, (float)story.ShareToChoose, lips);
            if (kind == PageKind.Flight)
            {
                _words.Update(dt, lips);
                _frame.Update(dt);
            }

            _darkness.style.opacity = kind == PageKind.Flight ? (float)_flow.Session.Story.Dark : 0;
            Arrange(_films.Place);
            _auto.EnableInClassList("on", _flow.Settings.storyGoesOn);
            if (kind == PageKind.Watch && _flow.Reading && _films.Over)
            {
                story.Next();
            }
        }

        public void Dispose() => _films.Dispose();

        private void OnLanguageChanged(TextTable texts)
        {
            _voices.Use(texts.Language);
            _flow.Story.Voices = _voices.Voices;
        }

        private void OnScreenChanged()
        {
            Make.Show(_telling, _flow.Telling && _flow.Screen != GameScreen.Arranging);
            Make.Show(_bar, _flow.Screen == GameScreen.Scene);
        }

        // The page looks different, or it is another one. The sounds on it are only told once.
        private void Turn(StoryPage p)
        {
            _page = p;
            _revision = _flow.Story.Revision;
            _sound.Song = p.music;
            Array.ForEach(p.sounds, _sound.Page);
            if (p.news.Length > 0)
            {
                _news.text = p.news;
            }

            _news.EnableInClassList("news-shown", p.news.Length > 0);
            _people.Show(p.stage);
            _films.Show(p.picture);
            _films.Expect(p.ahead);
            var kind = (PageKind)p.kind;
            bool flying = kind == PageKind.Flight;
            // In flight nothing covers the picture, except when somebody is introduced.
            _pages.Show(p, !flying ? kind : p.last ? PageKind.Meet : PageKind.None);
            if (flying)
            {
                _words.Show(p);
                _frame.Show((MissionSight)p.sight);
            }
            else
            {
                _words.Clear();
                _frame.PutAway();
            }

            _telling.EnableInClassList("with-people", kind == PageKind.Talk || kind == PageKind.Choice || kind == PageKind.Brief || kind == PageKind.Failed);
            _bar.EnableInClassList("on-paper", kind == PageKind.Title);
        }

        // The core says who is to be heard, and from which moment on. After a menu that is in the middle of a line.
        private void Speak(Narration told)
        {
            int number = _flow.Reading ? told.Number : 0;
            if (number == _voice)
            {
                return;
            }

            _sound.Hush();
            if (number == 0)
            {
                _voice = 0;
            }
            else if (_voices.Find(told.Says, out AudioClip clip, out double from, out double seconds))
            {
                _voice = number;
                _sound.Say(clip, from + told.Heard, seconds - told.Heard);
            }
        }

        private void Arrange(FilmPlace place)
        {
            if (place != _place)
            {
                _place = place;
                _telling.EnableInClassList("film-alone", place == FilmPlace.Alone);
            }
        }
    }
}
