using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>
    /// Decides which chunks exist and which are visible around a moving viewer. Building and rendering are
    /// left to the caller: take requests, build them on any thread, hand them back with <see cref="Submit"/>.
    /// A chunk stays visible until all four of its children are ready, so the ground never has holes.
    /// </summary>
    public sealed class TerrainStreamer
    {
        private const int RetainFrames = 240;

        private sealed class Node
        {
            public ChunkMesh Mesh;
            public int LastUsed;
        }

        private readonly Dictionary<ChunkKey, Node> _nodes = new Dictionary<ChunkKey, Node>();
        private readonly HashSet<ChunkKey> _requested = new HashSet<ChunkKey>();
        private readonly List<ChunkKey> _queue = new List<ChunkKey>();
        private readonly List<ChunkMesh> _visible = new List<ChunkMesh>();
        private readonly List<ChunkKey> _expired = new List<ChunkKey>();
        private readonly Comparison<ChunkKey> _byPriority;
        private double _north;
        private double _east;
        private double _altitude;
        private int _frame;

        /// <summary>Chunk size times this is the distance at which it splits. Larger means more detail.</summary>
        public double DetailFactor { get; set; } = 1.7;
        /// <summary>A second place that wants as much detail as the viewer, or nothing: where the view will be next, or where it returns to.</summary>
        public Vec3d? Also { get; set; }
        public IReadOnlyList<ChunkMesh> Visible => _visible;
        public int LoadedCount => _nodes.Count;

        /// <summary>
        /// Chunks that the last update found missing. Counted there and not while chunks arrive, because each of them may be the one that
        /// allows four finer ones: zero means that the ground is there in full detail.
        /// </summary>
        public int PendingCount { get; private set; }

        /// <summary>The renderer should release whatever it created for this chunk.</summary>
        public event Action<ChunkMesh> Removed;

        public TerrainStreamer()
        {
            _byPriority = (a, b) => Priority(b).CompareTo(Priority(a));
        }

        public void Update(double north, double east, double altitude)
        {
            _north = north;
            _east = east;
            _altitude = altitude;
            _frame++;
            _visible.Clear();
            _queue.Clear();

            int top = TerrainMesher.Levels - 1;
            double rootSize = TerrainMesher.FinestSize * (1 << top);
            int half = (int)(CalderCoast.Extent / rootSize);
            for (int z = -half; z < half; z++)
            {
                for (int x = -half; x < half; x++)
                {
                    Visit(new ChunkKey(top, x, z));
                }
            }

            PendingCount = _queue.Count + _requested.Count;
            _queue.Sort(_byPriority);
            if (_frame % 60 == 0)
            {
                Expire();
            }
        }

        /// <summary>Most urgent chunk that still has to be built. Last in the queue is most important.</summary>
        public bool TryTakeRequest(out ChunkKey key)
        {
            while (_queue.Count > 0)
            {
                key = _queue[_queue.Count - 1];
                _queue.RemoveAt(_queue.Count - 1);
                if (_requested.Add(key))
                {
                    return true;
                }
            }

            key = default;
            return false;
        }

        public void Submit(ChunkMesh mesh)
        {
            _requested.Remove(mesh.Key);
            _nodes[mesh.Key] = new Node { Mesh = mesh, LastUsed = _frame };
        }

        /// <summary>Forgets everything, for example after teleporting to another region.</summary>
        public void Clear()
        {
            foreach (Node node in _nodes.Values)
            {
                Removed?.Invoke(node.Mesh);
            }

            _nodes.Clear();
            _queue.Clear();
            _visible.Clear();
        }

        private void Visit(ChunkKey key)
        {
            bool ready = _nodes.TryGetValue(key, out Node node);
            if (ready)
            {
                node.LastUsed = _frame;
                if (node.Mesh.Empty && node.Mesh.MaxHeight < -20)
                {
                    // Deep water all over: nothing finer can surface.
                    return;
                }
            }
            else
            {
                Request(key);
            }

            if (key.Level > 0 && Distance(key) < key.Size * DetailFactor)
            {
                bool all = true;
                for (int i = 0; i < 4; i++)
                {
                    ChunkKey child = key.Child(i);
                    if (!_nodes.TryGetValue(child, out Node c))
                    {
                        all = false;
                        Request(child);
                    }
                    else
                    {
                        c.LastUsed = _frame;
                    }
                }

                if (all)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Visit(key.Child(i));
                    }

                    return;
                }
            }

            if (ready && !node.Mesh.Empty)
            {
                _visible.Add(node.Mesh);
            }
        }

        private void Request(ChunkKey key)
        {
            if (!_requested.Contains(key))
            {
                _queue.Add(key);
            }
        }

        private double Distance(ChunkKey key)
        {
            double distance = Distance(key, _north, _east, _altitude);
            return Also is Vec3d p ? Math.Min(distance, Distance(key, p.x, p.y, -p.z)) : distance;
        }

        private static double Distance(ChunkKey key, double north, double east, double altitude)
        {
            double de = Math.Max(Math.Max(key.East - east, east - key.East - key.Size), 0);
            double dn = Math.Max(Math.Max(key.North - north, north - key.North - key.Size), 0);
            double up = Math.Max(0, altitude - 300) * 0.8;
            return Math.Sqrt(de * de + dn * dn + up * up);
        }

        // Coarse chunks first, because they cover the most missing ground; then by distance.
        private double Priority(ChunkKey key) => Distance(key) / key.Size - key.Level * 0.35;

        private void Expire()
        {
            _expired.Clear();
            int top = TerrainMesher.Levels - 1;
            foreach (KeyValuePair<ChunkKey, Node> pair in _nodes)
            {
                if (pair.Key.Level < top && _frame - pair.Value.LastUsed > RetainFrames)
                {
                    _expired.Add(pair.Key);
                }
            }

            foreach (ChunkKey key in _expired)
            {
                Removed?.Invoke(_nodes[key].Mesh);
                _nodes.Remove(key);
            }
        }
    }
}
