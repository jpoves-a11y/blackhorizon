using System;
using BlackHorizon.FlightPhysics;

namespace BlackHorizon.World
{
    /// <summary>
    /// The first region of Asteria, about 50 km across: the headland with the air station, a bay that
    /// narrows into a fjord, the Varr foothills behind and the nearest of the Lantern Isles offshore.
    ///
    /// The region is a function of position, not a stored height map. Physics, meshes, scenery and baked
    /// textures all evaluate this same function. Coordinates are metres north and east of the runway centre.
    /// </summary>
    public sealed class CalderCoast
    {
        public const double SeaLevel = 0;
        /// <summary>Half the width of the square that contains all land.</summary>
        public const double Extent = 32768;

        private const uint Seed = 20340303;

        // Coastline: east coordinate (km) of the shore for each north coordinate (km).
        private static readonly double[] CoastNorth =
            { -30, -25, -21, -17, -13, -9, -6, -3.6, -1.6, 0.4, 2.0, 3.2, 4.6, 6.4, 8.4, 10.6, 13, 17, 21, 26, 31 };
        private static readonly double[] CoastEast =
            { 14, 8.5, 5.2, 3.2, 3.7, 2.4, 0.5, -1.6, -2.7, -2.95, -2.5, -0.9, 1.6, 2.5, 1.7, -0.6, -2.6, -3.3, -1.4, 3.2, 10 };

        // Centreline of the fjord with its half width, km.
        private static readonly double[] FjordEast = { 0.6, 3.6, 6.2, 8.6, 10.3, 12.4, 15.0, 17.2 };
        private static readonly double[] FjordNorth = { 8.0, 8.5, 7.5, 8.3, 10.6, 11.9, 11.2, 12.6 };
        private static readonly double[] FjordHalf = { 0.85, 0.55, 0.42, 0.36, 0.40, 0.34, 0.28, 0.16 };

        // East, north, radius along, radius across (km), orientation (degrees), peak (m).
        private static readonly double[,] Islands =
        {
            { -8.6, 2.6, 1.45, 0.75, 35, 150 },
            { -12.8, 6.2, 2.10, 1.05, -20, 265 },
            { -11.2, -4.8, 1.60, 0.90, 70, 180 },
            { -17.4, 0.8, 2.60, 1.35, 15, 340 },
            { -6.4, -9.6, 0.85, 0.55, -40, 85 },
            { -20.6, 9.8, 1.50, 1.10, 50, 210 },
            { -5.8, 13.6, 0.70, 0.45, 10, 70 },
        };

        /// <summary>Terrain height above sea level in metres. Negative under water.</summary>
        public double Height(double north, double east)
        {
            double n = north * 0.001, e = east * 0.001, nearField = FieldDistance(north, east);
            double inland = Inland(e, n, nearField, out double we, out double wn, out double shore, out double fjord);
            double land = double.MinValue;
            if (inland > 0)
            {
                land = Mainland(e, n, we, wn, shore, fjord, inland, nearField);
            }

            double islandShore = -10, island = double.MinValue;
            if (e < 0)
            {
                island = IslandHeight(e, n, out islandShore);
            }

            double height = Math.Max(land, island);
            double best = Math.Max(inland, islandShore);
            if (best < 0)
            {
                height = -46 * SimMath.SmoothStep(0, 2.2, -best) - 150 * Math.Min(-best, 0.03);
            }

            return height;
        }

        /// <summary>
        /// How far inland a place lies, metres, or below zero how far out at sea. Right only near a shore, but much cheaper than
        /// <see cref="Height"/>: enough for a map.
        /// </summary>
        public double Shore(double north, double east)
        {
            double n = north * 0.001, e = east * 0.001, island = -10;
            double inland = Inland(e, n, FieldDistance(north, east), out _, out _, out _, out _);
            if (e < 0)
            {
                IslandHeight(e, n, out island);
            }

            return 1000 * Math.Max(inland, island);
        }

        // Kilometres from the shore of the mainland, and everything that leads there: the bent coordinates, and the two shores by themselves.
        private static double Inland(double e, double n, double nearField, out double we, out double wn, out double shore, out double fjord)
        {
            // Bend the coordinates a little so that no hand-placed shape stays recognisable.
            double bendE = 0.42 * Noise.Fractal(e * 0.42 + 7.1, n * 0.42 - 3.3, Seed + 1, 3);
            double bendN = 0.42 * Noise.Fractal(e * 0.42 - 5.7, n * 0.42 + 9.2, Seed + 2, 3);
            double bend = SimMath.SmoothStep(300, 2500, nearField);
            we = e + bendE * bend;
            wn = n + bendN * bend;

            shore = MainlandShore(we, wn);
            fjord = FjordShore(we, wn);
            double inland = Math.Min(shore, fjord);
            // Coves and headlands, down to about 60 m.
            inland += bend * (0.34 * Noise.Fractal(0.8 * e + 0.6 * n, 0.8 * n - 0.6 * e, Seed + 3, 3)
                + 0.045 * Noise.Fractal(e * 4.3, n * 4.3, Seed + 4, 2));
            return inland;
        }

        /// <summary>Distance in metres outside the flat plate of the airfield, 0 on it.</summary>
        public static double FieldDistance(double north, double east)
        {
            double de = Math.Max(Math.Abs(east) - AirfieldLayout.PlateEast, 0);
            double dn = Math.Max(Math.Max(north - AirfieldLayout.PlateNorth, AirfieldLayout.PlateSouth - north), 0);
            return Math.Sqrt(de * de + dn * dn);
        }

        private static double MainlandShore(double e, double n)
        {
            double coast = Interpolate(CoastNorth, CoastEast, n);
            // Horizontal distance overstates the real one where the shore runs diagonally.
            double slope = (Interpolate(CoastNorth, CoastEast, n + 0.3) - Interpolate(CoastNorth, CoastEast, n - 0.3)) / 0.6;
            double d = (e - coast) / Math.Sqrt(1 + slope * slope);
            // The region ends in open sea on every side.
            double re = (e - 7) / 21, rn = (n - 1) / 27;
            double edge = (1 - Math.Sqrt(re * re + rn * rn)) * 21;
            return Math.Min(d, edge);
        }

        private static double FjordShore(double e, double n)
        {
            double best = 100;
            if (e < -2 || e > 20 || n < 4 || n > 16)
            {
                return best;
            }

            for (int i = 0; i + 1 < FjordEast.Length; i++)
            {
                double ax = FjordEast[i], ay = FjordNorth[i];
                double bx = FjordEast[i + 1] - ax, by = FjordNorth[i + 1] - ay;
                double t = SimMath.Clamp01(((e - ax) * bx + (n - ay) * by) / (bx * bx + by * by));
                double dx = e - ax - bx * t, dy = n - ay - by * t;
                double half = SimMath.Lerp(FjordHalf[i], FjordHalf[i + 1], t);
                best = Math.Min(best, Math.Sqrt(dx * dx + dy * dy) - half);
            }

            return best;
        }

        private static double Mainland(double e, double n, double we, double wn, double shore, double fjord,
            double inland, double nearField)
        {
            // Rolling farmland.
            double rolling = Noise.Fractal(0.42 * e + 0.31 * n, 0.42 * n - 0.31 * e, Seed + 10, 4);
            double broad = Noise.Fractal(e * 0.17 + 1.3, n * 0.17 + 5.1, Seed + 12, 2);
            double plain = 62 + 78 * rolling * (0.6 + 0.6 * broad) + 60 * broad
                + 7 * Noise.Fractal(e * 2.3, n * 2.3, Seed + 11, 3);
            plain = 10 + 0.5 * (plain + Math.Sqrt(plain * plain + 400));
            double flat = 1 - SimMath.SmoothStep(60, 1500, nearField);
            plain = SimMath.Lerp(plain, AirfieldLayout.Elevation, flat);

            // The massif north-east of the base, the lower hills south-east, and a ridge far inland. The
            // vale between them is the approach corridor of runway 27.
            double north = Blob(we, wn, 13.6, 14.6, 13.0, 11.2);
            double south = Blob(we, wn, 13.4, -12.8, 11.0, 9.4);
            double inner = Blob(we, wn, 23.0, 2.5, 6.0, 10.0);
            double vale = SimMath.SmoothStep(2.2, 5.4, Math.Abs(n - 0.2)) + SimMath.SmoothStep(15, 20, e);
            vale = Math.Min(1, vale);
            double mountains = 0;
            double mask = Math.Max(north, Math.Max(0.60 * south, 0.52 * inner)) * vale;
            if (mask > 0.001)
            {
                double profile = Noise.Mountain(0.20 * we + 0.13 * wn + 4.2, 0.20 * wn - 0.13 * we + 1.7, Seed + 20, 7);
                mountains = 5200 * mask * SimMath.Clamp(profile - 0.12, 0, 1);
            }

            // Fjord walls start at the water, ordinary coasts leave room for a shore.
            double toSea = SimMath.SmoothStep(0.02, 1.7, shore);
            double toFjord = SimMath.SmoothStep(-0.02, 0.95, fjord);
            double height = plain + mountains * toSea * toFjord;

            double cliff = SimMath.Clamp01(0.55 + 1.3 * Noise.Fractal(e * 0.33 + 2.0, n * 0.33, Seed + 30, 2));
            cliff = Math.Max(cliff, 0.9 * (1 - SimMath.SmoothStep(700, 2300, nearField)));
            cliff = Math.Max(cliff, 1 - SimMath.SmoothStep(0.05, 0.5, fjord));
            double width = SimMath.Lerp(0.85, 0.055, cliff);
            double rise = SimMath.Clamp01(inland / width);
            // Beaches are concave, cliffs convex.
            double profileShape = SimMath.Lerp(rise * rise * (3 - 2 * rise) * (0.35 + 0.65 * rise), Math.Sqrt(rise), cliff);
            return Math.Min(height, ApproachSurface(n * 1000, e * 1000)) * profileShape;
        }

        /// <summary>
        /// Height the ground may not exceed near the approach paths. It climbs at 1.6 % from the ends of the plate,
        /// well below the 5.2 % of a three-degree glide path, and gives way to the natural terrain at the sides.
        /// </summary>
        private static double ApproachSurface(double north, double east)
        {
            double beyond = Math.Abs(east) - AirfieldLayout.PlateEast;
            if (beyond <= 0 || beyond > 9000)
            {
                return double.MaxValue;
            }

            double side = Math.Max(0, Math.Abs(north) - 220 - 0.10 * beyond);
            return AirfieldLayout.Elevation + 0.016 * beyond + 0.10 * side + 0.0006 * side * side;
        }

        private static double IslandHeight(double e, double n, out double shore)
        {
            shore = -10;
            double height = double.MinValue;
            double ragged = 0.16 * Noise.Fractal(e * 1.7, n * 1.7, Seed + 40, 4);
            for (int i = 0; i < Islands.GetLength(0); i++)
            {
                double de = e - Islands[i, 0], dn = n - Islands[i, 1];
                double a = Islands[i, 2], b = Islands[i, 3];
                double angle = Islands[i, 4] * SimMath.Deg2Rad;
                double s = Math.Sin(angle), o = Math.Cos(angle);
                double u = (de * o + dn * s) / a, v = (-de * s + dn * o) / b;
                double r = Math.Sqrt(u * u + v * v);
                double d = (1 - r) * b + ragged * b;
                shore = Math.Max(shore, d);
                if (d <= 0)
                {
                    continue;
                }

                double crest = Noise.Mountain(e * 0.8 + i * 3.1, n * 0.8, Seed + 50, 5);
                double body = Islands[i, 5] * SimMath.SmoothStep(0, 0.9 * b, d) * (0.35 + 1.5 * crest);
                double lip = 14 * Math.Min(1, d / 0.05);
                height = Math.Max(height, lip + body);
            }

            return height;
        }

        /// <summary>Smooth bump, 1 at the centre and 0 outside the ellipse.</summary>
        private static double Blob(double e, double n, double ce, double cn, double re, double rn)
        {
            double x = (e - ce) / re, y = (n - cn) / rn;
            double r = x * x + y * y;
            return r >= 1 ? 0 : (1 - r) * (1 - r) * (1 + 1.2 * r);
        }

        private static double Interpolate(double[] xs, double[] ys, double x)
        {
            int last = xs.Length - 1;
            if (x <= xs[0])
            {
                return ys[0];
            }

            if (x >= xs[last])
            {
                return ys[last];
            }

            int i = 0;
            while (x > xs[i + 1])
            {
                i++;
            }

            // Cubic through the points with finite-difference tangents.
            double h = xs[i + 1] - xs[i], t = (x - xs[i]) / h;
            double m0 = i > 0 ? (ys[i + 1] - ys[i - 1]) / (xs[i + 1] - xs[i - 1]) : (ys[i + 1] - ys[i]) / h;
            double m1 = i + 2 <= last ? (ys[i + 2] - ys[i]) / (xs[i + 2] - xs[i]) : (ys[i + 1] - ys[i]) / h;
            double t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * ys[i] + (t3 - 2 * t2 + t) * h * m0 + (-2 * t3 + 3 * t2) * ys[i + 1] + (t3 - t2) * h * m1;
        }

        /// <summary>Unit normal in north-east-down axes, measured over the given distance.</summary>
        public Vec3d Normal(double north, double east, double span)
        {
            double dn = Height(north + span, east) - Height(north - span, east);
            double de = Height(north, east + span) - Height(north, east - span);
            return new Vec3d(-dn / (2 * span), -de / (2 * span), -1).Normalized;
        }

        /// <summary>0..1 share of the ground covered by trees.</summary>
        public double Forest(double north, double east, double height, double slope)
        {
            if (height < 6 || height > 980 || slope > 0.95)
            {
                return 0;
            }

            double field = SimMath.SmoothStep(150, 900, FieldDistance(north, east));
            // Keep the approach paths open.
            double corridor = 1 - (1 - SimMath.SmoothStep(180, 420, Math.Abs(north))) * (1 - SimMath.SmoothStep(4500, 7000, Math.Abs(east)));
            if (field * corridor <= 0)
            {
                return 0;
            }

            double n = north * 0.001, e = east * 0.001;
            double wx = e + 0.5 * Noise.Value(e * 0.8, n * 0.8, Seed + 62), wy = n + 0.5 * Noise.Value(e * 0.8 + 9, n * 0.8, Seed + 63);
            double patches = Noise.Fractal(0.62 * wx + 0.5 * wy + 3, 0.62 * wy - 0.5 * wx, Seed + 60, 6);
            double upland = SimMath.SmoothStep(90, 320, height);
            double cover = SimMath.SmoothStep(0.10 - 0.42 * upland, 0.26 - 0.36 * upland, patches);
            cover *= 1 - SimMath.SmoothStep(700, 980, height + 120 * patches);
            cover *= 1 - SimMath.SmoothStep(0.55, 0.95, slope);
            cover *= SimMath.SmoothStep(6, 16, height);
            return cover * field * corridor;
        }

        public SurfaceKind Surface(double height, double slope)
        {
            if (height <= SeaLevel)
            {
                return SurfaceKind.Water;
            }

            if (slope > 0.62)
            {
                return SurfaceKind.Rock;
            }

            return height < 3.2 ? SurfaceKind.Sand : SurfaceKind.Grass;
        }
    }
}
