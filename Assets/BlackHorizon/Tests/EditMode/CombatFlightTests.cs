using System;
using System.Collections.Generic;
using System.Linq;
using BlackHorizon.Cameras;
using BlackHorizon.Combat;
using BlackHorizon.Controls;
using BlackHorizon.Effects;
using BlackHorizon.FlightPhysics;
using BlackHorizon.Gameplay;
using BlackHorizon.Hud;
using BlackHorizon.World;
using NUnit.Framework;

namespace BlackHorizon.Tests
{
    /// <summary>The fight as the player has it: joystick and buttons on the glass in; hits, messages and sounds out.</summary>
    public sealed class CombatFlightTests
    {
        private const double Frame = 1 / 60.0;
        private const int ButtonThumb = 7;
        private static readonly CalderCoast Terrain = new CalderCoast();

        private List<SessionEvent> _events;
        private FlightSession _session;
        private SyntheticPilot _pilot;

        private Battle Battle => _session.Combat.Battle;
        private TouchControls Glass => _session.Controls.Touch;

        /// <param name="fighters">Most of these tests are about something else, and then none come.</param>
        private void Create(bool armed = true, bool fighters = false)
        {
            WeaponsConfig weapons = TestData.LoadWeapons();
            weapons.waves.firstSeconds = fighters ? weapons.waves.firstSeconds : 1e9;
            _session = new FlightSession(TestData.LoadAircraft("kestrel"), new ControlSettings { scheme = ControlScheme.Arcade }, new PilotLog(), Terrain,
                armed ? weapons : null) { Texts = TestData.Texts("es") };
            _session.SetLayout(ScreenLayout.Phone);
            _events = new List<SessionEvent>();
            _session.EventRaised += _events.Add;
            _pilot = new SyntheticPilot(_session);
        }

        private void Begin(StartPoint start = StartPoint.OverTheIslands, bool guided = false)
            => _session.Begin(new FlightPlan { start = start, hour = 9, guided = guided });

        /// <summary>Puts the aircraft on its way to a target, so many metres before it and above the sea.</summary>
        private void Approach(int target, double before, double height, double fromDeg = 0)
        {
            Vec3d there = Battle.Targets[target].position;
            double heading = fromDeg * SimMath.Deg2Rad;
            var from = new Vec3d(there.x - before * Math.Cos(heading), there.y - before * Math.Sin(heading), -height);
            _session.Aircraft.ResetInFlight(from, heading, 190, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
        }

        /// <summary>The turrets are gone, for tests about something else.</summary>
        private void Quieten()
        {
            for (int i = 0; i < Battle.Targets.Count; i++)
            {
                if (Battle.Targets[i].kind == TargetKind.Gun)
                {
                    Battle.Targets.Hit(i, 1e6);
                }
            }
        }

        private int Heard(SessionCue cue) => _events.Count(e => e.cue == cue);

        private void Hold(WidgetId id)
        {
            ControlWidget w = Glass.Find(id);
            Glass.TouchDown(ButtonThumb, w.X, w.Y);
        }

        private void LetGo() => Glass.TouchUp(ButtonThumb);

        private void Tap(WidgetId id)
        {
            Hold(id);
            LetGo();
        }

        [Test]
        public void An_aircraft_without_weapons_has_neither_buttons_nor_targets()
        {
            Create(armed: false);
            Begin();
            _pilot.FlyUntil(() => false, 1, null);
            Assert.That(_session.Combat, Is.Null);
            Assert.That(Glass.Find(WidgetId.Cannon).Visible, Is.False);
            _session.Use(ControlCommand.LaunchMissile);
            _pilot.FlyUntil(() => false, 0.1, null);
            Assert.That(_events, Is.Empty);
        }

        [Test]
        public void The_buttons_appear_in_the_air_and_show_what_is_left()
        {
            Create();
            Begin(StartPoint.Runway);
            _pilot.FlyUntil(() => false, 0.2, null);
            WidgetId[] weapons = { WidgetId.Cannon, WidgetId.Missile, WidgetId.Bomb, WidgetId.Flares };
            Assert.That(weapons.Any(id => Glass.Find(id).Visible), Is.False, "nobody fights on the runway");
            Begin();
            _pilot.FlyUntil(() => false, 0.2, null);
            Assert.That(weapons.All(id => Glass.Find(id).Visible), Is.True);
            Assert.That(Glass.Find(WidgetId.Missile).Left, Is.EqualTo(4));
            Assert.That(Glass.Find(WidgetId.Missile).Refill, Is.EqualTo(1));
            Tap(WidgetId.Flares);
            Tap(WidgetId.Bomb);
            _pilot.FlyUntil(() => false, 0.5, null);
            Assert.That(Glass.Find(WidgetId.Flares).Left, Is.EqualTo(5));
            Assert.That(Glass.Find(WidgetId.Bomb).Left, Is.EqualTo(3));
            Assert.That(Glass.Find(WidgetId.Bomb).Refill, Is.InRange(0.01, 0.2));
            Assert.That(Heard(SessionCue.FlaresAway) + Heard(SessionCue.BombAway), Is.EqualTo(2));
            Hold(WidgetId.Cannon);
            _pilot.FlyUntil(() => false, 1, null);
            Assert.That(Heard(SessionCue.CannonShot), Is.EqualTo(12).Within(2));
            Assert.That(Glass.Find(WidgetId.Cannon).Refill, Is.InRange(0.9, 0.99));
        }

        [Test]
        public void A_missile_without_a_target_stays_where_it_is_and_says_why()
        {
            Create();
            Begin();
            Approach(3, 3000, 900, 90);
            _pilot.FlyUntil(() => Battle.Aim.Target < 0, 20, () => _pilot.HoldPath(0.1, 1));
            Tap(WidgetId.Missile);
            _pilot.FlyUntil(() => false, 0.2, null);
            Assert.That(Heard(SessionCue.WeaponRefused), Is.EqualTo(1));
            Assert.That(Heard(SessionCue.MissileAway), Is.Zero);
            Assert.That(Battle.Missiles.Left, Is.EqualTo(4));
        }

        // The first boat lies ahead of whoever begins over the islands. A thumb steers, another one holds the button.
        [Test]
        public void The_first_boat_is_sunk_with_joystick_and_cannon()
        {
            Create();
            Begin();
            const int Boat = 10;
            bool firing = false;
            bool sunk = _pilot.FlyUntil(() => Battle.Targets[Boat].destroyed, 60, () =>
            {
                _pilot.HeadFor(Battle.Targets[Boat].Middle);
                if (Battle.Aim.CannonReaches != firing)
                {
                    firing = !firing;
                    if (firing)
                    {
                        Hold(WidgetId.Cannon);
                    }
                    else
                    {
                        LetGo();
                    }
                }
            });
            TestContext.WriteLine($"{_pilot.Seconds:F0} s, {Battle.Cannon.Left} shots left, {_session.CrashCause}");
            Assert.That(sunk, Is.True, $"{Battle.Targets[Boat].health:F0} left after {_pilot.Seconds:F0} s, {_session.CrashCause}");
            Assert.That(Heard(SessionCue.TargetDestroyed), Is.EqualTo(1));
            Assert.That(_session.Log.targetsDestroyed, Is.EqualTo(1));
            Assert.That(Battle.Score, Is.EqualTo(300));
        }

        [Test]
        public void A_missile_from_the_button_destroys_what_the_game_picked()
        {
            Create();
            Begin();
            Quieten();
            Battle.Targets.Hit(0, 1e6);
            Approach(1, 5200, 700, 60);
            bool full = _pilot.FlyUntil(() => Battle.Aim.Full, 12, () => _pilot.HeadFor(Battle.Targets[1].Middle));
            Assert.That(full, Is.True, $"picked {Battle.Aim.Target}, ring {Battle.Aim.Ring:F2}");
            Assert.That(Battle.Aim.Target, Is.EqualTo(1));
            Assert.That(Glass.Find(WidgetId.Missile).Lit, Is.True);
            Tap(WidgetId.Missile);
            Assert.That(_pilot.FlyUntil(() => Battle.Targets[1].destroyed, 9, () => _pilot.HoldPath(0.1, 0.5)), Is.True);
            Assert.That(Heard(SessionCue.LockedOn), Is.GreaterThan(0));
            Assert.That(Heard(SessionCue.Explosion), Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void A_bomb_dropped_on_its_mark_destroys_a_depot()
        {
            Create();
            Begin();
            Quieten();
            Battle.Targets.Hit(1, 1e6);
            Approach(3, 4500, 600, 90);
            Vec3d depot = Battle.Targets[3].position;
            bool marked = _pilot.FlyUntil(() => Battle.Mark.On == 3, 30, () =>
            {
                Vec3d to = depot - _session.Position;
                _pilot.HoldPath(0, SimMath.WrapPi(Math.Atan2(to.y, to.x) - _pilot.See.track));
            });
            Assert.That(marked, Is.True, $"passed at {_session.Position}");
            CombatModels models = _session.Combat.Models;
            Assert.That(models.CountOf(CombatModel.Bomb), Is.Zero);
            Tap(WidgetId.Bomb);
            _pilot.FlyUntil(() => false, 0.1, null);
            Assert.That(models.CountOf(CombatModel.Bomb), Is.EqualTo(1));
            Assert.That(models.Places[0].model, Is.EqualTo(CombatModel.Bomb), "sorted by model");
            Assert.That(models.Places[0].pitch, Is.LessThan(0), "it points where it falls");
            Assert.That(models.Places[0].size, Is.InRange(1, 1.7), "as large as it hung below the wing");
            double largest = 1;
            Assert.That(_pilot.FlyUntil(() =>
            {
                largest = models.CountOf(CombatModel.Bomb) > 0 ? models.Places[0].size : largest;
                return Battle.Targets[3].destroyed;
            }, 14, () => _pilot.HoldPath(0.05, 0)), Is.True);
            Assert.That(largest, Is.InRange(3.5, 4), "one sees it come in from above");
            Assert.That(models.CountOf(CombatModel.DepotWreck), Is.EqualTo(1));
            Assert.That(models.Count, Is.EqualTo(Battle.Targets.Count));
        }

        /// <summary>Circles within reach of the launcher until its missile comes, then does something about it.</summary>
        /// <param name="late">Seconds from the sign on the screen until the thumb moves.</param>
        private void Provoke(double turn, Difficulty difficulty = Difficulty.Easy, double late = 0)
        {
            Create();
            Begin();
            Battle.Difficulty = difficulty;
            double dodge = TestData.LoadWeapons().launchers.dodgeSeconds - late;
            Approach(1, 3500, 900, 20);
            _pilot.FlyUntil(() => Battle.Rockets.Any(r => r.Live && r.atPlayer), 30, () => _pilot.HoldPath(0, 0.15));
            Assert.That(Heard(SessionCue.Targeted), Is.GreaterThan(1), "one hears it coming");
            _pilot.FlyUntil(() => !Battle.Rockets.Any(r => r.Live && r.atPlayer), 14, () => _pilot.HoldPath(0, Battle.Danger.dodge && Battle.Danger.secondsLeft < dodge ? turn : 0));
            Assert.That(Heard(SessionCue.MissileComing), Is.GreaterThan(8));
        }

        [Test]
        public void Full_joystick_dodges_a_missile([Values] Difficulty difficulty)
        {
            Provoke(3, difficulty, 0.7);
            Assert.That(Heard(SessionCue.Dodged), Is.EqualTo(1));
            Assert.That(_events.Any(e => e.cue == SessionCue.AircraftHit && e.value >= 1), Is.False);
            Assert.That(_session.Log.missilesBeaten, Is.EqualTo(1));
        }

        [Test]
        public void One_missile_damages_the_aircraft_but_it_flies_on()
        {
            Provoke(0);
            Assert.That(_events.Any(e => e.cue == SessionCue.AircraftHit && e.value >= 1), Is.True);
            Assert.That(_session.Aircraft.Damage.Any, Is.True);
            Assert.That(_session.Lost, Is.False);
            Assert.That(_pilot.FlyUntil(() => false, 5, () => _pilot.HoldPath(0.1, 1)) || _session.Lost, Is.False);
        }

        [Test]
        public void Too_many_hits_bring_it_down_and_the_card_says_what_it_was()
        {
            Create();
            Begin();
            Vec3d high = new Vec3d(4000, 4000, -2500);
            _session.Aircraft.ResetInFlight(high, 0, 200, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            for (int i = 0; i < 12 && !_session.Lost; i++)
            {
                _session.Aircraft.Hit(AirframePart.Fuselage, 0.18, CrashCause.Missile, _session.Position);
                _pilot.FlyUntil(() => false, 0.2, null);
            }

            Assert.That(_session.Lost, Is.True);
            foreach (string language in new[] { "en", "es" })
            {
                Assert.That(_session.Loss.Text(TestData.Texts(language)), Does.StartWith(TestData.Texts(language)["lost.missile"]));
            }
        }

        [Test]
        public void Nobody_shoots_at_whoever_is_learning_to_fly()
        {
            Create();
            Begin(guided: true);
            Approach(1, 2500, 700, 20);
            _pilot.FlyUntil(() => false, 25, () => _pilot.HoldPath(0, 1));
            Assert.That(_session.Guide.Teaching, Is.True);
            Assert.That(Heard(SessionCue.Targeted) + Heard(SessionCue.MissileComing) + Heard(SessionCue.AircraftHit), Is.Zero);
        }

        [Test]
        public void Standing_at_the_base_loads_everything_again()
        {
            Create();
            Begin();
            _pilot.FlyUntil(() => false, 0.2, null);
            Tap(WidgetId.Bomb);
            _pilot.FlyUntil(() => false, 0.2, null);
            Assert.That(Battle.Bombs.Left, Is.EqualTo(3));
            RunwayGuide r = Runways.West;
            Vec3d p = r.threshold + r.direction * 400;
            _session.Aircraft.ResetOnGround(p.x, p.y, Math.Atan2(r.direction.y, r.direction.x), 0.6);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, true);
            Assert.That(_pilot.FlyUntil(() => Heard(SessionCue.Rearmed) > 0, 4, () => _pilot.HoldBrake()), Is.True);
            Assert.That(Battle.Loaded, Is.True);
        }

        [Test]
        public void Flying_into_a_boat_ends_the_flight()
        {
            Create();
            _session.Controls.Settings.groundGuard = false;
            Begin();
            Vec3d boat = Battle.Targets[10].Middle;
            _session.Aircraft.ResetInFlight(boat + new Vec3d(-220, 0, 0), 0, 200, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            _pilot.FlyUntil(() => _session.Lost, 3, null);
            Assert.That(_session.Loss.cause, Is.EqualTo(CrashCause.Ship));
            Assert.That(_session.Loss.Text(TestData.Texts("es")), Does.Contain("lancha"));
        }

        [Test]
        public void No_tree_grows_where_a_target_stands()
        {
            foreach (TargetSite site in TargetSites.CalderCoast.Where(s => s.circle <= 0))
            {
                Assert.That(SceneryScatter.Cleared(site.north, site.east), Is.True, $"{site.kind} at {site.east}, {site.north}");
                double reach = 0.5 * TestData.LoadWeapons().Target(site.kind).length + 10, cell = SceneryScatter.CellSize;
                for (int x = (int)((site.east - reach) / cell) - 2; x <= (site.east + reach) / cell + 2; x++)
                {
                    for (int z = (int)((site.north - reach) / cell) - 2; z <= (site.north + reach) / cell + 2; z++)
                    {
                        if (_trees.TryTree(x, z, out Tree tree))
                        {
                            double dn = tree.North - site.north, de = tree.East - site.east;
                            Assert.That(Math.Sqrt(dn * dn + de * de), Is.GreaterThan(reach), $"{site.kind} at {site.east}, {site.north}");
                        }
                    }
                }
            }
        }

        // Seen from above, a bomb is a dot. The line leads the eye to it.
        [Test]
        public void A_bomb_draws_a_white_line_from_the_aircraft_to_where_it_lands()
        {
            Create();
            Begin();
            Quieten();
            Battle.Targets.Hit(1, 1e6);
            Approach(3, 4500, 600, 90);
            Vec3d depot = Battle.Targets[3].position;
            Assert.That(_pilot.FlyUntil(() => Battle.Mark.On == 3, 30, () =>
            {
                Vec3d to = depot - _session.Position;
                _pilot.HoldPath(0, SimMath.WrapPi(Math.Atan2(to.y, to.x) - _pilot.See.track));
            }), Is.True);
            Tap(WidgetId.Bomb);
            Assert.That(_pilot.FlyUntil(() => Battle.Drops.Any(d => d.Live), 1, null), Is.True);
            Drop drop = Battle.Drops.First(d => d.Live);
            Assert.That(_pilot.FlyUntil(() => !Battle.Drops.Any(d => d.Live), 4, null), Is.True);
            var trails = new RibbonVertex[EffectsDirector.MaxTrailVertices];
            var counts = new int[EffectsDirector.TrailCount];
            _session.Trails.WriteTrails(trails, counts, drop.to, _session.View.Pose.position);
            // The lines of the bombs come right before the streaks of the cannon.
            int line = counts.Length - 1 - Battle.MostDrops, first = counts.Take(line).Sum(), all = counts.Skip(line).Take(Battle.MostDrops).Sum();
            Assert.That(all, Is.GreaterThan(20));
            RibbonVertex[] knots = trails.Skip(first).Take(all).ToArray();
            double[] away = knots.Select(k => Math.Sqrt(k.x * k.x + k.y * k.y + k.z * k.z)).ToArray();
            Assert.That(away.Min(), Is.LessThan(20), "down to the ground");
            Assert.That(away.Max(), Is.GreaterThan(0.7 * Vec3d.Distance(drop.from, drop.to)), "and up to where it left");
            Assert.That(knots.Max(k => k.alpha), Is.InRange(0.5, 0.8));
            Assert.That(knots.Select(k => k.shade), Is.All.EqualTo(1), "white");
        }

        // A band of smoke that is thick from its first metre ends in a straight cut right in front of the camera.
        [Test]
        public void The_smoke_of_a_missile_grows_out_of_nothing()
        {
            Create();
            Begin();
            Approach(1, 5200, 700, 60);
            Assert.That(_pilot.FlyUntil(() => Battle.Aim.Full, 12, () => _pilot.HeadFor(Battle.Targets[1].Middle)), Is.True);
            Tap(WidgetId.Missile);
            var trails = new RibbonVertex[EffectsDirector.MaxTrailVertices];
            var counts = new int[EffectsDirector.TrailCount];
            int looked = 0;
            float strongest = 0;
            _pilot.FlyUntil(() => false, 1.5, () =>
            {
                _session.Trails.WriteTrails(trails, counts, _session.Position, _session.View.Pose.position);
                int first = 0;
                for (int k = 0; k < counts.Length; first += counts[k++])
                {
                    // The smoke of missiles comes after the vapour of the aircraft, the streaks of the cannon come last.
                    if (k < counts.Length - CombatEffects.TrailCount || k == counts.Length - 1)
                    {
                        continue;
                    }

                    for (int i = first; i + 3 < first + counts[k]; i += 2)
                    {
                        RibbonVertex a = trails[i], b = trails[i + 2];
                        double apart = Math.Sqrt(Math.Pow(a.x - b.x, 2) + Math.Pow(a.y - b.y, 2) + Math.Pow(a.z - b.z, 2));
                        Assert.That(Math.Abs(a.alpha - b.alpha), Is.LessThan(0.12 + 0.02 * apart));
                        strongest = Math.Max(strongest, a.alpha);
                        looked++;
                    }
                }
            });
            Assert.That(looked, Is.GreaterThan(300));
            Assert.That(strongest, Is.GreaterThan(0.6));
        }

        private readonly SceneryScatter _trees = new SceneryScatter(Terrain);

        [Test]
        public void The_display_of_the_fight_draws_in_every_state_without_garbage([Values("en", "es")] string language)
        {
            Create();
            _session.Texts = TestData.Texts(language);
            Begin();
            Approach(1, 4300, 700, 30);
            var canvas = new VectorCanvas(32768);
            var puffs = new PuffInstance[PuffField.Capacity];
            var trails = new RibbonVertex[EffectsDirector.MaxTrailVertices];
            var counts = new int[EffectsDirector.TrailCount];
            Hold(WidgetId.Cannon);
            bool picked = false, incoming = false, marked = false;
            int frame = 0;
            _pilot.FlyUntil(() => false, 20, () =>
            {
                // Everything at once, over the larger island.
                _pilot.HoldPath(frame < 500 ? -0.05 : 0, frame < 300 ? 0 : 0.3);
                if (frame++ % 97 == 0)
                {
                    _session.Use(ControlCommand.LaunchMissile);
                    _session.Use(ControlCommand.DropBomb);
                    _session.Use(ControlCommand.DropFlares);
                }

                picked |= Battle.Aim.Target >= 0;
                incoming |= Battle.Danger.incoming;
                marked |= Battle.Mark.Shown;
                _session.DrawOverlay(canvas);
                for (int i = 0; i < canvas.VertexCount; i++)
                {
                    CanvasVertex v = canvas.Vertices[i];
                    Assert.That(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.x) || float.IsInfinity(v.y), Is.False);
                }

                int count = _session.Trails.WriteTrails(trails, counts, _session.Position, _session.View.Pose.position);
                Assert.That(counts.Sum(), Is.EqualTo(count));
                for (int i = 0; i < count; i++)
                {
                    Assert.That(float.IsNaN(trails[i].x + trails[i].y + trails[i].z), Is.False);
                    Assert.That(trails[i].alpha, Is.InRange(0, 1));
                }

                Assert.That(_session.Trails.Puffs.Write(puffs, _session.Position, _session.View.Pose.position), Is.LessThanOrEqualTo(PuffField.Capacity));
                Assert.That(_session.Combat.Lights.Count, Is.LessThanOrEqualTo(CombatLights.Most));
            });
            Assert.That(picked && marked && incoming, Is.True, $"{picked} {marked} {incoming}");
        }

        // --- Fighters -----------------------------------------------------------------------------------------------------

        private void Hunt() => Hunt(true);

        /// <summary>Goes after whoever is nearest with a thumb on the joystick, and taps the missile when the ring is full.</summary>
        private void Hunt(bool missile)
        {
            AimCircle aim = Battle.Aim;
            int foe = aim.Target >= 0 ? aim.Target : aim.Nearest;
            if (foe >= 0)
            {
                _pilot.HeadFor(Battle.Foes.Middle(foe));
            }

            if (missile && aim.Full)
            {
                Tap(WidgetId.Missile);
            }
        }

        // On the screen of a phone a fighter 600 metres away would be a dot. The rules know nothing of the bigger picture.
        [Test]
        public void A_fighter_far_away_is_drawn_bigger_but_still_gets_smaller_with_the_distance()
        {
            Assert.That(CombatModels.Enlarged(0), Is.EqualTo(1));
            Assert.That(CombatModels.Enlarged(100), Is.EqualTo(1), "side by side it is as big as it is");
            Assert.That(CombatModels.Enlarged(600), Is.InRange(1.8, 2.6));
            double seen = double.MaxValue;
            for (double away = 20; away < 8000; away += 20)
            {
                Assert.That(CombatModels.Enlarged(away) / away, Is.LessThan(seen));
                seen = CombatModels.Enlarged(away) / away;
            }
        }

        [Test]
        public void The_lights_of_a_fighter_sit_at_its_engines_however_big_it_is_drawn()
        {
            Create(fighters: true);
            Begin();
            _pilot.FlyUntil(() => Battle.Fighters.Flying > 0, 20, () => _pilot.HoldPath(0, 0));
            int seen = 0;
            _pilot.FlyUntil(() => false, 14, () =>
            {
                CombatModels models = _session.Combat.Models;
                ModelPlace place = models.Places.Take(models.Count).First(p => p.model == CombatModel.Fighter);
                Assert.That(models.Places.Take(models.Count).Where(p => p.model < CombatModel.Fighter).All(p => p.size == 1), Is.True);
                Fighter f = Battle.Fighters[0];
                Vec3d nozzle = f.At(-8.3 * place.size, 1.95 * place.size, 0.15 * place.size);
                CombatLights lights = _session.Combat.Lights;
                Assert.That(lights.Lamps.Take(lights.Count).Any(l => Math.Abs(l.x - nozzle.y) + Math.Abs(l.y + nozzle.z) + Math.Abs(l.z - nozzle.x) < 0.05), Is.True);
                seen += place.size > 1.5 ? 1 : 0;
            });
            Assert.That(seen, Is.GreaterThan(60), "it was far enough away for this to matter");
        }

        [Test]
        public void The_first_fighter_is_shot_down_with_joystick_and_button()
        {
            Create(fighters: true);
            Begin();
            _session.Aircraft.ResetInFlight(new Vec3d(-2000, -9000, -1200), 0, 190, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            Assert.That(_pilot.FlyUntil(() => Heard(SessionCue.FightersComing) > 0, 20, () => _pilot.HoldPath(0, 0)), Is.True);
            Assert.That(_events.Last(e => e.cue == SessionCue.FightersComing).value, Is.EqualTo(1), "the first one comes alone");
            CombatModels models = _session.Combat.Models;
            Assert.That(models.CountOf(CombatModel.Fighter), Is.EqualTo(1));
            Assert.That(_pilot.FlyUntil(() => Battle.FightersDown > 0, 60, Hunt), Is.True, $"{_session.CrashCause}");
            TestContext.WriteLine($"{_pilot.Seconds:F0} s, {Battle.Missiles.Left} missiles left");
            Assert.That(_session.Log.fightersDowned, Is.EqualTo(1));
            Assert.That(models.CountOf(CombatModel.Fighter), Is.Zero);
            Assert.That(models.CountOf(CombatModel.FighterWreck), Is.EqualTo(1));
            Assert.That(models.CountOf(CombatModel.FighterWing), Is.EqualTo(1));
            Assert.That(_pilot.FlyUntil(() => Heard(SessionCue.SkyClear) > 0, 4, () => _pilot.HoldPath(0.1, 0)), Is.True);
            Assert.That(_pilot.FlyUntil(() => models.CountOf(CombatModel.FighterWreck) == 0, 20, () => _pilot.HoldPath(0.1, 0)), Is.True);
            Assert.That(models.CountOf(CombatModel.FighterWing), Is.Zero);
        }

        [Test]
        public void Whoever_dodges_and_does_nothing_else_survives_on_easy([Values(1, 2, 3)] int flight)
        {
            Create(fighters: true);
            _session.Controls.Settings.groundGuard = true;
            Assert.That(Battle.Difficulty, Is.EqualTo(Difficulty.Easy), "for whoever has not chosen");
            for (int i = 0; i < flight; i++)
            {
                Begin();
            }

            _session.Aircraft.ResetInFlight(new Vec3d(9000, -9000, -2200), 0, 190, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            _pilot.FlyUntil(() => _session.Lost, 240, () =>
            {
                Danger danger = Battle.Danger;
                _pilot.HoldPath(0, danger.dodge ? 3 : Math.Sin(0.1 * _pilot.Seconds));
            });
            TestContext.WriteLine($"{Heard(SessionCue.FightersComing)} waves, {Heard(SessionCue.Dodged)} dodged, {Heard(SessionCue.AircraftHit)} hits");
            Assert.That(_session.Lost, Is.False);
            Assert.That(Heard(SessionCue.Dodged), Is.GreaterThan(0));
        }

        // Whoever has shaken one off reads "it flies past: shoot!" until there is something to shoot at, and a moment longer.
        [Test]
        public void The_words_about_one_that_flies_past_stay_until_it_is_ahead([Values(1, 2, 3)] int flight)
        {
            Create(fighters: true);
            for (int i = 0; i < flight; i++)
            {
                Begin();
            }

            Battle.Difficulty = Difficulty.Normal;
            _session.Aircraft.ResetInFlight(new Vec3d(9000, -9000, -2200), 0, 190, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            void Straight() => _pilot.HoldPath(0, 0);
            double Ahead(int fighter) => Vec3d.Dot(Battle.Fighters[fighter].position - _session.Position, _session.Aircraft.State.velocity.Normalized);
            Assert.That(_pilot.FlyUntil(() => Battle.Danger.hunted, 150, Straight), Is.True);
            int hunter = Battle.Fighters.Hunter;
            _pilot.HoldBrake();
            Assert.That(_pilot.FlyUntil(() => _session.Combat.Says == CombatNotice.ShakenOff, 5, Straight), Is.True);
            _pilot.ReleaseBrake();
            Assert.That(Ahead(hunter), Is.LessThan(0), "it is still behind");
            double since = _pilot.Seconds;
            Assert.That(_pilot.FlyUntil(() => Ahead(hunter) > 200 || _session.Combat.Says != CombatNotice.ShakenOff, 9, Straight), Is.True);
            TestContext.WriteLine($"ahead after {_pilot.Seconds - since:F1} s");
            _pilot.FlyUntil(() => false, 1, Straight);
            Assert.That(_session.Combat.Says, Is.EqualTo(CombatNotice.ShakenOff), "there it is");
            _pilot.FlyUntil(() => false, 3, Straight);
            Assert.That(_session.Combat.Says, Is.Not.EqualTo(CombatNotice.ShakenOff), "and then it is no news any more");
        }

        [Test]
        public void No_fighter_comes_while_the_wheels_are_down()
        {
            Create(fighters: true);
            Begin(StartPoint.Approach);
            _pilot.FlyUntil(() => false, 40, () => _pilot.HoldPath(0.05, 0));
            Assert.That(_session.Controls.GearDown, Is.True);
            Assert.That(Heard(SessionCue.FightersComing), Is.Zero);
            _session.ToggleGear();
            Assert.That(_pilot.FlyUntil(() => Heard(SessionCue.FightersComing) > 0, 20, () => _pilot.HoldPath(0.05, 0)), Is.True);
        }

        [Test]
        public void A_burst_of_a_fighter_is_named_on_the_card_of_the_loss()
        {
            Create(fighters: true);
            Begin();
            _session.Aircraft.ResetInFlight(new Vec3d(4000, 4000, -2500), 0, 200, 0, 0.6, gearDown: false);
            _session.Controls.Reset(_session.Aircraft.State, _session.Aircraft.Telemetry, false);
            _pilot.FlyUntil(() => false, 0.2, null);
            Battle.SendTame(300);
            Battle.Targets.Hit(0, 1e6);
            _pilot.FlyUntil(() => Battle.Aim.Full, 20, () => _pilot.HeadFor(Battle.Fighters[0].position));
            Tap(WidgetId.Missile);
            Assert.That(_pilot.FlyUntil(() => Battle.FightersDown == 1, 10, () => _pilot.HoldPath(0, 0)), Is.True);
            _session.Aircraft.Hit(AirframePart.Fuselage, 1.1, CrashCause.Fighter, _session.Position);
            _pilot.FlyUntil(() => _session.Lost, 1, null);
            foreach (string language in new[] { "en", "es" })
            {
                Localisation.TextTable texts = TestData.Texts(language);
                string card = _session.Loss.Text(texts);
                TestContext.WriteLine(card);
                Assert.That(card, Does.StartWith(texts["lost.fighter"]));
                Assert.That(card, Does.Contain(texts["lost.fighters.one"]));
                Assert.That(card, Does.Contain(texts["lost.targets.one"]));
            }
        }

        // --- The guided first flight --------------------------------------------------------------------------------------

        /// <summary>What somebody does who reads the lesson and follows it with a joystick and buttons.</summary>
        /// <param name="tapper">Never holds the button of the bomb, only taps it when the mark is on the target.</param>
        private void FollowTheLesson(bool tapper)
        {
            GuideStep step = _session.Guide.Step;
            if (step != GuideStep.Bomb && (step != GuideStep.Cannon || !Battle.Aim.CannonReaches))
            {
                LetGo();
            }

            switch (step)
            {
                case GuideStep.PushThrottle:
                    _pilot.Throttle(1);
                    break;
                case GuideStep.RaiseGear:
                    if (_session.Controls.GearDown && _pilot.See.radarAltitudeFt > 100)
                    {
                        _pilot.Tap(WidgetId.Gear);
                    }

                    break;
                case GuideStep.Steer:
                case GuideStep.Lighthouse:
                    _pilot.Throttle(0.55);
                    _pilot.HeadFor(new Vec3d(2900, -8250, -420));
                    break;
                case GuideStep.Cannon:
                case GuideStep.Missile:
                    if (Battle.Fighters.Flying > 0)
                    {
                        Hunt(step == GuideStep.Missile);
                    }
                    else
                    {
                        _pilot.HoldPath(0, 0);
                    }

                    if (step == GuideStep.Cannon && Battle.Aim.CannonReaches)
                    {
                        Hold(WidgetId.Cannon);
                    }

                    break;
                case GuideStep.Flares:
                    _pilot.HoldPath(0, 0);
                    if (Battle.Danger.incoming && Battle.Danger.secondsLeft < 8 && Battle.Flares.Left == Battle.Flares.Most)
                    {
                        Tap(WidgetId.Flares);
                    }

                    break;
                case GuideStep.Bomb:
                    // Somebody who wants to pass right over it steers harder than somebody on the way to a lighthouse.
                    Vec3d to = _session.Guide.Waypoint - _session.Position;
                    bool fresh = Battle.Bombs.Left == Battle.Bombs.Most, on = Battle.Mark.On >= 0;
                    if (_session.Camera.Mode == CameraMode.Bomb)
                    {
                        // To the side on which it will pass.
                        Vec3d push = _session.Guide.Waypoint - Battle.Mark.Chosen;
                        double track = _pilot.See.track;
                        _pilot.Stick(0, SimMath.Clamp((push.y * Math.Cos(track) - push.x * Math.Sin(track)) / 150, -1, 1));
                        if (on)
                        {
                            LetGo();
                        }

                        break;
                    }

                    _pilot.HoldPath(SimMath.Clamp((420 + _session.Position.z) / 900, -0.2, 0.2), 5 * SimMath.WrapPi(Math.Atan2(to.y, to.x) - _pilot.See.track));
                    if (tapper && fresh && on)
                    {
                        Tap(WidgetId.Bomb);
                    }
                    else if (!tapper && fresh && !Glass.BombHeld && to.Magnitude < 1700)
                    {
                        Hold(WidgetId.Bomb);
                    }

                    break;
                case GuideStep.ReturnToBase:
                    _pilot.HeadFor(_session.Guide.Waypoint);
                    break;
                case GuideStep.LowerGear:
                    _pilot.LetGo();
                    _pilot.Tap(WidgetId.Gear);
                    break;
            }
        }

        [Test]
        public void The_first_flight_teaches_every_weapon_and_ends_at_home([Values] bool tapper)
        {
            Create(fighters: true);
            Begin(StartPoint.Runway, guided: true);
            var steps = new List<GuideStep>();
            var begun = new List<double>();
            var words = new List<string>();
            bool aimed = false;
            bool landed = _pilot.FlyUntil(() => Heard(SessionCue.Landed) > 0, 600, () =>
            {
                GuideStep step = _session.Guide.Step;
                if (steps.Count == 0 || steps[steps.Count - 1] != step)
                {
                    steps.Add(step);
                    begun.Add(_pilot.Seconds);
                }

                bool far = step == GuideStep.Bomb && (_session.Guide.Waypoint - _session.Position).Magnitude > 1700;
                if (step >= GuideStep.Cannon && step <= GuideStep.Bomb && !far && _pilot.Seconds > begun[begun.Count - 1])
                {
                    Assert.That(_session.Guide.Control.ToString(), Is.EqualTo(step.ToString()), "the button that the message is about");
                    Assert.That(Glass.Find(_session.Guide.Control).Visible, Is.True);
                }

                if (step == GuideStep.Bomb && (words.Count == 0 || words[words.Count - 1] != _session.Guide.Message))
                {
                    words.Add(_session.Guide.Message);
                }

                aimed |= _session.Camera.Mode == CameraMode.Bomb;
                FollowTheLesson(tapper);
            });
            TestContext.WriteLine($"{_pilot.Seconds:F0} s: " + string.Join(", ", steps.Zip(begun, (s, at) => $"{s} {at:F0}"))
                + $"; {_session.LastLanding.grade} {_session.LastLanding.score}, sink {_session.LastLanding.sinkFpm:F0} fpm");
            Assert.That(landed, Is.True, $"stuck at {_session.Guide.Step}, {_session.Position}, {_session.CrashCause}");
            GuideStep[] lesson =
            {
                GuideStep.Lighthouse, GuideStep.Cannon, GuideStep.Missile, GuideStep.Flares, GuideStep.Bomb, GuideStep.ReturnToBase, GuideStep.LowerGear,
            };
            Assert.That(steps.Where(lesson.Contains), Is.EqualTo(lesson), "each once, in this order");
            Assert.That(Battle.FightersDown, Is.EqualTo(2));
            Assert.That(Battle.MissilesFooled, Is.EqualTo(1));
            Assert.That(aimed, Is.Not.EqualTo(tapper));
            string[] said = { "guide.bomb.fly", "guide.bomb.hold", "guide.bomb.aim" };
            Assert.That(words.Take(tapper ? 2 : 3), Is.EqualTo(said.Take(tapper ? 2 : 3).Select(w => TestData.Texts("es")[w])), "one thing at a time");
            Assert.That(Enumerable.Range(0, Battle.Targets.Count).Any(i => Battle.Targets[i].destroyed && Battle.Targets[i].kind == TargetKind.Depot), Is.True);
            Assert.That(Heard(SessionCue.AircraftHit), Is.Zero, "nobody hurts a beginner");
            Assert.That(Heard(SessionCue.FightersComing), Is.Zero, "and no wave comes before the first landing");
            Assert.That(_session.LastLanding.grade, Is.GreaterThanOrEqualTo(LandingGrade.Good));
        }

        [Test]
        public void Whoever_does_nothing_in_a_lesson_is_led_on_all_the_same()
        {
            Create(fighters: true);
            _session.Controls.Settings.groundGuard = true;
            Begin(guided: true);
            var steps = new List<GuideStep>();
            bool on = _pilot.FlyUntil(() => _session.Guide.Step == GuideStep.ReturnToBase, 500, () =>
            {
                GuideStep step = _session.Guide.Step;
                if (steps.Count == 0 || steps[steps.Count - 1] != step)
                {
                    steps.Add(step);
                }

                if (step == GuideStep.Lighthouse)
                {
                    _pilot.HeadFor(new Vec3d(2900, -8250, -700));
                }
                else
                {
                    _pilot.HoldPath(0, 0.05);
                }
            });
            TestContext.WriteLine($"{_pilot.Seconds:F0} s: " + string.Join(", ", steps));
            Assert.That(on, Is.True, $"stuck at {_session.Guide.Step}");
            Assert.That(steps, Is.EqualTo(new[] { GuideStep.Lighthouse, GuideStep.Cannon, GuideStep.Missile, GuideStep.Flares, GuideStep.Bomb }));
            Assert.That(Heard(SessionCue.AircraftHit), Is.Zero);
            Assert.That(Heard(SessionCue.Dodged), Is.Zero, "a missile of the lesson does not count for the record");
        }

        [Test]
        public void A_frame_of_a_flight_with_a_fight_allocates_nothing()
        {
            Create(fighters: true);
            Battle.Difficulty = Difficulty.Normal;
            Begin();
            Approach(1, 4300, 900, 30);
            _session.EventRaised -= _events.Add;
            var canvas = new VectorCanvas(32768);
            var trails = new RibbonVertex[EffectsDirector.MaxTrailVertices];
            var puffs = new PuffInstance[PuffField.Capacity];
            var counts = new int[EffectsDirector.TrailCount];
            Hold(WidgetId.Cannon);
            void Step(int i)
            {
                if (i % 90 == 0)
                {
                    _session.Use(ControlCommand.LaunchMissile);
                    _session.Use(ControlCommand.DropBomb);
                    _session.Use(ControlCommand.DropFlares);
                }

                _session.Update(default, Frame);
                _session.DrawOverlay(canvas);
                _session.Trails.WriteTrails(trails, counts, _session.Position, _session.View.Pose.position);
                _session.Trails.Puffs.Write(puffs, _session.Position, _session.View.Pose.position);
            }

            // Until everything has happened once, a hit on the aircraft and a burning fighter included.
            int step = 0, fallen = 0;
            while (step < 300 || (!_session.Aircraft.Damage.Any || fallen == 0 || Battle.Fighters.Flying == 0) && step < 9000)
            {
                Step(step++);
                fallen += Battle.Fighters.Flying > 0 && fallen == 0 && Battle.Fighters.Hit(0, 1e6) ? 1 : 0;
            }

            Assert.That(_session.Aircraft.Damage.Any && fallen > 0 && Battle.Fighters.Flying > 0, Is.True);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 600; i++)
            {
                Step(step++);
                if (i == 200)
                {
                    Battle.Fighters.Hit(0, 1e6);
                }
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void Words_of_the_fight_fit_the_screen([Values("en", "es")] string language)
        {
            var words = new HudWords(TestData.Texts(language));
            foreach (string word in new[]
            {
                words.Destroyed, words.AllDestroyed, words.Dodged, words.Fooled, words.NotReady, words.NoTarget, words.Empty, words.Hit, words.Loaded, words.Warned,
                words.FighterComing, words.FightersComing, words.FighterDown, words.TheirFlares, words.SkyClear, words.TooLow, words.Cancelled, words.LetGoTurn,
            })
            {
                Assert.That(StrokeFont.Measure(word, 14), Is.LessThan(330), word);
            }

            foreach (TargetKind kind in Enum.GetValues(typeof(TargetKind)))
            {
                Assert.That(StrokeFont.Measure(words.Target(kind), 9), Is.LessThan(80), kind.ToString());
            }

            Assert.That(StrokeFont.Measure(words.FighterTarget, 9), Is.LessThan(80));
            Assert.That(StrokeFont.Measure(words.Turn, 22), Is.LessThan(140));
            Assert.That(StrokeFont.Measure(words.LetGo, 17), Is.LessThan(140));
            Assert.That(StrokeFont.Measure(words.MoveMark, 10), Is.LessThan(250));
            Assert.That(StrokeFont.Measure(words.TiltMark, 10), Is.LessThan(300));
            Assert.That(StrokeFont.Measure(words.ToDrop, 10), Is.LessThan(250));
        }
    }
}
