using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Audio;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Hud;
using BlackHorizon.Localisation;
using BlackHorizon.World;

namespace BlackHorizon.Gameplay
{
    public enum StartPoint
    {
        Runway,
        Approach,
        OverTheIslands,
        FjordRun,
        /// <summary>Parked between the hangars. Scenes of the story take place around it; nobody flies from there.</summary>
        Apron,
    }

    public enum SessionPhase
    {
        Flying,
        Crashed,
    }

    /// <summary>Moments worth a sound, a vibration or a panel.</summary>
    public enum SessionCue
    {
        Click,
        ThrottleGate,
        ThrottleGateThrough,
        GearMoving,
        GearLocked,
        GearBlocked,
        Liftoff,
        Touchdown,
        Scrape,
        OverStress,
        Crash,
        Landed,
        GuideStep,
        PauseRequested,
        Warning,
        /// <summary>Something was torn off the aircraft.</summary>
        PartLost,
        /// <summary>A piece came down on the ground or the water.</summary>
        Debris,
        /// <summary>A damaged aircraft was brought back and is whole again.</summary>
        Repaired,
        /// <summary>One shot of the cannon.</summary>
        CannonShot,
        MissileAway,
        BombAway,
        FlaresAway,
        /// <summary>The ring is full: a missile would hit.</summary>
        LockedOn,
        /// <summary>A weapon has nothing left, or the ring is not full yet.</summary>
        WeaponRefused,
        /// <summary>The value is how big it is, 1 for a missile.</summary>
        Explosion,
        /// <summary>The value is what it was worth.</summary>
        TargetDestroyed,
        /// <summary>One beep of the warning that a launcher takes aim.</summary>
        Targeted,
        /// <summary>One beep while a missile is on its way. The value is the seconds left.</summary>
        MissileComing,
        /// <summary>It missed.</summary>
        Dodged,
        /// <summary>The value is 1 for a missile and less for a gun.</summary>
        AircraftHit,
        /// <summary>Back at the base, all weapons are loaded again. <see cref="Repaired"/> stands for both.</summary>
        Rearmed,
        /// <summary>Enemy fighters are here. The value is how many.</summary>
        FightersComing,
        /// <summary>One of them passes close by.</summary>
        FlyBy,
        /// <summary>None of them is left.</summary>
        SkyClear,
        /// <summary>Somebody begins to talk on the radio.</summary>
        Radio,
        /// <summary>A mark on the display was nothing but a mark.</summary>
        Vanished,
        /// <summary>The camera under the nose has taken a picture.</summary>
        Photo,
        /// <summary>One beep of a signal that the player looks for. The value is how strong it is, 0..1.</summary>
        Signal,
        ParcelLanded,
    }

    public struct SessionEvent
    {
        public SessionCue cue;
        /// <summary>Metres per second for contacts, 0..1 or an enum value for others.</summary>
        public double value;
        public CrashCause cause;
        /// <summary>One bit per <see cref="AirframePart"/> that came off.</summary>
        public uint parts;
        public Vec3d position;
        /// <summary>0..1, how loud its sound is where the camera is.</summary>
        public double loudness;
    }

    public struct FlightPlan
    {
        public StartPoint start;
        /// <summary>Local solar time, 0..24.</summary>
        public double hour;
        public WeatherKind weather;
        public bool guided;
        /// <summary>A flight of the story: nobody comes unless the story sends them.</summary>
        public bool story;
        /// <summary>In the story: there is something on the islands that shoots.</summary>
        public bool targets;
        /// <summary>It begins in the air at a place of its own, and not at one of the start points.</summary>
        public bool placed;
        public Vec3d position;
        /// <summary>Radians from north, metres per second, and 0..1 of the tanks.</summary>
        public double heading;
        public double speed;
        public double fuel;
    }

    /// <summary>What the platform layer reads from the device each frame.</summary>
    public struct SessionInput
    {
        /// <summary>Gravity in the screen frame; zero when there is no motion sensor.</summary>
        public Vec3d gravity;
        public HardwareInput hardware;
    }

    /// <summary>
    /// One flight from start to landing or crash. Owns the simulation and everything that reacts to it, and
    /// decides in which order they run. Front ends feed it touches and time, then draw what it reports.
    /// </summary>
    public sealed class FlightSession
    {
        private const double ApproachStartDistance = 7600;
        private const double HudFade = 6;
        /// <summary>The arcade scheme leaves this share of the fuel in the tanks, whatever happens.</summary>
        private const double ArcadeReserve = 0.25;
        /// <summary>Runway that has to lie ahead for a touchdown to make sense, metres.</summary>
        private const double RunwayToStop = 900;
        /// <summary>Seconds from a crash to the word about it: after a hard one there is more to see.</summary>
        private const double WreckShown = 3.6;
        private const double RestShown = 2.6;
        /// <summary>Nobody has to watch a fall from high up to the end.</summary>
        private const double LongestFall = 9;
        /// <summary>Standing still for this long repairs the aircraft.</summary>
        private const double RepairSeconds = 1.5;
        private const double NoticeSeconds = 4;
        /// <summary>The word about one damaged zone, before the next one takes its place. The fight has its news there as well.</summary>
        private const double ZoneSeconds = 3;
        /// <summary>Closer than this nobody needs a sign that says where the base is, metres.</summary>
        private const double HomeInSight = 2500;
        /// <summary>A blow like this, m/s, leaves no part on another.</summary>
        private const double Shattering = 32;
        /// <summary>What breaks within this many seconds belongs to one blow, or to one accident.</summary>
        private const double OneBlow = 0.8;
        private const double OneAccident = 10;
        /// <summary>Seconds after which contact counts as a new one.</summary>
        private const double OneTouch = 1.5;
        /// <summary>An aircraft that hits the ground this many seconds after it fell for want of speed was lost to that.</summary>
        private const double AfterFall = 5;
        /// <summary>Seconds between the sounds of pieces that come down; closer together they only make noise.</summary>
        private const double BetweenThuds = 0.09;
        /// <summary>The player may want to look down through the view of the bomb once a target is this close to the fence, and from about this high, metres.</summary>
        private const double FenceMatters = 2500;
        private const double FenceSeenFrom = 680;
        /// <summary>Where the aircraft stands while people talk: metres north and east of the middle of the runway. Its nose points south.</summary>
        private const double ApronNorth = 392;
        private const double ApronEast = 330;

        private readonly Runways _runways = new Runways();
        private readonly LandingJudge _judge = new LandingJudge();
        private readonly FlightDisplay _display = new FlightDisplay();
        private readonly CombatDisplay _combatDisplay = new CombatDisplay();
        private readonly CastDisplay _castDisplay = new CastDisplay();
        private readonly MiniMap _map;
        private readonly MapLight[] _lights = new MapLight[AirfieldLayout.Lighthouses.GetLength(0)];
        private readonly TouchControlsView _controlsView = new TouchControlsView();
        private readonly MfdPages _pages = new MfdPages();
        private readonly StandardAtmosphere _atmosphere = new StandardAtmosphere();

        private ScreenLayout _layout = ScreenLayout.Phone;
        private double _hudOpacity;
        private double _time;
        private double _lastGear;
        private Vec3d _cameraVelocity;
        private Vec3d _lastCamera;
        private Warning _lastWarnings;
        private Vec3d[] _glass;
        private LossReport _loss;
        private CrashCause _firstCause;
        private double _firstKnots;
        private double _firstBreak;
        private double _lastBreak;
        private double _touchKnots;
        private double _lastTouch;
        private double _lastFall;
        private bool _lost;
        private int _wreck;
        private Vec3d _wreckVelocity;
        private double _sinceLost;
        private double _standing;
        private HudNotice _notice;
        private double _noticeAge;
        /// <summary>One bit for every zone whose damage the player has been told about.</summary>
        private uint _zonesTold;
        private double _lastThud;

        public AircraftSimulation Aircraft { get; }
        public PilotControls Controls { get; }
        public CameraDirector Camera { get; } = new CameraDirector();
        public WarningSystem Warnings { get; }
        public AirframeEffects Effects { get; } = new AirframeEffects();
        public AircraftLamps Lamps { get; } = new AircraftLamps();
        /// <summary>Smoke, spray, fire and trails that stay behind in the world.</summary>
        public EffectsDirector Trails { get; } = new EffectsDirector();
        public FlightSoundscape Sound { get; } = new FlightSoundscape();
        public FlightGuide Guide { get; } = new FlightGuide();
        public SkyClock Sky { get; } = new SkyClock();
        public CalderCoast Terrain { get; }
        public SceneryScatter Scatter { get; }
        public WorldGround Ground { get; }
        public PilotLog Log { get; }
        /// <summary>The fight with the targets on the ground and the fighters, or nothing when the aircraft carries no weapons.</summary>
        public CombatDirector Combat { get; }
        /// <summary>The flight of the story, while there is one.</summary>
        public Mission Story { get; }
        /// <summary>Which lamps in the region burn.</summary>
        public LampGroups LampGroups { get; } = new LampGroups();
        /// <summary>0..1, how strongly windows and lamps stand out. Without power there is no light in any house, whatever the hour.</summary>
        public double LampPower => LampGroups.Burns(LampGroup.Houses) ? Sky.State.lamps : 0;

        public FlightPlan Plan { get; private set; }
        public Weather Weather { get; private set; }
        public SessionPhase Phase { get; private set; }
        public bool Paused { get; private set; }
        public LandingReport LastLanding { get; private set; }
        public CrashCause CrashCause { get; private set; }
        /// <summary>The aircraft is out of control or gone. Nothing the player does changes that.</summary>
        public bool Lost => _lost;
        /// <summary>It is lost, and there was time enough to see what happened.</summary>
        public bool Over => Phase == SessionPhase.Crashed ? SinceCrash > (_loss.resting ? RestShown : WreckShown) : _lost && _sinceLost > LongestFall;
        public LossReport Loss => _loss;
        /// <summary>What the display says about the aircraft now.</summary>
        public HudNotice Says => _noticeAge < (_notice < HudNotice.LeftWing ? NoticeSeconds : ZoneSeconds) ? _notice : HudNotice.None;
        /// <summary>Seconds since the crash, for the front end's timing.</summary>
        public double SinceCrash { get; private set; }
        public RunwayGuide Runway => _runways.Active;

        /// <summary>Interpolated pose for rendering.</summary>
        public Vec3d Position { get; private set; }
        public Quatd Attitude { get; private set; }
        public AirframePose Pose { get; private set; }
        public CameraView View { get; private set; }
        /// <summary>How much the flight display shows and how strongly. After a change, call <see cref="SettingsChanged"/>.</summary>
        public DisplaySettings Display { get; set; } = new DisplaySettings();
        /// <summary>How hard the opponents make it. It can change in the middle of a flight.</summary>
        public Difficulty Difficulty
        {
            set
            {
                if (Combat != null)
                {
                    Combat.Battle.Difficulty = value;
                }
            }
        }

        /// <summary>Hides the flight display and controls, for screenshots and menus.</summary>
        public bool HudVisible { get; set; } = true;
        /// <summary>How far the clouds have drifted since the start, metres north and east.</summary>
        public Vec3d CloudDrift { get; private set; }
        /// <summary>Wind at the height of a windsock.</summary>
        public Vec3d FieldWind => Aircraft.Wind.MeanWind(8);

        /// <summary>The model the front end draws: it knows the head-up display glass and where effects start.</summary>
        public RigDefinition Model
        {
            set
            {
                _glass = value.glass;
                Trails.Attach(value);
                Lamps.Attach(value);
            }
        }

        /// <summary>Language of the flight display and the lesson. Can change at any time.</summary>
        public TextTable Texts
        {
            set
            {
                var words = new HudWords(value);
                _display.Words = words;
                _combatDisplay.Words = words;
                _controlsView.Words = words;
                _pages.Words = words;
                _castDisplay.Words = words;
                Guide.Texts = value;
                Story.Language = value.Language;
            }
        }

        public event Action<SessionEvent> EventRaised;

        /// <param name="weapons">Nothing for an aircraft without weapons, in a region without targets.</param>
        public FlightSession(AircraftConfig aircraft, ControlSettings controls, PilotLog log, CalderCoast terrain = null, WeaponsConfig weapons = null)
        {
            Terrain = terrain ?? new CalderCoast();
            Ground = new WorldGround(Terrain);
            _map = new MiniMap(Terrain.Shore);
            Log = log;
            Weather = Weather.For(WeatherKind.Clear);
            Aircraft = new AircraftSimulation(aircraft, Ground, new WindField(Weather.Wind, 20340611));
            Aircraft.EventRaised += OnFlightEvent;
            Scatter = new SceneryScatter(Terrain);
            var obstacles = new FlightObstacles(new WorldObstacles(Terrain, Scatter));
            Aircraft.Obstacles = Trails.Debris.Obstacles = obstacles;
            Trails.Debris.Hit += ComeDown;
            Controls = new PilotControls(controls, aircraft);
            Controls.Touch.CommandRaised += OnCommand;
            Controls.Touch.HapticRequested += cue => Raise(
                cue == HapticCue.Gate ? SessionCue.ThrottleGate
                : cue == HapticCue.GateThrough ? SessionCue.ThrottleGateThrough : SessionCue.Click);
            Warnings = new WarningSystem(aircraft);
            Guide.StepReached += step => Raise(SessionCue.GuideStep, (double)step);
            _glass = DefaultGlass(aircraft.geometry.pilotEye);
            Story = new Mission(this);
            obstacles.Cast = Story.Cast;
            if (weapons != null)
            {
                Combat = new CombatDirector(this, weapons);
                obstacles.Targets = Combat.Battle.Targets;
                Guide.Battle = Combat.Battle;
            }
        }

        /// <summary>Glass 0.62 m ahead of the eye, 15 degrees to each side, 13 down and 8 up.</summary>
        private static Vec3d[] DefaultGlass(in Vec3d eye)
        {
            const double Ahead = 0.62;
            double side = Ahead * Math.Tan(15 * SimMath.Deg2Rad);
            double down = Ahead * Math.Tan(13 * SimMath.Deg2Rad), up = Ahead * Math.Tan(8 * SimMath.Deg2Rad);
            return new[]
            {
                eye + new Vec3d(Ahead, -side, down),
                eye + new Vec3d(Ahead, side, down),
                eye + new Vec3d(Ahead, side, -up),
                eye + new Vec3d(Ahead, -side, -up),
            };
        }

        public void SetLayout(in ScreenLayout layout)
        {
            _layout = layout;
            Controls.Touch.SetLayout(layout);
        }

        /// <summary>Applies changes from the settings screen without interrupting the flight.</summary>
        public void SettingsChanged()
        {
            Controls.Settings.Sanitise();
            Controls.Touch.CancelAll();
            Controls.Touch.SetLayout(_layout);
            Controls.Gyro.Recentre();
            Controls.Arcade.Hold(Aircraft.State, Aircraft.Telemetry.weightOnWheels);
            Display.Sanitise();
            Guide.Everyday = Display.Everyday;
            Guide.Refresh(Controls);
        }

        public void Begin(in FlightPlan plan)
        {
            if (!plan.story)
            {
                Story.Close();
            }

            Plan = plan;
            SetConditions(plan.hour, plan.weather);

            bool onGround = !plan.placed && (plan.start == StartPoint.Runway || plan.start == StartPoint.Apron);
            bool gearDown = onGround || !plan.placed && plan.start == StartPoint.Approach;
            switch (plan.start)
            {
                case var _ when plan.placed:
                    _runways.Use(Runways.IntoWind(Weather.Wind, Runways.West));
                    Aircraft.ResetInFlight(plan.position, plan.heading, plan.speed, 0, plan.fuel, gearDown: false);
                    break;
                case StartPoint.Apron:
                    Aircraft.ResetOnGround(ApronNorth, ApronEast, Math.PI, 0.62);
                    break;
                case StartPoint.Runway:
                {
                    RunwayGuide r = Runways.IntoWind(Weather.Wind, Runways.West);
                    _runways.Use(r);
                    Vec3d p = r.threshold + r.direction * 45;
                    Aircraft.ResetOnGround(p.x, p.y, Heading(r), 0.62);
                    break;
                }
                case StartPoint.Approach:
                {
                    RunwayGuide r = Runways.IntoWind(Weather.Wind, Runways.East);
                    _runways.Use(r);
                    Aircraft.ResetInFlight(Runways.OnGlidePath(r, ApproachStartDistance), Heading(r),
                        150 * SimMath.KnotsToMs, -r.glidePathDeg * SimMath.Deg2Rad, 0.35, gearDown: true);
                    break;
                }
                case StartPoint.FjordRun:
                    Aircraft.ResetInFlight(new Vec3d(7850, -900, -190), 88 * SimMath.Deg2Rad, 200, 0, 0.6, gearDown: false);
                    break;
                default:
                    Aircraft.ResetInFlight(new Vec3d(-1500, -21500, -900), 70 * SimMath.Deg2Rad, 190, 0, 0.7, gearDown: false);
                    break;
            }

            Controls.Reset(Aircraft.State, Aircraft.Telemetry, gearDown);
            Warnings.Reset();
            Effects.Reset();
            Combat?.Begin(plan.story, !plan.story || plan.targets);
            Trails.Clear();
            _judge.Reset();
            _lastGear = Aircraft.Telemetry.gear;
            _lastWarnings = Warning.None;
            _hudOpacity = 0;
            LastLanding = default;
            Phase = SessionPhase.Flying;
            Paused = false;
            SinceCrash = _sinceLost = _standing = 0;
            _loss = default;
            _firstCause = CrashCause.None;
            _firstBreak = _lastBreak = _lastTouch = _lastThud = _lastFall = -1000;
            CrashCause = CrashCause.None;
            _lost = false;
            _wreck = 0;
            _notice = HudNotice.None;
            _zonesTold = 0;
            Camera.Restart();
            Aircraft.GetInterpolatedPose(out Vec3d position, out Quatd attitude);
            Position = position;
            Attitude = attitude;
            Pose = AirframePose.From(Aircraft, Controls.Last);
            Camera.Update(Subject(), 0);
            _lastCamera = Camera.Pose.position;
            _cameraVelocity = Aircraft.State.velocity;
            View = new CameraView(Camera.Pose, _layout.width, _layout.height);
            if (plan.guided)
            {
                Guide.Start(plan.start, Controls);
            }
            else
            {
                Guide.Stop();
            }
        }

        /// <summary>Changes the time of day and the weather without touching the aircraft; the menu shows a choice at once.</summary>
        public void SetConditions(double hour, WeatherKind weather)
        {
            FlightPlan plan = Plan;
            plan.hour = hour;
            plan.weather = weather;
            Plan = plan;
            Weather = Weather.For(weather);
            Aircraft.Wind.Settings = Weather.Wind;
            Ground.Wetness = Weather.Wetness;
            Sky.Hour = hour;
            Sky.VisibilityKm = Weather.VisibilityKm;
            Sky.Update(0);
        }

        private static double Heading(in RunwayGuide r) => Math.Atan2(r.direction.y, r.direction.x);

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Release();
        }

        /// <summary>Forgets every finger and key, for example when another app comes to the front. A bomb that was only aimed does not drop.</summary>
        public void Release()
        {
            Controls.Touch.CancelAll();
            Combat?.Bombing.Cancel(said: false);
            if (Camera.Mode == CameraMode.Bomb)
            {
                Camera.Return();
            }
        }

        /// <summary>
        /// A scene of the story. The world goes on as always, the aircraft stands on the apron, and the camera looks at what the scene is about.
        /// </summary>
        /// <param name="shot">Where the camera stands, or nothing to walk around the aircraft.</param>
        /// <param name="dark">Without power: no lamp burns and no window is lit, until the next scene.</param>
        public void ShowScene(Story.Shot shot, double hour, WeatherKind weather, bool dark = false)
        {
            if (!Plan.story || Plan.start != StartPoint.Apron || Plan.placed || Plan.weather != weather)
            {
                Begin(new FlightPlan { start = StartPoint.Apron, hour = hour, weather = weather, story = true });
            }

            SetConditions(hour, weather);
            LampGroups.Dark = dark ? LampGroups.All : LampGroups.Usual;
            Sky.Brightness = shot?.Light ?? 1;
            if (shot == null)
            {
                Camera.SetMode(CameraMode.Orbit);
                return;
            }

            Camera.Stage(new Vec3d(shot.From[1], shot.From[0], -shot.From[2]), new Vec3d(shot.At[1], shot.At[0], -shot.At[2]), shot.Fov, shot.Drift);
        }

        /// <summary>
        /// The story cuts to something that cannot be seen from the aircraft. That flies on by itself meanwhile, nobody does it any harm, and
        /// nothing on the glass does anything.
        /// </summary>
        internal void Show(in Vec3d from, in Vec3d at, double fovDeg, double drift, double light)
        {
            Combat?.Bombing.Cancel(said: false);
            Combat?.Battle.LetOff();
            Controls.Touch.Resting = true;
            Camera.Stage(from, at, fovDeg, drift);
            Sky.Brightness = light;
            _hudOpacity = 0;
        }

        /// <summary>Back to the view the player flies with.</summary>
        internal void ShowFlight()
        {
            Controls.Touch.Resting = false;
            Sky.Brightness = 1;
            if (Camera.Mode == CameraMode.Scene)
            {
                Camera.Return();
            }
        }

        /// <summary>Everything is whole and loaded again, without a landing.</summary>
        internal void Mend()
        {
            if (Aircraft.Damage.Any)
            {
                Aircraft.Repair(Controls.Last.throttle);
                Notice(HudNotice.Repaired);
            }

            Combat?.Rearm();
        }

        /// <summary>Same flight again. After losing the aircraft on approach, straight back to the approach.</summary>
        public void Restart()
        {
            if (Story.State != MissionState.None)
            {
                Story.Retry();
                return;
            }

            FlightPlan plan = Plan;
            if (_lost && Aircraft.Telemetry.gearHandleDown && !Aircraft.Telemetry.weightOnWheels
                && Guide.Step >= GuideStep.ReturnToBase)
            {
                plan.start = StartPoint.Approach;
            }

            Begin(plan);
        }

        public void Update(in SessionInput input, double dt)
        {
            dt = SimMath.Clamp(dt, 0, 0.1);
            Controls.Touch.ConsumeLook(out double lookX, out double lookY);
            Camera.Look(lookX, lookY, Controls.Touch.LookHeld);
            if (Paused)
            {
                Camera.Update(Subject(), 0);
                View = new CameraView(Camera.Pose, _layout.width, _layout.height);
                return;
            }

            double real = dt;
            if (StandsStill)
            {
                Wait(dt);
                return;
            }

            if (Story.Frozen)
            {
                Story.Direct(real, 0);
                Camera.Update(Subject(), 0);
                View = new CameraView(Camera.Pose, _layout.width, _layout.height);
                return;
            }

            dt *= Story.Pace;
            _time += dt;
            _noticeAge += dt;
            _sinceLost += _lost ? dt : 0;
            Combat?.Bombing.Read(input.hardware.bomb, MayAim, dt);
            if (Phase == SessionPhase.Flying)
            {
                Fly(input, dt);
            }
            else
            {
                SinceCrash += dt;
                if (Trails.Debris.TryFind(_wreck, out DebrisPiece wreck))
                {
                    Position = wreck.centre;
                    Attitude = wreck.attitude;
                    _wreckVelocity = wreck.velocity;
                }
                else
                {
                    _wreckVelocity = Vec3d.Zero;
                }
            }

            Story.Move(dt);
            Combat?.Update(new PlayerState
            {
                flying = Fighting,
                cannon = (Controls.Touch.CannonHeld || input.hardware.cannon) && !LooksAway,
                peaceful = Guide.Teaching || LooksAway,
                landing = Controls.GearDown,
                braking = Controls.Braking,
                falling = Controls.Arcade.Falling,
            }, dt);
            Story.Direct(real, dt);
            if (Camera.InFlight && Aiming != (Camera.Mode == CameraMode.Bomb))
            {
                if (Aiming)
                {
                    Camera.SetMode(CameraMode.Bomb);
                }
                else
                {
                    Camera.Return();
                }
            }

            Camera.Update(Subject(), dt);
            View = new CameraView(Camera.Pose, _layout.width, _layout.height);
            FlightTelemetry t = Aircraft.Telemetry;
            Effects.Update(t, Weather.Humidity, dt);
            Trails.Update(new EffectsFrame
            {
                position = Position,
                attitude = Attitude,
                velocity = Aircraft.State.velocity,
                wind = Aircraft.Wind.MeanWind(t.radarAltitudeFt * SimMath.FeetToMetres),
                telemetry = t,
                wetness = Weather.Wetness,
                crashed = Phase == SessionPhase.Crashed,
                damage = Aircraft.Damage,
                groundHeight = Ground.Elevation(Position.x, Position.y),
            }, Effects, Ground, dt);
            CloudDrift += Aircraft.Wind.MeanWind(1800) * dt;
            Sky.Update(dt);
            Lamps.Update(Position, Attitude, Effects.Strobe, t.gear, Sky.State.lamps, Phase == SessionPhase.Crashed ? uint.MaxValue : Aircraft.Damage.Missing);
            Listen(t, dt);
            bool show = HudVisible && Phase == SessionPhase.Flying && Camera.InFlight;
            _hudOpacity = SimMath.Damp(_hudOpacity, show ? 1 : 0, HudFade, dt);
        }

        /// <summary>In a scene of the story, and before a flight of it, the aircraft stands or hangs where it is, and nothing is heard of it.</summary>
        public bool StandsStill => Story.State == MissionState.Ready || Story.State == MissionState.None && Plan.story && Plan.start == StartPoint.Apron;

        // Everything stands still but the sky, the sea and the camera.
        private void Wait(double dt)
        {
            _time += dt;
            Camera.Update(Subject(), dt);
            View = new CameraView(Camera.Pose, _layout.width, _layout.height);
            CloudDrift += Aircraft.Wind.MeanWind(1800) * dt;
            Sky.Update(dt);
            // In a scene nobody sits in the aircraft, and its lamps are out.
            Lamps.Update(Position, Attitude, Effects.Strobe, Aircraft.Telemetry.gear, Sky.State.lamps, Story.State == MissionState.None ? uint.MaxValue : 0);
            _hudOpacity = 0;
        }

        /// <summary>In the air and in one piece: nobody fights on the runway.</summary>
        private bool Fighting => Phase == SessionPhase.Flying && !_lost && !Aircraft.Telemetry.weightOnWheels;

        /// <summary>The player looks down through the view of the bomb, and the aircraft flies by itself.</summary>
        private bool Aiming => Combat != null && Combat.Bombing.Open;

        /// <summary>The story shows the player something else, and the aircraft flies by itself as well.</summary>
        private bool LooksAway => Story.Sight != MissionSight.Flight;

        /// <summary>Whoever is about to land or falls out of the sky has other worries.</summary>
        private bool MayAim => Fighting && !LooksAway && !Controls.GearDown && !Controls.GearWaiting && !(Controls.ArcadeActive && Controls.Arcade.Falling);

        /// <summary>
        /// Where the player hears from: where the view is, or with the aircraft while the view of the bomb is open. Nobody
        /// leaves the engine behind, not even on the way back.
        /// </summary>
        internal Vec3d Ear => Camera.Mode == CameraMode.Bomb ? Position + Attitude.Rotate(new Vec3d(-15, 0, -3)) : Camera.Goal.position;

        private double BetweenTheThumbs()
        {
            FreeSpace free = Free;
            return (0.5 * (free.messageLeft + free.messageRight) - _layout.CentreX) / (0.5 * _layout.height);
        }

        /// <summary>
        /// A second place, besides the one the view is at, where ground and trees should be ready: the aircraft while the view of the bomb
        /// is open or the story shows something else, and the place of such a view as soon as the fence has come near a target or the story is
        /// about to get there. False when there is none.
        /// </summary>
        public bool AlsoNear(out Vec3d place)
        {
            place = Position;
            if (Camera.Mode == CameraMode.Bomb || LooksAway)
            {
                return true;
            }

            if (Story.LooksSoon(out Vec3d shown))
            {
                place = shown;
                return true;
            }

            if (Combat == null || !Fighting || !Combat.Battle.Mark.Shown || !Combat.Battle.Targets.AnyWithin(Combat.Battle.Mark.Centre, FenceMatters))
            {
                return false;
            }

            place = Combat.Battle.Mark.Centre + new Vec3d(0, 0, -FenceSeenFrom);
            return true;
        }

        private void Fly(in SessionInput input, double dt)
        {
            RigidState state = Aircraft.State;
            FlightTelemetry before = Aircraft.Telemetry;
            var frame = new ControlFrame
            {
                state = state,
                telemetry = before,
                ground = Ground,
                runway = Ahead(_runways.Active),
                damage = Aircraft.Damage,
                gravity = input.gravity,
                hardware = input.hardware,
                aiming = Aiming || LooksAway,
                aimTurn = Aiming ? Combat.Bombing.Turn : 0,
            };
            bool wheels = Controls.GearDown;
            PilotInput pilot = Controls.Update(frame, dt);
            if (Controls.GearDown != wheels)
            {
                Raise(SessionCue.GearMoving, Controls.GearDown ? 1 : 0);
            }

            // Whoever wants to fly without a care does not have to count kilograms either.
            Aircraft.InfiniteFuel = Controls.ArcadeActive && before.fuelFraction < ArcadeReserve;
            Aircraft.Advance(dt, pilot);

            Aircraft.GetInterpolatedPose(out Vec3d position, out Quatd attitude);
            Position = position;
            Attitude = attitude;
            Pose = AirframePose.From(Aircraft, pilot);
            if (Phase == SessionPhase.Crashed)
            {
                return;
            }

            FlightTelemetry t = Aircraft.Telemetry;
            _runways.Follow(position, t.track);
            if (_lost)
            {
                return;
            }

            Repair(t, pilot, dt);
            FeelDamage();
            bool falling = Controls.ArcadeActive && Controls.Arcade.Falling;
            _lastFall = falling ? _time : _lastFall;
            bool guarded = Aiming || LooksAway || Controls.ArcadeActive && (Controls.Settings.groundGuard || Controls.LandsItself);
            Warnings.Update(Aircraft.State, t, guarded ? null : Ground, Controls.ArcadeActive, falling, dt);
            Warning raised = Warnings.Active & ~_lastWarnings;
            _lastWarnings = Warnings.Active;
            if (raised != Warning.None)
            {
                Raise(SessionCue.Warning, (int)raised);
            }

            Guide.Update(t, position, _runways.Active, Controls, dt);
            Log.Record(t, dt);
            if (_judge.Update(t, position, dt, out LandingReport report) && !Aircraft.Gear.Collapsed)
            {
                LastLanding = report;
                Log.Record(report);
                Raise(SessionCue.Landed, report.score);
            }

            bool locked = (t.gear >= 1 || t.gear <= 0) && _lastGear > 0 && _lastGear < 1;
            _lastGear = t.gear;
            if (locked)
            {
                Raise(SessionCue.GearLocked);
            }
        }

        // Whoever brings a damaged aircraft back and stops gets it mended, and new ammunition.
        private void Repair(in FlightTelemetry t, in PilotInput pilot, double dt)
        {
            bool damaged = Aircraft.Damage.Any, used = Combat != null && !Combat.Battle.Loaded;
            bool standing = (damaged || used) && t.weightOnWheels && t.groundSpeedKnots < 2 && !Aircraft.Gear.Collapsed;
            _standing = standing ? _standing + dt : 0;
            if (_standing <= RepairSeconds)
            {
                return;
            }

            _standing = 0;
            if (damaged)
            {
                Aircraft.Repair(pilot.throttle);
                Notice(HudNotice.Repaired);
                Raise(SessionCue.Repaired);
            }

            if (used)
            {
                Combat.Rearm();
                if (!damaged)
                {
                    Raise(SessionCue.Rearmed);
                }
            }
        }

        // Once a zone is damaged so much that one feels it, a word says what it does. Of several the worst.
        private void FeelDamage()
        {
            AirframeDamage damage = Aircraft.Damage;
            int worst = -1;
            for (int i = 0; i < AirframeDamage.ZoneCount; i++)
            {
                double felt = damage.Felt((AirframeZone)i);
                if (felt <= AirframeDamage.Noticed)
                {
                    _zonesTold &= ~(1u << i);
                    continue;
                }

                worst = (_zonesTold & 1u << i) == 0 && (worst < 0 || felt > damage.Felt((AirframeZone)worst)) ? i : worst;
            }

            if (worst >= 0 && Says < HudNotice.LeftWing)
            {
                _zonesTold |= 1u << worst;
                Notice(HudNotice.LeftWing + worst);
            }
        }

        private void Notice(HudNotice notice)
        {
            _notice = notice;
            _noticeAge = 0;
        }

        private static RunwayAhead Ahead(in RunwayGuide r) => new RunwayAhead
        {
            valid = r.valid,
            aim = r.AimPoint,
            direction = r.direction,
            slope = r.glidePathDeg * SimMath.Deg2Rad,
            before = r.aimDistance,
            behind = r.length - r.aimDistance - RunwayToStop,
        };

        private CameraSubject Subject()
        {
            FlightTelemetry t = Aircraft.Telemetry;
            double shake = Combat?.Shake ?? 0;
            return new CameraSubject
            {
                position = Position,
                attitude = Attitude,
                velocity = Phase == SessionPhase.Crashed ? _wreckVelocity : Aircraft.State.velocity,
                loadFactor = t.loadFactor,
                lateralG = t.lateralG,
                axialG = t.axialG,
                // Whoever stands somewhere else only feels what blows up there.
                shake = LooksAway ? shake : SimMath.Clamp01(t.buffet + (t.weightOnWheels ? 0.25 * SimMath.SmoothStep(20, 160, t.groundSpeedKnots) : 0)
                    + 0.12 * t.afterburner + shake),
                pilotEye = Aircraft.Config.geometry.pilotEye,
                calm = Controls.ArcadeActive,
                turning = Controls.ArcadeActive ? Controls.Arcade.Turning : 0,
                falling = Phase == SessionPhase.Flying && t.radarAltitudeFt > 250,
                wind = FieldWind,
                mark = Aiming ? Combat.Bombing.Place : Position,
                markRadius = Aiming ? Combat.Bombing.Around : 0,
                markGoesAlong = Aiming && Combat.Bombing.Marking,
                markRight = Aiming ? BetweenTheThumbs() : 0,
                ground = Ground,
            };
        }

        private void Listen(in FlightTelemetry t, double dt)
        {
            if (Phase == SessionPhase.Crashed)
            {
                Sound.Silence();
                return;
            }

            Vec3d camera = Ear;
            if (Camera.Cut || dt <= 0)
            {
                _cameraVelocity = Camera.Mode == CameraMode.Flyby ? Vec3d.Zero : Aircraft.State.velocity;
            }
            else
            {
                Vec3d measured = (camera - _lastCamera) / dt;
                // A flyby camera jumps to its next stand; that is not a speed anyone hears.
                measured = measured.Magnitude > 900 ? Vec3d.Zero : measured;
                _cameraVelocity = Vec3d.Lerp(_cameraVelocity, measured, 1 - Math.Exp(-10 * dt));
            }

            _lastCamera = camera;
            _atmosphere.Sample(Math.Max(0, -camera.z), out AtmosphereSample air);
            Sound.Update(t, new ListenerFrame
            {
                position = camera,
                velocity = _cameraVelocity,
                sourcePosition = Position,
                sourceVelocity = Aircraft.State.velocity,
                sourceForward = Attitude.Rotate(new Vec3d(1, 0, 0)),
                cockpit = Camera.Mode == CameraMode.Cockpit,
                speedOfSound = air.speedOfSound,
            }, dt);
        }

        private void OnCommand(ControlCommand command)
        {
            switch (command)
            {
                case ControlCommand.ToggleGear:
                    ToggleGear();
                    break;
                case ControlCommand.NextCamera:
                    NextView();
                    break;
                case ControlCommand.CancelBomb:
                    Combat?.Bombing.Cancel(said: true);
                    break;
                case ControlCommand.RecentreGyro:
                    Controls.Gyro.Recentre();
                    break;
                case ControlCommand.Pause:
                    Raise(SessionCue.PauseRequested);
                    break;
                default:
                    Use(command);
                    break;
            }
        }

        /// <summary>The next of the views in flight. Whoever is aiming a bomb leaves that view instead, without a bomb.</summary>
        public void NextView()
        {
            if (Aiming)
            {
                Combat.Bombing.Cancel(said: true);
            }
            else if (!LooksAway)
            {
                Camera.Next();
            }
        }

        /// <summary>Launches a missile, drops a bomb or drops flares. A key does the same as the button on the glass.</summary>
        public void Use(ControlCommand weapon)
        {
            if (LooksAway)
            {
                return;
            }

            switch (weapon)
            {
                case ControlCommand.LaunchMissile: Combat?.Battle.PressMissile(); break;
                case ControlCommand.DropBomb: Combat?.Battle.PressBomb(); break;
                case ControlCommand.DropFlares: Combat?.Battle.PressFlares(); break;
            }
        }

        /// <summary>
        /// Raises or lowers the wheels. Refused on the ground and at speeds that would tear the doors off, except in the
        /// arcade scheme, which slows down first.
        /// </summary>
        public void ToggleGear()
        {
            if (LooksAway)
            {
                return;
            }

            FlightTelemetry t = Aircraft.Telemetry;
            bool tooFast = !Controls.GearDown && t.calibratedKnots > Aircraft.Config.gear.maxExtendSpeedKnots;
            if (_lost || t.weightOnWheels || tooFast && !Controls.ArcadeActive)
            {
                Raise(SessionCue.GearBlocked);
                return;
            }

            if (tooFast || Controls.GearWaiting)
            {
                Controls.GearWaiting = !Controls.GearWaiting;
                return;
            }

            Controls.GearDown = !Controls.GearDown;
            Raise(SessionCue.GearMoving, Controls.GearDown ? 1 : 0);
        }

        private void OnFlightEvent(FlightEvent e)
        {
            switch (e.kind)
            {
                case FlightEventKind.Liftoff:
                    Log.takeoffs++;
                    Raise(SessionCue.Liftoff);
                    break;
                case FlightEventKind.Touchdown:
                    _judge.Touchdown(e, Aircraft.Telemetry, _runways.Active);
                    Effects.Touchdown(e.severity);
                    Raise(SessionCue.Touchdown, e.severity, e.position);
                    break;
                case FlightEventKind.HullScrape:
                    _touchKnots = _time - _lastTouch > OneTouch ? Aircraft.State.velocity.Magnitude * SimMath.MsToKnots : _touchKnots;
                    _lastTouch = _time;
                    Trails.Scrape(e.position, Aircraft.State.velocity, e.severity);
                    Raise(SessionCue.Scrape, e.severity, e.position);
                    break;
                case FlightEventKind.OverStress:
                    Raise(SessionCue.OverStress, e.severity, e.position);
                    break;
                case FlightEventKind.PartLost:
                    Tear(e);
                    break;
                case FlightEventKind.Crash:
                    End(e);
                    break;
            }
        }

        // Something came off. The aircraft may still fly, or this was the beginning of the end.
        private void Tear(in FlightEvent e)
        {
            RigidState s = Aircraft.State;
            AirframeDamage damage = Aircraft.Damage;
            double mass = 0;
            PartConfig root = null;
            for (int i = 0; i < AirframeDamage.PartCount; i++)
            {
                if ((e.parts & 1u << i) != 0)
                {
                    // The parts are in an order in which whatever carries another comes first.
                    PartConfig part = damage.Config((AirframePart)i);
                    root ??= part;
                    mass += part.massKg;
                }
            }

            // It keeps most of its speed, unless it stays behind in whatever it hit.
            DebrisField debris = Trails.Debris;
            bool hit = e.cause >= CrashCause.Tree && e.cause <= CrashCause.Aircraft || e.cause == CrashCause.Ship;
            Vec3d at = s.position + s.attitude.Rotate(root.from);
            Vec3d velocity = s.velocity * (hit ? 0.5 : 0.92) + debris.Scatter(4) + s.attitude.Rotate(new Vec3d(0, 0, -4));
            debris.Throw(Aircraft.Config, e.parts, Pose, s.position, s.attitude, velocity, s.angularVelocity + debris.Scatter(4),
                fire: 0, floats: 2 + 3 * Math.Abs(debris.Scatter(1).x));
            bool wing = (e.parts & (AirframeDamage.Bit(AirframePart.LeftWing) | AirframeDamage.Bit(AirframePart.RightWing))) != 0;
            Trails.Tear(at, s.velocity, mass, fuel: wing);
            if ((e.parts & ~AirframeDamage.Panels) == 0)
            {
                // A panel is no accident.
                Raise(SessionCue.PartLost, 0, at, e.cause, e.parts);
                return;
            }

            if (_time - _lastBreak > OneAccident || (damage.Missing & ~AirframeDamage.Panels) == (e.parts & ~AirframeDamage.Panels))
            {
                _firstCause = e.cause;
                _firstKnots = s.velocity.Magnitude * SimMath.MsToKnots;
                _firstBreak = _time;
            }

            _lastBreak = _time;
            Notice(HudNotice.Damaged);
            Raise(SessionCue.PartLost, e.severity, e.position, e.cause, e.parts);
            if (!damage.Controllable)
            {
                Lose(e.cause);
            }
        }

        // From here on the player only watches. What counts is what the accident began with, not the last blow of it.
        private void Lose(CrashCause cause)
        {
            _loss.parts = Aircraft.Damage.Missing & ~AirframeDamage.Panels;
            _loss.fighters = Combat?.Battle.FightersDown ?? 0;
            _loss.targets = Combat == null ? 0 : Combat.Battle.Targets.Count - Combat.Battle.Targets.Standing;
            if (_lost)
            {
                return;
            }

            _lost = true;
            _sinceLost = 0;
            bool resting = cause == CrashCause.Ditched || cause == CrashCause.Stranded, begun = _time - _lastBreak < OneAccident;
            _loss.cause = begun || resting ? _firstCause : cause;
            _loss.knots = begun || resting ? _firstKnots
                : _time - _lastTouch < OneTouch ? _touchKnots : Aircraft.State.velocity.Magnitude * SimMath.MsToKnots;
            double after = (begun ? _firstBreak : _time) - _lastFall;
            _loss.fell = !resting && after < AfterFall && after > -OneBlow;
            Log.aircraftLost += cause == CrashCause.Stranded ? 0 : 1;
            Warnings.Reset();
            _lastWarnings = Warning.None;
            Controls.Touch.CancelAll();
            Camera.SetMode(CameraMode.Wreck);
        }

        private void End(in FlightEvent e)
        {
            Lose(e.cause);
            bool afloat = e.cause == CrashCause.Ditched, resting = afloat || e.cause == CrashCause.Stranded;
            AirframeDamage damage = Aircraft.Damage;
            _loss.shattered = !resting && Violence(e.severity, Aircraft.State.velocity) > 0.5
                && ((damage.Missing & ~AirframeDamage.Panels) == 0 || _time - _firstBreak < OneBlow);
            _loss.resting = resting;
            _loss.afloat = afloat;
            _loss.unharmed = resting && damage.Controllable && damage.Has(AirframePart.Nose);
            _loss.wheelsUp = !afloat && !Controls.GearDown;
            Phase = SessionPhase.Crashed;
            CrashCause = e.cause;
            SinceCrash = 0;
            if (!resting)
            {
                Trails.Crash(e.position, Aircraft.State.velocity, Ground.Elevation(e.position.x, e.position.y), e.cause == CrashCause.Water);
            }

            BreakUp(e, resting);
            Raise(SessionCue.Crash, e.severity, e.position, e.cause, _loss.parts);
        }

        private static readonly AirframePart[] Shed =
        {
            AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTip, AirframePart.RightTip, AirframePart.LeftTail,
            AirframePart.RightTail, AirframePart.Fin, AirframePart.Nose, AirframePart.NoseGear, AirframePart.LeftGear, AirframePart.RightGear,
        };

        // 0 it stays in one piece, 1 nothing does.
        private static double Violence(double blow, in Vec3d velocity)
            => SimMath.Clamp01(Math.Max(blow, 0.12 * velocity.Magnitude) / Shattering);

        // What is left goes on as pieces: many after a hard blow, one after a soft end.
        private void BreakUp(in FlightEvent e, bool resting)
        {
            RigidState s = Aircraft.State;
            DebrisField debris = Trails.Debris;
            uint left = ~Aircraft.Damage.Missing;
            bool water = e.cause == CrashCause.Water;
            Vec3d onward = s.velocity;
            if (!resting)
            {
                // The blow into the ground is over; what goes on slides, and is thrown up and aside.
                Ground.Sample(e.position.x, e.position.y, out GroundSample g);
                double into = e.cause == CrashCause.Terrain || water ? Math.Min(0, Vec3d.Dot(onward, g.normal)) : 0;
                onward = (onward - g.normal * into) * (water ? 0.6 : 0.85);
                double violence = Violence(e.severity, onward);
                foreach (AirframePart part in Shed)
                {
                    if ((left & AirframeDamage.Bit(part)) == 0 || Aircraft.Damage.Config(part) == null || 0.5 + 0.5 * debris.Scatter(1).x > violence)
                    {
                        continue;
                    }

                    // It takes along what hangs on it and is still there.
                    uint piece = Aircraft.Damage.With(part) & left;
                    left &= ~piece;
                    bool wing = part == AirframePart.LeftWing || part == AirframePart.RightWing;
                    Vec3d thrown = onward * (0.75 + 0.2 * debris.Scatter(1).x) + debris.Scatter(5 + 9 * violence);
                    thrown.z = -(2 + 13 * violence * Math.Abs(debris.Scatter(1).x));
                    debris.Throw(Aircraft.Config, piece, Pose, s.position, s.attitude, thrown, s.angularVelocity + debris.Scatter(3 + 5 * violence),
                        fire: water ? 0 : wing ? EffectsDirector.WingBurns : 0, floats: 1 + 3 * Math.Abs(debris.Scatter(1).x));
                }

                onward.z -= 3 * violence;
            }

            _wreck = debris.Throw(Aircraft.Config, left, Pose, s.position, s.attitude, onward, s.angularVelocity * 0.7,
                fire: resting || water ? 0 : EffectsDirector.WreckBurns, floats: resting ? 6 : 1.5);
            _wreckVelocity = onward;
        }

        // A heavy piece is heard more than a light one that falls as fast.
        private void ComeDown(DebrisHit hit)
        {
            if (_time - _lastThud > BetweenThuds)
            {
                _lastThud = _time;
                Raise(SessionCue.Debris, hit.closing * Math.Sqrt(hit.massKg / 1000), hit.position, hit.water ? CrashCause.Water : CrashCause.Terrain);
            }
        }

        internal void Raise(SessionCue cue, double value = 0, Vec3d position = default, CrashCause cause = CrashCause.None, uint parts = 0)
            => EventRaised?.Invoke(new SessionEvent
            {
                cue = cue, value = value, cause = cause, parts = parts, position = position, loudness = Loudness(cue, value, position, parts),
            });

        // Harder contacts are louder, distant ones softer.
        private double Loudness(SessionCue cue, double value, in Vec3d position, uint parts)
        {
            switch (cue)
            {
                case SessionCue.Touchdown: return Math.Min(1, 0.35 + 0.2 * value);
                case SessionCue.Scrape: return Math.Min(1, 0.3 + 0.1 * value);
                case SessionCue.PartLost: return (parts & ~AirframeDamage.Panels) == 0 ? 0.4 : Math.Min(1, 0.6 + 0.02 * value);
                case SessionCue.Debris: return Math.Min(0.9, 0.09 * value) * 45 / Math.Max(45, Vec3d.Distance(position, Ear));
                case SessionCue.Explosion: return Math.Min(1, 0.7 * value) * Math.Sqrt(300 / Math.Max(300, Vec3d.Distance(position, Ear)));
                case SessionCue.AircraftHit: return Math.Min(1, 0.4 + 0.6 * value);
                case SessionCue.FlyBy: return 90 / Math.Max(90, Vec3d.Distance(position, Ear));
                default: return 1;
            }
        }

        /// <summary>What the controls leave free of the screen.</summary>
        public FreeSpace Free => FreeSpace.Find(_layout, Controls.Touch.Widgets);

        /// <summary>Flight display and touch controls, in points over the whole screen.</summary>
        public void DrawOverlay(VectorCanvas canvas)
        {
            canvas.Clear();
            if (_hudOpacity < 0.01 || Story.Frozen)
            {
                return;
            }

            FlightTelemetry t = Aircraft.Telemetry;
            bool story = Story.State == MissionState.Flying, goes = Story.Marker(out Vec3d waypoint, out string waypointName);
            Vec3d toRunway = _runways.Active.threshold - Position;
            bool near = toRunway.Magnitude < 18000, easy = Display.detail == HudDetail.Simple;
            double clarity = 1 - Display.transparency;
            FreeSpace free = Free;
            if (story && Story.HasGoal)
            {
                free.Wishing();
            }

            var frame = new HudFrame
            {
                telemetry = t,
                position = Position,
                attitude = Attitude,
                velocity = Aircraft.State.velocity,
                view = View,
                layout = _layout,
                free = free,
                full = !easy,
                cockpit = Camera.Mode == CameraMode.Cockpit,
                down = Camera.Mode == CameraMode.Bomb,
                combiner = _glass,
                warnings = Warnings.Active,
                braking = Controls.Braking,
                notice = Says,
                damage = Aircraft.Damage,
                runway = _runways.Active,
                showApproach = near && t.gearHandleDown && !t.weightOnWheels && t.radarAltitudeFt > 12,
                showTarget = Controls.ArcadeActive && Controls.Arcade.AvoidingTerrain && !t.weightOnWheels,
                target = Controls.Arcade.Target,
                showWaypoint = goes || Guide.HasWaypoint,
                waypoint = goes ? waypoint : Guide.Waypoint,
                waypointName = goes ? waypointName : Guide.WaypointName,
                // The story says where to go.
                showHome = !story && !t.weightOnWheels && toRunway.Magnitude > HomeInSight,
                home = _runways.Active.threshold + _runways.Active.direction * (0.5 * _runways.Active.length),
                showFuel = !Controls.ArcadeActive,
                wheelBrakes = Controls.Last.brakeLeft + Controls.Last.brakeRight > 0.1,
                approachPower = Controls.AutomaticPower,
                avoidingTerrain = Controls.Arcade.AvoidingTerrain,
                time = _time,
                opacity = _hudOpacity,
                clarity = clarity,
            };
            if (!story || !Story.Blind)
            {
                int cast = story ? Story.LookAround() : 0;
                _display.Draw(canvas, frame);
                _castDisplay.Draw(canvas, frame, Story.Signs, cast);
                if (Combat != null)
                {
                    _combatDisplay.Draw(canvas, frame, Combat.Frame(Fighting, Guide.Teaching || Controls.GearDown, Guide.Teaching));
                }

                _map.Draw(canvas, frame, new MapFrame
                {
                    battle = Combat != null && Fighting ? Combat.Battle : null, cast = Story.Signs, castCount = cast, lights = Lighthouses(),
                });
            }

            var throttle = new ThrottleReading
            {
                enginePower = t.enginePower, burning = t.afterburner > 0.01, wantedKnots = Controls.CruiseKnots, knots = t.calibratedKnots,
                easy = easy,
            };
            _controlsView.Draw(canvas, Controls.Touch, throttle, story ? Story.Pointed : Guide.Control, _time, _hudOpacity, clarity, Aiming);
        }

        private MapLight[] Lighthouses()
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                _lights[i] = new MapLight
                {
                    east = AirfieldLayout.Lighthouses[i, 0], north = AirfieldLayout.Lighthouses[i, 1], burns = LampGroups.Burns(LampGroup.Tom + i),
                };
            }

            return _lights;
        }

        public enum CockpitScreen
        {
            Left,
            Right,
            Standby,
        }

        /// <summary>One cockpit display in its own square of <see cref="MfdPages.Size"/> units.</summary>
        public void DrawScreen(CockpitScreen screen, VectorCanvas canvas)
        {
            canvas.Clear();
            FlightTelemetry t = Aircraft.Telemetry;
            switch (screen)
            {
                case CockpitScreen.Left:
                    _pages.Navigation(canvas, t, Position, _runways.Active, t.gearHandleDown ? 12 : 30);
                    break;
                case CockpitScreen.Right:
                    _pages.Systems(canvas, t, Aircraft.Config.mass.fuelCapacityKg);
                    break;
                default:
                    _pages.Attitude(canvas, t);
                    break;
            }
        }
    }
}
