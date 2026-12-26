using System.IO.Compression;
using System.Text;

namespace SproutlingTrek.Core.Graphics;

/// <summary>Minimal PNG writer (RGBA, no filtering). Used for the window icon and for screenshots.</summary>
public static class PngEncoder
{
    public static byte[] Encode(Canvas c, int scale = 1)
    {
        int w = c.Width * scale, h = c.Height * scale;
        var raw = new byte[(w * 4 + 1) * h];
        int o = 0;
        for (int y = 0; y < h; y++)
        {
            raw[o++] = 0;
            for (int x = 0; x < w; x++)
            {
                int p = c.Pixels[(y / scale) * c.Width + x / scale];
                raw[o++] = (byte)(p >> 16);
                raw[o++] = (byte)(p >> 8);
                raw[o++] = (byte)p;
                raw[o++] = (byte)((uint)p >> 24);
            }
        }
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        BigEndian(ihdr, 0, w);
        BigEndian(ihdr, 4, h);
        ihdr[8] = 8;  // bit depth
        ihdr[9] = 6;  // RGBA
        Chunk(ms, "IHDR", ihdr);
        using (var zs = new MemoryStream())
        {
            using (var z = new ZLibStream(zs, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);
            Chunk(ms, "IDAT", zs.ToArray());
        }
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    /// <summary>Packs PNG images into a Windows .ico file.</summary>
    public static byte[] EncodeIco(IReadOnlyList<(int Size, byte[] Png)> images)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        bw.Write((ushort)0);
        bw.Write((ushort)1);
        bw.Write((ushort)images.Count);
        int offset = 6 + 16 * images.Count;
        foreach (var (size, png) in images)
        {
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)(size >= 256 ? 0 : size));
            bw.Write((byte)0);
            bw.Write((byte)0);
            bw.Write((ushort)1);
            bw.Write((ushort)32);
            bw.Write(png.Length);
            bw.Write(offset);
            offset += png.Length;
        }
        foreach (var (_, png) in images) bw.Write(png);
        bw.Flush();
        return ms.ToArray();
    }

    /// <summary>A Sproutling on a transparent square, for icons.</summary>
    public static Canvas IconCanvas(int size)
    {
        var c = new Canvas(size, size);
        int scale = Math.Max(1, size / 10);
        int w = 7 * scale, h = 9 * scale;
        Sprites.DrawBig(c, (size - w) / 2, (size - h) / 2, 0, scale, false);
        return c;
    }

    private static void BigEndian(byte[] b, int i, int v)
    {
        b[i] = (byte)(v >> 24);
        b[i + 1] = (byte)(v >> 16);
        b[i + 2] = (byte)(v >> 8);
        b[i + 3] = (byte)v;
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        BigEndian(len, 0, data.Length);
        s.Write(len);
        var td = new byte[4 + data.Length];
        Encoding.ASCII.GetBytes(type).CopyTo(td, 0);
        data.CopyTo(td, 4);
        s.Write(td);
        var crc = new byte[4];
        BigEndian(crc, 0, (int)Crc32(td));
        s.Write(crc);
    }

    private static uint Crc32(byte[] d)
    {
        uint c = 0xFFFFFFFF;
        foreach (var b in d)
        {
            c ^= b;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xFFFFFFFF;
    }
}
