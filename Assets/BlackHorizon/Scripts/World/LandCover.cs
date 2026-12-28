using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>What covers a spot of ground, each 0..1.</summary>
    public struct GroundCover
    {
        /// <summary>Trees and hedgerows.</summary>
        public double forest;
        /// <summary>0 outside farmland, otherwise 0.2..1: the crop of the field.</summary>
        public double field;
        public double road;
    }

    /// <summary>
    /// Farmland, hedges and roads of the Calder Coast. Only the look of the ground depends on this, so it is
    /// evaluated once, when the region maps are baked, and never during the game.
    /// </summary>
    public sealed class LandCover
    {
        private const uint Seed = 90210;
        /// <summary>Metres covered by the region maps, centred on the runway.</summary>
        public const double MapSize = 2 * CalderCoast.Extent;
        /// <summary>The maps store heights from this level upwards, for shallows and surf.</summary>
        public const double DepthFloor = -24;
        public const double DepthRange = 32;

        // East, north in km. The first road leaves the gate of the air station.
        private static readonly double[][] Roads =
        {
            new[] { 0.30, 0.62, 0.55, 1.5, 1.35, 2.5, 2.10, 3.4, 2.85, 4.25, 4.10, 4.40, 5.60, 3.70, 6.70, 2.55, 7.60, 1.90 },
            new[] { 2.10, 3.4, 3.30, 2.2, 4.00, 0.90, 4.40, -0.70, 5.20, -2.30, 4.90, -3.80, 4.10, -5.20, 3.40, -6.40 },
            new[] { 7.60, 1.90, 9.40, 1.20, 11.6, 0.60, 14.0, 0.20, 16.8, 0.50 },
            new[] { 5.20, -2.30, 6.90, -2.60, 8.80, -1.60, 10.4, -0.40, 11.6, 0.60 },
        };

        private readonly CalderCoast _terrain;

        public LandCover(CalderCoast terrain)
        {
            _terrain = terrain;
        }

        public GroundCover Sample(double north, double east, double height, double slope)
        {
            var cover = new GroundCover { forest = _terrain.Forest(north, east, height, slope) };
            if (height < 3)
            {
                return cover;
            }

            cover.road = Road(north, east);
            double n = north * 0.001, e = east * 0.001;
            double open = (1 - SimMath.SmoothStep(110, 210, height)) * SimMath.SmoothStep(9, 16, height) * (1 - SimMath.SmoothStep(0.16, 0.30, slope));
            open *= 1 - SimMath.SmoothStep(0.10, 0.45, cover.forest);
            open *= SimMath.SmoothStep(-0.34, -0.16, Noise.Fractal(e * 0.45 + 3.7, n * 0.45, Seed, 3));
            open *= SimMath.SmoothStep(40, 90, CalderCoast.FieldDistance(north, east));
            if (open < 0.5)
            {
                return cover;
            }

            double tone = Parcel(e, n, out double edge, out double hedge);
            cover.field = 0.2 + 0.8 * tone;
            // Hedgerows are broken by gates and gaps.
            double gap = Noise.Value(e * 9, n * 9, Seed + 4);
            cover.forest = Math.Max(cover.forest, hedge * (1 - SimMath.SmoothStep(5, 15, edge)) * SimMath.SmoothStep(-0.75, -0.45, gap));
            cover.field *= 1 - cover.road;
            cover.forest *= 1 - cover.road;
            return cover;
        }

        /// <summary>Irregular four- to six-sided parcels. Returns the crop, 0..1, and the distance to the boundary in metres.</summary>
        private static double Parcel(double e, double n, out double edge, out double hedge)
        {
            // The lie of the fields follows the land, so it drifts slowly from place to place.
            double bendE = 0.11 * Noise.Value(e * 1.1, n * 1.1, Seed + 1), bendN = 0.11 * Noise.Value(e * 1.1 + 5, n * 1.1 + 9, Seed + 2);
            const double Width = 0.300, Depth = 0.185;
            double u = (0.88 * (e + bendE) + 0.47 * (n + bendN)) / Width, v = (0.88 * (n + bendN) - 0.47 * (e + bendE)) / Depth;
            int cu = (int)Math.Floor(u), cv = (int)Math.Floor(v);
            double best = 1e9, second = 1e9;
            int bestU = 0, bestV = 0;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    int x = cu + i, y = cv + j;
                    double du = (x + 0.5 + 0.62 * (Noise.Cell(x, y, Seed + 5) - 0.5) - u) * Width;
                    double dv = (y + 0.5 + 0.62 * (Noise.Cell(x, y, Seed + 6) - 0.5) - v) * Depth;
                    double d = Math.Sqrt(du * du + dv * dv);
                    if (d < best)
                    {
                        second = best;
                        best = d;
                        bestU = x;
                        bestV = y;
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }

            edge = (second - best) * 500;
            hedge = 0.55 + 0.45 * Noise.Cell(bestU, bestV, Seed + 8);
            return Noise.Cell(bestU, bestV, Seed + 7);
        }

        /// <summary>Share of a map texel covered by a seven-metre road.</summary>
        private static double Road(double north, double east)
        {
            double e = east * 0.001, n = north * 0.001;
            if (e < 0 || e > 17.5 || n < -7 || n > 5)
            {
                return 0;
            }

            double we = e + 0.05 * Noise.Value(e * 2.1, n * 2.1, Seed + 9), wn = n + 0.05 * Noise.Value(e * 2.1 + 4, n * 2.1, Seed + 10);
            double best = 1;
            foreach (double[] road in Roads)
            {
                int points = road.Length / 2;
                for (int i = 0; i + 1 < points; i++)
                {
                    best = Math.Min(best, CurveDistance(road, i, points, we, wn));
                }
            }

            return 0.75 * (1 - SimMath.SmoothStep(2, 11, best * 1000));
        }

        // Distance to one piece of a smooth curve through the points, walked in short chords.
        private static double CurveDistance(double[] p, int i, int points, double x, double y)
        {
            int a = Math.Max(i - 1, 0), b = i, c = i + 1, d = Math.Min(i + 2, points - 1);
            double margin = 0.5;
            if (x < Math.Min(p[2 * b], p[2 * c]) - margin || x > Math.Max(p[2 * b], p[2 * c]) + margin
                || y < Math.Min(p[2 * b + 1], p[2 * c + 1]) - margin || y > Math.Max(p[2 * b + 1], p[2 * c + 1]) + margin)
            {
                return 1;
            }

            const int Steps = 10;
            double best = 1, lastX = p[2 * b], lastY = p[2 * b + 1];
            for (int k = 1; k <= Steps; k++)
            {
                double t = (double)k / Steps, t2 = t * t, t3 = t2 * t;
                double w0 = -0.5 * t3 + t2 - 0.5 * t, w1 = 1.5 * t3 - 2.5 * t2 + 1, w2 = -1.5 * t3 + 2 * t2 + 0.5 * t, w3 = 0.5 * (t3 - t2);
                double nx = w0 * p[2 * a] + w1 * p[2 * b] + w2 * p[2 * c] + w3 * p[2 * d];
                double ny = w0 * p[2 * a + 1] + w1 * p[2 * b + 1] + w2 * p[2 * c + 1] + w3 * p[2 * d + 1];
                double vx = nx - lastX, vy = ny - lastY;
                double s = SimMath.Clamp01(((x - lastX) * vx + (y - lastY) * vy) / Math.Max(1e-12, vx * vx + vy * vy));
                double dx = x - lastX - s * vx, dy = y - lastY - s * vy;
                best = Math.Min(best, Math.Sqrt(dx * dx + dy * dy));
                lastX = nx;
                lastY = ny;
            }

            return best;
        }
    }
}
