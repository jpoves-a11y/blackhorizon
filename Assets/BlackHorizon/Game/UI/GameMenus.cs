using System;
using System.Collections.Generic;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Boot;
using BlackHorizon.Game.Controls;
using BlackHorizon.Game.Telling;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.UI
{
    /// <summary>
    /// Shows the open screen of <see cref="GameFlow"/> over the picture: main menu, panels, pause and results, and in flight the lesson.
    /// Layout and look are in Interface.uxml and Interface.uss. The flight display is not here; the core draws it as lines. The pages of the
    /// story are not here either; see <see cref="StoryScreens"/>.
    /// </summary>
    internal sealed class GameMenus
    {
        private const float HintSeconds = 4.2f;

        private readonly GameFlow _flow;
        private readonly LiveTexts _texts;
        private readonly VisualElement _root;
        private readonly VisualElement _shade;
        private readonly VisualElement _safe;
        private readonly VisualElement _languageSwitch;
        private readonly VisualElement _cardPlace;
        private readonly Label _lesson;
        private readonly VisualElement _lessonPlace;
        private readonly Label _hint;
        private readonly Button _first;
        private readonly Label _standing;
        private readonly StoryBookPanel _book;
        private readonly Dictionary<GameScreen, VisualElement> _screens = new Dictionary<GameScreen, VisualElement>();
        private readonly List<Action> _refresh = new List<Action>();
        private ScreenLayout _screen;
        private float _hintUntil;

        public GameMenus(VisualElement document, GameFlow flow, PortraitLibrary faces, Texture2D map)
        {
            _flow = flow;
            _root = document.Q("interface");
            _texts = new LiveTexts(_root);
            _shade = _root.Q("shade");
            _safe = _root.Q("safe");
            _languageSwitch = _root.Q("language-switch");
            _cardPlace = _root.Q("card-place");
            _lesson = _root.Q<Label>("lesson");
            _lessonPlace = _root.Q("lesson-place");
            _hint = _root.Q<Label>("hint");
            _first = _root.Q<Button>("go-first");
            _standing = _root.Q<Label>("standing");
            _book = new StoryBookPanel(_root.Q("book"), flow, faces, map);

            _screens.Add(GameScreen.Loading, _root.Q("loading"));
            _screens.Add(GameScreen.Menu, _root.Q("menu"));
            _screens.Add(GameScreen.FreeFlight, _root.Q("free"));
            _screens.Add(GameScreen.Settings, _root.Q("settings"));
            _screens.Add(GameScreen.Record, _root.Q("record"));
            _screens.Add(GameScreen.Book, _root.Q("book"));
            _screens.Add(GameScreen.Credits, _root.Q("credits"));
            _screens.Add(GameScreen.Arranging, _root.Q("arrange-place"));

            BuildMenu();
            BuildFreeFlight();
            BuildSettings();
            _root.Query<Button>(className: "back").ForEach(b => b.clicked += flow.Back);
            _root.Q<Button>("arrange-reset").clicked += flow.ResetArrangement;
            _root.Q<Button>("arrange-done").clicked += flow.FinishArranging;
            _shade.generateVisualContent += DrawShade;
            _root.RegisterCallback<NavigationMoveEvent>(_ => _root.AddToClassList("by-keys"), TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerDownEvent>(_ => _root.RemoveFromClassList("by-keys"), TrickleDown.TrickleDown);

            flow.LanguageChanged += OnLanguageChanged;
            flow.ScreenChanged += OnScreenChanged;
            flow.Noticed += ShowHint;
            OnScreenChanged();
        }

        /// <summary>True where a part of the menus that reacts to fingers covers the game. In points from the bottom left.</summary>
        public bool Covers(Vector2 point) => _root.panel.Pick(new Vector2(point.x, _root.layout.height - point.y)) != null;

        /// <summary>Keeps everything clear of the notch, the rounded corners and the home indicator.</summary>
        public void SetLayout(in ScreenLayout screen)
        {
            _screen = screen;
            _safe.style.left = (float)screen.insetLeft;
            _safe.style.right = (float)screen.insetRight;
            _safe.style.top = (float)screen.insetTop;
            _safe.style.bottom = (float)screen.insetBottom;
            float left = 20 + (float)screen.insetLeft, top = 8 + (float)screen.insetTop, bottom = (float)screen.insetBottom;
            _root.Query(className: "panel").ForEach(panel =>
            {
                panel.style.paddingLeft = left;
                panel.style.paddingTop = top;
                panel.style.paddingBottom = bottom;
            });
        }

        /// <summary>Share of the world that is ready, while the loading screen is up.</summary>
        public void ShowProgress(float share) => _root.Q("progress").style.width = Length.Percent(100 * share);

        /// <summary>Call once per frame.</summary>
        public void Update()
        {
            FlightGuide guide = _flow.Session.Guide;
            bool lesson = _flow.Flying && !string.IsNullOrEmpty(guide.Message);
            if (lesson)
            {
                _lesson.text = guide.Message;
                // Between the controls for the two thumbs.
                FreeSpace free = _flow.Session.Free;
                _lessonPlace.style.left = (float)(free.messageLeft - _screen.Left);
                _lessonPlace.style.right = (float)(_screen.Right - free.messageRight);
                _lessonPlace.style.bottom = (float)(free.messageBottom - _screen.Bottom);
            }

            _lesson.EnableInClassList("shown", lesson);
            _hint.EnableInClassList("shown", Time.unscaledTime < _hintUntil);
        }

        // --- Screens -------------------------------------------------------------------------------------------------------------

        private void OnScreenChanged()
        {
            GameScreen screen = _flow.Screen;
            bool card = true;
            switch (screen)
            {
                case GameScreen.Paused: ShowPause(); break;
                case GameScreen.Landed: ShowLanding(); break;
                case GameScreen.Lost: ShowLoss(); break;
                default: card = false; break;
            }

            if (screen == GameScreen.Record)
            {
                ShowRecord();
            }
            else if (screen == GameScreen.Book)
            {
                _book.Open();
            }

            foreach (KeyValuePair<GameScreen, VisualElement> s in _screens)
            {
                Show(s.Value, s.Key == screen);
            }

            Show(_cardPlace, card);
            Show(_shade, _flow.InMenu);
            Show(_languageSwitch, screen == GameScreen.Menu);
            Refresh();

            // Where a keyboard or a game controller starts.
            VisualElement open = card ? _cardPlace : _screens.TryGetValue(screen, out VisualElement e) ? e : null;
            (open?.Q<Button>(className: "lead") ?? open?.Q<Button>())?.Focus();
        }

        private void OnLanguageChanged(TextTable table)
        {
            _texts.Use(table);
            Refresh();
            if (_flow.Screen == GameScreen.Book)
            {
                _book.Refresh();
            }
        }

        private void Refresh()
        {
            _first.text = _texts[_flow.Settings.firstFlightDone ? "menu.again" : "menu.first"];
            if (_flow.Screen == GameScreen.Menu)
            {
                _standing.text = _book.Standing;
                Show(_standing, _standing.text.Length > 0);
            }

            foreach (Action refresh in _refresh)
            {
                refresh();
            }
        }

        private void ShowHint(string key)
        {
            _hint.text = _texts[key];
            _hintUntil = Time.unscaledTime + HintSeconds;
        }

        private void BuildMenu()
        {
            _root.Q<Button>("go-story").clicked += () => _flow.Open(GameScreen.Book);
            _first.clicked += _flow.FlyLesson;
            _root.Q<Button>("go-free").clicked += () => _flow.Open(GameScreen.FreeFlight);
            _root.Q<Button>("go-record").clicked += () => _flow.Open(GameScreen.Record);
            _root.Q<Button>("go-settings").clicked += () => _flow.Open(GameScreen.Settings);
            _root.Q<Button>("go-credits").clicked += () => _flow.Open(GameScreen.Credits);
            // Each language is written in itself, so everybody finds their own.
            Add(new ChoiceRow<string>(_languageSwitch, _texts, () => _texts.Table.Language,
                code => ChooseLanguage(code == TextTable.Spanish ? LanguageChoice.Spanish : LanguageChoice.English), false,
                (TextTable.English, "English"), (TextTable.Spanish, "Español")));
        }

        private void BuildFreeFlight()
        {
            Add(new ChoiceRow<StartPoint>(_root.Q("starts"), _texts, () => _flow.Plan.start, _flow.Prepare, false,
                (StartPoint.Runway, "@start.runway"), (StartPoint.Approach, "@start.approach"), (StartPoint.OverTheIslands, "@start.islands"), (StartPoint.FjordRun, "@start.fjord")));
            Add(new ChoiceRow<WeatherKind>(_root.Q("weathers"), _texts, () => _flow.Plan.weather, w => _flow.Prepare(_flow.Plan.hour, w), false,
                (WeatherKind.Clear, "@weather.clear"), (WeatherKind.Breezy, "@weather.breezy"), (WeatherKind.AfterRain, "@weather.afterRain")));
            AddSlider("hour", 0.25f, () => (float)_flow.Plan.hour, h => _flow.Prepare(h, _flow.Plan.weather),
                h => $"{(int)h:00}:{Mathf.RoundToInt(h % 1 * 60):00}");
            _root.Q<Button>("take-off").clicked += _flow.Fly;
        }

        private void BuildSettings()
        {
            GameSettings s = _flow.Settings;
            ControlSettings c = s.controls;
            Add(new ChoiceRow<LanguageChoice>(_root.Q("languages"), _texts, () => s.language, ChooseLanguage, false,
                (LanguageChoice.Automatic, "@settings.automatic"), (LanguageChoice.English, "English"), (LanguageChoice.Spanish, "Español")));
            Add(new ChoiceRow<Difficulty>(_root.Q("difficulties"), _texts, () => s.difficulty, v => Change(() => s.difficulty = v), true,
                (Difficulty.Easy, "@difficulty.easy"), (Difficulty.Normal, "@difficulty.normal"), (Difficulty.Hard, "@difficulty.hard")));
            Add(new ChoiceRow<ControlScheme>(_root.Q("schemes"), _texts, () => c.scheme, _flow.ChooseScheme, true,
                (ControlScheme.Arcade, "@scheme.arcade"), (ControlScheme.VirtualStick, "@scheme.stick"),
                (ControlScheme.Advanced, "@scheme.advanced"), (ControlScheme.Gyroscope, "@scheme.tilt")));
            const double Whole = ControlSettings.StandardStickRadius;
            AddSlider("stick-size", 0.05f, () => (float)(c.stickRadius / Whole), v => Change(() => c.stickRadius = v * Whole), Share);
            AddSlider("sensitivity", 0.1f, () => (float)c.stickSensitivity, v => Change(() => c.stickSensitivity = v), Share);

            VisualElement switches = _root.Q("switches");
            _ = new SwitchRow(switches, _texts, "settings.invertPitch", () => c.invertPitch, on => Change(() => c.invertPitch = on));
            _ = new SwitchRow(switches, _texts, "settings.leftHanded", () => c.leftHanded, on => Change(() => c.leftHanded = on));
            _ = new SwitchRow(switches, _texts, "settings.keepTurning", () => c.keepTurning, on => Change(() => c.keepTurning = on));
            _ = new SwitchRow(switches, _texts, "settings.landingHelp", () => c.landingHelp, on => Change(() => c.landingHelp = on));
            _ = new SwitchRow(switches, _texts, "settings.groundGuard", () => c.groundGuard, on => Change(() => c.groundGuard = on));
            _ = new SwitchRow(switches, _texts, "settings.haptics", () => c.haptics, on => Change(() => c.haptics = on));

            DisplaySettings d = s.display;
            Add(new ChoiceRow<HudDetail>(_root.Q("details"), _texts, () => d.detail, v => Change(() => d.detail = v), true,
                (HudDetail.Simple, "@display.simple"), (HudDetail.Full, "@display.full")));
            AddSlider("transparency", 0.05f, () => (float)d.transparency, v => Change(() => d.transparency = v), Share);

            AddSlider("master", 0.05f, () => (float)s.masterVolume, v => s.masterVolume = v, Share);
            AddSlider("engine", 0.05f, () => (float)s.engineVolume, v => s.engineVolume = v, Share);
            AddSlider("effects", 0.05f, () => (float)s.effectsVolume, v => s.effectsVolume = v, Share);
            AddSlider("voices", 0.05f, () => (float)s.voiceVolume, v => s.voiceVolume = v, Share);
            Add(new ChoiceRow<QualityTier>(_root.Q("qualities"), _texts, () => s.quality, q => Change(() => s.quality = q), false,
                (QualityTier.Automatic, "@settings.automatic"), (QualityTier.Low, "@settings.low"), (QualityTier.Medium, "@settings.medium"),
                (QualityTier.High, "@settings.high"), (QualityTier.Ultra, "@settings.ultra")));
            var rates = new List<(int, string)> { (0, "@settings.automatic"), (30, "30"), (60, "60") };
            if (UnityEngine.Device.Screen.currentResolution.refreshRateRatio.value > 100)
            {
                rates.Add((120, "120"));
            }

            Add(new ChoiceRow<int>(_root.Q("rates"), _texts, () => s.frameRate, r => Change(() => s.frameRate = r), false, rates.ToArray()));
        }

        private void ChooseLanguage(LanguageChoice choice) => _flow.ChooseLanguage(choice);

        private void Change(Action change)
        {
            change();
            _flow.ApplySettings();
        }

        private void ShowRecord()
        {
            PilotLog log = _flow.Log;
            int minutes = (int)(log.flightSeconds / 60);
            string none = _texts["record.none"];
            bool everyday = _flow.Settings.display.Everyday;
            Fill(_root.Q("figures"), new[]
            {
                ("record.time", minutes < 60 ? _texts.Table.Format("record.minutes", minutes) : _texts.Table.Format("record.hours", minutes / 60, minutes % 60)),
                ("record.takeoffs", _texts.Number(log.takeoffs)),
                ("record.landings", _texts.Number(log.landings)),
                ("record.superb", _texts.Number(log.superbLandings)),
                ("record.best", log.landings > 0 ? _texts.Table.Format("landing.points", log.bestScore) : none),
                ("record.softest", log.softestSinkFpm > 0 ? Figures.Sinking(_texts.Table, log.softestSinkFpm, everyday) : none),
                ("record.speed", "Mach " + _texts.Number(log.topMach, 2)),
                ("record.altitude", Figures.Height(_texts.Table, log.topAltitudeFt, everyday)),
                ("record.load", _texts.Number(log.topLoadFactor, 1) + " g"),
                ("record.fighters", _texts.Number(log.fightersDowned)),
                ("record.targets", _texts.Number(log.targetsDestroyed)),
                ("record.beaten", _texts.Number(log.missilesBeaten)),
                ("record.lost", _texts.Number(log.aircraftLost)),
            });
        }

        // --- Pause and results ---------------------------------------------------------------------------------------------------

        // A flight can be begun again, in the story from its last safe place. A scene can be left out if nothing has to be decided in it.
        private void ShowPause()
        {
            bool told = _flow.Telling, flown = !told || _flow.Story.Page == PageKind.Flight;
            var buttons = new List<(string, Action)> { ("pause.resume", _flow.Resume) };
            if (flown)
            {
                buttons.Add((told ? "story.lastPlace" : "pause.again", _flow.FlyAgain));
            }
            else if (_flow.MayHurry)
            {
                buttons.Add(("story.skip", _flow.Hurry));
            }

            buttons.Add(("menu.settings", () => _flow.Open(GameScreen.Settings)));
            if (flown)
            {
                buttons.Add(("settings.arrange", _flow.Arrange));
            }

            buttons.Add(told ? ("story.leave", _flow.LeaveStory) : ("pause.leave", (Action)_flow.OpenMenu));
            ShowCard(_texts["pause.title"], "", Array.Empty<(string, string)>(), buttons.ToArray());
        }

        private void ShowLanding()
        {
            LandingReport r = _flow.Session.LastLanding;
            string advice = r.offRunway ? "Off" : r.sinkFpm > 480 ? "Sink" : r.centrelineOffset > 6 ? "Centre"
                : Math.Abs(r.longitudinalError) > 260 ? r.longitudinalError > 0 ? "Long" : "Short" : r.bounces > 0 ? "Bounce" : "None";
            TextTable t = _texts.Table;
            bool everyday = _flow.Settings.display.Everyday;
            ShowCard(t["landing." + r.grade.ToString().ToLowerInvariant()], t["landing.advice" + advice], new[]
                {
                    ("landing.score", t.Format("landing.points", r.score)),
                    ("landing.touchdown", t.Format("landing.touchdownValue", Figures.Sinking(t, r.sinkFpm, everyday), Figures.Speed(t, r.speedKnots, everyday))),
                    ("landing.centre", t.Format("landing.metres", _texts.Number(r.centrelineOffset, 1))),
                    (r.longitudinalError >= 0 ? "landing.beyond" : "landing.before", t.Format("landing.metres", _texts.Number(Math.Abs(r.longitudinalError)))),
                    ("landing.rollout", t.Format("landing.metres", _texts.Number(r.rollout))),
                },
                ("landing.again", _flow.FlyAgain), ("landing.stay", _flow.Resume), ("pause.leave", _flow.OpenMenu));
        }

        private void ShowLoss()
        {
            LossReport loss = _flow.Session.Loss;
            ShowCard(loss.Title(_texts.Table), loss.Text(_texts.Table, _flow.Settings.display.Everyday), Array.Empty<(string, string)>(),
                ("lost.again", _flow.FlyAgain), ("pause.leave", _flow.OpenMenu));
        }

        private void ShowCard(string title, string text, (string key, string value)[] figures, params (string key, Action action)[] buttons)
        {
            _root.Q<Label>("card-title").text = title;
            var line = _root.Q<Label>("card-text");
            line.text = text;
            Show(line, text.Length > 0);
            VisualElement list = _root.Q("card-figures");
            Fill(list, figures);
            Show(list, figures.Length > 0);
            _cardPlace.EnableInClassList("wide", figures.Length > 0);
            VisualElement row = _root.Q("card-buttons");
            row.Clear();
            foreach ((string key, Action action) in buttons)
            {
                var button = new Button(action) { text = _texts[key] };
                button.EnableInClassList("lead", row.childCount == 0);
                row.Add(button);
            }
        }

        private void Fill(VisualElement list, (string key, string value)[] figures)
        {
            list.Clear();
            foreach ((string key, string value) in figures)
            {
                var row = new VisualElement();
                row.AddToClassList("figure");
                var name = new Label(_texts[key]);
                name.AddToClassList("figure-name");
                var number = new Label(value);
                number.AddToClassList("figure-value");
                row.Add(name);
                row.Add(number);
                list.Add(row);
            }
        }

        // --- Parts ---------------------------------------------------------------------------------------------------------------

        private void Add<T>(ChoiceRow<T> row) => _refresh.Add(row.Refresh);

        private void AddSlider(string name, float step, Func<float> get, Action<float> set, Func<float, string> write)
        {
            var slider = _root.Q<Slider>(name);
            var value = _root.Q<Label>(name + "-value");
            slider.RegisterValueChangedCallback(e =>
            {
                float v = Mathf.Round(e.newValue / step) * step;
                slider.SetValueWithoutNotify(v);
                value.text = write(v);
                set(v);
            });
            _refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(get());
                value.text = write(get());
            });
        }

        private static string Share(float v) => Mathf.RoundToInt(v * 100) + " %";

        private static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        // Darkens the side of the picture where the menu stands, so that its texts stay readable over a bright sky.
        private static void DrawShade(MeshGenerationContext context)
        {
            (float at, byte dark)[] stops = { (0, 230), (0.28f, 184), (0.5f, 61), (0.66f, 0) };
            Rect r = context.visualElement.contentRect;
            MeshWriteData mesh = context.Allocate(2 * stops.Length, 6 * (stops.Length - 1));
            foreach ((float at, byte dark) in stops)
            {
                var tint = new Color32(11, 16, 20, dark);
                mesh.SetNextVertex(new Vertex { position = new Vector3(at * r.width, 0, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(at * r.width, r.height, Vertex.nearZ), tint = tint });
            }

            for (int i = 0; i < stops.Length - 1; i++)
            {
                int v = 2 * i;
                foreach (int corner in new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 })
                {
                    mesh.SetNextIndex((ushort)corner);
                }
            }
        }
    }
}
