namespace OpenHolidayIsland.Core.World;

/// <summary>
/// Lets rivers run from the highlands to the sea over a height field (vertex heights, as in
/// <see cref="IslandGenerator"/>). The method follows the original's observable rules (tile values and the way a
/// bed is cut and sloped, checked against the reference run): a river starts with two cells at a height of at
/// least 3, flattens the cell it flows through or lets it fall by one level, turns towards the lowest ground and
/// ends at the sea. A river that runs into itself or cannot be cut is taken away again; its cuts stay.
/// </summary>
internal sealed class RiverGenerator
{
    /// <summary>Ground value of the first river tile; the pieces of a river are 0x3B..0x5E.</summary>
    public const int FirstTile = 0x37;

    private const int Last = 250;
    private const int TooHigh = 20;
    private const int Attempts = 40;

    // Drop of the corners (x, y), (x-1, y), (x, y-1), (x-1, y-1) for a fall in direction 0..3.
    private static readonly int[][] Drop = [[1, 1, 0, 0], [1, 0, 1, 0], [0, 0, 1, 1], [0, 1, 0, 1]];

    private readonly int[,] _h;
    private readonly Random _random;
    private readonly Dictionary<(int, int), int> _tiles = [];
    private readonly Dictionary<(int, int), int> _flat = [];

    private RiverGenerator(int[,] heights, Random random)
    {
        _h = heights;
        _random = random;
    }

    /// <summary>The river tiles by cell (row, column) after cutting <paramref name="count"/> rivers into the heights.</summary>
    public static IReadOnlyDictionary<(int Row, int Col), int> Run(int[,] heights, int count, Random random)
    {
        var generator = new RiverGenerator(heights, random);
        for (var i = 0; i < count; i++)
        {
            // The original gives up on a river that fails; this generator's terrain is rougher, so it tries again.
            for (var attempt = 0; attempt < Attempts && !generator.River(); attempt++)
            {
            }
        }

        return generator._tiles.ToDictionary(p => p.Key, p => p.Value);
    }

    private static (int X, int Y) Step((int X, int Y) p, int dir) => dir switch
    {
        0 => (p.X, p.Y + 1),
        1 => (p.X + 1, p.Y),
        2 => (p.X, p.Y - 1),
        _ => (p.X - 1, p.Y),
    };

    private static bool Inside(int x, int y) => x >= 0 && y >= 0 && x <= Last && y <= Last;

    private int H(int x, int y) => Inside(x, y) ? _h[x, y] : 0;

    private bool IsRiver(int x, int y) => _tiles.ContainsKey((x, y));

    private int MinH(int x, int y) =>
        x <= 0 || x >= Last || y <= 0 || y >= Last ? 0 : Math.Min(Math.Min(H(x, y), H(x - 1, y)), Math.Min(H(x, y - 1), H(x - 1, y - 1)));

    private int MaxH(int x, int y) =>
        x <= 0 || x >= Last || y <= 0 || y >= Last ? 0 : Math.Max(Math.Max(H(x, y), H(x - 1, y)), Math.Max(H(x, y - 1), H(x - 1, y - 1)));

    private bool Touches(int x, int y) => IsRiver(x, y) || IsRiver(x + 1, y) || IsRiver(x, y + 1) || IsRiver(x + 1, y + 1);

    private bool Raise(int x, int y)
    {
        if (Touches(x, y))
        {
            return false;
        }

        _h[x, y]++;
        foreach (var (nx, ny) in new[] { (x + 1, y), (x, y + 1), (x - 1, y), (x, y - 1) })
        {
            if (Inside(nx, ny) && _h[x, y] - _h[nx, ny] == 2 && !Raise(nx, ny))
            {
                return false;
            }
        }

        return true;
    }

    private bool Lower(int x, int y)
    {
        if (Touches(x, y))
        {
            return false;
        }

        _h[x, y]--;
        foreach (var (nx, ny) in new[] { (x + 1, y), (x, y + 1), (x - 1, y), (x, y - 1) })
        {
            if (Inside(nx, ny) && _h[nx, ny] - _h[x, y] == 2 && !Lower(nx, ny))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Moves one corner by one level with all that follows; nothing changes if it fails.</summary>
    private bool Move(int x, int y, int delta)
    {
        if (delta > 0 && (_h[x, y] >= TooHigh || _h[x, y] > 248 - x || _h[x, y] > y - 2 || _h[x, y] > x - 2 || _h[x, y] > 248 - y))
        {
            return false;
        }

        if (delta < 0 && _h[x, y] == 0)
        {
            return false;
        }

        var backup = (int[,])_h.Clone();
        if (delta > 0 ? Raise(x, y) : Lower(x, y))
        {
            return true;
        }

        Array.Copy(backup, _h, backup.Length);
        return false;
    }

    private bool SetVertex(int x, int y, int target)
    {
        if (x <= 0 || y <= 0 || x >= Last || y >= Last)
        {
            return false;
        }

        while (_h[x, y] < target)
        {
            if (!Move(x, y, 1))
            {
                return false;
            }
        }

        while (_h[x, y] > target)
        {
            if (!Move(x, y, -1))
            {
                return false;
            }
        }

        return true;
    }

    private bool Flatten(int x, int y, int level) =>
        SetVertex(x, y, level) && SetVertex(x - 1, y, level) && SetVertex(x, y - 1, level) && SetVertex(x - 1, y - 1, level);

    private bool Slope(int x, int y, int level, int dir)
    {
        var drop = Drop[dir];
        return SetVertex(x, y, level - drop[0]) && SetVertex(x - 1, y, level - drop[1]) &&
               SetVertex(x, y - 1, level - drop[2]) && SetVertex(x - 1, y - 1, level - drop[3]);
    }

    private int Ground(int x, int y)
    {
        int a = H(x - 1, y - 1), b = H(x - 1, y), c = H(x, y - 1), d = H(x, y);
        var min = Math.Min(Math.Min(a, b), Math.Min(c, d));
        var max = Math.Max(Math.Max(a, b), Math.Max(c, d));
        return min == 0 ? 2 : max <= 2 ? 0 : min >= 3 ? 1 : 4;
    }

    private int Shape(int x, int y) => Terrain.ShapeFor(H(x - 1, y - 1), H(x - 1, y), H(x, y - 1), H(x, y)) is var s and >= 0 ? s : Terrain.FlatShape;

    private int NeighbourRivers(int x, int y) =>
        (IsRiver(x - 1, y) ? 1 : 0) + (IsRiver(x + 1, y) ? 1 : 0) + (IsRiver(x, y - 1) ? 1 : 0) + (IsRiver(x, y + 1) ? 1 : 0);

    private int Evaluate(int x, int y)
    {
        if (x < 1 || y < 1 || x > 249 || y > 249 || NeighbourRivers(x, y) > 0)
        {
            return 0xffff;
        }

        return H(x - 1, y) + H(x, y - 1) + H(x, y) + H(x - 1, y - 1);
    }

    /// <summary>The direction towards the lowest ground, looking further out until one is left (never straight back).</summary>
    private int ChooseDirection(int x, int y, int dir, int[,] toSea)
    {
        // Rivers of this generator's terrain would wander over plateaus when only the lowest neighbouring ground
        // counts, so the way to the nearest sea decides first and the original's rule only breaks ties.
        var best = -1;
        var bestScore = (int.MaxValue, 0, 0);
        for (var k = 0; k < 4; k++)
        {
            if (k == (dir + 2) % 4)
            {
                continue;
            }

            var (nx, ny) = Step((x, y), k);
            var score = Evaluate(nx, ny) == 0xffff ? int.MaxValue : toSea[nx, ny];
            var candidate = (score, k == dir ? 0 : 1, Evaluate(nx, ny));
            if (score != int.MaxValue && candidate.CompareTo(bestScore) < 0)
            {
                best = k;
                bestScore = candidate;
            }
        }

        return best >= 0 ? best : ChooseLowest(x, y, dir);
    }

    /// <summary>Distance in steps to the nearest sea cell for every cell.</summary>
    private int[,] DistanceToSea()
    {
        var dist = new int[Last + 1, Last + 1];
        var queue = new Queue<(int, int)>();
        for (var x = 0; x <= Last; x++)
        {
            for (var y = 0; y <= Last; y++)
            {
                if (MaxH(x, y) == 0)
                {
                    queue.Enqueue((x, y));
                }
                else
                {
                    dist[x, y] = int.MaxValue;
                }
            }
        }

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            for (var k = 0; k < 4; k++)
            {
                var (nx, ny) = Step((x, y), k);
                if (Inside(nx, ny) && dist[nx, ny] == int.MaxValue)
                {
                    dist[nx, ny] = dist[x, y] + 1;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return dist;
    }

    private int ChooseLowest(int x, int y, int dir)
    {
        var open = new[] { true, true, true, true }; // y-d, x-d, y+d, x+d
        var value = new int[4];
        if (dir is >= 0 and <= 3)
        {
            open[dir] = false;
            value[dir] = 0xffff;
        }

        for (var d = 1; d < 260; d++)
        {
            if (open[0]) { value[0] = Evaluate(x, y - d); }
            if (open[1]) { value[1] = Evaluate(x - d, y); }
            if (open[2]) { value[2] = Evaluate(x, y + d); }
            if (open[3]) { value[3] = Evaluate(x + d, y); }
            var min = value.Min();
            for (var k = 0; k < 4; k++)
            {
                if (value[k] > min)
                {
                    open[k] = false;
                    value[k] = 0xffff;
                }
            }

            if (open.Count(o => o) <= 1)
            {
                break;
            }
        }

        var result = dir;
        if (open[1]) { result = 3; }
        if (open[0]) { result = 2; }
        if (open[2]) { result = 0; }
        if (open[3]) { result = 1; }
        return result;
    }

    /// <summary>The river tile for a cell entered going <paramref name="dir"/> and left going <paramref name="next"/>.</summary>
    private int? Bend(int x, int y, int dir, int next)
    {
        var ground = Ground(x, y);
        var shape = Shape(x, y);
        int? Pick(int sand, int grass, int transition, int sea) => ground switch
        {
            0 => sand,
            1 => grass,
            4 => transition >= 0 ? transition : null,
            2 => sea >= 0 ? sea : null,
            _ => null,
        };

        return (dir, next) switch
        {
            (0, 0) when shape == 0x10 => Pick(4, 5, -1, -1),
            (0, 0) when shape == 3 => Pick(0x19, 0x1a, 0x1b, 0x1f),
            (0, 1) => Pick(0xc, 0xd, -1, -1),
            (0, 3) => Pick(0xa, 0xb, -1, -1),
            (1, 0) => Pick(8, 9, -1, -1),
            (1, 1) when shape == 0x10 => Pick(6, 7, -1, -1),
            (1, 1) when shape == 0 => Pick(0x10, 0x11, 0x12, 0x1c),
            (1, 2) => Pick(0xa, 0xb, -1, -1),
            (2, 1) => Pick(0xe, 0xf, -1, -1),
            (2, 2) when shape == 0x10 => Pick(4, 5, -1, -1),
            (2, 2) when shape == 1 => Pick(0x13, 0x14, 0x15, 0x1d),
            (2, 3) => Pick(8, 9, -1, -1),
            (3, 0) => Pick(0xe, 0xf, -1, -1),
            (3, 2) => Pick(0xc, 0xd, -1, -1),
            (3, 3) when shape == 0x10 => Pick(6, 7, -1, -1),
            (3, 3) when shape == 2 => Pick(0x16, 0x17, 0x18, 0x1e),
            _ => null,
        };
    }

    private bool River()
    {
        (int X, int Y) p = (0, 0);
        var tries = 0;
        do
        {
            tries++;
            p = (_random.Next(1, 250), _random.Next(1, 250));
        }
        while (tries < 1500 && MinH(p.X, p.Y) < 4);
        if (tries >= 1500)
        {
            return true; // no highland at all: nothing to try
        }

        var dir = _random.Next(4);
        var next = Step(p, dir);
        var level = Math.Min(MinH(p.X, p.Y), MinH(next.X, next.Y));
        if (level < 3 || !Flatten(p.X, p.Y, level) || !Flatten(next.X, next.Y, level))
        {
            return false;
        }

        var path = new List<(int, int)> { (p.X, p.Y), (next.X, next.Y) };
        _tiles[(p.X, p.Y)] = (dir * 2) + 0x57;
        _tiles[(next.X, next.Y)] = (dir * 2) + 0x58;
        p = Step(next, dir);
        var toSea = DistanceToSea();
        var failed = false;
        while (MaxH(p.X, p.Y) != 0)
        {
            var hh = dir <= 1 ? H(p.X - 1, p.Y - 1) : H(p.X, p.Y);
            var nd = dir;
            bool ok;
            if (MaxH(p.X, p.Y) > hh)
            {
                ok = Flatten(p.X, p.Y, hh);
                if (ok)
                {
                    nd = ChooseDirection(p.X, p.Y, dir, toSea);
                }
            }
            else
            {
                ok = Slope(p.X, p.Y, Math.Max(hh, 1), dir);
            }

            if (!ok || NeighbourRivers(p.X, p.Y) > 1)
            {
                failed = true;
                break;
            }

            if (Bend(p.X, p.Y, dir, nd) is { } tile)
            {
                _tiles[(p.X, p.Y)] = tile + FirstTile;
                path.Add((p.X, p.Y));
            }

            p = Step(p, nd);
            dir = nd;
            if (path.Count > 2000)
            {
                failed = true;
                break;
            }
        }

        if (failed)
        {
            foreach (var cell in path)
            {
                _tiles.Remove(cell);
            }
        }

        return !failed;
    }
}
