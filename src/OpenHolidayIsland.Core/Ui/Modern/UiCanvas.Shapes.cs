namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Anti-aliased shapes for the modern interface. They are computed in target pixels, so edges stay sharp at any
/// <see cref="Scale"/>; large areas are shared between the processor cores.
/// </summary>
public readonly partial struct UiCanvas
{
    private const int ParallelPixels = 60_000;

    /// <summary>
    /// Blends a one-byte-per-pixel mask (glyphs) given in target pixels at (x, y) target pixels from the
    /// origin, each mask pixel <paramref name="repeat"/> pixels wide.
    /// </summary>
    public void Mask(int x, int y, int width, int height, byte[] coverage, UiColor color, int alpha = 255, int repeat = 1)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        var left = ToPixels(_originX) + x;
        var top = ToPixels(_originY) + y;
        var area = Pixels(_clip).Intersect(new UiRect(left, top, width * repeat, height * repeat));
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var row = (ty - top) / repeat * width;
            for (var tx = area.X; tx < area.Right; tx++)
            {
                Mix(Target, tx, ty, color, coverage[row + ((tx - left) / repeat)] * alpha / 255);
            }
        }
    }

    /// <summary>A filled rectangle with rounded corners; <paramref name="alpha"/> 0..255.</summary>
    public void Round(UiRect rect, int radius, UiColor color, int alpha = 255)
    {
        var shape = Pixels(rect.Offset(_originX, _originY));
        var corner = ToPixels(radius);
        var area = Pixels(_clip).Intersect(shape);
        var target = Target;
        Rows(area, ty =>
        {
            for (var tx = area.X; tx < area.Right; tx++)
            {
                var cover = Cover(shape, corner, tx, ty);
                if (cover > 0)
                {
                    Mix(target, tx, ty, color, (int)(alpha * cover));
                }
            }
        });
    }

    /// <summary>
    /// A filled convex polygon (corners in units, in order around it); a pixel belongs to it when its centre does,
    /// so neighbouring polygons that share an edge neither overlap nor leave a gap.
    /// </summary>
    public void Polygon(ReadOnlySpan<(int X, int Y)> corners, UiColor color, int alpha = 255)
    {
        if (corners.Length < 3)
        {
            return;
        }

        Span<(double X, double Y)> points = stackalloc (double X, double Y)[corners.Length];
        double top = double.MaxValue, bottom = double.MinValue;
        for (var i = 0; i < corners.Length; i++)
        {
            points[i] = ((corners[i].X + _originX) * Scale, (corners[i].Y + _originY) * Scale);
            top = Math.Min(top, points[i].Y);
            bottom = Math.Max(bottom, points[i].Y);
        }

        var clip = Pixels(_clip);
        var first = Math.Max(clip.Y, (int)Math.Ceiling(top - 0.5));
        var last = Math.Min(clip.Bottom - 1, (int)Math.Floor(bottom - 0.5));
        for (var ty = first; ty <= last; ty++)
        {
            var y = ty + 0.5;
            double left = double.MaxValue, right = double.MinValue;
            for (var i = 0; i < points.Length; i++)
            {
                var (a, b) = (points[i], points[(i + 1) % points.Length]);
                if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                {
                    var x = a.X + ((y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }

            var from = Math.Max(clip.X, (int)Math.Ceiling(left - 0.5));
            var to = Math.Min(clip.Right - 1, (int)Math.Ceiling(right - 0.5) - 1);
            for (var tx = from; tx <= to; tx++)
            {
                Mix(Target, tx, ty, color, alpha);
            }
        }
    }

    /// <summary>A rounded outline, one target pixel wide.</summary>
    public void Outline(UiRect rect, int radius, UiColor color, int alpha = 255)
    {
        var shape = Pixels(rect.Offset(_originX, _originY));
        var corner = ToPixels(radius);
        var inner = new UiRect(shape.X + 1, shape.Y + 1, shape.Width - 2, shape.Height - 2);
        var area = Pixels(_clip).Intersect(shape);
        for (var ty = area.Y; ty < area.Bottom; ty++)
        {
            var edgeRow = ty <= shape.Y + corner || ty >= shape.Bottom - 1 - corner;
            for (var tx = area.X; tx < area.Right; tx++)
            {
                if (!edgeRow && tx > shape.X && tx < shape.Right - 1)
                {
                    tx = shape.Right - 2;
                    continue;
                }

                var cover = Cover(shape, corner, tx, ty) - Cover(inner, corner - 1, tx, ty);
                if (cover > 0)
                {
                    Mix(Target, tx, ty, color, (int)(alpha * cover));
                }
            }
        }
    }

    /// <summary>Darkens the surroundings of a rounded rectangle, a little below it.</summary>
    public void Shadow(UiRect rect, int radius, int spread, int strength)
    {
        var shape = Pixels(rect.Offset(_originX, _originY));
        var corner = ToPixels(radius);
        var reach = ToPixels(spread);
        var cast = shape.Offset(0, reach / 3);
        var area = Pixels(_clip).Intersect(new UiRect(cast.X - reach, cast.Y - reach, cast.Width + (2 * reach), cast.Height + (2 * reach)));
        var target = Target;
        var black = new UiColor(0, 0, 0);
        Rows(area, ty =>
        {
            var inside = ty >= shape.Y + corner && ty < shape.Bottom - corner;
            for (var tx = area.X; tx < area.Right; tx++)
            {
                if (inside && tx == shape.X)
                {
                    tx += shape.Width - 1;
                    continue;
                }

                var open = 1 - Cover(shape, corner, tx, ty);
                if (open <= 0)
                {
                    continue;
                }

                var fade = 1 - (Math.Max(0, Distance(cast, corner, tx, ty)) / reach);
                if (fade > 0)
                {
                    Mix(target, tx, ty, black, (int)(strength * fade * fade * open));
                }
            }
        });
    }

    /// <summary>
    /// "Frosted glass": blurs what is already there within a rounded rectangle and lays
    /// <paramref name="tint"/> with <paramref name="alpha"/> over it.
    /// </summary>
    public void Frost(UiRect rect, int radius, UiColor tint, int alpha)
    {
        var shape = Pixels(rect.Offset(_originX, _originY));
        var corner = ToPixels(radius);
        var area = Pixels(_clip).Intersect(shape);
        var cell = ToPixels(4);
        if (area.Width < cell || area.Height < cell)
        {
            Round(rect, radius, tint, alpha);
            return;
        }

        var columns = (area.Width + cell - 1) / cell;
        var rows = (area.Height + cell - 1) / cell;
        var small = Shrink(Target, area, cell, columns, rows);
        Smooth(small, columns, rows, 1, columns);
        Smooth(small, rows, columns, columns, 1);
        alpha = Math.Clamp(alpha, 0, 255);
        var target = Target;

        // Back to full size with bilinear interpolation (fixed point, 8 bits), tinted on the way.
        Rows(area, ty =>
        {
            var pixels = target.Pixels;
            var fy = Math.Clamp((((ty - area.Y) * 256) - (128 * (cell - 1))) / cell, 0, (rows - 1) * 256);
            var y0 = (fy >> 8) * columns;
            var y1 = Math.Min(rows - 1, (fy >> 8) + 1) * columns;
            var wy = fy & 255;
            var edgeRow = ty < shape.Y + corner || ty >= shape.Bottom - corner;
            Span<int> add = [tint.R * alpha, tint.G * alpha, tint.B * alpha];
            for (var tx = area.X; tx < area.Right; tx++)
            {
                var cover = edgeRow ? Cover(shape, corner, tx, ty) : 1;
                if (cover <= 0)
                {
                    continue;
                }

                var fx = Math.Clamp((((tx - area.X) * 256) - (128 * (cell - 1))) / cell, 0, (columns - 1) * 256);
                var x0 = fx >> 8;
                var x1 = Math.Min(columns - 1, x0 + 1);
                var wx = fx & 255;
                var i = ((ty * target.Width) + tx) * 4;
                for (var c = 0; c < 3; c++)
                {
                    var upper = (small[((y0 + x0) * 3) + c] * (256 - wx)) + (small[((y0 + x1) * 3) + c] * wx);
                    var lower = (small[((y1 + x0) * 3) + c] * (256 - wx)) + (small[((y1 + x1) * 3) + c] * wx);
                    var value = ((upper * (256 - wy)) + (lower * wy)) >> 16;
                    value = ((value * (255 - alpha)) + add[c] + 127) / 255;
                    pixels[i + c] = cover >= 1 ? (byte)value : (byte)((value * cover) + (pixels[i + c] * (1 - cover)));
                }
            }
        });
    }

    private static void Rows(UiRect area, Action<int> row)
    {
        if ((long)area.Width * area.Height < ParallelPixels)
        {
            for (var y = area.Y; y < area.Bottom; y++)
            {
                row(y);
            }
        }
        else
        {
            Parallel.For(area.Y, area.Bottom, row);
        }
    }

    // The average colour of every cell of the area.
    private static int[] Shrink(Graphics.RgbaImage image, UiRect area, int cell, int columns, int rows)
    {
        var small = new int[columns * rows * 3];
        Rows(new UiRect(0, 0, columns * cell * cell, rows), row =>
        {
            var pixels = image.Pixels;
            for (var column = 0; column < columns; column++)
            {
                int r = 0, g = 0, b = 0, n = 0;
                var right = Math.Min(area.Right, area.X + ((column + 1) * cell));
                for (var y = area.Y + (row * cell); y < Math.Min(area.Bottom, area.Y + ((row + 1) * cell)); y++)
                {
                    for (var x = area.X + (column * cell); x < right; x++)
                    {
                        var i = ((y * image.Width) + x) * 4;
                        r += pixels[i];
                        g += pixels[i + 1];
                        b += pixels[i + 2];
                        n++;
                    }
                }

                var o = ((row * columns) + column) * 3;
                (small[o], small[o + 1], small[o + 2]) = (r / n, g / n, b / n);
            }
        });
        return small;
    }

    // A box filter of five cells along one direction.
    private static void Smooth(int[] image, int length, int lines, int step, int lineStep)
    {
        var line = new int[length * 3];
        for (var l = 0; l < lines; l++)
        {
            for (var i = 0; i < length; i++)
            {
                for (var c = 0; c < 3; c++)
                {
                    line[(i * 3) + c] = image[(((l * lineStep) + (i * step)) * 3) + c];
                }
            }

            for (var i = 0; i < length; i++)
            {
                for (var c = 0; c < 3; c++)
                {
                    var sum = 0;
                    for (var k = -2; k <= 2; k++)
                    {
                        sum += line[(Math.Clamp(i + k, 0, length - 1) * 3) + c];
                    }

                    image[(((l * lineStep) + (i * step)) * 3) + c] = sum / 5;
                }
            }
        }
    }

    /// <summary>Signed distance of the centre of pixel (x, y) to the edge of the rounded rectangle.</summary>
    private static double Distance(UiRect rect, int radius, int x, int y)
    {
        var halfX = rect.Width / 2.0;
        var halfY = rect.Height / 2.0;
        var r = Math.Clamp(radius, 0, Math.Min(halfX, halfY));
        var dx = Math.Abs(x + 0.5 - rect.X - halfX) - (halfX - r);
        var dy = Math.Abs(y + 0.5 - rect.Y - halfY) - (halfY - r);
        var outside = dx > 0 && dy > 0 ? Math.Sqrt((dx * dx) + (dy * dy)) : Math.Max(dx, dy);
        return outside - r;
    }

    private static double Cover(UiRect rect, int radius, int x, int y)
    {
        if (x < rect.X || y < rect.Y || x >= rect.Right || y >= rect.Bottom)
        {
            return 0;
        }

        var corner = (x < rect.X + radius || x >= rect.Right - radius) && (y < rect.Y + radius || y >= rect.Bottom - radius);
        return corner ? Math.Clamp(0.5 - Distance(rect, radius, x, y), 0, 1) : 1;
    }

    private static void Mix(Graphics.RgbaImage image, int tx, int ty, UiColor color, int alpha)
    {
        if (alpha <= 0)
        {
            return;
        }

        alpha = Math.Min(alpha, 255);
        var pixels = image.Pixels;
        var i = ((ty * image.Width) + tx) * 4;
        pixels[i] = (byte)(((color.R * alpha) + (pixels[i] * (255 - alpha)) + 127) / 255);
        pixels[i + 1] = (byte)(((color.G * alpha) + (pixels[i + 1] * (255 - alpha)) + 127) / 255);
        pixels[i + 2] = (byte)(((color.B * alpha) + (pixels[i + 2] * (255 - alpha)) + 127) / 255);
        pixels[i + 3] = 255;
    }
}
