using System;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>Smoke, spray, dust and fire, and the ribbons behind wingtips and engine.</summary>
    internal sealed class TrailView : IDisposable
    {
        private const int PuffSize = 32;
        private const int KnotSize = 24;

        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly PuffInstance[] _puffs = new PuffInstance[PuffField.Capacity];
        private readonly RibbonVertex[] _knots = new RibbonVertex[EffectsDirector.MaxTrailVertices];
        // How many of them belong to each ribbon.
        private readonly int[] _ribbons = new int[EffectsDirector.TrailCount];
        private readonly GraphicsBuffer _puffBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, PuffField.Capacity, PuffSize);
        private readonly GraphicsBuffer _knotBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, EffectsDirector.MaxTrailVertices, KnotSize);
        private readonly Material _material;
        private int _puffCount;
        private int _knotCount;

        public TrailView(Shader shader)
        {
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Update(FrameState f)
        {
            EffectsDirector trails = f.Session.Trails;
            Vec3d eye = f.Session.View.Pose.position;
            _puffCount = trails.Puffs.Write(_puffs, f.Origin, eye);
            if (_puffCount > 0)
            {
                _puffBuffer.SetData(_puffs, 0, 0, _puffCount);
            }

            _knotCount = trails.WriteTrails(_knots, _ribbons, f.Origin, eye);
            if (_knotCount > 0)
            {
                _knotBuffer.SetData(_knots, 0, 0, _knotCount);
            }
        }

        public void DrawRibbons(RasterCommandBuffer cmd)
        {
            if (_knotCount == 0)
            {
                return;
            }

            _properties.Clear();
            _properties.SetBuffer(ShaderIds.Knots, _knotBuffer);
            int first = 0;
            foreach (int knots in _ribbons)
            {
                if (knots > 2)
                {
                    _properties.SetVector(ShaderIds.At, new Vector4(0, 0, 0, first));
                    cmd.DrawProcedural(Matrix4x4.identity, _material, TrailPass.Ribbons, MeshTopology.Triangles, 3 * (knots - 2), 1, _properties);
                }

                first += knots;
            }
        }

        public void DrawPuffs(RasterCommandBuffer cmd)
        {
            if (_puffCount > 0)
            {
                _properties.Clear();
                _properties.SetBuffer(ShaderIds.Puffs, _puffBuffer);
                cmd.DrawProcedural(Matrix4x4.identity, _material, TrailPass.Puffs, MeshTopology.Triangles, 6, _puffCount, _properties);
            }
        }

        public void Dispose()
        {
            _puffBuffer.Dispose();
            _knotBuffer.Dispose();
            CoreUtils.Destroy(_material);
        }
    }
}
