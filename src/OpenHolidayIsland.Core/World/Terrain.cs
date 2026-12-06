namespace OpenHolidayIsland.Core.World;

/// <summary>
/// Terrain geometry of the map layers. The height layer stores vertex heights: cell (row, col) has the
/// corners (row-1, col-1), (row-1, col), (row, col-1) and (row, col). The slope shape (layer 3) is a pure
/// function of the four corner heights relative to the lowest one; the table below holds without exception
/// for every cell of all shipped scenarios.
/// </summary>
public static class Terrain
{
    public const int FlatShape = 16;
    public const int MaxHeight = 19;

    private static readonly Dictionary<(int, int, int, int), int> Shapes = new()
    {
        [(0, 0, 0, 0)] = 16,
        [(0, 0, 0, 1)] = 6,
        [(0, 0, 1, 0)] = 7,
        [(0, 0, 1, 1)] = 2,
        [(0, 1, 0, 0)] = 5,
        [(0, 1, 0, 1)] = 1,
        [(0, 1, 1, 0)] = 18,
        [(0, 1, 1, 1)] = 14,
        [(0, 1, 1, 2)] = 10,
        [(1, 0, 0, 0)] = 4,
        [(1, 0, 0, 1)] = 17,
        [(1, 0, 1, 0)] = 3,
        [(1, 0, 1, 1)] = 15,
        [(1, 0, 2, 1)] = 11,
        [(1, 1, 0, 0)] = 0,
        [(1, 1, 0, 1)] = 13,
        [(1, 1, 1, 0)] = 12,
        [(1, 2, 0, 1)] = 9,
        [(2, 1, 1, 0)] = 8,
    };

    /// <summary>
    /// Shape for the corner heights (row-1,col-1), (row-1,col), (row,col-1), (row,col), or -1 if the
    /// combination cannot be drawn (adjacent corners differ by more than one level).
    /// </summary>
    public static int ShapeFor(int northWest, int northEast, int southWest, int southEast)
    {
        var min = Math.Min(Math.Min(northWest, northEast), Math.Min(southWest, southEast));
        return Shapes.TryGetValue((northWest - min, northEast - min, southWest - min, southEast - min), out var s) ? s : -1;
    }

    /// <summary>
    /// Height changes needed to move vertex (row, col) by <paramref name="delta"/> (+1/-1) while keeping
    /// neighbouring vertices at most one level apart. Returns null if a limit would be exceeded.
    /// </summary>
    public static Dictionary<(int Row, int Col), int>? PlanVertexChange(LegacyMapGrid heights, int row, int col, int delta)
    {
        ArgumentNullException.ThrowIfNull(heights);
        if (!Inside(row, col) || Math.Abs(delta) != 1)
        {
            return null;
        }

        var changes = new Dictionary<(int, int), int>();
        var queue = new Queue<(int Row, int Col, int Height)>();
        queue.Enqueue((row, col, heights.GetValue(row, col) + delta));
        while (queue.Count > 0)
        {
            var (r, c, h) = queue.Dequeue();
            var current = changes.TryGetValue((r, c), out var planned) ? planned : heights.GetValue(r, c);
            if (delta > 0 ? current >= h : current <= h)
            {
                continue;
            }

            if (h < 0 || h > MaxHeight || changes.Count > 400)
            {
                return null;
            }

            changes[(r, c)] = h;
            foreach (var (nr, nc) in new[] { (r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1) })
            {
                if (Inside(nr, nc))
                {
                    queue.Enqueue((nr, nc, h - delta));
                }
            }
        }

        return changes.Count == 0 ? null : changes;
    }

    private static bool Inside(int row, int col) => row > 1 && col > 1 && row < 248 && col < 248;
}
