using System;
using System.IO;

namespace OschonQoL.Crosshair;

/// <summary>An uncompressed 32-bit TGA decoded to top-down BGRA pixels.</summary>
public sealed class TgaImage
{
    private const int HeaderSize = 18;

    private TgaImage(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    public static TgaImage Load(string path)
    {
        var data = File.ReadAllBytes(path);
        if (data.Length < HeaderSize)
            throw new InvalidDataException($"{path}: too short for a TGA header");

        int idLength = data[0];
        int colorMapType = data[1];
        int imageType = data[2];
        int width = data[12] | (data[13] << 8);
        int height = data[14] | (data[15] << 8);
        int bitsPerPixel = data[16];
        bool topDown = (data[17] & 0x20) != 0;

        if (colorMapType != 0 || imageType != 2 || bitsPerPixel != 32)
            throw new InvalidDataException($"{path}: only uncompressed 32-bit TGA is supported");

        int stride = width * 4;
        int offset = HeaderSize + idLength;
        if (width <= 0 || height <= 0 || data.Length < offset + (stride * height))
            throw new InvalidDataException($"{path}: pixel data is truncated");

        var pixels = new byte[stride * height];
        for (int row = 0; row < height; row++)
        {
            int sourceRow = topDown ? row : height - 1 - row;
            Buffer.BlockCopy(data, offset + (sourceRow * stride), pixels, row * stride, stride);
        }

        return new TgaImage(width, height, pixels);
    }
}
