using System.Runtime.InteropServices;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Ui;

public readonly record struct UiColor(byte R, byte G, byte B);

public readonly record struct UiRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    /// <summary>Rectangle from the inclusive corner coordinates used by the original layout tables.</summary>
    public static UiRect Corners(int left, int top, int right, int bottom) =>
        new(left, top, right - left + 1, bottom - top + 1);

    public bool Contains(int x, int y) => x >= X && y >= Y && x < Right && y < Bottom;

    public UiRect Intersect(UiRect other)
    {
        var x = Math.Max(X, other.X);
        var y = Math.Max(Y, other.Y);
        return new UiRect(x, y, Math.Max(0, Math.Min(Right, other.Right) - x), Math.Max(0, Math.Min(Bottom, other.Bottom) - y));
    }

    public UiRect Offset(int dx, int dy) => new(X + dx, Y + dy, Width, Height);
}

/// <summary>
/// Drawing surface in local coordinates with a clip rectangle, on top of an <see cref="RgbaImage"/>. All
/// coordinates are game screen units; the image may hold <see cref="Scale"/> pixels per unit in each direction
/// (also a fraction such as 1.25), so that anti-aliased text and shapes are computed in the resolution of the
/// display and never resampled afterwards.
/// </summary>
public readonly partial struct UiCanvas
{
    private readonly int _originX;
    private readonly int _originY;
    private readonly UiRect _clip;

    public UiCanvas(RgbaImage target, double scale = 1)
        : this(target, Math.Max(1, scale), 0, 0, new UiRect(0, 0, UnitsIn(target.Width, Math.Max(1, scale)), UnitsIn(target.Height, Math.Max(1, scale))))
    {
    }

    private UiCanvas(RgbaImage target, double scale, int originX, int originY, UiRect clip)
    {
        Target = target;
        Scale = scale;
        _originX = originX;
        _originY = originY;
        _clip = clip;
    }

    public RgbaImage Target { get; }

    /// <summary>Pixels of <see cref="Target"/> per unit.</summary>
    public double Scale { get; }

    /// <summary>The pixel where a unit coordinate (or a length from zero) begins at a scale.</summary>
    public static int ToPixels(int units, double scale) => (int)Math.Floor((units * scale) + 0.5);

    /// <inheritdoc cref="ToPixels(int, double)"/>
    public int ToPixels(int units) => ToPixels(units, Scale);

    private static int UnitsIn(int pixels, double scale) => (int)Math.Round(pixels / scale);

    // The unit that covers a pixel, the inverse of ToPixels.
    private int UnitAt(int pixel) => (int)((pixel + 0.4999) / Scale);

    /// <summary>A canvas whose origin is (x, y) and which clips to the given size.</summary>
    public UiCanvas Sub(int x, int y, int width, int height) =>
        new(Target, Scale, _originX + x, _originY + y, _clip.Intersect(new UiRect(_originX + x, _originY + y, width, height)));

    /// <summary>The same canvas restricted to a rectangle; unlike <see cref="Sub"/> the origin stays.</summary>
    public UiCanvas Clipped(UiRect area) =>
        new(Target, Scale, _originX, _originY, _clip.Intersect(area.Offset(_originX, _originY)));

    public void Pixel(int x, int y, UiColor color) => Fill(x, y, 1, 1, color);

    public void Fill(int x, int y, int width, int height, UiColor color)
    {
        var area = Pixels(_clip.Intersect(new UiRect(_originX + x, _originY + y, width, height)));
        if (area.Width <= 0)
        {
            return;
        }

        // whole rows at once: a large display has millions of pixels
        Span<byte> pixel = [color.R, color.G, color.B, 255];
        var value = MemoryMarshal.Read<uint>(pixel);
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            MemoryMarshal.Cast<byte, uint>(Target.Pixels.AsSpan(((ty * Target.Width) + area.X) * 4, area.Width * 4)).Fill(value);
        }
    }

    // Edges are rounded, not sizes: neighbouring rectangles join without gaps.
    private UiRect Pixels(UiRect units)
    {
        var (x, y) = (ToPixels(units.X), ToPixels(units.Y));
        return new UiRect(x, y, ToPixels(units.Right) - x, ToPixels(units.Bottom) - y);
    }

    /// <summary>
    /// Copies an opaque picture that already holds target pixels (<see cref="Scale"/> per unit) to (x, y).
    /// </summary>
    public void DrawSharp(RgbaImage image, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(image);
        var left = ToPixels(_originX + x);
        var top = ToPixels(_originY + y);
        var area = Pixels(_clip).Intersect(new UiRect(left, top, image.Width, image.Height));
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var s = (((ty - top) * image.Width) + area.X - left) * 4;
            var d = ((ty * Target.Width) + area.X) * 4;
            for (var tx = area.X; tx < area.Right; tx++, s += 4, d += 4)
            {
                Blend(image.Pixels, s, Target.Pixels, d, null);
            }
        }
    }

    /// <summary>Like <see cref="DrawSharp"/> for a picture without transparency, quickly.</summary>
    public void CopySharp(RgbaImage image, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(image);
        var left = ToPixels(_originX + x);
        var top = ToPixels(_originY + y);
        var area = Pixels(_clip).Intersect(new UiRect(left, top, image.Width, image.Height));
        for (var ty = area.Y; area.Width > 0 && ty < area.Bottom; ty++)
        {
            image.Pixels.AsSpan((((ty - top) * image.Width) + area.X - left) * 4, area.Width * 4)
                .CopyTo(Target.Pixels.AsSpan(((ty * Target.Width) + area.X) * 4));
        }
    }

    /// <summary>
    /// Copies an opaque picture of <paramref name="pixelsPerUnit"/> pixels per unit enlarged by <paramref name="factor"/>,
    /// its upper left corner at (<paramref name="x"/>, <paramref name="y"/>) units, nearest pixel; uncovered pixels get
    /// <paramref name="fill"/>. Used for the frames of an animated zoom.
    /// </summary>
    public void CopyEnlarged(RgbaImage image, double pixelsPerUnit, double factor, double x, double y, UiColor fill)
    {
        ArgumentNullException.ThrowIfNull(image);
        var area = Pixels(_clip);
        var step = pixelsPerUnit / (factor * Scale); // image pixels per target pixel
        var left = (_originX + x) * Scale;
        var top = (_originY + y) * Scale;
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var sy = (int)Math.Floor((ty + 0.5 - top) * step);
            var row = Target.Pixels.AsSpan(((ty * Target.Width) + area.X) * 4, area.Width * 4);
            for (var tx = 0; tx < area.Width; tx++)
            {
                var sx = (int)Math.Floor((area.X + tx + 0.5 - left) * step);
                var d = tx * 4;
                if (sx >= 0 && sy >= 0 && sx < image.Width && sy < image.Height)
                {
                    var o = ((sy * image.Width) + sx) * 4;
                    row[d] = image.Pixels[o];
                    row[d + 1] = image.Pixels[o + 1];
                    row[d + 2] = image.Pixels[o + 2];
                }
                else
                {
                    (row[d], row[d + 1], row[d + 2]) = (fill.R, fill.G, fill.B);
                }

                row[d + 3] = 255;
            }
        }
    }

    /// <summary>Copies an opaque picture of one pixel per unit to (x, y), quickly.</summary>
    public void CopyOpaque(RgbaImage image, int sourceX, int sourceY, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(image);
        var left = _originX + x;
        var top = _originY + y;
        var area = _clip.Intersect(new UiRect(left, top, image.Width - sourceX, image.Height - sourceY));
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var pixels = Pixels(area);
        Span<int> columns = pixels.Width <= 8192 ? stackalloc int[pixels.Width] : new int[pixels.Width];
        for (var i = 0; i < columns.Length; i++)
        {
            columns[i] = Math.Clamp(UnitAt(pixels.X + i), area.X, area.Right - 1) - left + sourceX;
        }

        var source = MemoryMarshal.Cast<byte, uint>(image.Pixels);
        var target = MemoryMarshal.Cast<byte, uint>(Target.Pixels.AsSpan());
        var previous = -1;
        for (var ty = pixels.Y; ty < pixels.Bottom; ty++)
        {
            var row = Math.Clamp(UnitAt(ty), area.Y, area.Bottom - 1) - top + sourceY;
            var line = target.Slice((ty * Target.Width) + pixels.X, pixels.Width);
            if (row == previous)
            {
                target.Slice(((ty - 1) * Target.Width) + pixels.X, pixels.Width).CopyTo(line);
                continue;
            }

            previous = row;
            var from = source.Slice(row * image.Width, image.Width);
            if (Scale == 1)
            {
                from.Slice(columns[0], line.Length).CopyTo(line);
                continue;
            }

            for (var i = 0; i < line.Length; i++)
            {
                line[i] = from[columns[i]];
            }
        }
    }

    public void Frame(int x, int y, int width, int height, UiColor color)
    {
        Fill(x, y, width, 1, color);
        Fill(x, y + height - 1, width, 1, color);
        Fill(x, y, 1, height, color);
        Fill(x + width - 1, y, 1, height, color);
    }

    public void Line(int x0, int y0, int x1, int y1, UiColor color)
    {
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;
        while (true)
        {
            Pixel(x0, y0, color);
            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            var twice = 2 * error;
            if (twice >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (twice <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    public void Draw(RgbaImage image, int x, int y) => DrawPart(image, 0, 0, image.Width, image.Height, x, y);

    /// <summary>Alpha-blends a part of <paramref name="image"/> to (x, y); <paramref name="tint"/> multiplies colours and alpha.</summary>
    public void DrawPart(RgbaImage image, int sourceX, int sourceY, int width, int height, int x, int y, (float R, float G, float B, float A)? tint = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        var left = _originX + x;
        var top = _originY + y;
        var units = _clip.Intersect(new UiRect(left, top, Math.Min(width, image.Width - sourceX), Math.Min(height, image.Height - sourceY)));
        if (units.Width <= 0 || units.Height <= 0)
        {
            return;
        }

        var area = Pixels(units);
        var source = image.Pixels;
        var target = Target.Pixels;
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var row = (((sourceY + Math.Min(UnitAt(ty), units.Bottom - 1) - top) * image.Width) + sourceX - left) * 4;
            var d = ((ty * Target.Width) + area.X) * 4;
            for (var tx = area.X; tx < area.Right; tx++, d += 4)
            {
                Blend(source, row + (Math.Min(UnitAt(tx), units.Right - 1) * 4), target, d, tint);
            }
        }
    }

    private static void Blend(byte[] source, int s, byte[] target, int d, (float R, float G, float B, float A)? tint)
    {
        int a = source[s + 3];
        if (a == 0)
        {
            return;
        }

        int r = source[s], g = source[s + 1], b = source[s + 2];
        if (tint is { } t)
        {
            r = Math.Min(255, (int)(r * t.R));
            g = Math.Min(255, (int)(g * t.G));
            b = Math.Min(255, (int)(b * t.B));
            a = Math.Min(255, (int)(a * t.A));
        }

        if (a >= 255)
        {
            target[d] = (byte)r;
            target[d + 1] = (byte)g;
            target[d + 2] = (byte)b;
        }
        else
        {
            target[d] = (byte)(((r * a) + (target[d] * (255 - a))) / 255);
            target[d + 1] = (byte)(((g * a) + (target[d + 1] * (255 - a))) / 255);
            target[d + 2] = (byte)(((b * a) + (target[d + 2] * (255 - a))) / 255);
        }

        target[d + 3] = 255;
    }

    /// <summary>Draws an opaque source rectangle stretched to a destination rectangle (nearest pixel).</summary>
    public void DrawScaled(RgbaImage image, UiRect source, UiRect destination)
    {
        ArgumentNullException.ThrowIfNull(image);
        for (var y = 0; y < destination.Height; y++)
        {
            var sy = source.Y + (y * source.Height / destination.Height);
            for (var x = 0; x < destination.Width; x++)
            {
                var sx = source.X + (x * source.Width / destination.Width);
                if (sx < image.Width && sy < image.Height)
                {
                    var o = ((sy * image.Width) + sx) * 4;
                    Pixel(destination.X + x, destination.Y + y, new UiColor(image.Pixels[o], image.Pixels[o + 1], image.Pixels[o + 2]));
                }
            }
        }
    }

    /// <summary>
    /// Draws a sprite of a zoomed view: <paramref name="image"/> lies at world pixel (worldX, worldY), the
    /// canvas origin shows world pixel (viewX, viewY). Every target pixel samples the same world grid, so
    /// neighbouring sprites join without seams at any factor.
    /// </summary>
    public void DrawZoomed(RgbaImage image, int worldX, int worldY, int viewX, int viewY, double zoom, (float R, float G, float B, float A)? tint = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (zoom == 1)
        {
            DrawPart(image, 0, 0, image.Width, image.Height, worldX - viewX, worldY - viewY, tint);
            return;
        }

        var factor = zoom * Scale;
        var (originX, originY) = (ToPixels(_originX), ToPixels(_originY));
        var left = (int)Math.Floor((worldX - viewX) * factor) + originX;
        var top = (int)Math.Floor((worldY - viewY) * factor) + originY;
        var right = (int)Math.Ceiling((worldX + image.Width - viewX) * factor) + originX;
        var bottom = (int)Math.Ceiling((worldY + image.Height - viewY) * factor) + originY;
        var area = Pixels(_clip).Intersect(new UiRect(left, top, right - left, bottom - top));
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        // The source column of every target column is the same in all rows.
        Span<int> columns = area.Width <= 1024 ? stackalloc int[area.Width] : new int[area.Width];
        for (var i = 0; i < columns.Length; i++)
        {
            var sx = (int)Math.Floor((area.X + i - originX + 0.5) / factor) + viewX - worldX;
            columns[i] = sx >= 0 && sx < image.Width ? sx : -1;
        }

        var source = image.Pixels;
        var target = Target.Pixels;
        var from = MemoryMarshal.Cast<byte, uint>(source.AsSpan());
        var to = MemoryMarshal.Cast<byte, uint>(target.AsSpan());
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var sy = (int)Math.Floor((ty - originY + 0.5) / factor) + viewY - worldY;
            if (sy < 0 || sy >= image.Height)
            {
                continue;
            }

            var row = sy * image.Width;
            var start = (ty * Target.Width) + area.X;
            for (var i = 0; i < columns.Length; i++)
            {
                if (columns[i] < 0)
                {
                    continue;
                }

                var s = (row + columns[i]) * 4;
                var alpha = source[s + 3];
                if (alpha == 255 && tint is null)
                {
                    to[start + i] = from[row + columns[i]];
                }
                else if (alpha != 0)
                {
                    Blend(source, s, target, (start + i) * 4, tint);
                }
            }
        }
    }

    /// <summary>Repeats a source rectangle over a destination rectangle.</summary>
    public void Tile(RgbaImage image, UiRect source, UiRect destination)
    {
        if (source.Width <= 0 || source.Height <= 0)
        {
            return;
        }

        for (var y = 0; y < destination.Height; y += source.Height)
        {
            for (var x = 0; x < destination.Width; x += source.Width)
            {
                DrawPart(
                    image,
                    source.X,
                    source.Y,
                    Math.Min(source.Width, destination.Width - x),
                    Math.Min(source.Height, destination.Height - y),
                    destination.X + x,
                    destination.Y + y);
            }
        }
    }
}
