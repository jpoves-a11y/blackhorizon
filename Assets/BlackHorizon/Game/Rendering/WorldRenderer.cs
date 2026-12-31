using System;
using System.Collections.Generic;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Data;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// Draws the game. Owns everything visible, decides once per frame what is in the picture, and knows the order in which things
    /// are drawn for the shadow maps, the mirror image and the player's view. <see cref="FramePasses"/> turns that into render passes.
    /// </summary>
    public sealed class WorldRenderer : IDisposable
    {
        private const float FieldHeight = (float)AirfieldLayout.Elevation;

        private readonly CalderCoast _terrainShape;
        private readonly Material _depthMaterial;
        private readonly Material _lineMaterial;
        private readonly TerrainView _terrain;
        private readonly TreeView _trees;
        private readonly SceneryView _scenery;
        private readonly CombatView _fight;
        private readonly SeaView _sea;
        private readonly AirframeView _aircraft;
        private readonly LampView _lamps;
        private readonly TrailView _trails;
        private readonly LineView _overlay = new LineView();
        private readonly VectorCanvas _canvas = new VectorCanvas();
        private readonly ShadowMaps _shadows = new ShadowMaps();
        private readonly View _mirror = new View();
        private readonly FramePasses _passes;
        private Vector2 _points;
        private float _mirrorShare;
        private bool _runwayMirrors;
        private double _greying;

        /// <summary>The renderer whose picture <see cref="WorldRendererFeature"/> puts on the screen.</summary>
        public static WorldRenderer Active { get; private set; }

        public WorldRenderer(GameContent content, AircraftDefinition aircraft, AirframeRig rig, CalderCoast terrain)
        {
            _terrainShape = terrain;
            ShaderSet shaders = content.shaders;
            _depthMaterial = new Material(shaders.depth) { hideFlags = HideFlags.HideAndDontSave };
            _lineMaterial = new Material(shaders.lines) { hideFlags = HideFlags.HideAndDontSave };
            _terrain = new TerrainView(terrain, shaders.terrain);
            _trees = new TreeView(terrain, shaders.trees, _depthMaterial,
                new TreeView.Kind { Near = content.conifers[0], Far = content.conifers[1], Height = (float)SceneryScatter.ConiferHeight, Spread = (float)SceneryScatter.ConiferSpread },
                new TreeView.Kind { Near = content.broadleaves[0], Far = content.broadleaves[1], Height = (float)SceneryScatter.BroadleafHeight, Spread = (float)SceneryScatter.BroadleafSpread });
            _aircraft = new AirframeView(aircraft, rig, shaders.aircraft, shaders.burner, shaders.glass, shaders.volumes, _lineMaterial, _depthMaterial);
            _scenery = new SceneryView(terrain, content.props, content.windsockCloth, aircraft.parked[0], aircraft.parked[1],
                shaders.props, shaders.airfield, _aircraft.Outside, _depthMaterial);
            _fight = new CombatView(content.combat, _scenery.Walls, _depthMaterial);
            _sea = new SeaView(shaders.sky, shaders.ocean);
            _lamps = new LampView(terrain, shaders.lamps);
            _trails = new TrailView(shaders.trails);
            _passes = new FramePasses(this, shaders.frame);

            Shader.SetGlobalTexture(ShaderIds.Noise, content.noise);
            Shader.SetGlobalTexture(ShaderIds.CloudNoise, content.cloudNoise);
            Shader.SetGlobalTexture(ShaderIds.RegionShape, content.regionShape);
            Shader.SetGlobalTexture(ShaderIds.RegionCover, content.regionCover);
            Shader.SetGlobalTexture(ShaderIds.GroundColor, content.groundColor);
            Shader.SetGlobalTexture(ShaderIds.GroundDetail, content.groundDetail);
            Shader.SetGlobalTexture(ShaderIds.AirfieldMap, content.airfieldMap);
            Shader.SetGlobalTexture(ShaderIds.RunwayNumbers, content.runwayNumbers);
            Shader.SetGlobalTexture(ShaderIds.WaterNormal, content.waterNormal);
            Shader.SetGlobalTexture(ShaderIds.WallColor, content.wallColor);
            Shader.SetGlobalTexture(ShaderIds.WallDetail, content.wallDetail);
            Active = this;
        }

        /// <summary>Something opaque lies over the whole picture, such as a film. Then it is prepared as always, but not drawn.</summary>
        public bool Covered { get; set; }

        internal FrameState Frame { get; } = new FrameState();
        internal ShadowMaps Shadows => _shadows;
        internal View Mirror => _mirrorShare > 0 ? _mirror : null;

        /// <summary>Zero to one. The loading screen waits for one.</summary>
        public float Loaded => _terrain.Loaded;

        /// <summary>
        /// Prepares everything one picture needs. Call it once per frame, after the flight has moved on and before Unity renders.
        /// </summary>
        /// <param name="points">Size of the screen in points, the unit of the instruments.</param>
        /// <param name="scale">Share of the full resolution on each axis; see <see cref="QualityGovernor"/>.</param>
        /// <param name="time">Seconds for everything in the scenery that moves by itself.</param>
        /// <param name="loading">Spends more time on missing ground, because nobody sees the picture yet.</param>
        public void Prepare(FlightSession session, RenderLevel level, Vector2 points, float scale, double time, double dt, bool loading)
        {
            FrameState f = Frame;
            float resolution = level.PixelsPerPoint * scale;
            _points = points;
            f.Gather(session, level, _terrainShape, Steps(points.x * resolution), Steps(points.y * resolution), points.x / points.y, time);
            CameraPose viewer = session.Camera.Goal;
            Vec3d? also = session.AlsoNear(out Vec3d place) ? place : (Vec3d?)null;
            _terrain.Update(viewer, also, level.TerrainDetail, loading ? 64 : 3);
            _trees.Update(viewer, also, level.TreeRange, loading ? 16 : 1);
            _scenery.Update(f);
            _fight.Update(f);
            _aircraft.Update(f);
            _lamps.Update(f);
            _trails.Update(f);
            session.DrawOverlay(_canvas);
            _overlay.Upload(_canvas);

            f.SetShaderConstants();
            SetTone(f, dt);
            _shadows.Update(f, _trees.Count, _fight.Revision);
            PlaceMirror(f);
        }

        /// <summary>Moves a Unity camera to the player's eye. Our own passes do not need it, but anything else placed in the scene does.</summary>
        public void Place(Camera camera)
        {
            View v = Frame.View;
            camera.transform.SetPositionAndRotation(v.Eye, Quaternion.LookRotation(v.Forward, v.Up));
            camera.fieldOfView = 2 * Mathf.Atan(v.TanY) * Mathf.Rad2Deg;
            camera.nearClipPlane = v.Near;
        }

        internal void Record(RenderGraph graph, TextureHandle target, Rect targetPixels, bool targetIsSrgb) => _passes.Record(graph, target, targetPixels, targetIsSrgb);

        /// <summary>Makes the following draw calls look through a camera.</summary>
        internal void Bind(RasterCommandBuffer cmd, View view)
        {
            view.Bind(cmd);
            cmd.SetGlobalVector(ShaderIds.Air, Frame.Air(view == _mirror));
        }

        // --- What each camera sees ------------------------------------------------------------------------------------------

        internal void DrawAircraftShadow(RasterCommandBuffer cmd)
        {
            BindLight(cmd, _shadows.NearView, Frame.BodyAt);
            cmd.SetGlobalDepthBias(2, 1.5f);
            _aircraft.DrawDepth(cmd, Frame, Frame.BodyAt, _shadows.NearHalf);
            cmd.SetGlobalDepthBias(0, 0);
        }

        internal void DrawWideShadow(RasterCommandBuffer cmd)
        {
            BindLight(cmd, _shadows.WideView, _shadows.WideCentre + Frame.FromField);
            cmd.SetGlobalDepthBias(3, 2);
            _scenery.DrawDepth(cmd, Frame);
            _fight.DrawDepth(cmd, Frame);
            _trees.DrawDepth(cmd, Frame, _shadows.WideCentre, ShadowMaps.TreeReach);
            cmd.SetGlobalDepthBias(0, 0);
            _shadows.WideDrawn();
        }

        internal void DrawMirror(RasterCommandBuffer cmd)
        {
            Bind(cmd, _mirror);
            // Everything is seen from below its own reflection, which turns front faces into back faces.
            cmd.SetInvertCulling(true);
            DrawSolids(cmd, _mirror, Vector4.zero, Vector4.zero);
            _sea.DrawSky(cmd, Frame, Frame.Level.MirrorCloudSteps);
            _lamps.Draw(cmd, Frame, true);
            if (Frame.Flying)
            {
                _aircraft.DrawExhaust(cmd, Frame, _mirror);
            }

            cmd.SetInvertCulling(false);
        }

        internal void DrawScene(RasterCommandBuffer cmd)
        {
            Bind(cmd, Frame.View);
            cmd.SetGlobalVector(ShaderIds.Sea, Frame.Sea(_runwayMirrors ? 0 : _mirrorShare));
            Vector4 beamDirection = _lamps.BeamDirection(Frame);
            beamDirection.w = _runwayMirrors ? 1 : 0;
            DrawSolids(cmd, Frame.View, _lamps.Beam(Frame), beamDirection);
            _sea.DrawSky(cmd, Frame, 0);
            _sea.DrawOcean(cmd);
            if (Frame.Cockpit && Frame.Flying)
            {
                Frame.View.BindCockpit(cmd);
                _aircraft.DrawFromInside(cmd, Frame);
            }
        }

        /// <summary>
        /// Everything see-through. It comes after the clouds, which would otherwise cover it even from behind, and finds out by itself
        /// what is hidden behind the scene.
        /// </summary>
        internal void DrawSeeThrough(RasterCommandBuffer cmd)
        {
            FrameState f = Frame;
            _trails.DrawRibbons(cmd);
            _trails.DrawPuffs(cmd);
            if (f.Flying)
            {
                _aircraft.DrawVapour(cmd, f);
                _aircraft.DrawExhaust(cmd, f, f.View);
            }

            _aircraft.DrawCanopiesFromOutside(cmd, f);
            _lamps.Draw(cmd, f, false);
            if (f.Cockpit && f.Flying)
            {
                f.View.BindCockpit(cmd);
                _aircraft.DrawGlassFromInside(cmd, f);
            }
        }

        /// <summary>Flight display and touch controls, at the full resolution of the screen.</summary>
        internal void DrawOverlay(RasterCommandBuffer cmd, bool turned, bool targetIsSrgb)
        {
            float up = turned ? -1 : 1;
            var place = new Matrix4x4(new Vector4(2 / _points.x, 0, 0, 0), new Vector4(0, 2 / _points.y * up, 0, 0), new Vector4(0, 0, 1, 0), new Vector4(-1, -up, 0, 1));
            // Symbols need a darker edge against the sky than against the dashboard.
            _overlay.Draw(cmd, _lineMaterial, LinePass.Overlay, place, new Vector4(Frame.Cockpit ? 0.34f : 0.62f, 0, targetIsSrgb ? 1 : 0, 0));
        }

        /// <summary>
        /// The hot jet on the screen, which bends the light behind it. <paramref name="axis"/>: from the nozzle to 14 m behind it;
        /// <paramref name="shape"/>: strength, half width at both ends, distance.
        /// </summary>
        internal void DescribeHeat(out Vector4 axis, out Vector4 shape)
        {
            View view = Frame.View;
            Vector3 nozzle = view.Project(_aircraft.Exhaust(0)), end = view.Project(_aircraft.Exhaust(14));
            bool visible = Frame.Flying && !Frame.Cockpit && nozzle.z > 2 && end.z > 2;
            axis = new Vector4(nozzle.x, nozzle.y, end.x, end.y);
            shape = !visible ? Vector4.zero : new Vector4((float)Frame.Effects.HeatHaze, 0.45f / (nozzle.z * view.TanY), 1.1f / (end.z * view.TanY), Mathf.Min(nozzle.z, end.z) - 0.6f);
        }

        public void Dispose()
        {
            if (Active == this)
            {
                Active = null;
            }

            foreach (IDisposable part in new IDisposable[] { _terrain, _trees, _fight, _scenery, _sea, _aircraft, _lamps, _trails, _overlay, _shadows, _passes })
            {
                part.Dispose();
            }

            CoreUtils.Destroy(_depthMaterial);
            CoreUtils.Destroy(_lineMaterial);
        }

        // --- Helpers ------------------------------------------------------------------------------------------------------------

        // Looks along the light, with the middle of the shadow map in the place of the eye.
        private void BindLight(RasterCommandBuffer cmd, in Matrix4x4 view, Vector3 centre)
        {
            cmd.SetGlobalMatrix(ShaderIds.ViewProjection, view);
            cmd.SetGlobalVector(ShaderIds.Eye, centre);
        }

        private void DrawSolids(RasterCommandBuffer cmd, View view, Vector4 beam, Vector4 beamDirection)
        {
            FrameState f = Frame;
            _aircraft.DrawFromOutside(cmd, f, view);
            _scenery.DrawBuildings(cmd, f, view);
            _fight.Draw(cmd, f);
            if (view == f.View)
            {
                _trees.Draw(cmd, f, view);
            }

            _scenery.DrawAirfield(cmd, f, view, beam, beamDirection);
            _terrain.Draw(cmd, f, view);
        }

        // One mirror per frame: the wet runway when low above it, otherwise the sea, which matters less from high up.
        private void PlaceMirror(FrameState f)
        {
            Vector3 eye = f.View.Eye, world = eye - f.FromField;
            _runwayMirrors = f.Session.Weather.Wetness > 0.3 && eye.y < FieldHeight + 60 && Mathf.Abs(world.x) < 2600 && Mathf.Abs(world.z) < 1100;
            _mirrorShare = f.Level.Reflection <= 0 ? 0 : _runwayMirrors ? 1 : 1 - Mathf.Clamp01((eye.y - 900) / 900);
            _runwayMirrors &= _mirrorShare > 0;
            if (_mirrorShare > 0)
            {
                _mirror.SetMirrored(f.View, _runwayMirrors ? FieldHeight : 0,
                    Mathf.CeilToInt(f.View.Width * f.Level.Reflection), Mathf.CeilToInt(f.View.Height * f.Level.Reflection));
            }
        }

        private void SetTone(FrameState f, double dt)
        {
            // Sustained hard turns narrow the view, as they do for a pilot.
            bool aboard = f.Session.Camera.Mode == CameraMode.Cockpit || f.Session.Camera.Mode == CameraMode.Chase;
            double pull = aboard ? Math.Min(0.42, Math.Max(0, f.Session.Aircraft.Telemetry.loadFactor - 7.4) * 0.16) : 0;
            _greying = SimMath.Damp(_greying, pull, 1.2, dt);
            Shader.SetGlobalVector(ShaderIds.GradeShape, new Vector4((float)f.Session.Sky.State.contrast, 0.085f, 0.30f, (float)_greying));
        }

        // Steps of eight pixels: the size of all smaller pictures follows without rounding.
        private static int Steps(float pixels) => Mathf.Max(64, Mathf.RoundToInt(pixels / 8) * 8);
    }
}
