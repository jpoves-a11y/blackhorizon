using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Audio;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.Story;
using BlackHorizon.World;

[assembly: SupportedOSPlatform("browser")]

namespace BlackHorizon.Preview
{
    [JsonSourceGenerationOptions(IncludeFields = true, UseStringEnumConverter = false)]
    [JsonSerializable(typeof(AircraftConfig))]
    [JsonSerializable(typeof(RigDefinition))]
    [JsonSerializable(typeof(GameSettings))]
    [JsonSerializable(typeof(PilotLog))]
    [JsonSerializable(typeof(TextFile))]
    [JsonSerializable(typeof(WeaponsConfig))]
    [JsonSerializable(typeof(CampaignSave))]
    [JsonSerializable(typeof(StoryPage))]
    [JsonSerializable(typeof(StoryBook))]
    [JsonSerializable(typeof(VoiceIndex))]
    internal partial class Json : JsonSerializerContext
    {
    }

    /// <summary>
    /// Everything the page needs from the game. Calls are few and coarse; bulk data goes through arrays pinned in WebAssembly
    /// memory, whose addresses the page asks for once. Positions are in Unity's axes: east, up, north.
    /// </summary>
    public static partial class Bridge
    {
        private const int StateSize = 1024;
        private const int BonesAt = 512;
        private const int WoundsAt = 400;
        private const int OwnLampsAt = 128;
        private const int StoryAt = 992;
        private const int EventStride = 8;
        // A piece of an aircraft: id, parts, soot, place from the eye, three axes; then its bones like those of the aircraft.
        private const int PieceHead = 16;
        private const int PieceSize = PieceHead + 12 * AirframeRig.MostBones;
        // A model of the fight: east, up, north, size, sine and cosine of the heading, how far the front and the right side hang down.
        private const int ModelSize = 8;

        private static readonly float[] State = GC.AllocateArray<float>(StateSize, pinned: true);
        private static readonly float[] Chunk = GC.AllocateArray<float>(TerrainMesher.VertexCount * 3, pinned: true);
        private static readonly int[] ChunkIndices = GC.AllocateArray<int>(TerrainMesher.StandardIndices.Length, pinned: true);
        private static readonly int[] Lists = GC.AllocateArray<int>(4096, pinned: true);
        private static readonly PuffInstance[] Puffs = GC.AllocateArray<PuffInstance>(PuffField.Capacity, pinned: true);
        private static readonly RibbonVertex[] Trails = GC.AllocateArray<RibbonVertex>(EffectsDirector.MaxTrailVertices, pinned: true);
        private static readonly int[] TrailCounts = GC.AllocateArray<int>(EffectsDirector.TrailCount, pinned: true);
        private static readonly float[] Pieces = GC.AllocateArray<float>(DebrisField.Capacity * PieceSize, pinned: true);
        private static readonly LampInstance[] FightLamps = GC.AllocateArray<LampInstance>(CombatLights.Most, pinned: true);
        private static readonly float[] FightModels = GC.AllocateArray<float>(CombatModels.Most * ModelSize, pinned: true);
        private static readonly int[] FightCounts = GC.AllocateArray<int>(CombatModels.Kinds, pinned: true);
        private static readonly double[] Events = GC.AllocateArray<double>(64 * EventStride, pinned: true);
        private static CanvasVertex[] _lineVertices = GC.AllocateArray<CanvasVertex>(16384, pinned: true);
        private static int[] _lineIndices = GC.AllocateArray<int>(32768, pinned: true);
        private static float[] _bulk = GC.AllocateArray<float>(65536, pinned: true);

        private static readonly CalderCoast Terrain = new CalderCoast();
        private static readonly TerrainMesher Mesher = new TerrainMesher(Terrain);
        private static readonly SceneryScatter Scatter = new SceneryScatter(Terrain);
        private static readonly TerrainStreamer Chunks = new TerrainStreamer();
        private static readonly TreeStreamer Trees = new TreeStreamer();
        private static readonly RenderOrigin Origin = new RenderOrigin();
        private static readonly VectorCanvas Canvas = new VectorCanvas();
        private static readonly Dictionary<ChunkMesh, int> ChunkIds = new Dictionary<ChunkMesh, int>();
        private static readonly Dictionary<TreeTile, int> TileIds = new Dictionary<TreeTile, int>();
        private static readonly List<int> Released = new List<int>();
        private static readonly QualityGovernor Governor = new QualityGovernor();
        private static int _nextId = 1;
        private static int _eventCount;

        private static GameSettings _settings;
        private static PilotLog _log;
        private static TextFile _texts;
        private static TextTable _words;
        private static FlightSession _session;
        private static AirframeRig _rig;
        private static TreeTile _tile;
        private static Campaign _campaign;
        private static int _storySaves;
        private static bool _storyHeld;

        public static void Main()
        {
        }

        private static unsafe int Address<T>(T[] pinned) where T : unmanaged => (int)Marshal.UnsafeAddrOfPinnedArrayElement(pinned, 0);

        /// <summary>Addresses of the shared arrays, in the order the page expects them.</summary>
        [JSExport]
        internal static int[] Addresses() => new[]
        {
            Address(State), Address(Chunk), Address(ChunkIndices), Address(Lists), Address(Puffs), Address(Trails), Address(TrailCounts),
            Address(Events), Address(_lineVertices), Address(_lineIndices), Address(_bulk), Address(Pieces),
            Address(FightLamps), Address(FightModels), Address(FightCounts),
        };

        [JSExport]
        internal static void Create(string aircraft, string rig, string texts, string weapons, string settings, string log)
        {
            AircraftConfig config = JsonSerializer.Deserialize(aircraft, Json.Default.AircraftConfig);
            _rig = new AirframeRig(JsonSerializer.Deserialize(rig, Json.Default.RigDefinition));
            _texts = JsonSerializer.Deserialize(texts, Json.Default.TextFile);
            _settings = Read(settings, Json.Default.GameSettings) ?? new GameSettings();
            _settings.Sanitise();
            _log = Read(log, Json.Default.PilotLog) ?? new PilotLog();
            _log.Sanitise();
            _session = new FlightSession(config, _settings.controls, _log, Terrain, JsonSerializer.Deserialize(weapons, Json.Default.WeaponsConfig))
            {
                Model = _rig.Definition, Display = _settings.display,
            };
            _session.Difficulty = _settings.difficulty;
            _session.SettingsChanged();
            _session.EventRaised += e =>
            {
                if ((_eventCount + 1) * EventStride > Events.Length)
                {
                    return;
                }

                Vec3d p = e.position - Origin.Value;
                int o = _eventCount++ * EventStride;
                Events[o] = (int)e.cue;
                Events[o + 1] = e.value;
                Events[o + 2] = (int)e.cause;
                Events[o + 3] = e.loudness;
                Events[o + 4] = e.parts;
                Events[o + 5] = p.y;
                Events[o + 6] = -p.z;
                Events[o + 7] = p.x;
            };
            Chunks.Removed += mesh => Release(ChunkIds, mesh);
            Trees.Removed += tile => Release(TileIds, tile);
        }

        private static void Release<T>(Dictionary<T, int> ids, T item)
        {
            if (ids.Remove(item, out int id))
            {
                Released.Add(id);
            }
        }

        /// <summary>Reads the story, after the language is known. Returns what is wrong with it, for whoever writes one.</summary>
        [JSExport]
        internal static string LoadStory(string[] names, string[] texts, string save)
        {
            Screenplay play = ScreenplayReader.Read(names, texts, out string[] problems);
            _campaign = new Campaign(_session, play, Read(save, Json.Default.CampaignSave) ?? new CampaignSave(), _words);
            _campaign.Saved += () => _storySaves++;
            _campaign.Narration.GoesOn = _settings.storyGoesOn;
            return string.Join("\n", problems);
        }

        /// <summary>What the player wants of the story: a word, and for some of them which answer or which chapter.</summary>
        [JSExport]
        internal static void Tell(string wish, string what)
        {
            switch (wish)
            {
                case "begin": _campaign.Begin(); break;
                case "continue": _campaign.Continue(); break;
                case "back": _campaign.GoBack(what); break;
                case "leave": _campaign.Leave(); break;
                case "next": _campaign.Next(); break;
                case "tap": _campaign.Tap(); break;
                case "choose": _campaign.Choose(int.Parse(what)); break;
                case "retry": _campaign.Retry(); break;
                case "skip": _campaign.Skip(); break;
                case "hurry": _campaign.Hurry(); break;
            }

            WriteStory();
        }

        /// <summary>The name of the voice that is to be heard now.</summary>
        [JSExport]
        internal static string StorySays() => _campaign.Narration.Says;

        /// <summary>What has been spoken in the language of the player, or nothing.</summary>
        [JSExport]
        internal static void LoadVoices(string index)
        {
            VoiceIndex voices = Read(index, Json.Default.VoiceIndex);
            _campaign.Voices = voices == null ? null : new Voices(voices);
        }

        /// <summary>The player has opened a menu over the story, or the voices of this page are still on their way.</summary>
        [JSExport]
        internal static void HoldStory(bool held, bool waits)
        {
            _storyHeld = held;
            _campaign.Narration.Waits = waits;
        }

        /// <summary>The page as it is now.</summary>
        [JSExport]
        internal static string StoryPageJson() => JsonSerializer.Serialize(_campaign.Show(), Json.Default.StoryPage);

        [JSExport]
        internal static string StoryBookJson() => JsonSerializer.Serialize(_campaign.Look(), Json.Default.StoryBook);

        [JSExport]
        internal static string StorySaveJson() => JsonSerializer.Serialize(_campaign.Save, Json.Default.CampaignSave);

        // A damaged or outdated save must never keep the game from starting.
        private static T Read<T>(string json, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) where T : class
        {
            try
            {
                return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize(json, type);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Applies a language choice; <paramref name="device"/> is the browser's language. Returns the two-letter code in use.</summary>
        [JSExport]
        internal static string SetLanguage(int choice, string device)
        {
            _settings.language = (LanguageChoice)choice;
            string language = TextTable.Choose(_settings.language, device);
            _session.Texts = _words = new TextTable(_texts, language);
            if (_campaign != null)
            {
                _campaign.Texts = _words;
            }

            return language;
        }

        /// <summary>Starts or ends moving the on-screen controls; a reset puts them back where they belong.</summary>
        [JSExport]
        internal static void Arrange(bool editing, bool reset)
        {
            TouchControls touch = _session.Controls.Touch;
            if (reset)
            {
                touch.ResetPlacements();
            }

            if (editing != touch.Editing)
            {
                if (editing)
                {
                    touch.BeginEditing();
                }
                else
                {
                    touch.EndEditing();
                }
            }
        }

        [JSExport]
        internal static string SettingsJson() => JsonSerializer.Serialize(_settings, Json.Default.GameSettings);

        [JSExport]
        internal static string LogJson() => JsonSerializer.Serialize(_log, Json.Default.PilotLog);

        /// <summary>Applies the settings screen. The session keeps its reference to the control settings.</summary>
        [JSExport]
        internal static void ApplyControls(int scheme, bool invertPitch, bool leftHanded, double stickRadius, double sensitivity,
            bool keepTurning, bool landingHelp, bool groundGuard, bool haptics)
        {
            ControlSettings c = _settings.controls;
            c.scheme = (ControlScheme)scheme;
            c.invertPitch = invertPitch;
            c.leftHanded = leftHanded;
            c.stickRadius = stickRadius;
            c.stickSensitivity = sensitivity;
            c.keepTurning = keepTurning;
            c.landingHelp = landingHelp;
            c.groundGuard = groundGuard;
            c.haptics = haptics;
            _session.SettingsChanged();
        }

        [JSExport]
        internal static void ApplyOptions(int quality, int frameRate, double master, double engine, double effects, double voices, bool goesOn, bool firstFlightDone)
        {
            _settings.quality = (QualityTier)quality;
            _settings.frameRate = frameRate;
            _settings.masterVolume = master;
            _settings.engineVolume = engine;
            _settings.effectsVolume = effects;
            _settings.voiceVolume = voices;
            _settings.storyGoesOn = goesOn;
            if (_campaign != null)
            {
                _campaign.Narration.GoesOn = goesOn;
            }

            _settings.firstFlightDone = firstFlightDone;
            _settings.Sanitise();
        }

        [JSExport]
        internal static void ApplyDisplay(int detail, double transparency)
        {
            _settings.display.detail = (HudDetail)detail;
            _settings.display.transparency = transparency;
            _session.SettingsChanged();
        }

        [JSExport]
        internal static void ApplyDifficulty(int level) => _session.Difficulty = _settings.difficulty = (Difficulty)level;

        [JSExport]
        internal static void Layout(double width, double height, double left, double right, double top, double bottom)
            => _session.SetLayout(new ScreenLayout
            {
                width = width, height = height, insetLeft = left, insetRight = right, insetTop = top, insetBottom = bottom,
            });

        [JSExport]
        internal static void Begin(int start, double hour, int weather, bool guided)
        {
            _session.Begin(new FlightPlan { start = (StartPoint)start, hour = hour, weather = (WeatherKind)weather, guided = guided });
            Origin.Follow(_session.Position);
        }

        /// <summary>Shows another time of day or weather around the standing aircraft.</summary>
        [JSExport]
        internal static void SetConditions(double hour, int weather) => _session.SetConditions(hour, (WeatherKind)weather);

        [JSExport]
        internal static void Restart() => _session.Restart();

        [JSExport]
        internal static void Pause(bool paused) => _session.SetPaused(paused);

        [JSExport]
        internal static void SetCamera(int mode) => _session.Camera.SetMode((CameraMode)mode);

        /// <summary>Places the view that circles the aircraft in the menus.</summary>
        [JSExport]
        internal static void Orbit(double distance, double elevation, double aside)
        {
            _session.Camera.Orbit.Distance = distance;
            _session.Camera.Orbit.Elevation = elevation;
            _session.Camera.Orbit.Aside = aside;
        }

        /// <summary>Turns the view by a finger movement in points; the menus use it to look around the aircraft.</summary>
        [JSExport]
        internal static void Look(double dx, double dy) => _session.Camera.Look(dx, dy, true);

        [JSExport]
        internal static void ShowDisplay(bool visible) => _session.HudVisible = visible;

        [JSExport]
        internal static void TouchDown(int id, double x, double y) => _session.Controls.Touch.TouchDown(id, x, y);

        [JSExport]
        internal static void TouchMove(int id, double x, double y) => _session.Controls.Touch.TouchMove(id, x, y);

        [JSExport]
        internal static void TouchUp(int id) => _session.Controls.Touch.TouchUp(id);

        /// <summary>The browser has taken the finger away.</summary>
        [JSExport]
        internal static void TouchLost(int id) => _session.Controls.Touch.TouchLost(id);

        [JSExport]
        internal static void Release() => _session.Release();

        /// <summary>Where a control lies, for preview/check.js: its middle from the bottom left, then its size, in points. Empty while hidden.</summary>
        [JSExport]
        internal static double[] Control(string name)
        {
            ControlWidget w = _session.Controls.Touch.Find((WidgetId)Enum.Parse(typeof(WidgetId), name));
            return w.Visible ? new[] { w.X, w.Y, w.Width, w.Height } : Array.Empty<double>();
        }

        [JSExport]
        internal static void Command(int command)
        {
            switch (command)
            {
                case 0: _session.ToggleGear(); break;
                case 1: _session.NextView(); break;
                case 2: _session.Controls.Gyro.Recentre(); break;
                case 3: _session.Use(ControlCommand.LaunchMissile); break;
                case 5: _session.Use(ControlCommand.DropFlares); break;
            }
        }

        /// <summary>For preview/check.js and for pictures: a blow that takes a share of its strength from a part of the aircraft.</summary>
        [JSExport]
        internal static void Harm(int part, double share) => _session.Aircraft.Hit((AirframePart)part, share, CrashCause.Gunfire, _session.Position);

        /// <summary>For pictures: one view of the screenplay, by its name.</summary>
        [JSExport]
        internal static void Shoot(string shot, double hour, int weather) => _session.ShowScene(_campaign.Play.View(shot), hour, (WeatherKind)weather);

        /// <summary>
        /// For preview/check.js: what is left of cannon, missiles, bombs and flares, the points, how many targets still stand, which of
        /// the four buttons say "now", one bit each, and how many fighters are in the air and have been shot down.
        /// </summary>
        [JSExport]
        internal static double[] Fight()
        {
            Battle b = _session.Combat.Battle;
            int now = 0;
            for (int i = 0; i < 4; i++)
            {
                now |= _session.Controls.Touch.Find(WidgetId.Cannon + i).Lit ? 1 << i : 0;
            }

            return new double[] { b.Cannon.Left, b.Missiles.Left, b.Bombs.Left, b.Flares.Left, b.Score, b.Targets.Standing, now, b.Fighters.Flying, b.FightersDown };
        }

        /// <summary>
        /// For preview/check.js: where the mark of the bomb lies, or where the player has pushed it, as east, up and north, and then the target
        /// that it sticks to, or -1. Empty while there is no mark.
        /// </summary>
        [JSExport]
        internal static double[] Mark()
        {
            BombMark m = _session.Combat.Battle.Mark;
            Vec3d at = m.Held ? m.Chosen : m.Place;
            return m.Shown ? new[] { at.y, -at.z, at.x, m.On } : Array.Empty<double>();
        }

        /// <summary>Advances the flight by one displayed frame and fills the state block. Returns the number of events.</summary>
        [JSExport]
        internal static int Frame(double dt, double gravityX, double gravityY, double gravityZ,
            double pitch, double roll, double yaw, double throttle, bool brake, bool cannon, bool bomb)
        {
            _session.Update(new SessionInput
            {
                gravity = new Vec3d(gravityX, gravityY, gravityZ),
                hardware = new HardwareInput { pitch = pitch, roll = roll, yaw = yaw, throttleRate = throttle, brake = brake, cannon = cannon, bomb = bomb },
            }, dt);
            if (!_storyHeld)
            {
                _campaign?.Update(dt);
            }

            bool moved = Origin.Follow(_session.Position);
            WriteState(moved);
            // The page reads them before anything else runs. What a finger raises after that, such as a pause, belongs to the next frame.
            int events = _eventCount;
            _eventCount = 0;
            return events;
        }

        private static void WriteState(bool originMoved)
        {
            FlightSession s = _session;
            FlightTelemetry t = s.Aircraft.Telemetry;
            Vec3d origin = Origin.Value;
            CameraPose camera = s.View.Pose;
            int i = 0;
            Place(ref i, camera.position - origin);
            Axis(ref i, camera.attitude.Rotate(new Vec3d(0, 1, 0)));
            Axis(ref i, camera.attitude.Rotate(new Vec3d(0, 0, -1)));
            Axis(ref i, camera.attitude.Rotate(new Vec3d(1, 0, 0)));
            State[i++] = (float)camera.fovDeg;                              // 12
            State[i++] = (float)origin.y;                                   // 13 east
            State[i++] = (float)origin.x;                                   // 14 north
            State[i++] = originMoved || s.Camera.Cut ? 1 : 0;               // 15

            SkyState sky = s.Sky.State;                                     // 16
            Axis(ref i, sky.sunDirection);
            Axis(ref i, sky.lightDirection);
            Put(ref i, sky.lightColor);
            Put(ref i, sky.zenith);
            Put(ref i, sky.horizon);
            Put(ref i, sky.glow);
            Put(ref i, sky.ambientSky);
            Put(ref i, sky.ambientGround);
            Put(ref i, sky.gradeShadows);
            Put(ref i, sky.gradeHighlights);                                // 43..45
            State[i++] = (float)sky.haze;                                   // 46
            State[i++] = (float)sky.stars;
            State[i++] = (float)s.LampPower;
            State[i++] = (float)sky.exposure;
            State[i++] = (float)sky.saturation;                             // 50
            State[i++] = (float)sky.contrast;
            State[i++] = (float)s.Weather.CloudCover;
            State[i++] = (float)s.Weather.Wetness;
            State[i++] = (float)s.CloudDrift.y;                             // 54 east
            State[i++] = (float)s.CloudDrift.x;                             // 55 north
            Vec3d wind = s.FieldWind;
            State[i++] = (float)wind.y;                                     // 56
            State[i++] = (float)wind.x;                                     // 57

            // From the eye, not from the origin: single precision is too coarse for a cockpit 15 km up.
            Place(ref i, s.Position - camera.position);                     // 58
            Axis(ref i, s.Attitude.Rotate(new Vec3d(0, 1, 0)));             // 61
            Axis(ref i, s.Attitude.Rotate(new Vec3d(0, 0, -1)));            // 64
            Axis(ref i, s.Attitude.Rotate(new Vec3d(1, 0, 0)));             // 67

            AirframeEffects e = s.Effects;                                  // 70
            State[i++] = (float)e.Burner;
            State[i++] = (float)e.HeatHaze;
            State[i++] = (float)e.WingVapour;
            State[i++] = (float)e.Strobe;
            State[i++] = (float)SimMath.Clamp01(t.enginePower / 50);        // 74
            State[i++] = (float)t.gear;
            State[i++] = (int)s.Camera.Mode;                                // 76
            State[i++] = (int)s.Phase;
            State[i++] = s.Paused ? 1 : 0;
            State[i++] = (float)s.SinceCrash;                               // 79
            State[i++] = (float)t.calibratedKnots;                          // 80
            State[i++] = (float)t.altitudeFt;
            State[i++] = (float)t.radarAltitudeFt;
            State[i++] = (float)t.loadFactor;
            State[i++] = (float)t.mach;                                     // 84
            State[i++] = t.weightOnWheels ? 1 : 0;
            State[i++] = (int)s.Guide.Step;                                 // 86
            State[i++] = (float)s.Controls.Touch.Throttle.Value;
            for (int k = 0; k < FlightSoundscape.LayerCount; k++)           // 88
            {
                LayerState layer = s.Sound.Layers[k];
                State[i++] = (float)layer.gain;
                State[i++] = (float)layer.pitch;
                State[i++] = (float)layer.cutoff;
            }                                                               // 106

            WriteBones(State, BonesAt, s.Pose, ~s.Aircraft.Damage.Missing);
            s.Trails.Wounds.Marks.CopyTo(State, WoundsAt);
            WritePieces(s.Trails.Debris, camera.position);
            State[107] = s.Trails.WritePuffs(Puffs, origin, camera.position);
            State[108] = s.Trails.WriteTrails(Trails, TrailCounts, origin, camera.position);
            State[112] = (float)s.Weather.CloudBase;
            State[113] = (float)s.Weather.CloudTop;
            State[114] = (float)s.Weather.Waves;
            State[115] = (float)s.Weather.WhiteCaps;
            State[116] = (int)s.Warnings.Active;
            State[117] = s.Guide.Revision;
            State[118] = s.Lost ? 1 : 0;
            State[119] = s.Over ? 1 : 0;
            State[120] = (float)s.Lamps.Beam;
            i = 121;
            Place(ref i, s.Lamps.BeamFrom - origin);
            Axis(ref i, s.Lamps.BeamDirection);
            State[127] = s.Combat.Battle.Targets.Revision;
            MemoryMarshal.Cast<LampInstance, float>(s.Lamps.Lamps).CopyTo(State.AsSpan(OwnLampsAt));
            State[106] = WriteFight(s.Combat);
            State[109] = s.LampGroups.Revision;
            WriteStory();
        }

        private static void WriteStory()
        {
            if (_campaign != null)
            {
                Mission m = _session.Story;
                State[StoryAt] = (int)_campaign.Page;
                State[StoryAt + 1] = _campaign.Revision;
                State[StoryAt + 2] = (float)_campaign.ShareToChoose;
                State[StoryAt + 3] = (float)m.Dark;
                State[StoryAt + 4] = (int)m.Gauge;
                State[StoryAt + 5] = (float)m.GaugeValue;
                State[StoryAt + 6] = m.Introduced != null ? 1 : 0;
                State[StoryAt + 7] = _storySaves;
                Narration n = _campaign.Narration;
                State[StoryAt + 8] = n.Letters;
                State[StoryAt + 9] = n.Lips;
                State[StoryAt + 10] = n.Number;
                State[StoryAt + 11] = (float)n.Heard;
            }
        }

        // From the airfield, as the buildings are. Returns the number of lights.
        private static int WriteFight(CombatDirector fight)
        {
            for (int k = 0; k < FightCounts.Length; k++)
            {
                FightCounts[k] = fight.Models.CountOf((CombatModel)k);
            }

            for (int k = 0; k < fight.Models.Count; k++)
            {
                ref readonly ModelPlace p = ref fight.Models.Places[k];
                int at = k * ModelSize;
                Turn(FightModels, at, p.position);
                FightModels[at + 3] = (float)p.size;
                FightModels[at + 4] = (float)Math.Sin(p.heading);
                FightModels[at + 5] = (float)Math.Cos(p.heading);
                FightModels[at + 6] = (float)-p.pitch;
                FightModels[at + 7] = (float)p.roll;
            }

            fight.Lights.Lamps.AsSpan(0, fight.Lights.Count).CopyTo(FightLamps);
            return fight.Lights.Count;
        }

        // Every piece keeps its place for as long as it exists, so its bones are only written once.
        private static void WritePieces(DebrisField debris, in Vec3d eye)
        {
            for (int k = 0; k < DebrisField.Capacity; k++)
            {
                ref readonly DebrisPiece piece = ref debris[k];
                int at = k * PieceSize, last = (int)Pieces[at];
                Pieces[at] = piece.id;
                if (piece.id == 0)
                {
                    continue;
                }

                Pieces[at + 1] = piece.parts & 0xffffff;
                Pieces[at + 2] = (float)piece.scorch;
                Turn(Pieces, at + 4, piece.position - eye);
                Turn(Pieces, at + 7, piece.attitude.Rotate(new Vec3d(0, 1, 0)));
                Turn(Pieces, at + 10, piece.attitude.Rotate(new Vec3d(0, 0, -1)));
                Turn(Pieces, at + 13, piece.attitude.Rotate(new Vec3d(1, 0, 0)));
                if (piece.id != last)
                {
                    WriteBones(Pieces, at + PieceHead, piece.pose, piece.parts);
                }
            }
        }

        private static void Place(ref int i, in Vec3d p) => Axis(ref i, p);

        private static void Axis(ref int i, in Vec3d v)
        {
            Turn(State, i, v);
            i += 3;
        }

        private static void Turn(float[] target, int at, in Vec3d v)
            => FrameConversion.ToUnity(v, out target[at], out target[at + 1], out target[at + 2]);

        private static void Put(ref int i, in Tint c)
        {
            State[i++] = (float)c.r;
            State[i++] = (float)c.g;
            State[i++] = (float)c.b;
        }

        private static void WriteBones(float[] target, int at, in AirframePose pose, uint parts)
        {
            _rig.Evaluate(pose, parts);
            for (int b = 0; b < _rig.Bones.Length; b++)
            {
                WriteBone(target, at + b * 12, _rig.Bones[b]);
            }
        }

        /// <summary>Three rows that take a point of the model at rest to the aircraft's axes: right, up, forward.</summary>
        private static void WriteBone(float[] target, int at, in RigTransform bone)
        {
            Vec3d right = bone.rotation.Rotate(new Vec3d(0, bone.scale, 0)), up = bone.rotation.Rotate(new Vec3d(0, 0, -bone.scale)),
                forward = bone.rotation.Rotate(new Vec3d(bone.scale, 0, 0)), p = bone.offset;
            target[at] = (float)right.y;
            target[at + 1] = (float)up.y;
            target[at + 2] = (float)forward.y;
            target[at + 3] = (float)p.y;
            target[at + 4] = (float)-right.z;
            target[at + 5] = (float)-up.z;
            target[at + 6] = (float)-forward.z;
            target[at + 7] = (float)-p.z;
            target[at + 8] = (float)right.x;
            target[at + 9] = (float)up.x;
            target[at + 10] = (float)forward.x;
            target[at + 11] = (float)p.x;
        }

        /// <summary>
        /// Lines for one surface: 0 is the overlay, 1 to 3 the cockpit displays. Returns the vertex count; the index count is in the
        /// first list entry. The address may change when the arrays grow, so the page asks for both.
        /// </summary>
        [JSExport]
        internal static int Lines(int surface)
        {
            if (surface == 0)
            {
                _session.DrawOverlay(Canvas);
            }
            else
            {
                _session.DrawScreen((FlightSession.CockpitScreen)(surface - 1), Canvas);
            }

            if (Canvas.VertexCount > _lineVertices.Length || Canvas.IndexCount > _lineIndices.Length)
            {
                _lineVertices = GC.AllocateArray<CanvasVertex>(Canvas.VertexCount * 2, pinned: true);
                _lineIndices = GC.AllocateArray<int>(Canvas.IndexCount * 2, pinned: true);
            }

            Array.Copy(Canvas.Vertices, _lineVertices, Canvas.VertexCount);
            Array.Copy(Canvas.Indices, _lineIndices, Canvas.IndexCount);
            Lists[0] = Canvas.IndexCount;
            Lists[1] = Address(_lineVertices);
            Lists[2] = Address(_lineIndices);
            return Canvas.VertexCount;
        }

        /// <summary>Moves terrain and trees along with the viewer. Lists: released ids, then visible chunks, then visible tree tiles.</summary>
        [JSExport]
        internal static void Stream(double detail, double treeRange)
        {
            Vec3d eye = _session.Camera.Goal.position;
            Chunks.Also = Trees.Also = _session.AlsoNear(out Vec3d place) ? place : (Vec3d?)null;
            Chunks.DetailFactor = detail;
            Chunks.Update(eye.x, eye.y, -eye.z);
            Trees.Range = treeRange;
            Trees.Update(eye.x, eye.y);
            int i = 3;
            foreach (int id in Released)
            {
                Lists[i++] = id;
            }

            Lists[0] = Released.Count;
            Released.Clear();
            int visible = 0;
            foreach (ChunkMesh mesh in Chunks.Visible)
            {
                if (ChunkIds.TryGetValue(mesh, out int id))
                {
                    Lists[i++] = id;
                    visible++;
                }
            }

            Lists[1] = visible;
            visible = 0;
            foreach (TreeTile tile in Trees.Visible)
            {
                if (TileIds.TryGetValue(tile, out int id))
                {
                    Lists[i++] = id;
                    visible++;
                }
            }

            Lists[2] = visible;
        }

        /// <summary>
        /// Builds the most urgent chunk that contains something and returns its id, or 0 when nothing is missing. Lists: level, x, z,
        /// index count (0 for the standard list); state 110 and 111 hold the lowest and highest point.
        /// </summary>
        [JSExport]
        internal static int BuildChunk()
        {
            while (Chunks.TryTakeRequest(out ChunkKey key))
            {
                ChunkMesh mesh = Mesher.Build(key);
                float[] positions = mesh.Positions;
                int[] indices = mesh.Indices;
                Chunks.Submit(mesh);
                if (mesh.Empty)
                {
                    continue;
                }

                Array.Copy(positions, Chunk, positions.Length);
                Lists[0] = key.Level;
                Lists[1] = key.X;
                Lists[2] = key.Z;
                Lists[3] = 0;
                if (!mesh.Regular)
                {
                    Array.Copy(indices, ChunkIndices, indices.Length);
                    Lists[3] = indices.Length;
                }

                State[110] = mesh.MinHeight;
                State[111] = mesh.MaxHeight;
                mesh.Positions = null;
                mesh.Indices = null;
                ChunkIds[mesh] = _nextId;
                return _nextId++;
            }

            return 0;
        }

        [JSExport]
        internal static int PendingChunks() => Chunks.PendingCount;

        /// <summary>
        /// Builds the nearest missing tile of trees: its id, or 0 when none is missing. Lists: x, z, conifers, broadleaves; the
        /// bulk array holds the conifers and then the broadleaves; state 110 and 111 the lowest and highest foot.
        /// </summary>
        [JSExport]
        internal static int BuildTrees()
        {
            while (Trees.TryTakeRequest(out int x, out int z))
            {
                _tile = Scatter.Build(x, z);
                Trees.Submit(_tile);
                if (_tile.ConiferCount + _tile.BroadleafCount == 0)
                {
                    continue;
                }

                Array.Copy(_tile.Conifers, 0, _bulk, 0, _tile.Conifers.Length);
                Array.Copy(_tile.Broadleaves, 0, _bulk, _tile.Conifers.Length, _tile.Broadleaves.Length);
                Lists[0] = x;
                Lists[1] = z;
                Lists[2] = _tile.ConiferCount;
                Lists[3] = _tile.BroadleafCount;
                State[110] = _tile.MinHeight;
                State[111] = _tile.MaxHeight;
                TileIds[_tile] = _nextId;
                return _nextId++;
            }

            return 0;
        }

        /// <summary>All buildings: kind, east, up, north, heading in radians and scale. Returns their number.</summary>
        [JSExport]
        internal static int Props()
        {
            int count = 0;
            void Add(in PropPlacement p, double up)
            {
                int o = count++ * 6;
                _bulk[o] = (int)p.Kind;
                _bulk[o + 1] = (float)p.East;
                _bulk[o + 2] = (float)up;
                _bulk[o + 3] = (float)p.North;
                _bulk[o + 4] = (float)(p.HeadingDeg * SimMath.Deg2Rad);
                _bulk[o + 5] = (float)p.Scale;
            }

            foreach (PropPlacement p in AirfieldLayout.Props)
            {
                Add(p, AirfieldLayout.Elevation);
            }

            foreach (PropPlacement p in Scatter.BuildSettlements())
            {
                Add(p, Terrain.Height(p.North, p.East));
            }

            return count;
        }

        /// <summary>All lamps, 12 floats each, in the bulk array.</summary>
        [JSExport]
        internal static int Lamps()
        {
            LampInstance[] lamps = LampTable.Build(Terrain, _session?.LampGroups);
            MemoryMarshal.Cast<LampInstance, float>(lamps).CopyTo(_bulk);
            return lamps.Length;
        }

        /// <summary>The disc of water: vertices in the bulk array, indices behind them. Lists: vertex count, index count.</summary>
        [JSExport]
        internal static void Ocean()
        {
            OceanGrid.Build(out float[] positions, out int[] indices);
            positions.CopyTo(_bulk, 0);
            MemoryMarshal.Cast<int, float>(indices).CopyTo(_bulk.AsSpan(positions.Length));
            Lists[0] = positions.Length / 3;
            Lists[1] = indices.Length;
        }

        [JSExport]
        internal static void StandardIndices() => TerrainMesher.StandardIndices.CopyTo(ChunkIndices, 0);

        [JSExport]
        internal static string GuideMessage() => _session.Guide.Message;

        /// <summary>Where a message can stand: from where to where, and how far above the lower edge. Then where the goal of a flight begins, below the readings.</summary>
        [JSExport]
        internal static double[] MessagePlace()
        {
            FreeSpace free = _session.Free;
            return new[] { free.messageLeft, free.messageRight, free.messageBottom, free.Wishes };
        }

        [JSExport]
        internal static string LandingReport()
        {
            LandingReport r = _session.LastLanding;
            return FormattableString.Invariant(
                $"{{\"grade\":\"{r.grade}\",\"score\":{r.score},\"sink\":{r.sinkFpm:0},\"knots\":{r.speedKnots:0},\"centre\":{r.centrelineOffset:0.0},\"aim\":{r.longitudinalError:0},\"rollout\":{r.rollout:0},\"bounces\":{r.bounces},\"off\":{(r.offRunway ? "true" : "false")}}}");
        }

        /// <summary>What to say about a lost aircraft: a line for the heading, the rest for the text.</summary>
        [JSExport]
        internal static string LossReport() => _session.Loss.Title(_words) + "\n" + _session.Loss.Text(_words, _settings.display.Everyday);

        /// <summary>A speed in knots, a height in feet or a sinking speed in feet per minute, in the units and the language of the player.</summary>
        [JSExport]
        internal static string Figure(string kind, double value)
        {
            bool everyday = _settings.display.Everyday;
            return kind == "speed" ? Figures.Speed(_words, value, everyday)
                : kind == "height" ? Figures.Height(_words, value, everyday) : Figures.Sinking(_words, value, everyday);
        }

        /// <summary>Height in metres and spread of an average conifer and an average broadleaf.</summary>
        [JSExport]
        internal static double[] TreeShapes() => new[]
        {
            SceneryScatter.ConiferHeight, SceneryScatter.ConiferSpread, SceneryScatter.BroadleafHeight, SceneryScatter.BroadleafSpread,
        };

        [JSExport]
        internal static void TuneQuality(int fps, double lowest, double highest) => Governor.Configure(fps, lowest, highest);

        /// <summary>Reports a frame time and returns resolution share + 10 * reduction.</summary>
        [JSExport]
        internal static double Quality(double frameMs)
        {
            Governor.Report(frameMs);
            return Governor.Scale + 10 * Governor.Reduction;
        }
    }
}
