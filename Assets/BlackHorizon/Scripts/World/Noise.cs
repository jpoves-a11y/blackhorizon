using System;

namespace BlackHorizon.World
{
    /// <summary>Deterministic lattice noise with analytic derivatives. Same result on every platform.</summary>
    public static class Noise
    {
        private static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = seed + (uint)x * 0x8DA6B343u + (uint)y * 0xD8163841u;
                h ^= h >> 13;
                h *= 0x5BD1E995u;
                h ^= h >> 15;
                h *= 0x27D4EB2Du;
                return h ^ (h >> 16);
            }
        }

        /// <summary>Uniform 0..1 for an integer cell.</summary>
        public static double Cell(int x, int y, uint seed) => Hash(x, y, seed) * (1.0 / 4294967296.0);

        /// <summary>Smooth value noise, -1..1, with its gradient per unit of x and y.</summary>
        public static double Value(double x, double y, uint seed, out double dx, out double dy)
        {
            double fx = Math.Floor(x), fy = Math.Floor(y);
            int ix = (int)fx, iy = (int)fy;
            double u = x - fx, v = y - fy;
            double a = Cell(ix, iy, seed), b = Cell(ix + 1, iy, seed);
            double c = Cell(ix, iy + 1, seed), d = Cell(ix + 1, iy + 1, seed);

            double su = u * u * u * (u * (u * 6 - 15) + 10), sv = v * v * v * (v * (v * 6 - 15) + 10);
            double du = 30 * u * u * (u * (u - 2) + 1), dv = 30 * v * v * (v * (v - 2) + 1);
            double k1 = b - a, k2 = c - a, k3 = a - b - c + d;
            dx = 2 * du * (k1 + k3 * sv);
            dy = 2 * dv * (k2 + k3 * su);
            return 2 * (a + k1 * su + k2 * sv + k3 * su * sv) - 1;
        }

        public static double Value(double x, double y, uint seed) => Value(x, y, seed, out _, out _);

        /// <summary>Plain fractal sum, about -1..1.</summary>
        public static double Fractal(double x, double y, uint seed, int octaves)
        {
            double sum = 0, amplitude = 0.5, total = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * Value(x, y, seed + (uint)i * 101u);
                total += amplitude;
                amplitude *= 0.5;
                // Rotating between octaves hides the lattice.
                double t = 1.6 * x + 1.2 * y;
                y = -1.2 * x + 1.6 * y;
                x = t;
            }

            return sum / total;
        }

        /// <summary>
        /// Mountain profile 0..1. Detail is suppressed where the accumulated slope is already steep, which
        /// leaves ridges sharp and valleys smooth, much like erosion does.
        /// </summary>
        public static double Mountain(double x, double y, uint seed, int octaves)
        {
            double sum = 0, amplitude = 0.5, slopeX = 0, slopeY = 0;
            for (int i = 0; i < octaves; i++)
            {
                double n = Value(x, y, seed + (uint)i * 131u, out double dx, out double dy);
                slopeX += dx * 0.5;
                slopeY += dy * 0.5;
                double ridge = 1 - Math.Abs(n);
                sum += amplitude * (0.35 * (n * 0.5 + 0.5) + 0.65 * ridge * ridge) / (1 + slopeX * slopeX + slopeY * slopeY);
                amplitude *= 0.5;
                double t = 1.6 * x + 1.2 * y;
                y = -1.2 * x + 1.6 * y;
                x = t;
            }

            return sum;
        }
    }
}
