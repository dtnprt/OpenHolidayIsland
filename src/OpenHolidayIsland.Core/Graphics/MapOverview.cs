using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Graphics;

/// <summary>Content of the "Übersichtskarte", selected by its five buttons.</summary>
public enum MinimapMode
{
    Owner,
    BuildingKind,
    Location,
    Nature,
    Utilisation,
}

public static class MapOverview
{
    private const int BucketSize = 12;
    private const int Last = LegacyMapGrid.LastPlayableCoordinate;

    /// <summary>Width of the minimap: the world at 1/16 scale (two pixels per cell along the iso diagonal).</summary>
    public const int MinimapWidth = (4 * (Last - LegacyMapGrid.FirstPlayableCoordinate)) + 4;

    public const int MinimapHeight = (2 * Last) + 2;

    // Colours sampled from screenshots of the original overview map.
    private static readonly (byte R, byte G, byte B) Sea = (39, 107, 179);
    private static readonly (byte R, byte G, byte B)[] SandRamp = [(155, 123, 83), (155, 123, 83), (175, 143, 99), (195, 163, 119)];
    private static readonly (byte R, byte G, byte B)[] GrassRamp =
        [(0, 99, 0), (0, 111, 0), (0, 123, 0), (0, 143, 0), (0, 167, 0), (0, 187, 0), (0, 211, 0), (0, 231, 0), (27, 243, 27), (75, 247, 75)];

    private static readonly (byte R, byte G, byte B) Plain = (195, 195, 195);

    /// <summary>Pixel of a cell in the minimap (iso projection, rotation 0): world position divided by 16.</summary>
    public static (int X, int Y) CellToMinimap(int row, int col) =>
        ((2 * (row - col)) + (MinimapWidth / 2), row + col);

    /// <summary>Inverse of <see cref="CellToMinimap"/> (cell at an overview pixel, may lie outside the island).</summary>
    public static (int Row, int Col) MinimapToCell(double x, double y)
    {
        var diff = (x - (MinimapWidth / 2)) / 2;
        return ((int)Math.Round((y + diff) / 2), (int)Math.Round((y - diff) / 2));
    }

    /// <summary>
    /// Renders the overview map. <paramref name="utilisation"/> supplies the colour of a building cell in
    /// <see cref="MinimapMode.Utilisation"/>. The "Lagequalität" view shows the location map.
    /// </summary>
    public static RgbaImage RenderMinimap(
        GameSession session,
        MinimapMode mode = MinimapMode.Owner,
        Func<int, int, (byte R, byte G, byte B)?>? utilisation = null,
        int rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(session);
        var image = new RgbaImage(MinimapWidth, MinimapHeight);
        for (var i = 0; i < image.Pixels.Length; i += 4)
        {
            (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2]) = Sea;
            image.Pixels[i + 3] = 255;
        }

        var height = session.RuntimeGrids[0];
        var ground = session.RuntimeGrids[1];
        var buildings = session.RuntimeGrids[2];
        var owners = session.RuntimeGrids[5];
        for (var r = LegacyMapGrid.FirstPlayableCoordinate; r <= Last; r++)
        {
            for (var c = LegacyMapGrid.FirstPlayableCoordinate; c <= Last; c++)
            {
                int g = ground.GetValue(r, c);
                int b = buildings.GetValue(r, c);
                if (g == 2 && b == 0xff)
                {
                    continue;
                }

                int h = height.GetValue(r, c);
                (byte R, byte G, byte B) colour = g switch
                {
                    0 => SandRamp[Math.Clamp(h, 0, SandRamp.Length - 1)],
                    1 => GrassRamp[Math.Clamp(h - 3, 0, GrassRamp.Length - 1)],
                    2 => Sea,
                    4 => (107, 111, 43),
                    >= 10 and <= 54 => ((byte)123, (byte)123, (byte)123),
                    >= 55 and <= 94 => Sea,
                    _ => (91, 91, 91),
                };
                var isBuilding = b != 0xff && b != 12;
                switch (mode)
                {
                    case MinimapMode.Owner when isBuilding:
                        int owner = owners.GetValue(r, c);
                        colour = owner is >= 1 and <= 8 ? PlayerColour(owner - 1) : ((byte)143, (byte)91, (byte)91);
                        break;
                    case MinimapMode.BuildingKind when isBuilding:
                        colour = KindColour(b);
                        break;
                    case MinimapMode.Location:
                        colour = LocationColour(session.Location.At(r, c), r, c);
                        break;
                    case MinimapMode.Nature:
                        colour = b == 12 ? ((byte)0, (byte)231, (byte)0) : g is >= 10 and <= 54 || isBuilding ? ((byte)123, (byte)123, (byte)123) : Plain;
                        break;
                    case MinimapMode.Utilisation:
                        colour = isBuilding ? utilisation?.Invoke(r, c) ?? ((byte)235, (byte)67, (byte)51) : Plain;
                        break;
                }

                var (vr, vc) = (r, c);
                for (var turn = rotation & 3; turn > 0; turn--)
                {
                    (vr, vc) = (vc, LegacyMapGrid.StorageSideLength - 1 - vr); // as the main view turns
                }

                Plot(image, vr, vc, colour);
            }
        }

        return image;
    }

    private static void Plot(RgbaImage image, int row, int col, (byte R, byte G, byte B) colour)
    {
        // A cell covers a 4x2 diamond.
        var (x, y) = CellToMinimap(row, col);
        Span<(int X, int Y)> pixels = [(0, 0), (1, 0), (-1, 1), (0, 1), (1, 1), (2, 1), (0, 2), (1, 2)];
        foreach (var (dx, dy) in pixels)
        {
            if (x + dx >= 0 && x + dx < image.Width && y + dy < image.Height)
            {
                image.SetPixel(x + dx, y + dy, colour.R, colour.G, colour.B, 255);
            }
        }
    }

    private static (byte R, byte G, byte B) PlayerColour(int index) => (index & 7) switch
    {
        0 => (255, 255, 0),
        1 => (255, 167, 0),
        2 => (255, 0, 127),
        3 => (183, 0, 255),
        4 => (255, 115, 255),
        5 => (0, 227, 227),
        6 => (0, 0, 255),
        _ => (0, 255, 119),
    };

    private static (byte R, byte G, byte B) KindColour(int type) => type switch
    {
        >= 88 and <= 107 => (255, 255, 255),
        28 or 32 or 33 => (255, 255, 0),
        >= 39 and <= 50 => (183, 0, 255),
        38 or >= 53 and <= 56 => (235, 67, 51),
        <= 2 or >= 13 and <= 18 => (255, 115, 115),
        _ => (123, 123, 123),
    };

    /// <summary>Green for low, yellow and orange (dithered) for high location values; 127 is neutral.</summary>
    private static (byte R, byte G, byte B) LocationColour(int value, int row, int col)
    {
        var dither = ((row + (2 * col)) % 4) * 6;
        return (value + dither) switch
        {
            < 128 => (31, 163, 31),
            < 150 => (75, 247, 75),
            < 175 => (159, 247, 91),
            < 215 => (243, 243, 91),
            < 245 => (255, 223, 59),
            _ => (255, 191, 43),
        };
    }

    /// <summary>The sand or grass cell closest to (row, col), or that cell itself on a map without land.</summary>
    private static (int Row, int Col) NearestLand(LegacyMapGrid ground, int row, int col)
    {
        var best = (Row: row, Col: col);
        var distance = int.MaxValue;
        for (var r = LegacyMapGrid.FirstPlayableCoordinate; r <= Last; r++)
        {
            for (var c = LegacyMapGrid.FirstPlayableCoordinate; c <= Last; c++)
            {
                var d = ((r - row) * (r - row)) + ((c - col) * (c - col));
                if (d < distance && ground.GetValue(r, c) < 2)
                {
                    (best, distance) = ((r, c), d);
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Finds a sensible initial camera cell: the centre of the 12x12 block holding the most
    /// buildings (palms, building type 12, are ignored). Falls back to the map centre.
    /// </summary>
    public static (int Row, int Col) FindDensestCell(GameSession session)
    {
        var buildings = session.RuntimeGrids[2];
        var buckets = new int[(Last / BucketSize) + 1, (Last / BucketSize) + 1];
        var best = 0;
        var bestCell = NearestLand(session.RuntimeGrids[1], 125, 125);
        for (var r = LegacyMapGrid.FirstPlayableCoordinate; r <= Last; r++)
        {
            for (var c = LegacyMapGrid.FirstPlayableCoordinate; c <= Last; c++)
            {
                var b = buildings.GetValue(r, c);
                if (b == 0xff || b == 12)
                {
                    continue;
                }

                var count = ++buckets[r / BucketSize, c / BucketSize];
                if (count > best)
                {
                    best = count;
                    bestCell = ((r / BucketSize * BucketSize) + (BucketSize / 2), (c / BucketSize * BucketSize) + (BucketSize / 2));
                }
            }
        }

        return bestCell;
    }
}
