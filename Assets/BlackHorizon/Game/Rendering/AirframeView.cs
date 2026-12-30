using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Game.Data;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// The aircraft being flown: airframe with its moving parts, cockpit with working screens, glass, engine glow, exhaust and wing
    /// vapour. And whatever has come off it: every piece is the same model with all other parts left out.
    /// </summary>
    internal sealed class AirframeView : IDisposable
    {
        // Distances for the three levels of detail at the normal field of view, metres.
        private const float NearRange = 45;
        private const float MiddleRange = 130;
        private const float ViewAngle = 0.45f;
        // Canvas units across a cockpit screen, see Hud/MfdPages.cs.
        private const float ScreenUnits = 100;
        // With more soot than this a fire has burst the canopy.
        private const float BurntGlass = 0.5f;

        private readonly AircraftDefinition _model;
        private readonly AirframeRig _rig;
        private readonly AirframeBody _own;
        private readonly AirframeBody[] _pieces = new AirframeBody[DebrisField.Capacity];
        private readonly Vector4[] _wounds = new Vector4[AirframeWounds.Most];
        private readonly Vector3 _nozzle;
        private readonly LineView[] _screens;
        private readonly VectorCanvas _canvas = new VectorCanvas();
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Mesh _box;
        private readonly Material _outside;
        private readonly Material _inside;
        private readonly Material _burner;
        private readonly Material _glass;
        private readonly Material _volumes;
        private readonly Material _lines;
        private readonly Material _depth;

        public AirframeView(AircraftDefinition model, AirframeRig rig, Shader surface, Shader burner, Shader glass, Shader volumes, Material lines, Material depth)
        {
            _model = model;
            _rig = rig;
            _own = new AirframeBody(rig.Bones.Length);
            for (int i = 0; i < _pieces.Length; i++)
            {
                _pieces[i] = new AirframeBody(rig.Bones.Length);
            }

            _nozzle = Axes.Body(rig.Definition.Point("NozzleExit"));
            _screens = Array.ConvertAll(rig.Definition.screens, s => new LineView());
            _box = BuildBox();
            _outside = Surface(surface, model.outside);
            _inside = Surface(surface, model.inside);
            _burner = new Material(burner) { hideFlags = HideFlags.HideAndDontSave };
            _glass = new Material(glass) { hideFlags = HideFlags.HideAndDontSave };
            _volumes = new Material(volumes) { hideFlags = HideFlags.HideAndDontSave };
            _lines = lines;
            _depth = depth;
        }

        /// <summary>Paint of the airframe; parked aircraft wear the same.</summary>
        public Material Outside => _outside;

        /// <summary>A place on the axis of the engine in render space, so many metres behind the nozzle.</summary>
        public Vector3 Exhaust(float behind) => _own.Point(_nozzle + behind * Vector3.back);

        public void Update(FrameState f)
        {
            _own.Place(f.Session.Position, f.Session.Attitude, f.Origin);
            _own.Bend(_rig, f.Session.Pose, ~f.Session.Aircraft.Damage.Missing);
            float[] marks = f.Session.Trails.Wounds.Marks;
            for (int i = 0; i < _wounds.Length; i++)
            {
                _wounds[i] = new Vector4(marks[4 * i], marks[4 * i + 1], marks[4 * i + 2], marks[4 * i + 3]);
            }

            // Pieces carry the marks that they had on the aircraft.
            _outside.SetVectorArray(ShaderIds.Wounds, _wounds);
            DebrisField debris = f.Session.Trails.Debris;
            for (int i = 0; i < _pieces.Length; i++)
            {
                ref readonly DebrisPiece piece = ref debris[i];
                AirframeBody body = _pieces[i];
                bool isNew = body.Id != piece.id;
                body.Id = piece.id;
                if (piece.id == 0)
                {
                    continue;
                }

                body.Place(piece.position, piece.attitude, f.Origin);
                body.Soot = (float)piece.scorch;
                if (isNew)
                {
                    // Nothing moves on a piece any more.
                    body.Bend(_rig, piece.pose, piece.parts);
                }
            }

            if (f.Cockpit)
            {
                for (int i = 0; i < _screens.Length; i++)
                {
                    f.Session.DrawScreen((FlightSession.CockpitScreen)i, _canvas);
                    _screens[i].Upload(_canvas);
                }
            }
        }

        public void DrawFromOutside(RasterCommandBuffer cmd, FrameState f, View view)
        {
            if (f.Flying && (view != f.View || !f.Cockpit))
            {
                DrawFromOutside(cmd, f, view, _own);
            }

            foreach (AirframeBody piece in _pieces)
            {
                if (piece.Id != 0 && piece.IsSeenBy(view))
                {
                    DrawFromOutside(cmd, f, view, piece);
                }
            }
        }

        // The lamps and screens of a piece are dark, its engine is cold and its seat is empty.
        private void DrawFromOutside(RasterCommandBuffer cmd, FrameState f, View view, AirframeBody body)
        {
            // Reflections are small and rippled.
            int detail = view == f.View ? Detail(f, body) : 2;
            bool alive = body == _own;
            body.Bind(cmd, view.FromEye(body.Position));
            Draw(cmd, _model.airframe[detail], _outside, alive ? 1.5f : 0, 0, body.Soot);
            if (!body.HasCabin)
            {
                return;
            }

            if (detail < 2)
            {
                float glow = alive ? 0.6f + 0.8f * f.Lamps : 0;
                Draw(cmd, Whole(_model.cockpit[detail]), _inside, glow, 1, body.Soot);
                if (alive)
                {
                    Draw(cmd, Whole(_model.pilot), _inside, glow, 1, 0);
                }
            }

            float power = (float)SimMath.Clamp01(f.Session.Aircraft.Telemetry.enginePower / 50);
            _properties.Clear();
            _properties.SetVector(ShaderIds.Engine, alive ? new Vector4((float)f.Effects.Burner, power, 0, 0) : Vector4.zero);
            Draw(cmd, _model.burner[detail], _burner, 0);
        }

        /// <summary>The view from the seat. The camera must use its cockpit slice of the depth range.</summary>
        public void DrawFromInside(RasterCommandBuffer cmd, FrameState f)
        {
            Vector3 body = f.View.FromEye(_own.Position);
            _own.Bind(cmd, body);
            Draw(cmd, Whole(_model.cockpit[0]), _inside, 0.6f + 0.9f * f.Lamps, 1, 0);
            Draw(cmd, _model.airframe[0], _outside, 1.5f, 0, 0);

            // The screens shine as bright as a pilot would set them for the light outside.
            float brightness = 1.6f / Mathf.Max((float)f.Session.Sky.State.exposure, 0.05f);
            Matrix4x4 projection = f.View.CockpitProjection;
            for (int i = 0; i < _screens.Length; i++)
            {
                RigScreen screen = _rig.Definition.screens[i];
                Vector3 right = _own.Direction(Axes.Body(screen.right)), up = _own.Direction(Axes.Body(screen.up)), outward = Vector3.Cross(up, right);
                float size = (float)screen.size, unit = size / ScreenUnits;
                Vector3 corner = body + _own.Direction(Axes.Body(screen.center)) - (right + up) * (size / 2) + outward * 0.0008f;
                var place = new Matrix4x4(right * unit, up * unit, outward, new Vector4(corner.x, corner.y, corner.z, 1));
                _screens[i].Draw(cmd, _lines, LinePass.CockpitScreen, projection * place, new Vector4(0, brightness, 0, 0));
            }
        }

        public void DrawCanopiesFromOutside(RasterCommandBuffer cmd, FrameState f)
        {
            foreach (AirframeBody piece in _pieces)
            {
                if (piece.Id != 0 && piece.HasCabin && piece.Soot < BurntGlass && piece.IsSeenBy(f.View))
                {
                    Draw(piece);
                }
            }

            if (f.Flying && !f.Cockpit)
            {
                Draw(_own);
            }

            void Draw(AirframeBody body)
            {
                Mesh canopy = _model.canopy[Mathf.Min(Detail(f, body), 1)];
                body.Bind(cmd, f.View.FromEye(body.Position));
                DrawGlass(cmd, canopy, GlassPass.FarSide, 1, 1, false);
                DrawGlass(cmd, canopy, GlassPass.NearSide, 1, 1, false);
            }
        }

        /// <summary>Canopy and display glass around the pilot's head, in the cockpit slice of the depth range.</summary>
        public void DrawGlassFromInside(RasterCommandBuffer cmd, FrameState f)
        {
            _own.Bind(cmd, f.View.FromEye(_own.Position));
            DrawGlass(cmd, _model.canopy[0], GlassPass.NearSide, 0.55f, 0.22f, false);
            DrawGlass(cmd, _model.combiner, GlassPass.NearSide, 1, 1, true);
        }

        public void DrawExhaust(RasterCommandBuffer cmd, FrameState f, View view)
        {
            float strength = (float)f.Effects.Burner;
            if (strength > 0.01f)
            {
                _own.Bind(cmd, view.FromEye(_own.Position));
                DrawVolume(cmd, view != f.View ? VolumePass.ExhaustInMirror : VolumePass.Exhaust, _nozzle,
                    new Vector3(-0.85f, -0.85f, -9.5f), new Vector3(0.85f, 0.85f, 0.05f), strength);
            }
        }

        public void DrawVapour(RasterCommandBuffer cmd, FrameState f)
        {
            float strength = (float)f.Effects.WingVapour;
            if (strength > 0.01f)
            {
                _own.Bind(cmd, f.View.FromEye(_own.Position));
                DrawVolume(cmd, VolumePass.WingVapour, Vector3.zero, new Vector3(-4.4f, 0.05f, -4.2f), new Vector3(4.4f, 1.5f, 1.7f), strength);
            }
        }

        /// <summary>For the sharp shadow map: the aircraft while it flies, afterwards all that lies around its wreck.</summary>
        public void DrawDepth(RasterCommandBuffer cmd, FrameState f, Vector3 centre, float half)
        {
            _properties.Clear();
            if (f.Flying)
            {
                _own.Bind(cmd, _own.At - centre);
                Draw(cmd, _model.airframe[0], _depth, DepthPass.Rigged);
                Draw(cmd, _model.burner[1], _depth, DepthPass.Rigged);
                Draw(cmd, Whole(_model.pilot), _depth, DepthPass.Rigged);
                return;
            }

            foreach (AirframeBody piece in _pieces)
            {
                if (piece.Id != 0 && Vector3.Distance(piece.At, centre) < half + AirframeBody.Reach)
                {
                    piece.Bind(cmd, piece.At - centre);
                    Draw(cmd, _model.airframe[1], _depth, DepthPass.Rigged);
                }
            }
        }

        public void Dispose()
        {
            foreach (LineView screen in _screens)
            {
                screen.Dispose();
            }

            foreach (Material material in new[] { _outside, _inside, _burner, _glass, _volumes })
            {
                CoreUtils.Destroy(material);
            }

            CoreUtils.Destroy(_box);
        }

        private static int Detail(FrameState f, AirframeBody body)
        {
            float distance = Vector3.Distance(f.View.Eye, body.At) * f.View.TanY / ViewAngle;
            return distance < NearRange ? 0 : distance < MiddleRange ? 1 : 2;
        }

        private static AircraftDefinition.Part Whole(Mesh mesh) => new AircraftDefinition.Part { mesh = mesh };

        private void Draw(RasterCommandBuffer cmd, in AircraftDefinition.Part part, Material material, float glow, float inside, float soot)
        {
            _properties.Clear();
            _properties.SetVector(ShaderIds.Finish, new Vector4(glow, inside, soot, 0));
            Draw(cmd, part, material, AircraftPass.Rigged);
        }

        private void Draw(RasterCommandBuffer cmd, in AircraftDefinition.Part part, Material material, int pass)
            => cmd.DrawMesh(part.mesh, Matrix4x4.identity, material, part.submesh, pass, _properties);

        private void DrawGlass(RasterCommandBuffer cmd, Mesh mesh, int pass, float reflection, float tint, bool display)
        {
            _properties.Clear();
            _properties.SetVector(ShaderIds.Glass, new Vector4(reflection, tint, display ? 1 : 0, 0));
            cmd.DrawMesh(mesh, Matrix4x4.identity, _glass, 0, pass, _properties);
        }

        // A box around a point of the aircraft, all in its axes: right, up, forward.
        private void DrawVolume(RasterCommandBuffer cmd, int pass, Vector3 at, Vector4 low, Vector3 high, float strength)
        {
            low.w = strength;
            _properties.Clear();
            _properties.SetVector(ShaderIds.At, at);
            _properties.SetVector(ShaderIds.Low, low);
            _properties.SetVector(ShaderIds.High, high);
            cmd.DrawMesh(_box, Matrix4x4.identity, _volumes, 0, pass, _properties);
        }

        private static Material Surface(Shader shader, in AircraftDefinition.Surface surface)
        {
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture(ShaderIds.Base, surface.color);
            material.SetTexture(ShaderIds.Bump, surface.normal);
            material.SetTexture(ShaderIds.Mask, surface.mask);
            material.SetTexture(ShaderIds.Lit, surface.emission);
            return material;
        }

        // Unit cube from 0 to 1, clockwise seen from outside.
        private static Mesh BuildBox()
        {
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                corners[i] = new Vector3(i & 1, i >> 1 & 1, i >> 2);
            }

            int[] sides = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
            var indices = new int[36];
            for (int side = 0, i = 0; side < 24; side += 4)
            {
                foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
                {
                    indices[i++] = sides[side + corner];
                }
            }

            return new Mesh { name = "Volume", hideFlags = HideFlags.HideAndDontSave, vertices = corners, triangles = indices };
        }
    }
}
