using System;
using System.Collections.Generic;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>
    /// Everything that stands on the ground of the region as solid shapes: the buildings of the base and the villages,
    /// lighthouses, parked aircraft and every tree. A building is a few boxes and drums, close enough to its model that nothing
    /// is hit that is not there, and that one can fly between the hangars and into an open one.
    /// </summary>
    public sealed class WorldObstacles : IObstacles
    {
        /// <summary>One solid piece of a building in its own axes: x out of the front, y to the right, h above the ground.</summary>
        private readonly struct Solid
        {
            public readonly double X0, X1, Y0, Y1, H0, H1, Radius;
            public readonly ObstacleKind Kind;

            private Solid(double x0, double x1, double y0, double y1, double h0, double h1, double radius, ObstacleKind kind)
            {
                X0 = x0;
                X1 = x1;
                Y0 = y0;
                Y1 = y1;
                H0 = h0;
                H1 = h1;
                Radius = radius;
                Kind = kind;
            }

            public static Solid Box(double x0, double x1, double y0, double y1, double h0, double h1, ObstacleKind kind = ObstacleKind.Building)
                => new Solid(x0, x1, y0, y1, h0, h1, 0, kind);

            public static Solid Drum(double x, double y, double radius, double h0, double h1, ObstacleKind kind = ObstacleKind.Building)
                => new Solid(x, x, y, y, h0, h1, radius, kind);
        }

        private const double Square = 64;
        /// <summary>Whatever stands on the ground also reaches into it, so that a slope leaves no gap.</summary>
        private const double Footing = 6;
        // Trunk and crown of the models in tools/art/vegetation.py, as shares of the height.
        private const double ConiferTrunk = 0.022;
        private const double ConiferCrown = 0.235;
        private const double ConiferCrownFrom = 0.10;
        private const double BroadleafTrunk = 0.030;
        private const double BroadleafCrown = 0.34;
        private const double BroadleafCrownFrom = 0.24;

        private static readonly Dictionary<PropKind, Solid[]> Shapes = new Dictionary<PropKind, Solid[]>
        {
            [PropKind.ControlTower] = new[]
            {
                Solid.Box(-9.3, 9.3, -15.3, 15.3, 0, 7.7), Solid.Box(9, 12.5, -3.6, 3.6, 3.4, 3.8), Solid.Drum(0, 0, 4.1, 0, 28.5),
                Solid.Drum(0, 0, 6.5, 28.8, 36.5), Solid.Drum(0, 0, 0.3, 36, 39.2, ObstacleKind.Mast),
                Solid.Drum(-2.5, 2.5, 0.08, 36, 41.5, ObstacleKind.Mast),
            },
            [PropKind.Hangar] = Hangar(),
            [PropKind.MaintenanceHangar] = new[]
            {
                Solid.Box(-32.6, 32.6, -42.6, 42.6, 0, 18.2), Solid.Box(-20, 20, -32.5, 32.5, 18, 19.8), Solid.Box(-28, 18, -54, -42, 0, 7),
                Solid.Box(-26, -6, 42, 51, 0, 5),
            },
            [PropKind.SquadronBuilding] = new[]
            {
                Solid.Box(-9.3, 9.3, -24.3, 24.3, 0, 7.8), Solid.Box(9, 13.2, -5, 5, 0, 8.6), Solid.Drum(14, -9, 0.08, 0, 11, ObstacleKind.Mast),
            },
            [PropKind.Shelter] = Shelter(),
            [PropKind.FuelTank] = new[]
            {
                Solid.Drum(0, 0, 9.2, 0, 11.2), Solid.Box(12.7, 13, -13, 13, 0, 1.3), Solid.Box(-13, -12.7, -13, 13, 0, 1.3),
                Solid.Box(-13, 13, 12.7, 13, 0, 1.3), Solid.Box(-13, 13, -13, -12.7, 0, 1.3),
            },
            [PropKind.FireStation] = new[]
            {
                Solid.Box(-9.2, 9.4, -18.2, 8, 0, 6.9), Solid.Box(-9.2, 7.2, 8, 20.2, 0, 7.5), Solid.Box(-9.3, -3.7, -18.3, -12.7, 0, 15.5),
            },
            [PropKind.RadarDome] = new[]
            {
                Solid.Box(-6.6, 6.6, -6.6, 6.6, 0, 7.2), Solid.Box(-10, -6, -4, 4, 0, 3.4), Solid.Drum(0, 0, 6.6, 7, 17.2), Solid.Drum(0, 0, 4.6, 17, 20.4),
            },
            [PropKind.Windsock] = new[] { Solid.Drum(0, 0, 0.12, 0, 7.9, ObstacleKind.Mast) },
            [PropKind.Lighthouse] = new[]
            {
                Solid.Drum(0, 0, 6.0, -3, 0.2), Solid.Drum(0, 0, 3.2, 0, 8), Solid.Drum(0, 0, 2.4, 8, 22), Solid.Drum(0, 0, 3.0, 21.8, 23.5),
                Solid.Drum(0, 0, 2.0, 23.4, 28.4), Solid.Box(-12.8, -6.2, -4.1, 4.1, 0, 4.4), Solid.Box(-6.2, -2.8, -1.2, 1.2, 0, 2.6),
            },
            [PropKind.House] = new[]
            {
                Solid.Box(-3.9, 3.9, -5.7, 5.7, 0, 5.9), Solid.Box(-1.8, 1.8, -5.7, 5.7, 5.8, 8.2), Solid.Box(-3.7, 1.7, 5.6, 10.9, 0, 3.8),
                Solid.Box(-0.6, 0.6, -4.9, -4.1, 7, 10), Solid.Box(8.6, 8.95, -7.5, 11, 0, 0.8),
            },
            [PropKind.Barn] = new[] { Solid.Box(-5.3, 5.3, -9.1, 9.1, 0, 4.8), Solid.Box(-2.7, 2.7, -9.1, 9.1, 4.6, 7.3), Solid.Drum(-2, 12.4, 2.1, 0, 9.4) },
            [PropKind.ParkedAircraft] = new[]
            {
                Solid.Box(-6, 5.4, -0.9, 0.9, 0.8, 2.9, ObstacleKind.Aircraft), Solid.Box(5.4, 8.2, -0.4, 0.4, 1.2, 2.2, ObstacleKind.Aircraft),
                Solid.Box(-2.4, 0.8, -4.7, 4.7, 1.6, 2.0, ObstacleKind.Aircraft), Solid.Box(-5.8, -4, -2.8, 2.8, 1.5, 1.9, ObstacleKind.Aircraft),
                Solid.Box(-5.4, -2.6, -0.1, 0.1, 2.8, 5.0, ObstacleKind.Aircraft), Solid.Box(-1, 3.8, -1.2, 1.2, 0, 0.9, ObstacleKind.Aircraft),
            },
            [PropKind.FuelTruck] = new[] { Solid.Box(-4.35, 4.6, -1.25, 1.25, 0, 2.95, ObstacleKind.Vehicle) },
            [PropKind.FloodLight] = new[] { Solid.Drum(0, 0, 0.22, 0, 18.2, ObstacleKind.Mast), Solid.Box(-0.3, 0.6, -2.2, 2.2, 17, 19, ObstacleKind.Mast) },
        };

        private readonly SceneryScatter _trees;
        private readonly Dictionary<(int x, int z), List<Obstacle>> _squares = new Dictionary<(int x, int z), List<Obstacle>>();
        private double _widest;

        public double Tallest => 42;
        /// <summary>Solid pieces of all buildings and vehicles, trees not counted.</summary>
        public int Count { get; private set; }

        public WorldObstacles(CalderCoast terrain, SceneryScatter scatter)
        {
            _trees = scatter;
            foreach (PropPlacement p in AirfieldLayout.Props)
            {
                Add(p, AirfieldLayout.Elevation);
            }

            foreach (PropPlacement p in scatter.BuildSettlements())
            {
                Add(p, terrain.Height(p.North, p.East));
            }
        }

        private void Add(in PropPlacement p, double ground)
        {
            double heading = p.HeadingDeg * SimMath.Deg2Rad, cos = Math.Cos(heading), sin = Math.Sin(heading), k = p.Scale;
            foreach (Solid s in Shapes[p.Kind])
            {
                double x = 0.5 * (s.X0 + s.X1) * k, y = 0.5 * (s.Y0 + s.Y1) * k;
                var o = new Obstacle
                {
                    kind = s.Kind,
                    north = p.North + x * cos - y * sin,
                    east = p.East + x * sin + y * cos,
                    bottom = ground + (s.H0 <= 0 ? s.H0 - Footing : s.H0 * k),
                    top = ground + s.H1 * k,
                    radius = s.Radius * k,
                    halfLength = 0.5 * (s.X1 - s.X0) * k,
                    halfWidth = 0.5 * (s.Y1 - s.Y0) * k,
                    cos = cos,
                    sin = sin,
                };
                (int, int) key = ((int)Math.Floor(o.east / Square), (int)Math.Floor(o.north / Square));
                if (!_squares.TryGetValue(key, out List<Obstacle> list))
                {
                    _squares[key] = list = new List<Obstacle>();
                }

                list.Add(o);
                _widest = Math.Max(_widest, o.Reach);
                Count++;
            }
        }

        public void Gather(double north, double east, double reach, ObstacleList into)
        {
            double far = reach + _widest;
            for (int x = (int)Math.Floor((east - far) / Square); x <= (int)Math.Floor((east + far) / Square); x++)
            {
                for (int z = (int)Math.Floor((north - far) / Square); z <= (int)Math.Floor((north + far) / Square); z++)
                {
                    if (!_squares.TryGetValue((x, z), out List<Obstacle> list))
                    {
                        continue;
                    }

                    for (int i = 0; i < list.Count; i++)
                    {
                        Obstacle o = list[i];
                        double dn = o.north - north, de = o.east - east, near = reach + o.Reach;
                        if (dn * dn + de * de < near * near)
                        {
                            into.Add(o);
                        }
                    }
                }
            }

            const double Crown = 6;
            const double Cell = SceneryScatter.CellSize;
            if (CalderCoast.FieldDistance(north, east) <= 0)
            {
                return;
            }

            double wide = reach + Crown;
            for (int x = (int)Math.Floor((east - wide) / Cell); x <= (int)Math.Floor((east + wide) / Cell); x++)
            {
                for (int z = (int)Math.Floor((north - wide) / Cell); z <= (int)Math.Floor((north + wide) / Cell); z++)
                {
                    if (_trees.TryTree(x, z, out Tree tree))
                    {
                        into.Add(Describe(tree));
                    }
                }
            }
        }

        private static Obstacle Describe(in Tree tree)
        {
            double tall = tree.Height;
            return new Obstacle
            {
                kind = ObstacleKind.Tree,
                north = tree.North,
                east = tree.East,
                bottom = tree.Ground - 1,
                top = tree.Ground + tall,
                radius = tall * (tree.Conifer ? ConiferTrunk : BroadleafTrunk),
                crown = tall * (tree.Conifer ? ConiferCrown * SceneryScatter.ConiferSpread : BroadleafCrown),
                crownBottom = tree.Ground + tall * (tree.Conifer ? ConiferCrownFrom : BroadleafCrownFrom),
                pointed = tree.Conifer,
            };
        }

        // Open at the front between the stacked doors; an arched roof in strips.
        private static Solid[] Hangar() => new[]
        {
            Solid.Box(-26, 26, -31, -29.8, 0, 9), Solid.Box(-26, 26, 29.8, 31, 0, 9), Solid.Box(-26, -25, -31, 31, 0, 14),
            Solid.Box(25, 27.3, -31, -17, 0, 12.4), Solid.Box(25, 27.3, 17, 31, 0, 12.4), Solid.Box(25.4, 27.6, -24, 24, 11.6, 14.5),
            Solid.Box(-26, 26, -10, 10, 15.6, 17.4), Solid.Box(-26, 26, -19, -10, 14.2, 16.6), Solid.Box(-26, 26, 10, 19, 14.2, 16.6),
            Solid.Box(-26, 26, -26, -19, 11.8, 15), Solid.Box(-26, 26, 19, 26, 11.8, 15), Solid.Box(-26, 26, -31, -26, 8, 12.4),
            Solid.Box(-26, 26, 26, 31, 8, 12.4), Solid.Box(-16, 6, 31, 38, 0, 4.2),
        };

        // A concrete arch, open at the front, with its doors rolled aside.
        private static Solid[] Shelter() => new[]
        {
            Solid.Box(-20, 18, -12.5, -11.1, 0, 4.2), Solid.Box(-20, 18, 11.1, 12.5, 0, 4.2), Solid.Box(-20, -19, -12, 12, 0, 8.6),
            Solid.Box(-20, 18, -5, 5, 7.6, 9.4), Solid.Box(-20, 18, -9, -5, 5.8, 8.6), Solid.Box(-20, 18, 5, 9, 5.8, 8.6),
            Solid.Box(-20, 18, -11.4, -9, 3, 6.6), Solid.Box(-20, 18, 9, 11.4, 3, 6.6), Solid.Box(-23, -20, -4, 4, 0, 4.5),
            Solid.Box(18.3, 19.5, -19.6, -10.8, 0, 7.6), Solid.Box(18.3, 19.5, 10.8, 19.6, 0, 7.6),
        };
    }
}
