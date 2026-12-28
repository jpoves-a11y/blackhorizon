using System;
using System.Threading.Tasks;
using BlackHorizon.World;

/// <summary>
/// The surface of the levelled airfield, 2 m per texel, north at the top:
/// r = distance to the edge of all pavement, g = distance to the edge of concrete, both as 0.5 + metres / 24 (inside is above 0.5),
/// b = light left beside the buildings. Distances are smooth, so the shader gets sharp edges out of a small image.
/// </summary>
internal static class AirfieldBake
{
    private const double Texel = 2;
    private const int Fine = 4;
    private const double Range = 24;
    /// <summary>Inner corners between runway, taxiways and apron get curves of this radius.</summary>
    private const double Fillet = 16;

    /// <summary>Half size of each building on the ground: along its front, front to back, and how far its middle lies behind the origin.</summary>
    private static (double Across, double Along, double Back) Footprint(PropKind kind) => kind switch
    {
        PropKind.ControlTower => (15, 9, 0),
        PropKind.Hangar => (31, 26, 0),
        PropKind.MaintenanceHangar => (51, 32, 0),
        PropKind.SquadronBuilding => (24, 9, 0),
        PropKind.Shelter => (18, 19, 2),
        PropKind.FuelTank => (11, 11, 0),
        PropKind.FireStation => (18, 9, 0),
        PropKind.RadarDome => (6, 6, 0),
        PropKind.FuelTruck => (1.3, 4.2, 0),
        PropKind.ParkedAircraft => (1.5, 6, 0),
        _ => (0, 0, 0),
    };

    public static void Write(string path)
    {
        int width = (int)(2 * AirfieldLayout.PlateEast / Texel), height = (int)((AirfieldLayout.PlateNorth - AirfieldLayout.PlateSouth) / Texel);
        int w = width * Fine, h = height * Fine;
        double cell = Texel / Fine;
        double East(double x) => -AirfieldLayout.PlateEast + (x + 0.5) * cell;
        double North(double y) => AirfieldLayout.PlateNorth - (y + 0.5) * cell;

        var paved = new bool[w * h];
        var concrete = new bool[w * h];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                foreach (PavedArea a in AirfieldLayout.Paved)
                {
                    if (a.Contains(North(y), East(x)))
                    {
                        paved[y * w + x] = true;
                        concrete[y * w + x] |= a.Concrete;
                    }
                }
            }
        });

        // Growing and shrinking again rounds the inner corners and leaves straight edges where they are.
        float[] outside = Distance(paved, w, h);
        double fillet = Fillet / cell;
        for (int i = 0; i < paved.Length; i++)
        {
            paved[i] = outside[i] > fillet;
        }

        float[] shrink = Distance(paved, w, h);
        for (int i = 0; i < paved.Length; i++)
        {
            paved[i] = shrink[i] > fillet - 0.5;
        }

        byte[] edge = Signed(paved, w, h, cell), slabs = Signed(concrete, w, h, cell);
        var pixels = new byte[width * height * 3];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                int o = (y * width + x) * 3;
                pixels[o] = edge[y * width + x];
                pixels[o + 1] = slabs[y * width + x];
                double light = 1;
                double east = East((x + 0.5) * Fine - 0.5), north = North((y + 0.5) * Fine - 0.5);
                foreach (PropPlacement p in AirfieldLayout.Props)
                {
                    (double across, double along, double back) = Footprint(p.Kind);
                    if (across <= 0)
                    {
                        continue;
                    }

                    double turn = p.HeadingDeg * Math.PI / 180, de = east - p.East, dn = north - p.North;
                    double forward = de * Math.Sin(turn) + dn * Math.Cos(turn) + back, side = de * Math.Cos(turn) - dn * Math.Sin(turn);
                    double fx = Math.Max(Math.Abs(side) - across, 0), fy = Math.Max(Math.Abs(forward) - along, 0);
                    double reach = p.Kind == PropKind.ParkedAircraft || p.Kind == PropKind.FuelTruck ? 1.6 : 7;
                    light = Math.Min(light, 0.42 + 0.58 * (1 - Math.Exp(-Math.Sqrt(fx * fx + fy * fy) / reach)));
                }

                pixels[o + 2] = (byte)(light * 255 + 0.5);
            }
        });
        PngFile.Write(path, width, height, 3, pixels);

        byte[] Signed(bool[] mask, int fw, int fh, double size)
        {
            float[] inside = Distance(Array.ConvertAll(mask, m => !m), fw, fh), beyond = Distance(mask, fw, fh);
            var result = new byte[width * height];
            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    double sum = 0;
                    for (int j = 0; j < Fine; j++)
                    {
                        for (int i = 0; i < Fine; i++)
                        {
                            int k = (y * Fine + j) * fw + x * Fine + i;
                            sum += inside[k] > 0 ? inside[k] - 0.5 : 0.5 - beyond[k];
                        }
                    }

                    double metres = sum / (Fine * Fine) * size;
                    result[y * width + x] = (byte)(Math.Clamp(0.5 + metres / Range, 0, 1) * 255 + 0.5);
                }
            });
            return result;
        }
    }

    /// <summary>Distance in cells from every cell to the nearest one that is set. Exact, one axis after the other.</summary>
    private static float[] Distance(bool[] set, int w, int h)
    {
        const double Far = 1e12;
        var columns = new double[w * h];
        Parallel.For(0, w, x =>
        {
            double last = Far;
            for (int y = 0; y < h; y++)
            {
                last = set[y * w + x] ? 0 : last + 1;
                columns[y * w + x] = last;
            }

            last = Far;
            for (int y = h - 1; y >= 0; y--)
            {
                last = set[y * w + x] ? 0 : last + 1;
                double d = Math.Min(columns[y * w + x], last);
                columns[y * w + x] = d >= Far ? Far : d * d;
            }
        });

        var result = new float[w * h];
        Parallel.For(0, h, () => (new int[w], new double[w + 1]), (y, _, scratch) =>
        {
            // Lower envelope of parabolas.
            (int[] at, double[] from) = scratch;
            int row = y * w, k = 0;
            at[0] = 0;
            from[0] = double.NegativeInfinity;
            from[1] = double.PositiveInfinity;
            for (int q = 1; q < w; q++)
            {
                double s;
                do
                {
                    int p = at[k];
                    s = (columns[row + q] + (double)q * q - columns[row + p] - (double)p * p) / (2.0 * (q - p));
                }
                while (s <= from[k] && --k >= 0);
                k++;
                at[k] = q;
                from[k] = s;
                from[k + 1] = double.PositiveInfinity;
            }

            k = 0;
            for (int q = 0; q < w; q++)
            {
                while (from[k + 1] < q)
                {
                    k++;
                }

                double dx = q - at[k];
                result[row + q] = (float)Math.Sqrt(dx * dx + columns[row + at[k]]);
            }

            return scratch;
        }, _ => { });
        return result;
    }
}
