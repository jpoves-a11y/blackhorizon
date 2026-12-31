using System;
using System.Collections.Generic;
using System.IO;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Audio;
using BlackHorizon.Game.Controls;
using BlackHorizon.Game.Data;
using BlackHorizon.Game.Performance;
using BlackHorizon.Game.Rendering;
using BlackHorizon.Game.Telling;
using BlackHorizon.Game.UI;
using BlackHorizon.Gameplay;
using BlackHorizon.Localisation;
using BlackHorizon.Story;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace BlackHorizon.Game.Boot
{
    /// <summary>
    /// The one object of the game scene. Creates every part of the game, connects them, and runs them once per frame in a fixed order:
    /// input, flight, story, screens, picture, sound.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        [SerializeField] private GameContent content;
        [SerializeField] private Camera view;
        [SerializeField] private UIDocument interfaceDocument;

        private readonly List<SessionEvent> _events = new List<SessionEvent>();
        private readonly ScreenPoints _screen = new ScreenPoints();
        private FlightSession _session;
        private WorldRenderer _world;
        private PictureQuality _picture;
        private DeviceInput _input;
        private GameFlow _flow;
        private GameMenus _menus;
        private StoryScreens _story;
        private SoundscapePlayer _sound;
        private PanelSettings _panel;

        private void Awake()
        {
            if (content == null || content.fighter == null)
            {
                Debug.LogError("The game has no content yet. Choose Black Horizon > Set Up Project in the menu bar.", this);
                enabled = false;
                return;
            }

            var profile = new Profile(Path.Combine(Application.persistentDataPath, "Profile"));
            var aircraft = JsonUtility.FromJson<AircraftConfig>(content.fighter.flightModel.text);
            var rig = new AirframeRig(JsonUtility.FromJson<RigDefinition>(content.fighter.rig.text));
            var terrain = new CalderCoast();
            _session = new FlightSession(aircraft, profile.Settings.controls, profile.Log, terrain, JsonUtility.FromJson<WeaponsConfig>(content.weapons.text))
            {
                Model = rig.Definition, Display = profile.Settings.display,
            };
            _session.SettingsChanged();
            // Collected here and handled after the flight has finished its step.
            _session.EventRaised += _events.Add;
            _picture = new PictureQuality(profile.Settings);
            _world = new WorldRenderer(content, content.fighter, rig, terrain);
            _flow = new GameFlow(_session, new Campaign(_session, ReadScreenplay(content.story), profile.Story, TextTable.None), profile, _picture,
                JsonUtility.FromJson<TextFile>(content.texts.text));

            // A copy, because its scale changes while the game runs and the original is a file of the project.
            _panel = Instantiate(interfaceDocument.panelSettings);
            interfaceDocument.panelSettings = _panel;
            VisualElement document = interfaceDocument.rootVisualElement;
            var faces = new PortraitLibrary(content.story);
            _sound = new SoundscapePlayer(content.sounds, content.story, profile.Settings, view.transform);
            _story = new StoryScreens(document, _flow, content.story, faces, _sound, gameObject);
            _menus = new GameMenus(document, _flow, faces, content.story.map);
            _input = new DeviceInput(_session, _screen, _menus.Covers);
            _input.CommandRaised += _flow.Command;
            _flow.ChooseLanguage(profile.Settings.language);
            FitScreen();
            _flow.OpenBackdrop();
            if (profile.Lost)
            {
                _flow.Notice("hint.saveLost");
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            FitScreen();
            _input.Steering = _flow.Flying || _flow.Screen == GameScreen.Arranging;
            SessionInput input = _input.Read(_flow.Settings.controls, _flow.Flying, dt);
            if (_flow.InMenu && !_input.Touching)
            {
                // The camera walks slowly around the aircraft.
                _session.Camera.Look(-7 * dt, 0, true);
            }

            _session.Update(input, dt);
            _flow.Tell(dt);
            foreach (SessionEvent e in _events)
            {
                _sound.Play(e);
                Tap(e);
                _flow.React(e);
            }

            _events.Clear();
            _flow.Update(dt);
            _story.Update(dt);
            _picture.Update(_flow.Flying, Time.unscaledDeltaTime);
            _world.Covered = _story.Covered;
            _world.Prepare(_session, _picture.Level, _screen.Size, _picture.Scale, Time.timeAsDouble, dt, _flow.Screen == GameScreen.Loading);
            _world.Place(view);
            _sound.Update(_session, _flow.InMenu, _story.InScene, dt);
            _menus.Update();
            if (_flow.Screen == GameScreen.Loading)
            {
                Load();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && _flow != null)
            {
                _input.Release();
                if (_flow.Flying || _flow.Reading)
                {
                    _flow.Pause();
                }
            }
        }

        // iOS may end a game in the background without telling it.
        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _flow?.Save();
            }
        }

        private void OnDestroy()
        {
            _input?.Dispose();
            _story?.Dispose();
            _world?.Dispose();
            Destroy(_panel);
        }

        private void FitScreen()
        {
            if (_screen.Refresh())
            {
                _panel.scale = _screen.PixelsPerPoint;
                _session.SetLayout(_screen.Layout);
                _menus.SetLayout(_screen.Layout);
                _story.SetLayout(_screen.Layout);
            }
        }

        // What is wrong with it is told here as well, but the tests find it earlier.
        private static Screenplay ReadScreenplay(StorySet story)
        {
            Screenplay play = ScreenplayReader.Read(Array.ConvertAll(story.screenplay, f => f.name), Array.ConvertAll(story.screenplay, f => f.text), out string[] problems);
            Array.ForEach(problems, Debug.LogError);
            return play;
        }

        // The first pictures are drawn behind the loading screen, while the ground around the airfield is being built.
        private void Load()
        {
            _menus.ShowProgress(_world.Loaded);
            if (_world.Loaded >= 1)
            {
                _flow.OpenMenu();
            }
        }

        private void Tap(in SessionEvent e)
        {
            if (!_flow.Settings.controls.haptics)
            {
                return;
            }

            switch (e.cue)
            {
                case SessionCue.Click: Device.Tap(TapWeight.Light, 0.6f); break;
                case SessionCue.ThrottleGate: Device.Tap(TapWeight.Medium, 0.7f); break;
                case SessionCue.ThrottleGateThrough: Device.Tap(TapWeight.Heavy, 0.9f); break;
                case SessionCue.GearLocked: Device.Tap(TapWeight.Medium, 0.6f); break;
                case SessionCue.Touchdown: Device.Tap(TapWeight.Heavy, Mathf.Clamp01(0.3f + 0.2f * (float)e.value)); break;
                case SessionCue.Scrape: Device.Tap(TapWeight.Heavy, 0.8f); break;
                case SessionCue.PartLost: case SessionCue.Crash: Device.Tap(TapWeight.Heavy, 1); break;
                case SessionCue.Repaired: case SessionCue.Rearmed: Device.Tap(TapWeight.Medium, 0.6f); break;
                case SessionCue.CannonShot: Device.Tap(TapWeight.Light, 0.45f); break;
                case SessionCue.MissileAway: Device.Tap(TapWeight.Heavy, 0.7f); break;
                case SessionCue.BombAway: case SessionCue.FlaresAway: Device.Tap(TapWeight.Medium, 0.7f); break;
                case SessionCue.LockedOn: Device.Tap(TapWeight.Light, 0.8f); break;
                case SessionCue.TargetDestroyed: Device.Tap(TapWeight.Heavy, 0.8f); break;
                case SessionCue.AircraftHit: Device.Tap(TapWeight.Heavy, 1); break;
                case SessionCue.FightersComing: Device.Tap(TapWeight.Medium, 0.8f); break;
                case SessionCue.FlyBy: Device.Tap(TapWeight.Light, Mathf.Clamp01((float)e.loudness)); break;
                case SessionCue.Photo: Device.Tap(TapWeight.Light, 0.7f); break;
                case SessionCue.Vanished: Device.Tap(TapWeight.Medium, 0.7f); break;
                case SessionCue.ParcelLanded: Device.Tap(TapWeight.Medium, 0.6f); break;
            }
        }
    }
}
