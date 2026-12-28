using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Hashing;
using System.Threading.Tasks;
using BlackHorizon.FlightPhysics;
using BlackHorizon.World;

// Usage: dotnet run -c Release --project tools/dotnet/WorldBake -- <size> <output folder>
//
// CalderCoast_Shape: rg = ground normal (east, north), b = light reaching the ground from the sky
// CalderCoast_Cover: r = trees and hedges, g = field crop (0 = no field), b = height from -24 m to +8 m, a = 1 - road
// Rows run from north to south, as in any map.
int size = args.Length > 0 ? int.Parse(args[0]) : 4096;
string folder = args.Length > 1 ? args[1] : "Assets/BlackHorizon/Art/Environment/Region";
Directory.CreateDirectory(folder);
var watch = Stopwatch.StartNew();
var terrain = new CalderCoast();
var cover = new LandCover(terrain);
double texel = LandCover.MapSize / size;

double East(int x) => -CalderCoast.Extent + (x + 0.5) * texel;
double North(int y) => CalderCoast.Extent - (y + 0.5) * texel;
double Ground(double north, double east) => AirfieldLayout.OnPlate(north, east) ? AirfieldLayout.Elevation : terrain.Height(north, east);

// One extra texel on every side for the slopes.
int wide = size + 2;
var height = new float[wide * wide];
Parallel.For(0, wide, y =>
{
    for (int x = 0; x < wide; x++)
    {
        height[y * wide + x] = (float)Ground(North(y - 1), East(x - 1));
    }
});
Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s heights");

// Sky light: how far the ground lies below its surroundings, at three distances.
var sky = new float[size * size];
Array.Fill(sky, 1f);
foreach ((double radius, double strength) in new[] { (48.0, 0.9), (190.0, 0.8), (760.0, 0.65) })
{
    float[] blurred = Blur(height, wide, Math.Max(1, (int)Math.Round(radius / texel)));
    Parallel.For(0, size, y =>
    {
        for (int x = 0; x < size; x++)
        {
            int i = (y + 1) * wide + x + 1;
            double below = Math.Max(0, blurred[i] - Math.Max(height[i], 0)) / radius;
            sky[y * size + x] *= (float)(1 - strength * SimMath.SmoothStep(0, 0.75, below));
        }
    });
}

Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s sky light");

var shape = new byte[size * size * 3];
var ground = new byte[size * size * 4];
Parallel.For(0, size, y =>
{
    for (int x = 0; x < size; x++)
    {
        int i = (y + 1) * wide + x + 1, o = y * size + x;
        double e = (height[i + 1] - height[i - 1]) / (2 * texel), n = (height[i - wide] - height[i + wide]) / (2 * texel);
        double length = Math.Sqrt(e * e + n * n + 1), slope = Math.Sqrt(e * e + n * n);
        shape[o * 3] = Code(0.5 - 0.5 * e / length);
        shape[o * 3 + 1] = Code(0.5 - 0.5 * n / length);
        shape[o * 3 + 2] = Code(sky[o]);
        GroundCover c = cover.Sample(North(y), East(x), height[i], slope);
        ground[o * 4] = Code(c.forest);
        ground[o * 4 + 1] = Code(c.field);
        ground[o * 4 + 2] = Code((height[i] - LandCover.DepthFloor) / LandCover.DepthRange);
        ground[o * 4 + 3] = Code(1 - c.road);
    }
});
Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s cover");
Parallel.Invoke(
    () => Png(Path.Combine(folder, "CalderCoast_Shape.png"), size, 3, shape),
    () => Png(Path.Combine(folder, "CalderCoast_Cover.png"), size, 4, ground));
Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s written to {folder}");

static byte Code(double v) => (byte)(Math.Clamp(v, 0, 1) * 255 + 0.5);

// Three box passes come close to a Gaussian and cost the same for every radius.
static float[] Blur(float[] source, int n, int radius)
{
    float[] a = source, b = new float[source.Length];
    a = (float[])a.Clone();
    for (int pass = 0; pass < 3; pass++)
    {
        for (int axis = 0; axis < 2; axis++)
        {
            int step = axis == 0 ? 1 : n, line = axis == 0 ? n : 1;
            Parallel.For(0, n, k =>
            {
                int start = k * line;
                double sum = 0;
                for (int i = -radius; i <= radius; i++)
                {
                    sum += Math.Max(0, a[start + Math.Clamp(i, 0, n - 1) * step]);
                }

                for (int i = 0; i < n; i++)
                {
                    b[start + i * step] = (float)(sum / (2 * radius + 1));
                    sum += Math.Max(0, a[start + Math.Min(i + radius + 1, n - 1) * step]) - Math.Max(0, a[start + Math.Max(i - radius, 0) * step]);
                }
            });
            (a, b) = (b, a);
        }
    }

    return a;
}

static void Png(string path, int size, int channels, byte[] pixels)
{
    // Predict each byte from its upper neighbour or left neighbour, whichever gives the smaller row.
    int stride = size * channels;
    var raw = new byte[(stride + 1) * size];
    Parallel.For(0, size, y =>
    {
        int row = y * stride, target = y * (stride + 1);
        long costUp = 0, costLeft = 0;
        for (int i = 0; i < stride; i++)
        {
            byte up = y > 0 ? pixels[row - stride + i] : (byte)0, left = i >= channels ? pixels[row + i - channels] : (byte)0;
            costUp += Math.Abs((int)(sbyte)(pixels[row + i] - up));
            costLeft += Math.Abs((int)(sbyte)(pixels[row + i] - left));
        }

        bool useUp = costUp < costLeft;
        raw[target] = (byte)(useUp ? 2 : 1);
        for (int i = 0; i < stride; i++)
        {
            byte near = useUp ? (y > 0 ? pixels[row - stride + i] : (byte)0) : (i >= channels ? pixels[row + i - channels] : (byte)0);
            raw[target + 1 + i] = (byte)(pixels[row + i] - near);
        }
    });
    using var file = File.Create(path);
    file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, size);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), size);
    header[8] = 8;
    header[9] = (byte)(channels == 4 ? 6 : 2);
    Chunk(file, "IHDR", header);
    using var packed = new MemoryStream();
    using (var z = new ZLibStream(packed, CompressionLevel.SmallestSize, true))
    {
        z.Write(raw);
    }

    Chunk(file, "IDAT", packed.ToArray());
    Chunk(file, "IEND", Array.Empty<byte>());
}

static void Chunk(Stream file, string type, byte[] data)
{
    var body = new byte[4 + data.Length];
    System.Text.Encoding.ASCII.GetBytes(type, body);
    data.CopyTo(body, 4);
    var number = new byte[4];
    BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
    file.Write(number);
    file.Write(body);
    BinaryPrimitives.WriteUInt32BigEndian(number, Crc32.HashToUInt32(body));
    file.Write(number);
}
