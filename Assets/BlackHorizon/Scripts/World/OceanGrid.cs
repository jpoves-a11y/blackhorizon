using System;

namespace BlackHorizon.World
{
    /// <summary>
    /// A disc of water centred on the viewer: rings that grow with distance, so waves near the camera get
    /// enough vertices and the last ring lies beyond the horizon. Clockwise seen from above in a left-handed system.
    /// </summary>
    public static class OceanGrid
    {
        public const int Spokes = 96;
        public const int Rings = 72;
        private const double InnerRadius = 3;
        public const double OuterRadius = 90000;

        public static void Build(out float[] positions, out int[] indices)
        {
            positions = new float[(Spokes * Rings + 1) * 3];
            indices = new int[Spokes * 3 + (Rings - 1) * Spokes * 6];
            int v = 3, k = 0;
            for (int ring = 0; ring < Rings; ring++)
            {
                double radius = InnerRadius * Math.Pow(OuterRadius / InnerRadius, ring / (double)(Rings - 1));
                for (int s = 0; s < Spokes; s++)
                {
                    double angle = 2 * Math.PI * (s + 0.5 * (ring & 1)) / Spokes;
                    positions[v++] = (float)(radius * Math.Sin(angle));
                    positions[v++] = 0;
                    positions[v++] = (float)(radius * Math.Cos(angle));
                }
            }

            for (int s = 0; s < Spokes; s++)
            {
                indices[k++] = 0;
                indices[k++] = 1 + s;
                indices[k++] = 1 + (s + 1) % Spokes;
            }

            for (int ring = 1; ring < Rings; ring++)
            {
                int inner = 1 + (ring - 1) * Spokes, outer = inner + Spokes;
                for (int s = 0; s < Spokes; s++)
                {
                    int next = (s + 1) % Spokes;
                    // Odd rings are turned by half a step, which decides where the diagonal goes.
                    int a = inner + s, b = inner + next, c = outer + s, d = outer + next;
                    bool turned = (ring & 1) == 1;
                    indices[k++] = a;
                    indices[k++] = c;
                    indices[k++] = turned ? b : d;
                    indices[k++] = turned ? b : a;
                    indices[k++] = turned ? c : d;
                    indices[k++] = turned ? d : b;
                }
            }
        }
    }
}
