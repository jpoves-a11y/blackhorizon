using System;
using System.Collections.Generic;
using BlackHorizon.Cameras;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackHorizon.Game.Rendering
{
    /// <summary>
    /// Trees around the viewer, drawn as instances from one buffer. Each tile owns a stretch of that buffer; tiles are computed in
    /// the background as the viewer moves.
    /// </summary>
    internal sealed class TreeView : IDisposable
    {
        private const float DetailRange = 260;
        // Tallest tree above the foot of the highest one.
        private const float Crown = 22;
        private const double Side = SceneryScatter.TileSize;

        public struct Kind
        {
            public Mesh Near;
            public Mesh Far;
            public float Height;
            public float Spread;
        }

        private readonly TreeStreamer _streamer = new TreeStreamer();
        private readonly BackgroundWork<(int x, int z), TreeTile> _builder;
        private readonly Dictionary<TreeTile, int> _stretches = new Dictionary<TreeTile, int>();
        private readonly Stack<int> _free = new Stack<int>();
        private readonly Vector4[] _scratch = new Vector4[SceneryScatter.MostTrees];
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private readonly Material _material;
        private readonly Material _depth;
        private readonly Kind _conifer;
        private readonly Kind _broadleaf;
        private GraphicsBuffer _trees;
        private float _range;

        public TreeView(CalderCoast terrain, Shader shader, Material depth, in Kind conifer, in Kind broadleaf)
        {
            var scatter = new SceneryScatter(terrain);
            _builder = new BackgroundWork<(int x, int z), TreeTile>(tile => scatter.Build(tile.x, tile.z));
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _depth = depth;
            _conifer = conifer;
            _broadleaf = broadleaf;
            _streamer.Removed += tile =>
            {
                if (_stretches.Remove(tile, out int stretch))
                {
                    _free.Push(stretch);
                }
            };
        }

        /// <summary>Tiles with trees that are ready. The wide shadow map is redrawn when it changes.</summary>
        public int Count => _streamer.Visible.Count;

        /// <param name="also">A second place that wants trees around it, or nothing.</param>
        public void Update(in CameraPose viewer, Vec3d? also, float range, int uploads)
        {
            if (range != _range)
            {
                Reserve(range);
            }

            _streamer.Also = also;
            _streamer.Update(viewer.position.x, viewer.position.y);
            while (uploads-- > 0 && _free.Count > 0 && _builder.TryCollect(out TreeTile tile))
            {
                Upload(tile);
                _streamer.Submit(tile);
            }

            while (_builder.HasRoom && _streamer.TryTakeRequest(out int x, out int z))
            {
                _builder.Start((x, z));
            }
        }

        public void Draw(RasterCommandBuffer cmd, FrameState f, View view)
        {
            float range = f.Level.TreeRange;
            Vector3 eye = view.Eye - f.FromField;
            IReadOnlyList<TreeTile> tiles = _streamer.Visible;
            for (int i = 0; i < tiles.Count; i++)
            {
                TreeTile tile = tiles[i];
                double west = tile.X * Side, south = tile.Z * Side;
                float distance = Distance(tile, eye);
                if (distance < range && view.Sees(west, south, west + Side, south + Side, tile.MinHeight, tile.MaxHeight + Crown))
                {
                    Draw(cmd, f, tile, _material, 0, distance < DetailRange, range * 0.72f, range * 0.98f);
                }
            }
        }

        /// <summary>For the wide shadow map: every tree within reach of a point, at its simplest and without fading.</summary>
        public void DrawDepth(RasterCommandBuffer cmd, FrameState f, Vector3 centre, float reach)
        {
            IReadOnlyList<TreeTile> tiles = _streamer.Visible;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (Distance(tiles[i], centre) < reach)
                {
                    Draw(cmd, f, tiles[i], _depth, DepthPass.Trees, false, 1e6f, 2e6f);
                }
            }
        }

        public void Dispose()
        {
            _streamer.Clear();
            _trees?.Dispose();
            CoreUtils.Destroy(_material);
        }

        // The buffer has room for every tile the streamer may keep at this range: two circles full, with a tile of slack each.
        private void Reserve(float range)
        {
            _range = range;
            _streamer.Clear();
            _streamer.Range = range;
            _trees?.Dispose();
            float reach = range / (float)Side + 1.71f;
            int tiles = Mathf.CeilToInt(2 * Mathf.PI * reach * reach);
            _trees = new GraphicsBuffer(GraphicsBuffer.Target.Structured, tiles * SceneryScatter.MostTrees, 16);
            _free.Clear();
            for (int i = tiles - 1; i >= 0; i--)
            {
                _free.Push(i);
            }
        }

        private void Upload(TreeTile tile)
        {
            if (tile.ConiferCount + tile.BroadleafCount == 0)
            {
                return;
            }

            int stretch = _free.Pop();
            _stretches.Add(tile, stretch);
            int count = Copy(tile.Conifers, 0);
            count = Copy(tile.Broadleaves, count);
            _trees.SetData(_scratch, 0, stretch * SceneryScatter.MostTrees, count);
            // Only the graphics chip needs these from now on.
            tile.Conifers = tile.Broadleaves = null;
        }

        private int Copy(float[] trees, int at)
        {
            for (int i = 0; i < trees.Length; i += 4)
            {
                _scratch[at++] = new Vector4(trees[i], trees[i + 1], trees[i + 2], trees[i + 3]);
            }

            return at;
        }

        // Metres from the nearest edge of the tile.
        private static float Distance(TreeTile tile, Vector3 eye)
        {
            float x = (float)(tile.X * Side) - eye.x, z = (float)(tile.Z * Side) - eye.z, side = (float)Side;
            float dx = Mathf.Max(x, -x - side, 0), dz = Mathf.Max(z, -z - side, 0), dy = Mathf.Max(0, eye.y - tile.MaxHeight - Crown);
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private void Draw(RasterCommandBuffer cmd, FrameState f, TreeTile tile, Material material, int pass, bool near, float fadeStart, float fadeEnd)
        {
            int first = _stretches[tile] * SceneryScatter.MostTrees;
            Vector3 corner = f.FromField + new Vector3((float)(tile.X * Side), 0, (float)(tile.Z * Side));
            _properties.SetBuffer(ShaderIds.Trees, _trees);
            Add(_conifer, first, tile.ConiferCount);
            Add(_broadleaf, first + tile.ConiferCount, tile.BroadleafCount);

            void Add(in Kind kind, int start, int count)
            {
                if (count > 0)
                {
                    _properties.SetVector(ShaderIds.At, new Vector4(corner.x, corner.y, corner.z, start));
                    _properties.SetVector(ShaderIds.Tree, new Vector4(kind.Height, kind.Spread, fadeStart, fadeEnd));
                    cmd.DrawMeshInstancedProcedural(near ? kind.Near : kind.Far, 0, material, pass, count, _properties);
                }
            }
        }
    }
}
