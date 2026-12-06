using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Modern;

/// <summary>A small picture of a whole island, derived from the overview map.</summary>
internal static class MapThumbnail
{
    public static RgbaImage Render(GameSession session, int width, int height)
    {
        var map = MapOverview.RenderMinimap(session);
        var sea = (R: map.Pixels[0], G: map.Pixels[1], B: map.Pixels[2]);

        // The part of the map that holds land, with a margin and the proportions of the target.
        int left = map.Width, top = map.Height, right = 0, bottom = 0;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var i = ((y * map.Width) + x) * 4;
                if (map.Pixels[i] != sea.R || map.Pixels[i + 1] != sea.G || map.Pixels[i + 2] != sea.B)
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
                }
            }
        }

        if (left >= right)
        {
            (left, top, right, bottom) = (0, 0, map.Width, map.Height);
        }

        var scale = Math.Max((right - left + 24.0) / width, (bottom - top + 16.0) / height);
        var originX = ((left + right) / 2.0) - (width * scale / 2);
        var originY = ((top + bottom) / 2.0) - (height * scale / 2);
        var result = new RgbaImage(width, height);
        const int Samples = 3;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                int r = 0, g = 0, b = 0;
                for (var j = 0; j < Samples; j++)
                {
                    for (var k = 0; k < Samples; k++)
                    {
                        var sx = (int)Math.Floor(originX + ((x + ((k + 0.5) / Samples)) * scale));
                        var sy = (int)Math.Floor(originY + ((y + ((j + 0.5) / Samples)) * scale));
                        var inside = sx >= 0 && sy >= 0 && sx < map.Width && sy < map.Height;
                        var i = inside ? ((sy * map.Width) + sx) * 4 : 0;
                        r += map.Pixels[i];
                        g += map.Pixels[i + 1];
                        b += map.Pixels[i + 2];
                    }
                }

                const int N = Samples * Samples;
                result.SetPixel(x, y, (byte)(r / N), (byte)(g / N), (byte)(b / N), 255);
            }
        }

        return result;
    }
}
