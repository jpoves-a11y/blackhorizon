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
        public bool crashed;
        /// <summary>Height of the ground under the aircraft, metres above the sea.</summary>
        public double groundHeight;
    }

    /// <summary>
    /// Turns what happens to the aircraft into smoke, spray, fire and vapour trails that stay behind in the world.
    /// </summary>
    public sealed class EffectsDirector
    {
        private const double ColumnSeconds = 40;

        private readonly RibbonTrail[] _trails =
        {
            new RibbonTrail(90, 5, 1.5, 0.10, 0.9),
            new RibbonTrail(90, 5, 1.5, 0.10, 0.9),
            new RibbonTrail(170, 30, 26, 1.4, 26),
        };

        private readonly Vec3d[] _trailSources = new Vec3d[3];
        private readonly Vec3d[] _tyres = new Vec3d[3];
        private double _tyreClock;
        private double _columnClock;
        private double _columnAge = ColumnSeconds;
        private Vec3d _column;

        public PuffField Puffs { get; } = new PuffField();
        /// <summary>Left wingtip, right wingtip, engine.</summary>
        public const int TrailCount = 3;
        public const int MaxTrailVertices = 2 * (90 + 90 + 170);

        public EffectsDirector()
        {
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
            foreach (RibbonTrail trail in _trails)
            {
                trail.Clear();
            }

            _columnAge = ColumnSeconds;
        }

        public void Update(in EffectsFrame f, AirframeEffects strengths, double dt)
        {
            for (int i = 0; i < 3; i++)
            {
                double strength = f.crashed ? 0 : i < 2 ? strengths.TipTrails : strengths.Contrail;
                _trails[i].Update(f.position + f.attitude.Rotate(_trailSources[i]), strength, f.wind, dt);
            }

            if (!f.crashed && f.telemetry.weightOnWheels)
            {
                RollingWheels(f, strengths, dt);
            }

            if (_columnAge < ColumnSeconds)
            {
                _columnAge += dt;
                _columnClock -= dt;
                if (_columnClock <= 0)
                {
                    _columnClock = 0.16 + 0.004 * _columnAge;
                    Puffs.Emit(PuffKind.Smoke, _column + Puffs.Scatter(1.5), new Vec3d(0, 0, -5) + Puffs.Scatter(1.5),
                        1 - 0.5 * _columnAge / ColumnSeconds);
                    if (_columnAge < 14)
                    {
                        Puffs.Emit(PuffKind.Fire, _column + Puffs.Scatter(2), new Vec3d(0, 0, -2) + Puffs.Scatter(1), 0.45);
                    }
                }
            }

            Puffs.Update(f.wind, dt);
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

        public void Crash(in Vec3d at, in Vec3d velocity, double groundHeight, bool water)
        {
            Vec3d along = velocity * 0.22;
            along.z = -Math.Abs(along.z) * 0.3;
            Vec3d centre = at;
            centre.z = Math.Min(centre.z, -groundHeight - 1);
            if (water)
            {
                Splash(centre, along);
                _columnAge = ColumnSeconds;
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

            for (int i = 0; i < 24; i++)
            {
                Puffs.Emit(PuffKind.Spark, centre, along + Puffs.Scatter(34) + new Vec3d(0, 0, -12), 2.2);
            }

            _column = centre;
            _columnAge = 0;
            _columnClock = 0.4;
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

            return total;
        }
    }
}
