namespace OpenHolidayIsland.Core.World;

/// <summary>
/// The islands of a map: connected (4-neighbour) areas of cells whose height is not zero. The original keeps
/// one record per such area and merges or splits them when land is raised or lowered (1078:0B00..0D00);
/// guests, demand and the island quality are evaluated per record.
/// </summary>
public sealed class IslandMap
{
    private const int First = LegacyMapGrid.FirstPlayableCoordinate;
    private const int Last = LegacyMapGrid.LastPlayableCoordinate;
    private const int Side = Last + 2;

    private readonly int[] _ids;

    private IslandMap(int[] ids, IReadOnlyList<int> areas)
    {
        _ids = ids;
        Areas = areas;
    }

    /// <summary>Land cells of every island, indexed by island number.</summary>
    public IReadOnlyList<int> Areas { get; }

    public int Count => Areas.Count;

    /// <summary>Island number of a cell, or -1 for water and cells outside the map.</summary>
    public int At(int row, int col) =>
        row >= 0 && col >= 0 && row < Side && col < Side ? _ids[(row * Side) + col] : -1;

    public static IslandMap Compute(LegacyMapGrid heights)
    {
        ArgumentNullException.ThrowIfNull(heights);
        var ids = new int[Side * Side];
        Array.Fill(ids, -1);
        var areas = new List<int>();
        var open = new Stack<(int Row, int Col)>();
        for (var r = First; r <= Last; r++)
        {
            for (var c = First; c <= Last; c++)
            {
                if (ids[(r * Side) + c] >= 0 || heights.GetValue(r, c) == 0)
                {
                    continue;
                }

                var id = areas.Count;
                var area = 0;
                ids[(r * Side) + c] = id;
                open.Push((r, c));
                while (open.TryPop(out var cell))
                {
                    area++;
                    Visit(cell.Row - 1, cell.Col);
                    Visit(cell.Row + 1, cell.Col);
                    Visit(cell.Row, cell.Col - 1);
                    Visit(cell.Row, cell.Col + 1);
                }

                areas.Add(area);

                void Visit(int row, int col)
                {
                    if (row >= First && col >= First && row <= Last && col <= Last &&
                        ids[(row * Side) + col] < 0 && heights.GetValue(row, col) != 0)
                    {
                        ids[(row * Side) + col] = id;
                        open.Push((row, col));
                    }
                }
            }
        }

        return new IslandMap(ids, areas);
    }
}
