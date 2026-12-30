using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    public sealed class WorldTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();

        [Test]
        public void Both_approaches_are_clear_of_terrain()
        {
            double tan = Math.Tan(3 * SimMath.Deg2Rad);
            foreach (int side in new[] { -1, 1 })
            {
                for (double d = 0; d < 12000; d += 50)
                {
                    for (double n = -200; n <= 200; n += 50)
                    {
                        double ground = Terrain.Height(n, side * (AirfieldLayout.RunwayHalf + d));
                        double glide = AirfieldLayout.Elevation + (300 + d) * tan;
                        Assert.That(glide - ground, Is.GreaterThan(8 + d * 0.02), $"{d} m before the threshold, side {side}");
                    }
                }
            }
        }

        [Test]
        public void Airfield_plate_joins_the_terrain_without_a_step()
        {
            for (double e = -AirfieldLayout.PlateEast; e <= AirfieldLayout.PlateEast; e += 16)
            {
                Assert.That(Terrain.Height(AirfieldLayout.PlateNorth + 0.5, e), Is.EqualTo(AirfieldLayout.Elevation).Within(0.05));
                Assert.That(Terrain.Height(AirfieldLayout.PlateSouth - 0.5, e), Is.EqualTo(AirfieldLayout.Elevation).Within(0.05));
            }
        }

        [Test]
        public void Physics_and_mesh_agree_at_every_vertex()
        {
            var mesher = new TerrainMesher(Terrain);
            var ground = new WorldGround(Terrain);
            ChunkMesh mesh = mesher.Build(new ChunkKey(0, 12, 20));
            Assert.That(mesh.Empty, Is.False);
            for (int i = 0; i < 33 * 33; i++)
            {
                double east = mesh.Key.East + mesh.Positions[i * 3], north = mesh.Key.North + mesh.Positions[i * 3 + 2];
                ground.Sample(north, east, out GroundSample s);
                Assert.That(mesh.Positions[i * 3 + 1], Is.EqualTo(Math.Max(s.elevation, mesh.Positions[i * 3 + 1])).Within(0.01));
            }

            Assert.That(mesh.Positions.Length, Is.EqualTo(TerrainMesher.VertexCount * 3));
        }

        [Test]
        public void Triangles_face_up_in_a_left_handed_frame()
        {
            ChunkMesh mesh = new TerrainMesher(Terrain).Build(new ChunkKey(0, 12, 20));
            float[] p = mesh.Positions;
            for (int i = 0; i < 32 * 32 * 6; i += 3)
            {
                int a = mesh.Indices[i] * 3, b = mesh.Indices[i + 1] * 3, c = mesh.Indices[i + 2] * 3;
                double ux = p[b] - p[a], uz = p[b + 2] - p[a + 2], vx = p[c] - p[a], vz = p[c + 2] - p[a + 2];
                Assert.That(uz * vx - ux * vz, Is.GreaterThan(0), "clockwise seen from above");
            }
        }

        [Test]
        public void The_plate_is_cut_out_of_the_terrain()
        {
            var mesher = new TerrainMesher(Terrain);
            Assert.That(mesher.Build(new ChunkKey(0, 0, 0)).Empty, Is.True, "completely under the plate");
            ChunkMesh edge = mesher.Build(new ChunkKey(0, 0, 1));
            Assert.That(edge.Regular, Is.False);
            Assert.That(edge.Indices.Length, Is.LessThan(TerrainMesher.StandardIndices.Length));
        }

        [Test]
        public void Streaming_covers_all_land_without_holes_or_overlaps()
        {
            var streamer = new TerrainStreamer();
            var mesher = new TerrainMesher(Terrain);
            var ready = new Dictionary<ChunkKey, ChunkMesh>();
            int removed = 0;
            streamer.Removed += _ => removed++;
            int worst = 0;
            // Fly diagonally across the region at 600 m/s, building only four chunks per frame.
            for (int frame = 0; frame < 1500; frame++)
            {
                double d = -15000 + frame * 20;
                streamer.Update(d, d * 0.6 + 4000, 800);
                for (int i = 0; i < 4 && streamer.TryTakeRequest(out ChunkKey key); i++)
                {
                    if (!ready.TryGetValue(key, out ChunkMesh mesh))
                    {
                        ready[key] = mesh = mesher.Build(key);
                    }

                    streamer.Submit(mesh);
                }

                if (frame > 60 && frame % 50 == 0)
                {
                    AssertCoverage(streamer);
                    worst = Math.Max(worst, streamer.LoadedCount);
                }
            }

            Assert.That(worst, Is.LessThan(900), "memory stays bounded");
            Assert.That(removed, Is.GreaterThan(100), "chunks left behind are released");
        }

        [Test]
        public void Nothing_is_pending_only_once_the_ground_has_its_full_detail()
        {
            var streamer = new TerrainStreamer();
            var mesher = new TerrainMesher(Terrain);
            int frame = 0;
            do
            {
                Assert.That(++frame, Is.LessThan(30), "loading ends");
                streamer.Update(0, 0, 60);
                // Everything that was asked for arrives within the frame, as it can on a fast phone.
                while (streamer.TryTakeRequest(out ChunkKey key))
                {
                    streamer.Submit(mesher.Build(key));
                }
            }
            while (streamer.PendingCount > 0);

            // The airfield itself has another surface, so look at the ground next to it.
            int[] near = streamer.Visible.Where(c => Math.Abs(c.Key.North - 1280) < 300 && Math.Abs(c.Key.East) < 600).Select(c => c.Key.Level).ToArray();
            Assert.That(near, Is.Not.Empty.And.All.Zero);
        }

        [Test]
        public void A_second_place_gets_the_same_detail_as_the_viewer()
        {
            var streamer = new TerrainStreamer { Also = new Vec3d(0, 0, -60) };
            var mesher = new TerrainMesher(Terrain);
            int frame = 0;
            do
            {
                Assert.That(++frame, Is.LessThan(30), "loading ends");
                streamer.Update(9000, 2500, 200);
                while (streamer.TryTakeRequest(out ChunkKey key))
                {
                    streamer.Submit(mesher.Build(key));
                }
            }
            while (streamer.PendingCount > 0);

            int[] Near() => streamer.Visible.Where(c => Math.Abs(c.Key.North - 1280) < 300 && Math.Abs(c.Key.East) < 600).Select(c => c.Key.Level).ToArray();
            Assert.That(Near(), Is.Not.Empty.And.All.Zero);
            AssertCoverage(streamer);
            streamer.Also = null;
            streamer.Update(9000, 2500, 200);
            Assert.That(Near(), Has.None.Zero, "and no longer than somebody looks there");
        }

        private static void AssertCoverage(TerrainStreamer streamer)
        {
            const double Cell = TerrainMesher.FinestSize;
            var covered = new HashSet<(int, int)>();
            foreach (ChunkMesh mesh in streamer.Visible)
            {
                int cells = 1 << mesh.Key.Level;
                for (int z = 0; z < cells; z++)
                {
                    for (int x = 0; x < cells; x++)
                    {
                        Assert.That(covered.Add((mesh.Key.X * cells + x, mesh.Key.Z * cells + z)), Is.True, $"{mesh.Key} overlaps");
                    }
                }
            }

            for (double n = -25000; n < 28000; n += 1700)
            {
                for (double e = -21000; e < 27000; e += 1700)
                {
                    if (Terrain.Height(n, e) > 5 && CalderCoast.FieldDistance(n, e) > 0)
                    {
                        Assert.That(covered.Contains(((int)Math.Floor(e / Cell), (int)Math.Floor(n / Cell))), Is.True, $"hole at {n}, {e}");
                    }
                }
            }
        }

        [Test]
        public void Trees_stand_on_land_and_off_the_airfield()
        {
            var scatter = new SceneryScatter(Terrain);
            int trees = 0;
            for (int x = -6; x < 12; x += 3)
            {
                for (int z = -6; z < 12; z += 3)
                {
                    TreeTile tile = scatter.Build(x, z);
                    foreach (float[] list in new[] { tile.Conifers, tile.Broadleaves })
                    {
                        for (int i = 0; i < list.Length; i += 4)
                        {
                            double e = x * SceneryScatter.TileSize + list[i], n = z * SceneryScatter.TileSize + list[i + 2];
                            Assert.That(Terrain.Height(n, e), Is.EqualTo(list[i + 1] + 0.25).Within(0.01));
                            Assert.That(list[i + 1], Is.GreaterThan(4));
                            Assert.That(CalderCoast.FieldDistance(n, e), Is.GreaterThan(50));
                            trees++;
                        }
                    }
                }
            }

            Assert.That(trees, Is.GreaterThan(3000));
        }

        [Test]
        public void Buildings_stand_on_firm_ground()
        {
            List<PropPlacement> props = new SceneryScatter(Terrain).BuildSettlements();
            Assert.That(props.Count, Is.GreaterThan(250));
            foreach (PropPlacement p in props)
            {
                Assert.That(Terrain.Height(p.North, p.East), Is.GreaterThan(3.9), $"{p.Kind} at {p.North:F0}, {p.East:F0}");
            }
        }

        [Test]
        public void Every_surface_of_the_airfield_is_what_it_looks_like()
        {
            var ground = new WorldGround(Terrain) { Wetness = 0.5 };
            ground.Sample(0, 0, out GroundSample s);
            Assert.That((s.surface, s.elevation, s.wetness), Is.EqualTo((SurfaceKind.Runway, 28.0, 0.5)));
            ground.Sample(AirfieldLayout.TaxiwayNorth, 300, out s);
            Assert.That(s.surface, Is.EqualTo(SurfaceKind.Taxiway));
            ground.Sample(-200, 300, out s);
            Assert.That(s.surface, Is.EqualTo(SurfaceKind.Grass));
            ground.Sample(0, -9000, out s);
            Assert.That((s.surface, s.elevation), Is.EqualTo((SurfaceKind.Water, 0.0)));
        }

        [Test]
        public void The_sun_rises_in_the_east_and_sets_in_the_west()
        {
            Assert.That(SkyClock.SunDirection(7).y, Is.GreaterThan(0.9));
            Assert.That(SkyClock.SunDirection(17).y, Is.LessThan(-0.9));
            Vec3d noon = SkyClock.SunDirection(12);
            Assert.That(noon.x, Is.LessThan(0), "southern sky");
            Assert.That(Math.Asin(-noon.z) * SimMath.Rad2Deg, Is.EqualTo(36).Within(0.1));

            var clock = new SkyClock();
            double last = -1;
            for (double hour = 0; hour < 24; hour += 0.02)
            {
                clock.Hour = hour;
                clock.Update(0);
                SkyState state = clock.State;
                double level = state.lightColor.r + state.ambientSky.b;
                Assert.That(level, Is.GreaterThan(0));
                Assert.That(last < 0 || Math.Abs(level - last) < 0.12, Is.True, $"brightness jumps at {hour:F2}");
                Assert.That(state.lightDirection.z, Is.LessThan(0), "light always comes from above");
                last = level;
            }
        }

        [Test]
        public void Farmland_keeps_to_gentle_open_ground()
        {
            var cover = new LandCover(Terrain);
            int fields = 0, crops = 0;
            for (double n = -9000; n < 9000; n += 230)
            {
                for (double e = -2500; e < 12000; e += 230)
                {
                    double height = Terrain.Height(n, e);
                    Vec3d normal = Terrain.Normal(n, e, 16);
                    double slope = Math.Sqrt(normal.x * normal.x + normal.y * normal.y) / -normal.z;
                    GroundCover c = cover.Sample(n, e, height, slope);
                    Assert.That(c.forest, Is.InRange(0, 1));
                    Assert.That(c.field, Is.InRange(0, 1));
                    Assert.That(c.road, Is.InRange(0, 1));
                    if (c.field > 0.1)
                    {
                        fields++;
                        crops |= 1 << (int)((c.field - 0.2) * 4.99);
                        Assert.That(height, Is.GreaterThan(8));
                        Assert.That(slope, Is.LessThan(0.3));
                        Assert.That(AirfieldLayout.OnPlate(n, e), Is.False);
                    }
                }
            }

            Assert.That(fields, Is.GreaterThan(400), "the plain is farmed");
            Assert.That(crops, Is.EqualTo(15), "all kinds of crops occur");
        }

        [Test]
        public void Trees_follow_the_viewer_and_are_released_behind()
        {
            var streamer = new TreeStreamer { Range = 1500 };
            int alive = 0, most = 0;
            streamer.Removed += _ => alive--;
            for (double north = 0; north < 12000; north += 60)
            {
                streamer.Update(north, 3000);
                for (int i = 0; i < 4 && streamer.TryTakeRequest(out int x, out int z); i++)
                {
                    streamer.Submit(new TreeTile { X = x, Z = z, ConiferCount = 1 });
                    alive++;
                }

                most = Math.Max(most, alive);
                Assert.That(streamer.Visible.Count, Is.EqualTo(alive));
            }

            Assert.That(most, Is.InRange(25, 60), "about pi * 3 * 3 tiles, plus slack");
            Assert.That(streamer.TryTakeRequest(out _, out _), Is.False, "keeps up");
            Assert.That(streamer.Visible, Has.All.Matches<TreeTile>(t => Math.Abs(t.X - 5) <= 4 && Math.Abs(t.Z - 23) <= 4));
        }

        [Test]
        public void Trees_grow_around_a_second_place_after_those_around_the_viewer()
        {
            var streamer = new TreeStreamer { Range = 1500, Also = new Vec3d(9000, 3000, 0) };
            int alive = 0;
            streamer.Removed += _ => alive--;
            streamer.Update(0, 3000);
            var order = new List<int>();
            while (streamer.TryTakeRequest(out int x, out int z))
            {
                streamer.Submit(new TreeTile { X = x, Z = z, ConiferCount = 1 });
                alive++;
                order.Add(z);
            }

            int half = order.Count / 2;
            Assert.That(order.Take(half), Has.All.LessThan(6), "those one can see come first");
            Assert.That(order.Skip(half), Has.All.GreaterThan(12));
            streamer.Update(0, 3000);
            Assert.That(alive, Is.EqualTo(order.Count).And.InRange(40, 120));
            streamer.Also = null;
            streamer.Update(0, 3000);
            Assert.That(alive, Is.EqualTo(half));
        }

        [Test]
        public void Boxes_are_hidden_exactly_when_no_corner_can_be_seen()
        {
            // Compared with a dense set of points inside each box, projected one by one.
            var random = new Random(3);
            double Pick(double low, double high) => low + (high - low) * random.NextDouble();
            var frustum = new ViewFrustum();
            int hidden = 0, wasted = 0;
            for (int i = 0; i < 4000; i++)
            {
                var eye = new Vec3d(Pick(-4000, 4000), Pick(-4000, 4000), -Pick(30, 3000));
                Quatd attitude = Quatd.FromEuler(Pick(-3, 3), Pick(-1.2, 1.2), Pick(-3, 3));
                double tanY = Pick(0.2, 0.7), tanX = tanY * 2.16;
                frustum.Set(eye, attitude, tanX, tanY, 130000);
                double west = Pick(-6000, 6000), south = Pick(-6000, 6000), size = Pick(20, 2000), low = Pick(-50, 200), high = low + Pick(1, 700);
                bool visible = false;
                for (int k = 0; k < 729 && !visible; k++)
                {
                    var p = new Vec3d(south + size * (k % 9) / 8, west + size * (k / 9 % 9) / 8, -(low + (high - low) * (k / 81) / 8));
                    Vec3d c = attitude.InverseRotate(p - eye);
                    visible = c.x > 0 && Math.Abs(c.y) < tanX * c.x && Math.Abs(c.z) < tanY * c.x;
                }

                bool seen = frustum.Sees(west, south, west + size, south + size, low, high);
                Assert.That(seen || !visible, $"box {i} vanished although part of it is in the picture");
                hidden += seen ? 0 : 1;
                wasted += seen && !visible ? 1 : 0;
            }

            Assert.That(hidden, Is.GreaterThan(2000), "most of the world is behind or beside the camera");
            Assert.That(wasted, Is.LessThan(400), "few boxes are drawn in vain");
        }
    }
}
