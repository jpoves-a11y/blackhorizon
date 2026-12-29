using System;
using BlackHorizon.Gameplay;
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

        public LampView(CalderCoast terrain, Shader shader)
        {
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            LampInstance[] lamps = LampTable.Build(terrain);
            _fixed = new GraphicsBuffer(GraphicsBuffer.Target.Structured, lamps.Length, LampSize);
            _fixed.SetData(lamps);
            _own = new GraphicsBuffer(GraphicsBuffer.Target.Structured, AircraftLamps.Count, LampSize);
        }

        public void Update(FrameState f) => _own.SetData(f.Session.Lamps.Lamps);

        /// <summary>Position and strength of the landing light's beam.</summary>
        public Vector4 Beam(FrameState f)
        {
            Vector4 beam = Axes.ToUnity(f.Session.Lamps.BeamFrom - f.Origin);
            beam.w = (float)f.Session.Lamps.Beam;
            return beam;
        }

        public Vector3 BeamDirection(FrameState f) => Axes.ToUnity(f.Session.Lamps.BeamDirection);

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
