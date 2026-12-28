using System;

namespace BlackHorizon.FlightPhysics
{
    /// <summary>Piecewise-linear table, clamped at both ends. Breakpoints must ascend.</summary>
    [Serializable]
    public sealed class Table1D
    {
        public double[] x;
        public double[] v;

        public Table1D() { }

        public Table1D(double[] x, double[] v)
        {
            this.x = x;
            this.v = v;
        }

        public double Evaluate(double at)
        {
            int i = LookupTable.Locate(x, at, out double t);
            return t <= 0 ? v[i] : v[i] + (v[i + 1] - v[i]) * t;
        }

        public string Validate(string name) => LookupTable.ValidateAxis(x, name + ".x")
            ?? (v == null || v.Length != x.Length ? $"{name}: value count does not match breakpoints" : null);
    }

    public static class LookupTable
    {
        /// <summary>
        /// Finds the cell containing <paramref name="at"/>. t is 0 when clamped to an end, so the
        /// caller may skip reading element i + 1.
        /// </summary>
        public static int Locate(double[] axis, double at, out double t)
        {
            int last = axis.Length - 1;
            // Negated comparison so NaN clamps to the first entry instead of running off the end.
            if (!(at > axis[0]))
            {
                t = 0;
                return 0;
            }

            if (at >= axis[last])
            {
                t = 0;
                return last;
            }

            int i = 0;
            while (at >= axis[i + 1])
            {
                i++;
            }

            t = (at - axis[i]) / (axis[i + 1] - axis[i]);
            return i;
        }

        /// <summary>Bilinear lookup in a row-major array: values[row * columns + column].</summary>
        public static double Bilinear(double[] values, int columns, int row, double rowT, int col, double colT)
        {
            int c1 = colT > 0 ? col + 1 : col;
            int r0 = row * columns;
            double a = values[r0 + col] + (values[r0 + c1] - values[r0 + col]) * colT;
            if (rowT <= 0)
            {
                return a;
            }

            int r1 = r0 + columns;
            double b = values[r1 + col] + (values[r1 + c1] - values[r1 + col]) * colT;
            return a + (b - a) * rowT;
        }

        public static string ValidateAxis(double[] axis, string name)
        {
            if (axis == null || axis.Length < 2)
            {
                return $"{name}: needs at least two breakpoints";
            }

            for (int i = 1; i < axis.Length; i++)
            {
                if (!(axis[i] > axis[i - 1]))
                {
                    return $"{name}: breakpoints must ascend (index {i})";
                }
            }

            return null;
        }
    }
}
