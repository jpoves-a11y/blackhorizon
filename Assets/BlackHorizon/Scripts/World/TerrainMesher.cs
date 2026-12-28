using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>A square of terrain. Level 0 is the finest; each level doubles the size.</summary>
    public readonly struct ChunkKey : IEquatable<ChunkKey>
    {
        public readonly int Level;
        public readonly int X;
        public readonly int Z;

        public ChunkKey(int level, int x, int z)
        {
            Level = level;
            X = x;
            Z = z;
        }

        public double Size => TerrainMesher.FinestSize * (1 << Level);
        /// <summary>South-west corner in metres.</summary>
        public double East => X * Size;
        public double North => Z * Size;

        public ChunkKey Child(int index) => new ChunkKey(Level - 1, X * 2 + (index & 1), Z * 2 + (index >> 1));

        public bool Equals(ChunkKey o) => Level == o.Level && X == o.X && Z == o.Z;
        public override bool Equals(object obj) => obj is ChunkKey o && Equals(o);
        public override int GetHashCode() => (Level * 73856093) ^ (X * 19349663) ^ (Z * 83492791);
        public override string ToString() => $"L{Level} ({X}, {Z})";
    }

    /// <summary>Geometry of one chunk. Positions are relative to its south-west corner: east, up, north.</summary>
    public sealed class ChunkMesh
    {
        public ChunkKey Key;
        /// <summary>Nothing to draw: under water, or covered by the airfield plate.</summary>
        public bool Empty;
        /// <summary>True when the standard index list applies.</summary>
        public bool Regular;
        public float[] Positions;
        public int[] Indices;
        public float MinHeight;
        public float MaxHeight;
    }

    /// <summary>
    /// Builds chunk geometry: a grid plus a skirt that hides the cracks between neighbouring levels.
    /// Has no state, so chunks can be built on worker threads.
    /// </summary>
    public sealed class TerrainMesher
    {
        public const int Quads = 32;
        public const double FinestSize = 512;
        public const int Levels = 5;
        private const int Side = Quads + 1;
        public const int VertexCount = Side * Side + 4 * Side;

        private readonly CalderCoast _terrain;

        /// <summary>
        /// Index list for every regular chunk, clockwise seen from above in a left-handed system (Unity).
        /// Right-handed renderers negate north and get the counter-clockwise order they expect.
        /// </summary>
        public static readonly int[] StandardIndices = BuildIndices(null);

        public TerrainMesher(CalderCoast terrain)
        {
            _terrain = terrain;
        }

        public ChunkMesh Build(ChunkKey key)
        {
            double size = key.Size, step = size / Quads;
            var mesh = new ChunkMesh { Key = key, Regular = true, MinHeight = float.MaxValue, MaxHeight = float.MinValue };
            var positions = new float[VertexCount * 3];
            bool[] covered = null;
            int coveredCount = 0;
            for (int z = 0; z < Side; z++)
            {
                double north = key.North + z * step;
                for (int x = 0; x < Side; x++)
                {
                    double east = key.East + x * step;
                    float height = (float)_terrain.Height(north, east);
                    if (AirfieldLayout.OnPlate(north, east))
                    {
                        height = (float)AirfieldLayout.Elevation;
                        covered ??= new bool[Side * Side];
                        covered[z * Side + x] = true;
                        coveredCount++;
                    }

                    mesh.MinHeight = Math.Min(mesh.MinHeight, height);
                    mesh.MaxHeight = Math.Max(mesh.MaxHeight, height);
                    int i = (z * Side + x) * 3;
                    positions[i] = (float)(x * step);
                    positions[i + 1] = height;
                    positions[i + 2] = (float)(z * step);
                }
            }

            if (mesh.MaxHeight < -1.5f || coveredCount == Side * Side)
            {
                mesh.Empty = true;
                return mesh;
            }

            AddSkirt(positions, (float)(step * 0.9 + 2));
            mesh.Positions = positions;
            mesh.Indices = StandardIndices;
            if (coveredCount > 0)
            {
                mesh.Regular = false;
                mesh.Indices = BuildIndices(covered);
            }

            return mesh;
        }

        // Four strips of vertices hanging below the edges.
        private static void AddSkirt(float[] p, float depth)
        {
            int v = Side * Side;
            for (int edge = 0; edge < 4; edge++)
            {
                for (int i = 0; i < Side; i++)
                {
                    int source = EdgeVertex(edge, i) * 3, target = v++ * 3;
                    p[target] = p[source];
                    p[target + 1] = p[source + 1] - depth;
                    p[target + 2] = p[source + 2];
                }
            }
        }

        private static int EdgeVertex(int edge, int i)
        {
            switch (edge)
            {
                case 0: return i;
                case 1: return i * Side + Quads;
                case 2: return Quads * Side + Quads - i;
                default: return (Quads - i) * Side;
            }
        }

        private static int[] BuildIndices(bool[] covered)
        {
            var list = new System.Collections.Generic.List<int>(Quads * Quads * 6 + 4 * Quads * 6);
            for (int z = 0; z < Quads; z++)
            {
                for (int x = 0; x < Quads; x++)
                {
                    int a = z * Side + x, b = a + 1, c = a + Side, d = c + 1;
                    // Quads with all corners on the airfield plate are replaced by the plate's own mesh.
                    if (covered != null && covered[a] && covered[b] && covered[c] && covered[d])
                    {
                        continue;
                    }

                    // Alternate the diagonal to avoid a visible grain.
                    if (((x ^ z) & 1) == 0)
                    {
                        Triangle(list, a, c, d);
                        Triangle(list, a, d, b);
                    }
                    else
                    {
                        Triangle(list, a, c, b);
                        Triangle(list, b, c, d);
                    }
                }
            }

            for (int edge = 0; edge < 4; edge++)
            {
                int skirt = Side * Side + edge * Side;
                for (int i = 0; i < Quads; i++)
                {
                    int a = EdgeVertex(edge, i), b = EdgeVertex(edge, i + 1);
                    if (covered != null && covered[a] && covered[b])
                    {
                        continue;
                    }

                    Triangle(list, a, b, skirt + i + 1);
                    Triangle(list, a, skirt + i + 1, skirt + i);
                }
            }

            return list.ToArray();
        }

        private static void Triangle(System.Collections.Generic.List<int> list, int a, int b, int c)
        {
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }
    }
}
