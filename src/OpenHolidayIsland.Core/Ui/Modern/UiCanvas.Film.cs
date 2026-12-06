namespace OpenHolidayIsland.Core.Ui;

using OpenHolidayIsland.Core.Graphics;

/// <summary>
/// Enlarging the small films (432 x 324) for today's screens, in the modern interface (not in the original).
/// </summary>
public readonly partial struct UiCanvas
{
    /// <summary>
    /// Draws an opaque picture stretched to a rectangle (in units) with the full resolution of the target.
    /// </summary>
    public void DrawFilm(RgbaImage picture, UiRect destination, FilmFilter filter, UiSettings? look = null)
    {
        ArgumentNullException.ThrowIfNull(picture);
        look ??= new UiSettings();
        var (depth, brightness) = (look.FilmLineDepth, look.FilmLineBrightness);
        var whole = Pixels(destination.Offset(_originX, _originY));
        var area = Pixels(_clip).Intersect(whole);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        var smooth = filter != FilmFilter.Pixels;
        var lines = filter == FilmFilter.Lines && whole.Height >= picture.Height * look.FilmLinePixels;
        var columns = new (int Left, int Right, int Weight)[area.Width];
        for (var i = 0; i < columns.Length; i++)
        {
            columns[i] = Sample(area.X - whole.X + i, whole.Width, picture.Width, smooth);
        }

        var source = picture.Pixels;
        var target = Target.Pixels;
        var targetWidth = Target.Width;
        Parallel.For(area.Y, area.Bottom, y =>
        {
            var (upper, lower, below) = Sample(y - whole.Y, whole.Height, picture.Height, smooth);
            var gain = 256;
            if (lines)
            {
                // bright in the middle of a film line, dark between two lines
                var line = (y - whole.Y + 0.5) * picture.Height / whole.Height;
                var gap = 0.5 + (0.5 * Math.Cos(2 * Math.PI * (line - Math.Floor(line))));
                gain = (int)(256 * brightness * (1 - (depth * gap)));
            }

            var top = upper * picture.Width * 4;
            var bottom = lower * picture.Width * 4;
            var d = ((y * targetWidth) + area.X) * 4;
            foreach (var (left, right, weight) in columns)
            {
                for (var channel = 0; channel < 3; channel++)
                {
                    var l = (left * 4) + channel;
                    var r = (right * 4) + channel;
                    var first = (source[top + l] * (256 - weight)) + (source[top + r] * weight);
                    var second = (source[bottom + l] * (256 - weight)) + (source[bottom + r] * weight);
                    var value = ((first * (256 - below)) + (second * below)) >> 16;
                    target[d + channel] = (byte)Math.Min(255, (value * gain) >> 8);
                }

                target[d + 3] = 255;
                d += 4;
            }
        });
    }

    // The two source pixels around target pixel i of size pixels, and the weight of the second in 1/256.
    private static (int First, int Second, int Weight) Sample(int i, int size, int sourceSize, bool smooth)
    {
        if (!smooth)
        {
            var nearest = (int)((long)i * sourceSize / size);
            return (nearest, nearest, 0);
        }

        var at = Math.Clamp(((i + 0.5) * sourceSize / size) - 0.5, 0, sourceSize - 1);
        var first = (int)at;
        return (first, Math.Min(sourceSize - 1, first + 1), (int)((at - first) * 256));
    }
}
