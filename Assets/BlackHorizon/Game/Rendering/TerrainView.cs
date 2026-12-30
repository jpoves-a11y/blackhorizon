using System;
using System.Collections.Generic;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>The ground: builds chunks around the viewer in the background and draws those in the picture.</summary>
    internal sealed class TerrainView : IDisposable
    {
        // Chunks that a viewer on the ground needs, for the loading bar.
        private const float UsualCount = 320;
        private const MeshUpdateFlags Trusted = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        private static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
        private static readonly ushort[] StandardIndices = Array.ConvertAll(TerrainMesher.StandardIndices, i => (ushort)i);

        private readonly TerrainStreamer _streamer = new TerrainStreamer();
        private readonly BackgroundWork<ChunkKey, ChunkMesh> _builder;
        private readonly Dictionary<ChunkMesh, Mesh> _meshes = new Dictionary<ChunkMesh, Mesh>();
        // Meshes of chunks that are gone, kept for the next ones. All use the standard index list.
        private readonly Stack<Mesh> _spare = new Stack<Mesh>();
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material _material;

        public TerrainView(CalderCoast terrain, Shader shader)
        {
            var mesher = new TerrainMesher(terrain);
            _builder = new BackgroundWork<ChunkKey, ChunkMesh>(mesher.Build);
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _streamer.Removed += Release;
        }

        /// <summary>Share of the ground around the viewer that is there. Exactly one when nothing is missing, not even detail.</summary>
        public float Loaded => _streamer.PendingCount == 0 ? 1 : Mathf.Min(0.99f, _streamer.LoadedCount / UsualCount);

        /// <param name="also">A second place that wants the same detail, or nothing.</param>
        /// <param name="uploads">How many finished chunks may be handed to the graphics chip in this frame.</param>
        public void Update(in CameraPose viewer, Vec3d? also, double detail, int uploads)
        {
            _streamer.DetailFactor = detail;
            _streamer.Also = also;
            _streamer.Update(viewer.position.x, viewer.position.y, -viewer.position.z);
            while (uploads-- > 0 && _builder.TryCollect(out ChunkMesh chunk))
            {
                Upload(chunk);
                _streamer.Submit(chunk);
            }

            while (_builder.HasRoom && _streamer.TryTakeRequest(out ChunkKey key))
            {
                _builder.Start(key);
            }
        }

        public void Draw(RasterCommandBuffer cmd, FrameState f, View view)
        {
            // In the mirror every slope is painted as forest instead of leaving room for single trees.
            float range = f.Level.TreeRange;
            _properties.SetVector(ShaderIds.TreeFade, view == f.View ? new Vector4(range * 0.55f, range * 0.9f, 0, 0) : new Vector4(0, 1, 0, 0));
            IReadOnlyList<ChunkMesh> chunks = _streamer.Visible;
            for (int i = 0; i < chunks.Count; i++)
            {
                ChunkMesh chunk = chunks[i];
                double east = chunk.Key.East, north = chunk.Key.North, size = chunk.Key.Size;
                if (!view.Sees(east, north, east + size, north + size, chunk.MinHeight - 2, chunk.MaxHeight))
                {
                    continue;
                }

                _properties.SetVector(ShaderIds.At, f.FromField + new Vector3((float)east, 0, (float)north));
                cmd.DrawMesh(_meshes[chunk], Matrix4x4.identity, _material, 0, 0, _properties);
            }
        }

        public void Dispose()
        {
            _streamer.Clear();
            while (_spare.Count > 0)
            {
                CoreUtils.Destroy(_spare.Pop());
            }

            CoreUtils.Destroy(_material);
        }

        private void Upload(ChunkMesh chunk)
        {
            if (chunk.Empty)
            {
                return;
            }

            Mesh mesh = _spare.Count > 0 ? _spare.Pop() : Create();
            mesh.SetVertexBufferData(chunk.Positions, 0, 0, chunk.Positions.Length, 0, Trusted);
            if (!chunk.Regular)
            {
                SetIndices(mesh, Array.ConvertAll(chunk.Indices, i => (ushort)i));
            }

            _meshes.Add(chunk, mesh);
            // Only the graphics chip needs these from now on.
            chunk.Positions = null;
            chunk.Indices = null;
        }

        private void Release(ChunkMesh chunk)
        {
            if (!_meshes.TryGetValue(chunk, out Mesh mesh))
            {
                return;
            }

            _meshes.Remove(chunk);
            if (chunk.Regular)
            {
                _spare.Push(mesh);
            }
            else
            {
                CoreUtils.Destroy(mesh);
            }
        }

        private static Mesh Create()
        {
            var mesh = new Mesh { name = "Ground", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertexBufferParams(TerrainMesher.VertexCount, Layout);
            SetIndices(mesh, StandardIndices);
            return mesh;
        }

        private static void SetIndices(Mesh mesh, ushort[] indices)
        {
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Trusted);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), Trusted);
        }
    }
}
