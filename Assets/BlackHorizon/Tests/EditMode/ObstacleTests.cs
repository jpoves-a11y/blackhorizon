using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>What one flies into has to be where one sees it.</summary>
    public sealed class ObstacleTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();
        private static readonly SceneryScatter Scatter = new SceneryScatter(Terrain);
        private static readonly WorldObstacles World = new WorldObstacles(Terrain, Scatter);
        private static readonly double Field = AirfieldLayout.Elevation;

        [Serializable]
        public sealed class Corner
        {
            public double x;
            public double y;
            public double z;
        }

        [Serializable]
        public sealed class Model
        {
            public string name;
            public Corner low;
            public Corner high;
        }

        [Serializable]
        public sealed class ModelList
        {
            public Model[] models;
        }

        private static Model Bounds(string name)
        {
            string json = File.ReadAllText(Path.Combine(TestData.Root, "Assets/BlackHorizon/Game/Editor/ModelBounds.json"));
#if UNITY_5_3_OR_NEWER
            ModelList list = UnityEngine.JsonUtility.FromJson<ModelList>(json);
#else
            ModelList list = System.Text.Json.JsonSerializer.Deserialize<ModelList>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
            return list.models.First(m => m.name == name);
        }

        private static bool Solid(double north, double east, double up, out ObstacleKind kind)
        {
            var near = new ObstacleList();
            World.Gather(north, east, 0.1, near);
            var at = new Vec3d(north, east, -up);
            for (int i = 0; i < near.Count; i++)
            {
                if (near[i].Meets(at, at, 0.01, 0.01, out _, out _) == ObstacleTouch.Firm)
                {
                    kind = near[i].kind;
                    return true;
                }
            }

            kind = default;
            return false;
        }

        // Samples a building and everything around it: solid only inside the model, and as high, long and wide as that.
        [Test]
        public void Every_building_is_as_solid_as_it_looks([Values] PropKind kind)
        {
            Model model = Bounds(kind == PropKind.ParkedAircraft ? "KestrelParked_LOD0" : kind.ToString());
            // Parked aircraft stand on their wheels; their model has its origin at the centre of gravity.
            double lift = kind == PropKind.ParkedAircraft ? -model.low.y : 0;
            PropPlacement p = AirfieldLayout.Props.Concat(Scatter.BuildSettlements()).First(q => q.Kind == kind);
            double ground = AirfieldLayout.Props.Any(q => q.Kind == kind) ? Field : Terrain.Height(p.North, p.East), k = p.Scale;
            double cos = Math.Cos(p.HeadingDeg * SimMath.Deg2Rad), sin = Math.Sin(p.HeadingDeg * SimMath.Deg2Rad);
            double wide = Math.Max(model.high.x - model.low.x, model.high.z - model.low.z), step = Math.Max(0.25, wide / 90);
            double highest = 0, lowX = 1e9, highX = -1e9, lowZ = 1e9, highZ = -1e9;
            for (double z = model.low.z - 2; z < model.high.z + 2; z += step)
            {
                for (double x = model.low.x - 2; x < model.high.x + 2; x += step)
                {
                    for (double y = 0.2; y < model.high.y + lift + 2; y += Math.Max(0.4, step))
                    {
                        double north = p.North + (z * cos - x * sin) * k, east = p.East + (z * sin + x * cos) * k;
                        if (!Solid(north, east, ground + y * k, out _))
                        {
                            continue;
                        }

                        const double Slack = 0.45;
                        Assert.That(x, Is.InRange(model.low.x - Slack, model.high.x + Slack), $"to the side at {y:F1} m");
                        Assert.That(z, Is.InRange(model.low.z - Slack, model.high.z + Slack), $"to the front at {y:F1} m");
                        Assert.That(y, Is.LessThan(model.high.y + lift + 0.6), "above it");
                        highest = Math.Max(highest, y);
                        lowX = Math.Min(lowX, x);
                        highX = Math.Max(highX, x);
                        lowZ = Math.Min(lowZ, z);
                        highZ = Math.Max(highZ, z);
                    }
                }
            }

            TestContext.WriteLine($"{highest:F1} of {model.high.y + lift:F1} m high, {highX - lowX:F1} of {model.high.x - model.low.x:F1} wide, "
                + $"{highZ - lowZ:F1} of {model.high.z - model.low.z:F1} long");
            Assert.That(highest, Is.GreaterThan(0.85 * (model.high.y + lift) - 0.5));
            Assert.That(highest, Is.LessThan(World.Tallest));
        }

        [Test]
        public void One_can_fly_into_an_open_hangar_but_not_through_it()
        {
            PropPlacement hangar = AirfieldLayout.Props.First(p => p.Kind == PropKind.Hangar);
            // Its front looks along the heading, which is south.
            for (double north = hangar.North - 60; north < hangar.North + 24; north += 0.5)
            {
                Assert.That(Solid(north, hangar.East, Field + 5, out _), Is.False, $"free at {north - hangar.North:F1}");
            }

            Assert.That(Solid(hangar.North + 25.5, hangar.East, Field + 5, out ObstacleKind back), Is.True);
            Assert.That(back, Is.EqualTo(ObstacleKind.Building));
            Assert.That(Solid(hangar.North, hangar.East + 30.4, Field + 5, out _), Is.True, "a side wall");
            Assert.That(Solid(hangar.North, hangar.East, Field + 16.5, out _), Is.True, "the roof");
        }

        [Test]
        public void Whoever_draws_trees_and_whoever_hits_them_agree()
        {
            int trees = 0;
            var near = new ObstacleList();
            foreach ((int x, int z) in new[] { (1, -10), (3, 4), (12, 9), (-6, 12) })
            {
                TreeTile tile = Scatter.Build(x, z);
                foreach ((float[] list, int count) in new[] { (tile.Conifers, tile.ConiferCount), (tile.Broadleaves, tile.BroadleafCount) })
                {
                    for (int i = 0; i < count; i += 7)
                    {
                        double east = x * SceneryScatter.TileSize + list[4 * i], north = z * SceneryScatter.TileSize + list[4 * i + 2];
                        near.Clear();
                        World.Gather(north, east, 2, near);
                        bool found = false;
                        for (int k = 0; k < near.Count; k++)
                        {
                            Obstacle o = near[k];
                            found |= o.kind == ObstacleKind.Tree && Math.Abs(o.north - north) < 0.01 && Math.Abs(o.east - east) < 0.01
                                && Math.Abs(o.bottom - list[4 * i + 1]) < 1 && o.top > o.bottom + 5;
                        }

                        Assert.That(found, Is.True, $"tree {i} of tile {x}, {z}");
                        trees++;
                    }
                }
            }

            Assert.That(trees, Is.GreaterThan(150));
        }

        // A tree gives way at its tip, scratches with its crown and stops with its trunk.
        [Test]
        public void A_tree_is_softest_at_the_top()
        {
            var tree = new Obstacle { kind = ObstacleKind.Tree, bottom = 0, top = 20, radius = 0.4, crown = 4, crownBottom = 3, pointed = true };
            ObstacleTouch At(double aside, double up)
            {
                var p = new Vec3d(aside, 0, -up);
                return tree.Meets(p, p, 0.1, 0.1, out _, out _);
            }

            Assert.That(At(0, 6), Is.EqualTo(ObstacleTouch.Firm));
            Assert.That(At(1.5, 6), Is.EqualTo(ObstacleTouch.Leaves));
            Assert.That(At(5, 6), Is.EqualTo(ObstacleTouch.None));
            Assert.That(At(0, 17), Is.EqualTo(ObstacleTouch.Leaves));
            Assert.That(At(0, 21), Is.EqualTo(ObstacleTouch.None));
            Assert.That(At(1.5, 17), Is.EqualTo(ObstacleTouch.None), "it narrows to the top");
            // A wing that passes on both sides of the trunk meets it.
            Assert.That(tree.Meets(new Vec3d(3, -6, -8), new Vec3d(3, 6, -8), 1.0, 0.1, out _, out _), Is.EqualTo(ObstacleTouch.Leaves));
            Assert.That(tree.Meets(new Vec3d(0.5, -6, -8), new Vec3d(0.5, 6, -8), 1.0, 0.1, out Vec3d at, out Vec3d outwards),
                Is.EqualTo(ObstacleTouch.Firm));
            Assert.That(Math.Abs(at.y), Is.LessThan(0.1));
            Assert.That(outwards.x, Is.EqualTo(1).Within(1e-6));
        }

        [Test]
        public void The_ways_in_and_out_are_free()
        {
            var near = new ObstacleList();
            foreach (RunwayGuide runway in new[] { Runways.West, Runways.East })
            {
                var right = new Vec3d(-runway.direction.y, runway.direction.x, 0);
                for (double along = -7000; along < runway.length; along += 5)
                {
                    double slope = Math.Max(0, runway.aimDistance - along) * Math.Tan(runway.glidePathDeg * SimMath.Deg2Rad);
                    for (double above = -0.25; above <= 0.25; above += 0.25)
                    {
                        Vec3d p = runway.threshold + runway.direction * along - new Vec3d(0, 0, Math.Max(1.5, slope * (1 + above) + 1.5));
                        near.Clear();
                        World.Gather(p.x, p.y, 25, near);
                        for (int i = 0; i < near.Count; i++)
                        {
                            Assert.That(near[i].Meets(p - right * 18, p + right * 18, 5, 1.5, out _, out _), Is.EqualTo(ObstacleTouch.None),
                                $"runway {runway.name}, {along:F0} m, {-p.z:F0} m up");
                        }
                    }
                }
            }
        }

        [Test]
        public void Looking_for_obstacles_costs_no_memory()
        {
            var near = new ObstacleList();
            void Sweep()
            {
                for (int i = 0; i < 400; i++)
                {
                    near.Clear();
                    World.Gather(-5000 + 30 * i, 700 + 11 * i, 17.5, near);
                }
            }

            Sweep();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Sweep();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        // The list has a limit, and the densest places of the map stay below it.
        [Test]
        public void Nothing_is_left_out_where_it_stands_close()
        {
            var near = new ObstacleList();
            int most = 0;
            var places = new List<(double north, double east)>();
            foreach (PropPlacement p in AirfieldLayout.Props.Concat(Scatter.BuildSettlements()))
            {
                places.Add((p.North, p.East));
            }

            for (int i = 0; i < 6000; i++)
            {
                places.Add((-9000 + 3.1 * i, -4000 + i * 7919 % 12000));
            }

            foreach ((double north, double east) in places)
            {
                near.Clear();
                World.Gather(north, east, 17.5, near);
                most = Math.Max(most, near.Count);
            }

            TestContext.WriteLine($"at most {most} at once, {World.Count} solid pieces in all");
            Assert.That(most, Is.LessThan(100));
        }
    }
}
