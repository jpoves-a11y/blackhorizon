using System;
using BlackHorizon.AircraftSystems;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.Effects
{
    /// <summary>What the effects need to know about the aircraft in one frame.</summary>
    public struct EffectsFrame
    {
        public Vec3d position;
        public Quatd attitude;
        public Vec3d velocity;
        public Vec3d wind;
        public FlightTelemetry telemetry;
        public double wetness;
        /// <summary>The aircraft has come to an end: only its pieces are left.</summary>
        public bool crashed;
        /// <summary>What it has lost so far, or nothing.</summary>
        public AirframeDamage damage;
        /// <summary>Height of the ground under the aircraft, metres above the sea.</summary>
        public double groundHeight;
    }

    /// <summary>
    /// Turns what happens to the aircraft into smoke, spray, fire and vapour trails that stay behind in the world.
    /// </summary>
    public sealed class EffectsDirector
    {
        /// <summary>Seconds that what is left of a fuselage burns, and a wing full of fuel.</summary>
        public const double WreckBurns = 40;
        public const double WingBurns = 14;
        private const int VapourPoints = 90;
        private const int ContrailPoints = 170;
        private const int SmokePoints = 80;
        /// <summary>Mass of a piece whose smoke is as thick as that of a whole aircraft, kilograms.</summary>
        private const double Heavy = 4000;

        private readonly RibbonTrail[] _trails =
        {
            new RibbonTrail(VapourPoints, 5, 1.5, 0.10, 0.9),
            new RibbonTrail(VapourPoints, 5, 1.5, 0.10, 0.9),
            new RibbonTrail(ContrailPoints, 30, 26, 1.4, 26),
            new RibbonTrail(SmokePoints, 9, 3.2, 0.25, 4.5, 0.72),
            new RibbonTrail(SmokePoints, 12, 5, 0.9, 9, 0.12),
        };

        private readonly Vec3d[] _trailSources = new Vec3d[3];
        private readonly Vec3d[] _tyres = new Vec3d[3];
        private readonly double[] _pieceClocks = new double[DebrisField.Capacity];
        private double _tyreClock;

        public PuffField Puffs { get; } = new PuffField();
        /// <summary>Everything that has come off an aircraft.</summary>
        public DebrisField Debris { get; } = new DebrisField();
        /// <summary>Smoke and light of the fight, or nothing when the aircraft carries no weapons.</summary>
        public CombatEffects Combat { get; set; }
        /// <summary>Left wingtip, right wingtip, contrail, what leaks where something broke off, a damaged engine.</summary>
        private const int OwnTrails = 5;
        public const int TrailCount = OwnTrails + CombatEffects.TrailCount;
        public const int MaxTrailVertices = 2 * (2 * VapourPoints + ContrailPoints + 2 * SmokePoints) + CombatEffects.MaxTrailVertices;

        public EffectsDirector()
        {
            Debris.Hit += ComeDown;
            _trailSources[0] = new Vec3d(-1.9, -4.6, 0);
            _trailSources[1] = new Vec3d(-1.9, 4.6, 0);
            _trailSources[2] = new Vec3d(-7, 0, -0.1);
            _tyres[0] = new Vec3d(3.4, 0, 1.8);
            _tyres[1] = new Vec3d(-0.5, -1.2, 1.8);
            _tyres[2] = new Vec3d(-0.5, 1.2, 1.8);
        }

        /// <summary>Takes the places where trails and smoke start from the model.</summary>
        public void Attach(RigDefinition rig)
        {
            _trailSources[0] = rig.Point("WingtipLeft");
            _trailSources[1] = rig.Point("WingtipRight");
            _trailSources[2] = rig.Point("NozzleExit");
            _tyres[0] = rig.Point("TyreNose");
            _tyres[1] = rig.Point("TyreLeft");
            _tyres[2] = rig.Point("TyreRight");
        }

        public void Clear()
        {
            Puffs.Clear();
            Debris.Clear();
            Combat?.Clear();
            foreach (RibbonTrail trail in _trails)
            {
                trail.Clear();
            }
        }

        public void Update(in EffectsFrame f, AirframeEffects strengths, IGroundModel ground, double dt)
        {
            for (int i = 0; i < 3; i++)
            {
                bool there = f.damage == null || i == 2 || f.damage.Has(i == 0 ? AirframePart.LeftTip : AirframePart.RightTip);
                double strength = f.crashed || !there ? 0 : i < 2 ? strengths.TipTrails : strengths.Contrail;
                _trails[i].Update(f.position + f.attitude.Rotate(_trailSources[i]), strength, f.wind, dt);
            }

            Wounds(f, dt);
            Debris.Update(ground, f.wind, dt);
            Burn(dt);
            Combat?.Update(f.wind, dt);

            if (!f.crashed && f.telemetry.weightOnWheels)
            {
                RollingWheels(f, strengths, dt);
            }

            Puffs.Update(f.wind, dt);
        }

        private static readonly AirframePart[] Leaking =
        {
            AirframePart.LeftWing, AirframePart.RightWing, AirframePart.LeftTip, AirframePart.RightTip,
        };

        // Fuel and smoke stream out where something is missing or full of holes.
        private void Wounds(in EffectsFrame f, double dt)
        {
            double leak = 0, smoke = 0;
            Vec3d where = _trailSources[2];
            if (f.damage != null && f.damage.Any && !f.crashed)
            {
                foreach (AirframePart part in Leaking)
                {
                    double open = f.damage.Config(part) == null ? 0 : f.damage.Has(part) ? 0.6 * (1 - f.damage.Health(part)) : 1;
                    if (open > leak)
                    {
                        leak = open;
                        where = f.damage.Config(part).from;
                    }
                }

                smoke = f.damage.Config(AirframePart.Engine) == null ? 0 : 1 - f.damage.Health(AirframePart.Engine);
            }

            _trails[3].Update(f.position + f.attitude.Rotate(where), 0.5 * leak, f.wind, dt);
            _trails[4].Update(f.position + f.attitude.Rotate(_trailSources[2]), 0.75 * SimMath.SmoothStep(0.05, 0.6, smoke), f.wind, dt);
        }

        // Burning pieces trail smoke while they fly and stand under a column of it when they lie still.
        private void Burn(double dt)
        {
            for (int i = 0; i < DebrisField.Capacity; i++)
            {
                ref readonly DebrisPiece piece = ref Debris[i];
                if (piece.id == 0 || piece.fire <= 0)
                {
                    _pieceClocks[i] = 0;
                    continue;
                }

                _pieceClocks[i] -= dt;
                if (_pieceClocks[i] > 0)
                {
                    continue;
                }

                bool main = (piece.parts & 1) != 0;
                double speed = piece.velocity.Magnitude, left = SimMath.Clamp01(piece.fire / (main ? WreckBurns : WingBurns));
                double size = (main ? 1 : 0.42) * (0.5 + 0.5 * left);
                _pieceClocks[i] = SimMath.Lerp(0.32 - 0.16 * left, 0.075, SimMath.SmoothStep(8, 60, speed)) * (main ? 1 : 1.7);
                Vec3d at = piece.centre + Puffs.Scatter(main ? 1.5 : 0.5);
                Puffs.Emit(PuffKind.Smoke, at, piece.velocity * 0.15 + new Vec3d(0, 0, -5) + Puffs.Scatter(1.5), size);
                if (left > 0.6 || speed > 20)
                {
                    Puffs.Emit(PuffKind.Fire, at, piece.velocity * 0.55 + new Vec3d(0, 0, -2) + Puffs.Scatter(1), 0.45 * size);
                }
            }
        }

        // A piece came down: dust or water, and sparks from the hard ones.
        private void ComeDown(DebrisHit hit)
        {
            double weight = SimMath.Clamp(Math.Sqrt(hit.massKg / Heavy), 0.12, 1), blow = SimMath.Clamp01(hit.closing / 30);
            Vec3d along = new Vec3d(hit.velocity.x, hit.velocity.y, 0) * 0.35;
            if (hit.water)
            {
                int drops = 5 + (int)(16 * weight);
                for (int i = 0; i < drops; i++)
                {
                    double height = (double)i / drops;
                    Vec3d thrown = along * (1 - 0.5 * height) + Puffs.Scatter(3.5);
                    thrown.z = -(3 + 15 * height * height * (0.4 + blow)) * (0.45 + 0.55 * weight);
                    Puffs.Emit(PuffKind.Splash, hit.position, thrown, 0.35 + 0.6 * weight);
                }

                return;
            }

            int puffs = 1 + (int)(5 * weight * (0.4 + blow));
            for (int i = 0; i < puffs; i++)
            {
                Vec3d thrown = along + Puffs.Scatter(3 + 5 * blow);
                thrown.z = -Math.Abs(thrown.z) * 0.8 - 1;
                Puffs.Emit(PuffKind.Dust, hit.position, thrown, 0.35 + 0.75 * weight);
                Puffs.Emit(PuffKind.Clod, hit.position, thrown * 1.4 + new Vec3d(0, 0, -4 * blow) + Puffs.Scatter(4), 0.5 + 0.6 * weight);
                Puffs.Emit(PuffKind.Spark, hit.position, hit.velocity * 0.5 + Puffs.Scatter(7) + new Vec3d(0, 0, -3), 1.2);
            }
        }

        /// <summary>Something was torn off: sparks, scraps and, from a wing, burning fuel.</summary>
        public void Tear(in Vec3d at, in Vec3d velocity, double massKg, bool fuel)
        {
            double size = SimMath.Clamp(Math.Sqrt(massKg / 700), 0.35, 1);
            for (int i = 0; i < 8 + (int)(10 * size); i++)
            {
                Puffs.Emit(PuffKind.Spark, at, velocity * 0.6 + Puffs.Scatter(12) + new Vec3d(0, 0, -2), 1.5);
                if (i % 3 == 0)
                {
                    Puffs.Emit(PuffKind.Clod, at, velocity * 0.7 + Puffs.Scatter(9), 0.4 + 0.4 * size);
                }
            }

            Puffs.Emit(PuffKind.Dust, at, velocity * 0.4 + Puffs.Scatter(3), 0.6 * size);
            for (int i = 0; fuel && i < 5; i++)
            {
                Puffs.Emit(PuffKind.Fire, at + Puffs.Scatter(0.8), velocity * 0.75 + Puffs.Scatter(6), 0.45);
                Puffs.Emit(PuffKind.Smoke, at + Puffs.Scatter(1), velocity * 0.6 + Puffs.Scatter(5), 0.3);
            }
        }

        private void RollingWheels(in EffectsFrame f, AirframeEffects strengths, double dt)
        {
            double speed = f.telemetry.groundSpeedKnots;
            double spray = f.wetness * SimMath.SmoothStep(35, 110, speed);
            double rate = Math.Max(strengths.TyreSmoke * 55, spray * 40);
            if (rate < 1)
            {
                return;
            }

            _tyreClock += dt * rate;
            while (_tyreClock > 1)
            {
                _tyreClock -= 1;
                bool smoke = strengths.TyreSmoke > spray;
                for (int i = smoke ? 1 : 0; i < 3; i++)
                {
                    Vec3d at = f.position + f.attitude.Rotate(_tyres[i]);
                    at.z = Math.Min(at.z, -f.groundHeight - 0.2);
                    Vec3d thrown = f.velocity * (smoke ? 0.18 : 0.45) + Puffs.Scatter(1.2);
                    thrown.z = -Math.Abs(thrown.z) - (smoke ? 0.4 : 3.5);
                    Puffs.Emit(smoke ? PuffKind.TyreSmoke : PuffKind.Spray, at, thrown, 0.6 + 0.5 * Math.Max(strengths.TyreSmoke, spray));
                }
            }
        }

        public void Scrape(in Vec3d at, in Vec3d velocity, double strength)
        {
            for (int i = 0; i < 6; i++)
            {
                Puffs.Emit(PuffKind.Spark, at, velocity * 0.55 + Puffs.Scatter(5) + new Vec3d(0, 0, -2.5));
            }

            Puffs.Emit(PuffKind.Dust, at, velocity * 0.2, SimMath.Clamp(0.4 + strength * 0.1, 0.4, 1));
        }

        /// <summary>The end of an aircraft at speed: a ball of fire, or a column of water.</summary>
        public void Crash(in Vec3d at, in Vec3d velocity, double groundHeight, bool water)
        {
            Vec3d along = velocity * 0.22;
            along.z = -Math.Abs(along.z) * 0.3;
            Vec3d centre = at;
            centre.z = Math.Min(centre.z, -groundHeight - 1);
            if (water)
            {
                Splash(centre, along);
                return;
            }

            for (int i = 0; i < 26; i++)
            {
                Vec3d burst = along + Puffs.Scatter(16);
                burst.z = -Math.Abs(burst.z) * 1.1;
                Puffs.Emit(PuffKind.Fire, centre + Puffs.Scatter(3), burst, 1.1);
                if (i % 2 == 0)
                {
                    Puffs.Emit(PuffKind.Smoke, centre + Puffs.Scatter(4), burst * 0.6, 0.8);
                }
            }

            for (int i = 0; i < 36; i++)
            {
                Puffs.Emit(PuffKind.Spark, centre, along + Puffs.Scatter(34) + new Vec3d(0, 0, -12), 2.2);
                Puffs.Emit(PuffKind.Clod, centre + Puffs.Scatter(2), along + Puffs.Scatter(20) + new Vec3d(0, 0, -16), 0.7 + 1.2 * (i % 5) / 4);
            }

            for (int i = 0; i < 10; i++)
            {
                Vec3d skirt = along * 0.8 + Puffs.Scatter(15);
                skirt.z = -1 - 0.2 * Math.Abs(skirt.z);
                Puffs.Emit(PuffKind.Dust, centre, skirt, 1.7);
            }
        }

        // A column of water in the middle, a low ring around it and mist that stays longest.
        private void Splash(in Vec3d centre, in Vec3d along)
        {
            for (int i = 0; i < 46; i++)
            {
                double height = i / 45.0;
                Vec3d burst = along * (0.7 - 0.5 * height) + Puffs.Scatter(6 - 3 * height);
                burst.z = -(5 + 27 * height * height) + burst.z * 0.4;
                Puffs.Emit(PuffKind.Splash, centre + Puffs.Scatter(3), burst, 1.25 - 0.55 * height);
            }

            for (int i = 0; i < 20; i++)
            {
                double angle = i * Math.PI / 10;
                Vec3d outward = new Vec3d(Math.Cos(angle), Math.Sin(angle), 0) * 13 + along * 0.4 + Puffs.Scatter(2.5);
                outward.z = -4.5 - Math.Abs(outward.z);
                Puffs.Emit(PuffKind.Splash, centre, outward, 0.85);
                if (i % 2 == 0)
                {
                    Puffs.Emit(PuffKind.Spray, centre, outward * 0.8, 2.1);
                }
            }
        }

        /// <summary>
        /// Writes all trails into one array. <paramref name="counts"/> receives the vertices of each strip, which follow one another.
        /// </summary>
        public int WriteTrails(RibbonVertex[] target, int[] counts, in Vec3d origin, in Vec3d camera)
        {
            int total = 0;
            for (int i = 0; i < _trails.Length; i++)
            {
                counts[i] = _trails[i].Write(target, total, origin, camera);
                total += counts[i];
            }

            if (Combat != null)
            {
                return total + Combat.Write(target, total, counts, OwnTrails, origin, camera);
            }

            Array.Clear(counts, OwnTrails, CombatEffects.TrailCount);
            return total;
        }
    }
}
