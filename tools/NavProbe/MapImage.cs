using System.IO.Compression;
using System.Numerics;

namespace NavProbe;

/// <summary>Top-down picture of the navmesh, one colour per connected part, saved as PNG.</summary>
public sealed class MapImage
{
    private readonly int width;
    private readonly int height;
    private readonly float scale;
    private readonly Vector2 origin;
    private readonly byte[] pixels;

    public MapImage(Vector2 min, Vector2 max, float pixelsPerMetre)
    {
        this.scale = pixelsPerMetre;
        this.origin = min;
        this.width = Math.Max(1, (int)((max.X - min.X) * pixelsPerMetre) + 1);
        this.height = Math.Max(1, (int)((max.Y - min.Y) * pixelsPerMetre) + 1);
        this.pixels = new byte[this.width * this.height * 3];
    }

    public static (byte R, byte G, byte B) IslandColour(int island) => island switch
    {
        0 => (60, 110, 255),
        1 => (60, 200, 90),
        2 => (240, 200, 40),
        3 => (230, 90, 200),
        4 => (40, 210, 220),
        _ => ((byte)(90 + ((island * 53) % 120)), (byte)(40 + ((island * 97) % 60)), (byte)(40 + ((island * 31) % 60))),
    };

    public void FillTriangle(Vector3 a, Vector3 b, Vector3 c, (byte R, byte G, byte B) colour)
    {
        var pa = this.ToPixel(a);
        var pb = this.ToPixel(b);
        var pc = this.ToPixel(c);
        var minX = Math.Max(0, (int)MathF.Floor(MathF.Min(pa.X, MathF.Min(pb.X, pc.X))));
        var maxX = Math.Min(this.width - 1, (int)MathF.Ceiling(MathF.Max(pa.X, MathF.Max(pb.X, pc.X))));
        var minY = Math.Max(0, (int)MathF.Floor(MathF.Min(pa.Y, MathF.Min(pb.Y, pc.Y))));
        var maxY = Math.Min(this.height - 1, (int)MathF.Ceiling(MathF.Max(pa.Y, MathF.Max(pb.Y, pc.Y))));
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var d1 = Cross(pa, pb, p);
                var d2 = Cross(pb, pc, p);
                var d3 = Cross(pc, pa, p);
                var negative = d1 < 0 || d2 < 0 || d3 < 0;
                var positive = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(negative && positive))
                    this.Set(x, y, colour);
            }
        }
    }

    public void Dot(Vector3 point, int radius, (byte R, byte G, byte B) colour)
    {
        var p = this.ToPixel(point);
        for (var y = (int)p.Y - radius; y <= (int)p.Y + radius; y++)
        {
            for (var x = (int)p.X - radius; x <= (int)p.X + radius; x++)
            {
                if (x >= 0 && y >= 0 && x < this.width && y < this.height)
                    this.Set(x, y, colour);
            }
        }
    }

    public void Save(string path)
    {
        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Fastest, true))
        {
            for (var y = 0; y < this.height; y++)
            {
                zlib.WriteByte(0);
                zlib.Write(this.pixels, y * this.width * 3, this.width * 3);
            }
        }

        using var file = File.Create(path);
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        WriteBigEndian(header, 0, this.width);
        WriteBigEndian(header, 4, this.height);
        header[8] = 8;
        header[9] = 2;
        WriteChunk(file, "IHDR", header);
        WriteChunk(file, "IDAT", raw.ToArray());
        WriteChunk(file, "IEND", []);
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));

    private Vector2 ToPixel(Vector3 world) => new((world.X - this.origin.X) * this.scale, (world.Z - this.origin.Y) * this.scale);

    private void Set(int x, int y, (byte R, byte G, byte B) colour)
    {
        var i = ((y * this.width) + x) * 3;
        this.pixels[i] = colour.R;
        this.pixels[i + 1] = colour.G;
        this.pixels[i + 2] = colour.B;
    }

    private static void WriteBigEndian(byte[] target, int offset, int value)
    {
        target[offset] = (byte)(value >> 24);
        target[offset + 1] = (byte)(value >> 16);
        target[offset + 2] = (byte)(value >> 8);
        target[offset + 3] = (byte)value;
    }

    private static void WriteChunk(Stream stream, string type, byte[] body)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, body.Length);
        stream.Write(length);
        var typed = new byte[4 + body.Length];
        for (var i = 0; i < 4; i++)
            typed[i] = (byte)type[i];
        body.CopyTo(typed, 4);
        stream.Write(typed);
        var crc = new byte[4];
        WriteBigEndian(crc, 0, unchecked((int)Crc32(typed)));
        stream.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}
