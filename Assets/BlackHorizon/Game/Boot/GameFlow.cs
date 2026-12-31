using System;
using BlackHorizon.Cameras;
using BlackHorizon.Controls;
using BlackHorizon.Game.Controls;
using BlackHorizon.Game.Performance;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using UnityEngine;

namespace BlackHorizon.Game.Boot
{
    internal enum GameScreen
    {
        Loading,
        Menu,
        FreeFlight,
        Settings,
        Record,
        /// <summary>The story, and everything one can look up in it.</summary>
        Book,
        Credits,
        Flight,
        /// <summary>A page of the story over the picture.</summary>
        Scene,
        Paused,
        Landed,
        Lost,
        Arranging,
    }

    /// <summary>
    /// What the player sees and what happens next: from the menu into a flight, to its result, and back, or into the story, which then says
    /// itself what comes next. Knows nothing about how the screens look; <see cref="UI.GameMenus"/> and <see cref="Telling.StoryScreens"/>
    /// show what is open and call the methods here.
    /// </summary>
    internal sealed class GameFlow
    {
        private const float SecondsToLandingReport = 1.1f;

        private readonly FlightSession _session;
        private readonly Profile _profile;
        private readonly PictureQuality _picture;
        private readonly TextFile _texts;
        private readonly Campaign _story;
        private PageKind _page;
        private bool _settingsFromPause;
        private float _secondsToReport;
        private FlightPlan _plan = new FlightPlan { start = StartPoint.Runway, hour = 17, weather = WeatherKind.Clear };

        public GameFlow(FlightSession session, Campaign story, Profile profile, PictureQuality picture, TextFile texts)
        {
            _session = session;
            _story = story;
            _profile = profile;
            _picture = picture;
            _texts = texts;
            _session.Difficulty = Settings.difficulty;
            _story.Saved += Save;
            _story.Narration.GoesOn = Settings.storyGoesOn;
        }

        /// <summary>The screen changed, or its content did.</summary>
        public event Action ScreenChanged;
        public event Action<TextTable> LanguageChanged;
        /// <summary>A short message that fades by itself; the argument is the key of its text.</summary>
        public event Action<string> Noticed;

        public GameScreen Screen { get; private set; } = GameScreen.Loading;
        public bool Flying => Screen == GameScreen.Flight;
        /// <summary>The aircraft stands still behind a menu, circled by the camera.</summary>
        public bool InMenu => Screen <= GameScreen.Credits && !(Screen == GameScreen.Settings && _settingsFromPause);
        /// <summary>The flight being prepared or flown.</summary>
        public FlightPlan Plan => _plan;
        public FlightSession Session => _session;
        public Campaign Story => _story;
        /// <summary>A story is being told, whether one sees a page of it, a flight, or the pause card in front of them.</summary>
        public bool Telling => _story.Page != PageKind.None;
        /// <summary>The same without a menu in front of it.</summary>
        public bool Reading => Telling && (Flying || Screen == GameScreen.Scene);
        /// <summary>Every text in the language of the player.</summary>
        public TextTable Texts { get; private set; } = TextTable.None;
        public GameSettings Settings => _profile.Settings;
        public PilotLog Log => _profile.Log;

        // --- Menu --------------------------------------------------------------------------------------------------------------

        /// <summary>Puts the aircraft on the runway while the game is still loading.</summary>
        public void OpenBackdrop()
        {
            ShowStart();
            FrameAircraft();
        }

        public void OpenMenu() => ComeBack(GameScreen.Menu);

        public void Open(GameScreen screen)
        {
            _settingsFromPause = Screen == GameScreen.Paused;
            Show(screen);
        }

        public void Back()
        {
            Save();
            if (_settingsFromPause)
            {
                _settingsFromPause = false;
                Show(GameScreen.Paused);
            }
            else
            {
                OpenMenu();
            }
        }

        public void Prepare(StartPoint start)
        {
            _plan.start = start;
            ShowStart();
            FrameAircraft();
        }

        public void Prepare(double hour, WeatherKind weather)
        {
            _plan.hour = hour;
            _plan.weather = weather;
            _session.SetConditions(hour, weather);
        }

        // --- Flight ------------------------------------------------------------------------------------------------------------

        /// <summary>The guided flight: from the runway into the evening sun and back.</summary>
        public void FlyLesson()
        {
            _plan = new FlightPlan { start = StartPoint.Runway, hour = 17, weather = WeatherKind.Clear };
            Fly(true);
        }

        public void Fly() => Fly(false);

        public void Pause()
        {
            _session.SetPaused(true);
            Save();
            Show(GameScreen.Paused);
        }

        public void Resume()
        {
            _session.SetPaused(Stands(_page));
            Show(_page == PageKind.None || _page == PageKind.Flight ? GameScreen.Flight : GameScreen.Scene);
        }

        public void FlyAgain()
        {
            _secondsToReport = 0;
            _session.Restart();
            Show(GameScreen.Flight);
        }

        public void Arrange()
        {
            _session.Controls.Touch.BeginEditing();
            Show(GameScreen.Arranging);
        }

        public void ResetArrangement() => _session.Controls.Touch.ResetPlacements();

        public void FinishArranging()
        {
            _session.Controls.Touch.EndEditing();
            Pause();
        }

        /// <summary>A key or a button of a game controller.</summary>
        public void Command(KeyCommand command)
        {
            if (Flying)
            {
                switch (command)
                {
                    case KeyCommand.Gear: _session.ToggleGear(); break;
                    case KeyCommand.View: _session.NextView(); break;
                    case KeyCommand.Recentre: _session.Controls.Gyro.Recentre(); break;
                    case KeyCommand.Pause: Pause(); break;
                    case KeyCommand.Missile: _session.Use(ControlCommand.LaunchMissile); break;
                    case KeyCommand.Flares: _session.Use(ControlCommand.DropFlares); break;
                }
            }
            else if (command == KeyCommand.Pause)
            {
                switch (Screen)
                {
                    case GameScreen.Scene: Pause(); break;
                    case GameScreen.Paused: Resume(); break;
                    case GameScreen.Arranging: FinishArranging(); break;
                    case GameScreen.FreeFlight: case GameScreen.Settings: case GameScreen.Record: case GameScreen.Book: case GameScreen.Credits: Back(); break;
                }
            }
        }

        public void React(in SessionEvent e)
        {
            switch (e.cue)
            {
                case SessionCue.PauseRequested when Flying: Pause(); break;
                case SessionCue.Landed when !Telling: _secondsToReport = SecondsToLandingReport; break;
                case SessionCue.GuideStep when (GuideStep)(int)e.value == GuideStep.Finished:
                    Settings.firstFlightDone = true;
                    Save();
                    break;
            }
        }

        /// <summary>Call once per frame.</summary>
        public void Update(float dt)
        {
            // In the story a flight does not end with a card: it says itself what comes of it.
            if (!Flying || Telling)
            {
                return;
            }

            if (_session.Lost)
            {
                _secondsToReport = 0;
                // The session knows when there was time enough to see what happened.
                if (_session.Over)
                {
                    Save();
                    Show(GameScreen.Lost);
                }
            }
            else if (_secondsToReport > 0)
            {
                _secondsToReport -= dt;
                if (_secondsToReport <= 0)
                {
                    _session.SetPaused(true);
                    Save();
                    Show(GameScreen.Landed);
                }
            }
        }

        // --- The story ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lets the story go on, unless a menu lies in front of it. Call it once per frame, right after the session. When a page of another kind
        /// comes, the screen changes with it.
        /// </summary>
        public void Tell(float dt)
        {
            if (!Telling || Reading)
            {
                _story.Update(dt);
            }

            PageKind page = _story.Page;
            if (page == _page)
            {
                return;
            }

            _page = page;
            if (page == PageKind.None)
            {
                ComeBack(GameScreen.Book);
                return;
            }

            _session.SetPaused(Stands(page));
            _session.HudVisible = page == PageKind.Flight;
            Show(page == PageKind.Flight ? GameScreen.Flight : GameScreen.Scene);
        }

        /// <summary>These pages cover the picture, so nothing has to move behind them.</summary>
        public static bool Covers(PageKind page) => page == PageKind.Title || page == PageKind.Card || page == PageKind.Report || page == PageKind.Fate || page == PageKind.End;

        /// <summary>A scene in which nothing has to be decided or flown: whoever knows it may leave it out.</summary>
        public bool MayHurry => _page == PageKind.Talk || _page == PageKind.Card || _page == PageKind.Meet || _page == PageKind.Learn || _page == PageKind.Watch;

        /// <summary>From the pause card straight to the next decision, flight or chapter.</summary>
        public void Hurry()
        {
            Resume();
            _story.Hurry();
        }

        /// <summary>The player closes the book. The story stays where this scene or flight began.</summary>
        public void LeaveStory() => _story.Leave();

        public void LetStoryGoOn(bool byItself)
        {
            Settings.storyGoesOn = _story.Narration.GoesOn = byItself;
            Save();
        }

        // Nothing flies on by itself into a mountain while somebody reads. A lost aircraft may fall.
        private bool Stands(PageKind page) => Covers(page) || (page == PageKind.Failed && !_session.Lost);

        // --- Settings ----------------------------------------------------------------------------------------------------------

        /// <summary>Call after changing <see cref="Settings"/>.</summary>
        public void ApplySettings()
        {
            Settings.Sanitise();
            _session.Difficulty = Settings.difficulty;
            _session.SettingsChanged();
            _picture.Apply();
        }

        public void ChooseScheme(ControlScheme scheme)
        {
            if (scheme == ControlScheme.Gyroscope && !DeviceInput.CanTilt)
            {
                Noticed?.Invoke("hint.noTilt");
                scheme = ControlScheme.VirtualStick;
            }

            Settings.controls.scheme = scheme;
            ApplySettings();
        }

        public void ChooseLanguage(LanguageChoice choice)
        {
            Settings.language = choice;
            Texts = new TextTable(_texts, TextTable.Choose(choice, Application.systemLanguage.ToString()));
            _session.Texts = _story.Texts = Texts;
            LanguageChanged?.Invoke(Texts);
        }

        public void Save()
        {
            if (!_profile.Save())
            {
                Noticed?.Invoke("hint.notSaved");
            }
        }

        public void Notice(string key) => Noticed?.Invoke(key);

        // --- Helpers -----------------------------------------------------------------------------------------------------------

        private void Fly(bool guided)
        {
            if (Settings.controls.scheme == ControlScheme.Gyroscope && !DeviceInput.CanTilt)
            {
                ChooseScheme(ControlScheme.Gyroscope);
            }

            _secondsToReport = 0;
            _plan.guided = guided;
            _session.Begin(_plan);
            _session.Camera.SetMode(CameraMode.Chase);
            _session.HudVisible = true;
            Show(GameScreen.Flight);
        }

        // To a menu before the standing aircraft, with nothing left of the last flight.
        private void ComeBack(GameScreen screen)
        {
            Save();
            _settingsFromPause = false;
            _secondsToReport = 0;
            _plan.start = StartPoint.Runway;
            ShowStart();
            Show(screen);
        }

        // The standing aircraft, or the place in the air where the flight will start.
        private void ShowStart()
        {
            _plan.guided = false;
            _session.Begin(_plan);
            _session.Camera.SetMode(CameraMode.Orbit);
            _session.SetPaused(true);
        }

        private void Show(GameScreen screen)
        {
            Screen = screen;
            // In flight and while somebody tells a story the screen stays on without being touched.
            UnityEngine.Device.Screen.sleepTimeout = Flying || screen == GameScreen.Scene ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            if (InMenu)
            {
                FrameAircraft();
            }

            ScreenChanged?.Invoke();
        }

        // Keeps the aircraft in the part of the picture that no menu covers.
        private void FrameAircraft()
        {
            bool panel = Screen != GameScreen.Menu && Screen != GameScreen.Loading;
            OrbitCamera orbit = _session.Camera.Orbit;
            orbit.Distance = panel ? 25 : 17;
            orbit.Elevation = _plan.start == StartPoint.Runway || !panel ? 0.13 : 0.22;
            orbit.Aside = panel ? 0.42 : 0.2;
        }
    }
}
