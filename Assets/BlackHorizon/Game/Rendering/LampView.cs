using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>All lamps: runway, taxiways, beacons, villages, and the aircraft's own.</summary>
    internal sealed class LampView : IDisposable
    {
        private const int LampSize = 48;
        private const int Corners = 6;

        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material _material;
        private readonly GraphicsBuffer _fixed;
        private readonly GraphicsBuffer _own;
        private readonly LampInstance[] _ownLamps = new LampInstance[6];
        private readonly Vector3 _navLeft;
        private readonly Vector3 _navRight;
        private readonly Vector3 _navTail;
        private readonly Vector3 _strobeTop;
        private readonly Vector3 _strobeBelly;
        private readonly Vector3 _landing;

        public LampView(CalderCoast terrain, RigDefinition rig, Shader shader)
        {
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            LampInstance[] lamps = LampTable.Build(terrain);
            _fixed = new GraphicsBuffer(GraphicsBuffer.Target.Structured, lamps.Length, LampSize);
            _fixed.SetData(lamps);
            _own = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _ownLamps.Length, LampSize);
            _navLeft = Axes.Body(rig.Point("NavLeft"));
            _navRight = Axes.Body(rig.Point("NavRight"));
            _navTail = Axes.Body(rig.Point("NavTail"));
            _strobeTop = Axes.Body(rig.Point("StrobeTop"));
            _strobeBelly = Axes.Body(rig.Point("StrobeBelly"));
            _landing = Axes.Body(rig.Point("LandingLight"));
        }

        public void Update(FrameState f)
        {
            float on = f.Flying ? 1 : 0, strobe = 26 * (float)f.Effects.Strobe, landing = 20 * f.Gear * Mathf.Max(f.Lamps, 0.25f);
            float heading = Mathf.Atan2(f.BodyForward.x, f.BodyForward.z);
            _ownLamps[0] = Own(_navLeft, 0.16f, new Color(3.2f, 0.12f, 0.07f), -10);
            _ownLamps[1] = Own(_navRight, 0.16f, new Color(0.12f, 2.8f, 0.7f), -10);
            _ownLamps[2] = Own(_navTail, 0.12f, new Color(1.5f, 1.4f, 1.25f), -10);
            _ownLamps[3] = Own(_strobeTop, 0.4f, new Color(strobe, strobe, strobe), -10);
            _ownLamps[4] = Own(_strobeBelly, 0.4f, new Color(strobe, strobe, strobe), -10);
            _ownLamps[5] = Own(_landing, 0.32f, new Color(landing, landing * 0.95f, landing * 0.85f), heading);
            _own.SetData(_ownLamps);

            LampInstance Own(Vector3 place, float radius, Color light, float towards)
            {
                // Relative to the airfield, like the fixed ones.
                Vector3 at = f.OnBody(place) - f.FromField;
                return new LampInstance
                {
                    x = at.x, y = at.y, z = at.z, radius = radius, r = light.r * on, g = light.g * on, b = light.b * on, heading = towards, always = 1,
                };
            }
        }

        /// <summary>Position and strength of the landing light's beam.</summary>
        public Vector4 Beam(FrameState f)
        {
            Vector4 beam = f.OnBody(_landing);
            beam.w = f.Flying ? f.Gear * f.Lamps : 0;
            return beam;
        }

        /// <summary>The beam points slightly down, so that it meets the runway in the approach attitude.</summary>
        public Vector3 BeamDirection(FrameState f) => (f.BodyForward - 0.1f * f.BodyUp).normalized;

        public void Draw(RasterCommandBuffer cmd, FrameState f, bool inMirror)
        {
            _properties.SetVector(ShaderIds.At, f.FromField);
            Add(_fixed);
            Add(_own);

            void Add(GraphicsBuffer lamps)
            {
                _properties.SetBuffer(ShaderIds.Lamps, lamps);
                cmd.DrawProcedural(Matrix4x4.identity, _material, inMirror ? LampPass.InMirror : LampPass.Lamps, MeshTopology.Triangles, Corners, lamps.count, _properties);
            }
        }

        public void Dispose()
        {
            _fixed.Dispose();
            _own.Dispose();
            CoreUtils.Destroy(_material);
        }
    }
}
