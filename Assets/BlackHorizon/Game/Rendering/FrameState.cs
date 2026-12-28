using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using UnityEngine;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>What one frame shows, gathered from the flight once and then read by everything that draws.</summary>
    internal sealed class FrameState
    {
        private readonly RenderOrigin _origin = new RenderOrigin();

        public FlightSession Session { get; private set; }
        public RenderLevel Level { get; private set; }
        /// <summary>The player's camera.</summary>
        public View View { get; } = new View();
        /// <summary>Counts frames; shifts the noise of clouds and light shafts.</summary>
        public int Number { get; private set; }
        /// <summary>Seconds for everything that moves by itself. Starts over once an hour to stay precise.</summary>
        public float Time { get; private set; }
        /// <summary>North-east-down position everything is drawn around, metres.</summary>
        public Vec3d Origin => _origin.Value;
        /// <summary>From world to render space, for things whose places were stored relative to the airfield.</summary>
        public Vector3 FromField { get; private set; }

        public bool Cockpit { get; private set; }
        /// <summary>False after a crash, when only smoke and wreckage are left.</summary>
        public bool Flying { get; private set; }
        public AirframeEffects Effects => Session.Effects;
        public float Gear { get; private set; }
        /// <summary>0 by day, 1 when lamps burn.</summary>
        public float Lamps { get; private set; }
        public Vector3 LightDirection { get; private set; }

        public Vector3 BodyAt { get; private set; }
        public Vector3 BodyRight { get; private set; }
        public Vector3 BodyUp { get; private set; }
        public Vector3 BodyForward { get; private set; }

        public float WindSpeed { get; private set; }
        /// <summary>Unit vector the wind blows towards: east, north.</summary>
        public Vector2 WindToward { get; private set; }

        public void Gather(FlightSession session, RenderLevel level, CalderCoast terrain, int width, int height, float aspect, double time)
        {
            Session = session;
            Level = level;
            Number++;
            Time = (float)(time % 3600);
            _origin.Follow(session.Position);
            FromField = -Axes.ToUnity(Origin);
            Cockpit = session.Camera.Mode == CameraMode.Cockpit;
            Flying = session.Phase == SessionPhase.Flying;
            Gear = (float)session.Aircraft.Telemetry.gear;
            Lamps = (float)session.Sky.State.lamps;
            LightDirection = Axes.ToUnity(session.Sky.State.lightDirection);

            BodyAt = Axes.ToUnity(session.Position - Origin);
            BodyRight = Axes.Right(session.Attitude);
            BodyUp = Axes.Up(session.Attitude);
            BodyForward = Axes.Forward(session.Attitude);

            Vec3d wind = session.FieldWind;
            WindSpeed = (float)Math.Sqrt(wind.x * wind.x + wind.y * wind.y);
            WindToward = WindSpeed > 0.05f ? new Vector2((float)wind.y, (float)wind.x) / WindSpeed : Vector2.right;

            // Close to the ground details need a near plane of about a metre; higher up a farther one keeps distant depth exact.
            CameraPose pose = session.View.Pose;
            double clearance = Math.Max(0, -pose.position.z - Math.Max(0, terrain.Height(pose.position.x, pose.position.y)));
            View.Set(pose, Origin, (float)Math.Min(5, 1.1 + clearance * 0.05), width, height, aspect);
        }

        /// <summary>A place on the aircraft (right, up, forward) in render space.</summary>
        public Vector3 OnBody(Vector3 place) => BodyAt + BodyDirection(place);

        public Vector3 BodyDirection(Vector3 v) => BodyRight * v.x + BodyUp * v.y + BodyForward * v.z;

        /// <summary>Values that are the same for every camera and every shader.</summary>
        public void SetShaderConstants()
        {
            SkyState sky = Session.Sky.State;
            Weather weather = Session.Weather;
            Vector4 origin = Axes.ToUnity(Origin);
            origin.w = Time;
            Shader.SetGlobalVector(ShaderIds.Origin, origin);
            Shader.SetGlobalVector(ShaderIds.LightDir, LightDirection);
            Shader.SetGlobalVector(ShaderIds.LightColor, Axes.Color(sky.lightColor));
            Shader.SetGlobalVector(ShaderIds.SunDir, Axes.Direction(sky.sunDirection, sky.stars));
            Shader.SetGlobalVector(ShaderIds.Zenith, Axes.Color(sky.zenith));
            Shader.SetGlobalVector(ShaderIds.Horizon, Axes.Color(sky.horizon));
            Shader.SetGlobalVector(ShaderIds.Glow, Axes.Color(sky.glow));
            Shader.SetGlobalVector(ShaderIds.AmbientSky, Axes.Color(sky.ambientSky));
            Shader.SetGlobalVector(ShaderIds.AmbientGround, Axes.Color(sky.ambientGround));
            Shader.SetGlobalVector(ShaderIds.Cloud, new Vector4((float)weather.CloudCover, (float)weather.CloudBase, (float)weather.CloudTop, 1));
            Shader.SetGlobalVector(ShaderIds.Drift, new Vector4((float)Session.CloudDrift.y, (float)Session.CloudDrift.x, WindToward.x, WindToward.y));
            Shader.SetGlobalVector(ShaderIds.GradeShadows, Axes.Color(sky.gradeShadows, sky.exposure));
            Shader.SetGlobalVector(ShaderIds.GradeHighlights, Axes.Color(sky.gradeHighlights, sky.saturation));
            Shader.SetGlobalVector(ShaderIds.BodyRight, BodyRight);
            Shader.SetGlobalVector(ShaderIds.BodyUp, BodyUp);
            Shader.SetGlobalVector(ShaderIds.BodyForward, BodyForward);
        }

        /// <summary>Haze, lamps and wetness. In the mirror no light shafts follow, so the haze has to glow by itself.</summary>
        public Vector4 Air(bool mirror) => new Vector4((float)Session.Sky.State.haze, mirror ? 1 : 0, Lamps, (float)Session.Weather.Wetness);

        public Vector4 Sea(float reflection) => new Vector4((float)Session.Weather.Waves, (float)Session.Weather.WhiteCaps, reflection, 0);
    }
}
