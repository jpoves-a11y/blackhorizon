using System;
using BlackHorizon.Hud;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>The lines and shapes of one <see cref="VectorCanvas"/> on the graphics chip.</summary>
    internal sealed class LineView : IDisposable
    {
        private const int CornerSize = 20;

        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private GraphicsBuffer _corners;
        private GraphicsBuffer _indices;
        private int _count;

        public void Upload(VectorCanvas canvas)
        {
            _count = canvas.IndexCount;
            if (_count == 0)
            {
                return;
            }

            Reserve(ref _corners, GraphicsBuffer.Target.Structured, canvas.VertexCount, CornerSize);
            Reserve(ref _indices, GraphicsBuffer.Target.Index, canvas.IndexCount, sizeof(int));
            _corners.SetData(canvas.Vertices, 0, 0, canvas.VertexCount);
            _indices.SetData(canvas.Indices, 0, 0, canvas.IndexCount);
        }

        /// <param name="place">From the units of the canvas to clip space.</param>
        /// <param name="style">See _BH_Style in Shaders/Lines.shader.</param>
        public void Draw(RasterCommandBuffer cmd, Material material, int pass, in Matrix4x4 place, Vector4 style)
        {
            if (_count == 0)
            {
                return;
            }

            _properties.SetBuffer(ShaderIds.Corners, _corners);
            _properties.SetMatrix(ShaderIds.Place, place);
            _properties.SetVector(ShaderIds.Style, style);
            cmd.DrawProcedural(_indices, Matrix4x4.identity, material, pass, MeshTopology.Triangles, _count, 1, _properties);
        }

        public void Dispose()
        {
            _corners?.Dispose();
            _indices?.Dispose();
        }

        private static void Reserve(ref GraphicsBuffer buffer, GraphicsBuffer.Target target, int count, int stride)
        {
            if (buffer == null || buffer.count < count)
            {
                buffer?.Dispose();
                buffer = new GraphicsBuffer(target, Mathf.Max(2048, count * 3 / 2), stride);
            }
        }
    }
}
