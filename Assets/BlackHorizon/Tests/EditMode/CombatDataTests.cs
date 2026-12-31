using System;
using System.Linq;
using BlackHorizon.Combat;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The numbers of the fight, what comes back by itself, and the places where the targets stand.</summary>
    public sealed class CombatDataTests
    {
        private static readonly CalderCoast Terrain = new CalderCoast();

        [Test]
        public void The_data_file_is_complete()
        {
            Assert.That(TestData.LoadWeapons().Validate(), Is.Null);
        }

        [Test]
        public void A_missing_target_is_noticed([Values] TargetKind kind)
        {
            WeaponsConfig config = TestData.LoadWeapons();
            config.targets = config.targets.Where(t => t.kind != kind.ToString()).ToArray();
            Assert.That(config.Validate(), Does.Contain(kind.ToString()));
        }

        [Test]
        public void Every_target_is_as_big_as_it_looks([Values] TargetKind kind)
        {
            TargetConfig config = TestData.LoadWeapons().Target(kind);
            TestData.Model whole = TestData.Bounds(kind.ToString()), wreck = TestData.Bounds(kind + "Wreck");
            Assert.That(whole.high.z - whole.low.z, Is.EqualTo(config.length).Within(1), "length");
            Assert.That(whole.high.x - whole.low.x, Is.EqualTo(config.width).Within(1), "width");
            Assert.That(whole.high.y, Is.EqualTo(config.height).Within(0.5), "height");
            Assert.That(wreck.high.y, Is.LessThan(whole.high.y), "less is left of it");
        }

        [Test]
        public void A_fighter_is_as_big_as_it_looks()
        {
            TestData.Model model = TestData.Bounds("Fighter");
            Assert.That(model.high.x - model.low.x, Is.EqualTo(TestData.LoadWeapons().fighters.size).Within(1), "from one wing tip to the other");
            Assert.That(model.high.z - model.low.z, Is.EqualTo(17.3).Within(0.4), "length");
            Assert.That(model.high.x + model.low.x, Is.EqualTo(0).Within(0.01), "both sides are the same");
        }

        [Test]
        public void A_missing_or_senseless_number_of_the_fighters_is_noticed()
        {
            foreach ((string what, Action<WeaponsConfig> spoil) in new (string, Action<WeaponsConfig>)[]
            {
                ("levels", c => c.levels = c.levels.Take(2).ToArray()),
                ("waves", c => c.waves.sizes = new int[0]),
                ("waves", c => c.waves.sizes = new[] { 1, FighterSet.MostInWave + 1 }),
                ("fighters", c => c.fighters.health = 0),
                ("most", c => c.levels[0].most = 0),
                ("most", c => c.levels[2].most = FighterSet.MostInWave + 1),
            })
            {
                WeaponsConfig config = TestData.LoadWeapons();
                spoil(config);
                Assert.That(config.Validate(), Is.Not.Null, what);
            }
        }

        [Test]
        public void Every_model_of_the_fight_exists([Values] CombatModel model)
        {
            Assert.That(TestData.Bounds(model.ToString()).high.y, Is.GreaterThan(0));
        }

        [Test]
        public void What_was_used_comes_back_piece_by_piece()
        {
            var stock = new WeaponStock(4, 10);
            Assert.That(stock.Take() && stock.Take(), Is.True);
            Assert.That(stock.Left, Is.EqualTo(2));
            for (int i = 0; i < 300; i++)
            {
                stock.Update(1 / 60.0);
            }

            Assert.That(stock.Left, Is.EqualTo(2));
            Assert.That(stock.Refill, Is.EqualTo(0.5).Within(0.01));
            stock.Update(5.1);
            Assert.That(stock.Left, Is.EqualTo(3));
            stock.Update(60);
            Assert.That(stock.Left, Is.EqualTo(4), "never more than fits");
            Assert.That(stock.Refill, Is.EqualTo(1));
        }

        [Test]
        public void Nothing_comes_out_of_an_empty_stock_until_it_is_filled()
        {
            var stock = new WeaponStock(1, 10);
            Assert.That(stock.Take(), Is.True);
            Assert.That(stock.Take(), Is.False);
            Assert.That(stock.Left, Is.Zero);
            stock.Fill();
            Assert.That(stock.Left, Is.EqualTo(1));
        }

        [Test]
        public void Targets_on_land_stand_on_level_ground_and_apart()
        {
            TargetSite[] land = TargetSites.CalderCoast.Where(s => s.circle <= 0).ToArray();
            Assert.That(land, Is.Not.Empty);
            WeaponsConfig config = TestData.LoadWeapons();
            foreach (TargetSite site in land)
            {
                double height = Terrain.Height(site.north, site.east), reach = 0.5 * config.Target(site.kind).length;
                Assert.That(height, Is.GreaterThan(8), $"{site.kind} at {site.east}, {site.north}");
                for (int k = 0; k < 16; k++)
                {
                    double a = k * Math.PI / 8;
                    double around = Terrain.Height(site.north + reach * Math.Cos(a), site.east + reach * Math.Sin(a));
                    Assert.That(around, Is.EqualTo(height).Within(0.7), $"{site.kind} at {site.east}, {site.north}");
                }

                Assert.That(land.Count(o => Distance(o.north - site.north, o.east - site.east) < 80), Is.EqualTo(1), "only itself");
                for (int i = 0; i < AirfieldLayout.Lighthouses.GetLength(0); i++)
                {
                    double away = Distance(AirfieldLayout.Lighthouses[i, 1] - site.north, AirfieldLayout.Lighthouses[i, 0] - site.east);
                    Assert.That(away, Is.GreaterThan(150), $"{site.kind} beside a lighthouse");
                }
            }
        }

        [Test]
        public void Boats_have_water_all_the_way_round()
        {
            TargetSite[] boats = TargetSites.CalderCoast.Where(s => s.circle > 0).ToArray();
            Assert.That(boats, Is.Not.Empty);
            foreach (TargetSite boat in boats)
            {
                Assert.That(boat.kind, Is.EqualTo(TargetKind.Boat));
                for (int k = 0; k < 180; k++)
                {
                    double a = k * Math.PI / 90;
                    foreach (double r in new[] { boat.circle - 40, boat.circle, boat.circle + 40 })
                    {
                        double height = Terrain.Height(boat.north + r * Math.Cos(a), boat.east + r * Math.Sin(a));
                        Assert.That(height, Is.LessThan(-3), $"boat at {boat.east}, {boat.north}");
                    }
                }
            }
        }

        private static double Distance(double north, double east) => Math.Sqrt(north * north + east * east);
    }
}
