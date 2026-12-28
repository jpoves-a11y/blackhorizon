using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.IO.Hashing;
using System.Threading.Tasks;

/// <summary>Writes 8-bit RGB and RGBA images without any image library.</summary>
internal static class PngFile
{
    public static void Write(string path, int width, int height, int channels, byte[] pixels)
    {
        // Predict each byte from its upper neighbour or left neighbour, whichever gives the smaller row.
        int stride = width * channels;
        var raw = new byte[(stride + 1) * height];
        Parallel.For(0, height, y =>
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
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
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

    private static void Chunk(Stream file, string type, byte[] data)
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
}
