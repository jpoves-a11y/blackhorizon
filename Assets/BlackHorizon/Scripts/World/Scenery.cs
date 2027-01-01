using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>Trees of one tile. Four floats each: east, up, north from the tile corner, and a seed 0..1.</summary>
    public sealed class TreeTile
    {
        public int X;
        public int Z;
        public float[] Conifers;
        public float[] Broadleaves;
        public int ConiferCount;
        public int BroadleafCount;
        public float MinHeight;
        public float MaxHeight;
    }

    /// <summary>One tree, the same for whoever draws it and whoever flies into it.</summary>
    public struct Tree
    {
        public double North;
        public double East;
        /// <summary>Height of the ground it stands on, metres above the sea.</summary>
        public double Ground;
        public float Seed;
        public bool Conifer;

        /// <summary>Metres from the foot to the top. Include/Trees.hlsl grows it by the same rule.</summary>
        public double Height => (Conifer ? SceneryScatter.ConiferHeight : SceneryScatter.BroadleafHeight) * (0.65 + 0.7 * (Seed * 7.13 % 1));
    }

    /// <summary>
    /// Places vegetation from the same functions that shape the ground, so nothing has to be stored.
    /// The renderer derives size and rotation from each tree's seed.
    /// </summary>
    public sealed class SceneryScatter
    {
        public const double TileSize = 512;
        private const int CellsPerSide = 36;
        /// <summary>At most one tree grows in a square of this size, metres.</summary>
        public const double CellSize = TileSize / CellsPerSide;
        /// <summary>Height of an average tree in metres, and its width as a multiple of the model's.</summary>
        public const double ConiferHeight = 15;
        public const double ConiferSpread = 0.95;
        public const double BroadleafHeight = 10.5;
        public const double BroadleafSpread = 1.0;
        /// <summary>Metres by which every tree is sunk, so that none floats on a slope.</summary>
        private const double Rooted = 0.25;
        /// <summary>No tile has more trees than this.</summary>
        public const int MostTrees = CellsPerSide * CellsPerSide;
        private const uint Seed = 77231;

        private readonly CalderCoast _terrain;

        public SceneryScatter(CalderCoast terrain)
        {
            _terrain = terrain;
        }

        public TreeTile Build(int x, int z)
        {
            double originEast = x * TileSize, originNorth = z * TileSize;
            var tile = new TreeTile { X = x, Z = z, MinHeight = float.MaxValue, MaxHeight = float.MinValue };
            var conifers = new List<float>();
            var broadleaves = new List<float>();
            for (int j = 0; j < CellsPerSide; j++)
            {
                for (int i = 0; i < CellsPerSide; i++)
                {
                    if (!TryTree(x * CellsPerSide + i, z * CellsPerSide + j, out Tree tree))
                    {
                        continue;
                    }

                    List<float> list = tree.Conifer ? conifers : broadleaves;
                    list.Add((float)(tree.East - originEast));
                    list.Add((float)(tree.Ground - Rooted));
                    list.Add((float)(tree.North - originNorth));
                    list.Add(tree.Seed);
                    tile.MinHeight = Math.Min(tile.MinHeight, (float)tree.Ground);
                    tile.MaxHeight = Math.Max(tile.MaxHeight, (float)tree.Ground);
                }
            }

            tile.Conifers = conifers.ToArray();
            tile.Broadleaves = broadleaves.ToArray();
            tile.ConiferCount = conifers.Count / 4;
            tile.BroadleafCount = broadleaves.Count / 4;
            return tile;
        }

        /// <summary>The tree of one square of <see cref="CellSize"/>, counted eastwards and northwards, if there is one.</summary>
        public bool TryTree(int cx, int cz, out Tree tree)
        {
            tree = default;
            double east = (cx + 0.1 + 0.8 * Noise.Cell(cx, cz, Seed)) * CellSize;
            double north = (cz + 0.1 + 0.8 * Noise.Cell(cx, cz, Seed + 1)) * CellSize;
            if (CalderCoast.FieldDistance(north, east) < 60 || Cleared(north, east))
            {
                return false;
            }

            double height = _terrain.Height(north, east);
            if (height < 5)
            {
                return false;
            }

            double slopeN = (_terrain.Height(north + 8, east) - height) / 8, slopeE = (_terrain.Height(north, east + 8) - height) / 8;
            double slope = Math.Sqrt(slopeN * slopeN + slopeE * slopeE);
            // A few lone trees stand in the fields.
            double cover = Math.Max(_terrain.Forest(north, east, height, slope), height < 260 && slope < 0.5 ? 0.012 : 0);
            if (Noise.Cell(cx, cz, Seed + 2) > cover)
            {
                return false;
            }

            double upland = SimMath.SmoothStep(60, 340, height + 60 * (Noise.Cell(cx, cz, Seed + 3) - 0.5));
            tree.North = north;
            tree.East = east;
            tree.Ground = height;
            tree.Seed = (float)Noise.Cell(cx, cz, Seed + 5);
            tree.Conifer = Noise.Cell(cx, cz, Seed + 4) < 0.15 + 0.85 * upland;
            return true;
        }

        /// <summary>
        /// Open places in the woods: centre east, centre north, radius (m). First those of the two islands without a village, then the meadow
        /// beside Mercy with the old strip, and the last one is for the mast in the hills that is on no map.
        /// </summary>
        private static readonly double[,] Clearings =
        {
            { -11405, -5115, 34 }, { -11140, -4990, 32 }, { -11235, -5265, 28 }, { -10850, -3505, 44 }, { -11035, -3410, 28 }, { -11380, -5890, 44 },
            { -6555, -9435, 34 }, { -6495, -9605, 32 }, { -6315, -9705, 28 }, { -5940, -10140, 44 },
            { -11212, -4955, 36 }, { -11170, -4912, 36 }, { -11127, -4870, 36 }, { -11085, -4827, 36 }, { -11042, -4785, 36 }, { -11000, -4742, 36 },
            { -10958, -4700, 36 }, { -11078, -4891, 24 },
            { 8690, -7811, 50 },
        };

        /// <summary>Whether a place is kept free of trees.</summary>
        public static bool Cleared(double north, double east)
        {
            // Nearly every question is about somewhere else.
            bool islands = east > -11500 && east < -5850 && north > -10250 && north < -3350, hills = east > 8600 && east < 8800 && north > -7900 && north < -7700;
            if (!islands && !hills)
            {
                return false;
            }

            for (int i = 0; i < Clearings.GetLength(0); i++)
            {
                double de = east - Clearings[i, 0], dn = north - Clearings[i, 1], radius = Clearings[i, 2];
                if (de * de + dn * dn < radius * radius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Villages and farms: centre east, centre north, radius (m), houses, street direction (degrees).</summary>
        private static readonly double[,] Settlements =
        {
            { 2900, 4250, 620, 150, 25 },
            { 5200, -2300, 260, 34, 70 },
            { 7600, 1900, 300, 42, 10 },
            { 3400, -6400, 340, 55, 60 },
            { -2100, 12600, 260, 36, 80 },
            { -8900, 2300, 150, 14, 40 },
            { -12100, 6000, 220, 26, 150 },
            { -17800, 500, 260, 30, 20 },
        };

        /// <summary>All buildings outside the base, plus the lighthouses. Heights are already on the ground.</summary>
        public List<PropPlacement> BuildSettlements()
        {
            // The shed beside Mercy, where the first aircraft of the squadron stood.
            var props = new List<PropPlacement>(420) { new PropPlacement(PropKind.Barn, -4891, -11078, 45) };
            for (int s = 0; s < Settlements.GetLength(0); s++)
            {
                double ce = Settlements[s, 0], cn = Settlements[s, 1], radius = Settlements[s, 2], street = Settlements[s, 4];
                int wanted = (int)Settlements[s, 3];
                double sin = Math.Sin(street * SimMath.Deg2Rad), cos = Math.Cos(street * SimMath.Deg2Rad);
                int placed = 0;
                const double Plot = 34;
                int cells = (int)(radius / Plot);
                for (int ring = 0; ring <= cells && placed < wanted; ring++)
                {
                    for (int i = -ring; i <= ring && placed < wanted; i++)
                    {
                        for (int j = -ring; j <= ring && placed < wanted; j++)
                        {
                            if (Math.Max(Math.Abs(i), Math.Abs(j)) != ring || j % 3 == 0)
                            {
                                continue;
                            }

                            double keep = Noise.Cell(i + 1000 * s, j, Seed + 20);
                            if (keep < 0.22 + 0.4 * ring / Math.Max(1, cells))
                            {
                                continue;
                            }

                            double u = (i + 0.35 * (Noise.Cell(i, j + 77 * s, Seed + 21) - 0.5)) * Plot;
                            double v = (j + 0.30 * (Noise.Cell(i, j + 77 * s, Seed + 22) - 0.5)) * Plot * 0.8;
                            double east = ce + u * sin + v * cos, north = cn + u * cos - v * sin;
                            double height = _terrain.Height(north, east);
                            Vec3d normal = _terrain.Normal(north, east, 10);
                            if (height < 4 || -normal.z < 0.965)
                            {
                                continue;
                            }

                            bool barn = keep > 0.95;
                            double heading = street + (j % 3 == 1 ? 90 : 270) + 6 * (keep - 0.5);
                            double scale = 0.88 + 0.3 * Noise.Cell(i, j, Seed + 23);
                            props.Add(new PropPlacement(barn ? PropKind.Barn : PropKind.House, north, east, heading, scale));
                            placed++;
                        }
                    }
                }
            }

            for (int i = 0; i < AirfieldLayout.Lighthouses.GetLength(0); i++)
            {
                props.Add(new PropPlacement(PropKind.Lighthouse, AirfieldLayout.Lighthouses[i, 1], AirfieldLayout.Lighthouses[i, 0], 0));
            }

            return props;
        }
    }
}
