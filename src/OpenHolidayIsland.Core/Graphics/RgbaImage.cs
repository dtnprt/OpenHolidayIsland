namespace OpenHolidayIsland.Core.Graphics;

/// <summary>Simple non-premultiplied RGBA8 image (row-major, top-down).</summary>
public sealed class RgbaImage
{
    public RgbaImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        Width = width;
        Height = height;
        Pixels = new byte[checked(width * height * 4)];
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    public void SetPixel(int x, int y, byte r, byte g, byte b, byte a)
    {
        var o = ((y * Width) + x) * 4;
        Pixels[o] = r;
        Pixels[o + 1] = g;
        Pixels[o + 2] = b;
        Pixels[o + 3] = a;
    }

    /// <summary>Alpha-composites <paramref name="source"/> onto this image at the given position (clipped).</summary>
    public void Blit(RgbaImage source, int destX, int destY)
    {
        for (var sy = 0; sy < source.Height; sy++)
        {
            var dy = destY + sy;
            if (dy < 0 || dy >= Height)
            {
                continue;
            }

            for (var sx = 0; sx < source.Width; sx++)
            {
                var dx = destX + sx;
                if (dx < 0 || dx >= Width)
                {
                    continue;
                }

                var so = ((sy * source.Width) + sx) * 4;
                var a = source.Pixels[so + 3];
                if (a == 0)
                {
                    continue;
                }

                var d = ((dy * Width) + dx) * 4;
                if (a == 255)
                {
                    Buffer.BlockCopy(source.Pixels, so, Pixels, d, 4);
                    continue;
                }

                for (var c = 0; c < 3; c++)
                {
                    Pixels[d + c] = (byte)(((source.Pixels[so + c] * a) + (Pixels[d + c] * (255 - a))) / 255);
                }

                Pixels[d + 3] = (byte)Math.Max(a, Pixels[d + 3]);
            }
        }
    }
}
