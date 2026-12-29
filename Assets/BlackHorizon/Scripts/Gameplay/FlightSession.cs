using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Audio;
using BlackHorizon.Cameras;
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
    }

    public struct SessionEvent
    {
        public SessionCue cue;
        /// <summary>Metres per second for contacts, 0..1 or an enum value for others.</summary>
        public double value;
        public CrashCause cause;
        public Vec3d position;
    }

    public struct FlightPlan
    {
        public StartPoint start;
        /// <summary>Local solar time, 0..24.</summary>
        public double hour;
        public WeatherKind weather;
        public bool guided;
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

        private readonly Runways _runways = new Runways();
        private readonly LandingJudge _judge = new LandingJudge();
        private readonly FlightDisplay _display = new FlightDisplay();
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

        public AircraftSimulation Aircraft { get; }
        public PilotControls Controls { get; }
        public CameraDirector Camera { get; } = new CameraDirector();
        public WarningSystem Warnings { get; }
        public AirframeEffects Effects { get; } = new AirframeEffects();
        /// <summary>Smoke, spray, fire and trails that stay behind in the world.</summary>
        public EffectsDirector Trails { get; } = new EffectsDirector();
        public FlightSoundscape Sound { get; } = new FlightSoundscape();
        public FlightGuide Guide { get; } = new FlightGuide();
        public SkyClock Sky { get; } = new SkyClock();
        public CalderCoast Terrain { get; }
        public WorldGround Ground { get; }
        public PilotLog Log { get; }

        public FlightPlan Plan { get; private set; }
        public Weather Weather { get; private set; }
        public SessionPhase Phase { get; private set; }
        public bool Paused { get; private set; }
        public LandingReport LastLanding { get; private set; }
        public CrashCause CrashCause { get; private set; }
        /// <summary>Seconds since the crash, for the front end's timing.</summary>
        public double SinceCrash { get; private set; }
        public RunwayGuide Runway => _runways.Active;

        /// <summary>Interpolated pose for rendering.</summary>
        public Vec3d Position { get; private set; }
        public Quatd Attitude { get; private set; }
        public AirframePose Pose { get; private set; }
        public CameraView View { get; private set; }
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
            }
        }

        /// <summary>Language of the flight display and the lesson. Can change at any time.</summary>
        public TextTable Texts
        {
            set
            {
                var words = new HudWords(value);
                _display.Words = words;
                _controlsView.Words = words;
                _pages.Words = words;
                Guide.Texts = value;
            }
        }

        public event Action<SessionEvent> EventRaised;

        public FlightSession(AircraftConfig aircraft, ControlSettings controls, PilotLog log, CalderCoast terrain = null)
        {
            Terrain = terrain ?? new CalderCoast();
            Ground = new WorldGround(Terrain);
            Log = log;
            Weather = Weather.For(WeatherKind.Clear);
            Aircraft = new AircraftSimulation(aircraft, Ground, new WindField(Weather.Wind, 20340611));
            Aircraft.EventRaised += OnFlightEvent;
            Controls = new PilotControls(controls, aircraft);
            Controls.Touch.CommandRaised += OnCommand;
            Controls.Touch.HapticRequested += cue => Raise(
                cue == HapticCue.Gate ? SessionCue.ThrottleGate
                : cue == HapticCue.GateThrough ? SessionCue.ThrottleGateThrough : SessionCue.Click);
            Warnings = new WarningSystem(aircraft);
            Guide.StepReached += step => Raise(SessionCue.GuideStep, (double)step);
            _glass = DefaultGlass(aircraft.geometry.pilotEye);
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
            Guide.Refresh(Controls);
        }

        public void Begin(in FlightPlan plan)
        {
            Plan = plan;
            SetConditions(plan.hour, plan.weather);

            bool onGround = plan.start == StartPoint.Runway;
            bool gearDown = onGround || plan.start == StartPoint.Approach;
            switch (plan.start)
            {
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
            Trails.Clear();
            _judge.Reset();
            _lastGear = Aircraft.Telemetry.gear;
            _lastWarnings = Warning.None;
            _hudOpacity = 0;
            LastLanding = default;
            Phase = SessionPhase.Flying;
            Paused = false;
            SinceCrash = 0;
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
            Controls.Touch.CancelAll();
        }

        /// <summary>Same flight again. After losing the aircraft on approach, straight back to the approach.</summary>
        public void Restart()
        {
            FlightPlan plan = Plan;
            if (Phase == SessionPhase.Crashed && Aircraft.Telemetry.gearHandleDown && !Aircraft.Telemetry.weightOnWheels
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

            _time += dt;
            if (Phase == SessionPhase.Flying)
            {
                Fly(input, dt);
            }
            else
            {
                SinceCrash += dt;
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
                groundHeight = Ground.Elevation(Position.x, Position.y),
            }, Effects, dt);
            CloudDrift += Aircraft.Wind.MeanWind(1800) * dt;
            Sky.Update(dt);
            Listen(t, dt);
            bool show = HudVisible && Phase == SessionPhase.Flying && Camera.Mode < CameraMode.Orbit;
            _hudOpacity = SimMath.Damp(_hudOpacity, show ? 1 : 0, HudFade, dt);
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
                gravity = input.gravity,
                hardware = input.hardware,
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
            Warnings.Update(Aircraft.State, t, Controls.ArcadeActive ? null : Ground, dt);
            Warning raised = Warnings.Active & ~_lastWarnings;
            _lastWarnings = Warnings.Active;
            if (raised != Warning.None)
            {
                Raise(SessionCue.Warning, (int)raised);
            }

            Guide.Update(t, position, _runways.Active, Controls, dt);
            Log.Record(t, dt);
            if (_judge.Update(t, position, dt, out LandingReport report))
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
            return new CameraSubject
            {
                position = Position,
                attitude = Attitude,
                velocity = Phase == SessionPhase.Crashed ? Vec3d.Zero : Aircraft.State.velocity,
                loadFactor = t.loadFactor,
                lateralG = t.lateralG,
                axialG = t.axialG,
                shake = SimMath.Clamp01(t.buffet + (t.weightOnWheels ? 0.25 * SimMath.SmoothStep(20, 160, t.groundSpeedKnots) : 0)
                    + 0.12 * t.afterburner),
                pilotEye = Aircraft.Config.geometry.pilotEye,
                calm = Controls.ArcadeActive,
                turning = Controls.ArcadeActive ? Controls.Arcade.Turning : 0,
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

            Vec3d camera = Camera.Pose.position;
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
                    Camera.Next();
                    break;
                case ControlCommand.RecentreGyro:
                    Controls.Gyro.Recentre();
                    break;
                case ControlCommand.Pause:
                    Raise(SessionCue.PauseRequested);
                    break;
            }
        }

        /// <summary>
        /// Raises or lowers the wheels. Refused on the ground and at speeds that would tear the doors off, except in the
        /// arcade scheme, which slows down first.
        /// </summary>
        public void ToggleGear()
        {
            FlightTelemetry t = Aircraft.Telemetry;
            bool tooFast = !Controls.GearDown && t.calibratedKnots > Aircraft.Config.gear.maxExtendSpeedKnots;
            if (Phase != SessionPhase.Flying || t.weightOnWheels || tooFast && !Controls.ArcadeActive)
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
                    Trails.Scrape(e.position, Aircraft.State.velocity, e.severity);
                    Raise(SessionCue.Scrape, e.severity, e.position);
                    break;
                case FlightEventKind.OverStress:
                    Raise(SessionCue.OverStress, e.severity, e.position);
                    break;
                case FlightEventKind.Crash:
                    Phase = SessionPhase.Crashed;
                    CrashCause = e.cause;
                    SinceCrash = 0;
                    Log.aircraftLost++;
                    Trails.Crash(e.position, Aircraft.State.velocity, Ground.Elevation(e.position.x, e.position.y), e.cause == CrashCause.Water);
                    Controls.Touch.CancelAll();
                    Camera.SetMode(CameraMode.Wreck);
                    EventRaised?.Invoke(new SessionEvent
                    {
                        cue = SessionCue.Crash, value = e.severity, cause = e.cause, position = e.position,
                    });
                    break;
            }
        }

        private void Raise(SessionCue cue, double value = 0, Vec3d position = default)
            => EventRaised?.Invoke(new SessionEvent { cue = cue, value = value, position = position });

        /// <summary>Flight display and touch controls, in points over the whole screen.</summary>
        public void DrawOverlay(VectorCanvas canvas)
        {
            canvas.Clear();
            if (_hudOpacity < 0.01)
            {
                return;
            }

            FlightTelemetry t = Aircraft.Telemetry;
            Vec3d toRunway = _runways.Active.threshold - Position;
            bool near = toRunway.Magnitude < 18000;
            var frame = new HudFrame
            {
                telemetry = t,
                position = Position,
                attitude = Attitude,
                velocity = Aircraft.State.velocity,
                view = View,
                layout = _layout,
                cockpit = Camera.Mode == CameraMode.Cockpit,
                combiner = _glass,
                warnings = Warnings.Active,
                runway = _runways.Active,
                showApproach = near && t.gearHandleDown && !t.weightOnWheels && t.radarAltitudeFt > 12,
                showTarget = Controls.ArcadeActive && Controls.Arcade.AvoidingTerrain && !t.weightOnWheels,
                target = Controls.Arcade.Target,
                showWaypoint = Guide.HasWaypoint,
                waypoint = Guide.Waypoint,
                waypointName = Guide.WaypointName,
                wheelBrakes = Controls.Last.brakeLeft + Controls.Last.brakeRight > 0.1,
                approachPower = Controls.AutomaticPower,
                avoidingTerrain = Controls.Arcade.AvoidingTerrain,
                time = _time,
                opacity = _hudOpacity,
            };
            _display.Draw(canvas, frame);
            var throttle = new ThrottleReading
            {
                enginePower = t.enginePower, burning = t.afterburner > 0.01, wantedKnots = Controls.CruiseKnots, knots = t.calibratedKnots,
            };
            _controlsView.Draw(canvas, Controls.Touch, throttle, Guide.Control, _time, _hudOpacity);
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
