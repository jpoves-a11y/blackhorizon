using System;
using System.Collections.Generic;

namespace BlackHorizon.World
{
    /// <summary>
    /// Decides which tiles of trees exist around a moving viewer. Like <see cref="TerrainStreamer"/>, it leaves building
    /// and drawing to the caller.
    /// </summary>
    public sealed class TreeStreamer
    {
        private readonly Dictionary<(int x, int z), TreeTile> _tiles = new Dictionary<(int x, int z), TreeTile>();
        private readonly HashSet<(int x, int z)> _requested = new HashSet<(int x, int z)>();
        private readonly List<TreeTile> _visible = new List<TreeTile>();
        private readonly List<(int x, int z)> _expired = new List<(int x, int z)>();
        private int _centreX = int.MinValue;
        private int _centreZ;
        private bool _changed = true;
        private double _range = 2300;

        /// <summary>Tiles within this distance in metres are kept.</summary>
        public double Range
        {
            get => _range;
            set
            {
                _changed |= value != _range;
                _range = value;
            }
        }

        /// <summary>Tiles that are ready and contain trees.</summary>
        public IReadOnlyList<TreeTile> Visible => _visible;

        /// <summary>The renderer should release whatever it created for this tile.</summary>
        public event Action<TreeTile> Removed;

        public void Update(double north, double east)
        {
            int x = (int)Math.Floor(east / SceneryScatter.TileSize), z = (int)Math.Floor(north / SceneryScatter.TileSize);
            if (x == _centreX && z == _centreZ && !_changed)
            {
                return;
            }

            _centreX = x;
            _centreZ = z;
            _changed = false;
            _expired.Clear();
            foreach (KeyValuePair<(int x, int z), TreeTile> pair in _tiles)
            {
                // One tile of slack keeps a tile from coming and going along its border.
                if (Distance(pair.Key.x, pair.Key.z) > _range + SceneryScatter.TileSize)
                {
                    _expired.Add(pair.Key);
                }
            }

            foreach ((int x, int z) key in _expired)
            {
                Removed?.Invoke(_tiles[key]);
                _tiles.Remove(key);
            }

            List();
        }

        /// <summary>The nearest tile that still has to be built.</summary>
        public bool TryTakeRequest(out int x, out int z)
        {
            int reach = (int)Math.Ceiling(_range / SceneryScatter.TileSize);
            double best = double.MaxValue;
            x = z = 0;
            if (_centreX == int.MinValue)
            {
                return false;
            }

            for (int j = _centreZ - reach; j <= _centreZ + reach; j++)
            {
                for (int i = _centreX - reach; i <= _centreX + reach; i++)
                {
                    double d = Distance(i, j);
                    if (d < best && d <= _range && !_tiles.ContainsKey((i, j)) && !_requested.Contains((i, j)))
                    {
                        best = d;
                        x = i;
                        z = j;
                    }
                }
            }

            return best < double.MaxValue && _requested.Add((x, z));
        }

        public void Submit(TreeTile tile)
        {
            _requested.Remove((tile.X, tile.Z));
            _tiles[(tile.X, tile.Z)] = tile;
            List();
        }

        public void Clear()
        {
            foreach (TreeTile tile in _tiles.Values)
            {
                Removed?.Invoke(tile);
            }

            _tiles.Clear();
            _visible.Clear();
            _changed = true;
        }

        private double Distance(int x, int z)
        {
            double dx = x - _centreX, dz = z - _centreZ;
            return Math.Sqrt(dx * dx + dz * dz) * SceneryScatter.TileSize;
        }

        private void List()
        {
            _visible.Clear();
            foreach (TreeTile tile in _tiles.Values)
            {
                if (tile.ConiferCount + tile.BroadleafCount > 0)
                {
                    _visible.Add(tile);
                }
            }
        }
    }
}
