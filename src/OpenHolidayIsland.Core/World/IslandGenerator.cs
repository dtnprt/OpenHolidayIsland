namespace OpenHolidayIsland.Core.World;

public enum IslandShape
{
    Atoll,
    Archipelago,
    SingleIsland,
}

/// <summary>Options of the start dialog: shape, relief and land amount (0 low .. 2 high).</summary>
public sealed record IslandOptions(IslandShape Shape = IslandShape.Archipelago, int Relief = 1, int Land = 1, int Seed = 1996, int Rivers = 2, IslandHeightTables? Tables = null);

/// <summary>
/// Creates a new island map for a standard game. This is <b>not the original generator</b> (not reverse
/// engineered); it only follows the verified map rules: vertex heights differ by at most one between
/// neighbours, shapes follow from the corners, sea at height 0, sand low, grass higher up. Rivers are cut
/// by <see cref="RiverGenerator"/> in the way the original lets them flow.
/// </summary>
public static class IslandGenerator
{
    private const int Size = LegacyMapGrid.StorageSideLength;
    private const int Last = LegacyMapGrid.LastPlayableCoordinate;
    private const int Border = 6;
    private const byte Palm = 12;
    private const byte NoBuilding = 0xff;

    public static void Generate(IReadOnlyList<LegacyMapGrid> grids, IslandOptions options)
    {
        ArgumentNullException.ThrowIfNull(grids);
        ArgumentNullException.ThrowIfNull(options);
        var random = new Random(options.Seed);
        var heights = Heights(options, random);
        var rivers = RiverGenerator.Run(heights, options.Rivers, random);

        for (var r = LegacyMapGrid.FirstPlayableCoordinate; r <= Last; r++)
        {
            for (var c = LegacyMapGrid.FirstPlayableCoordinate; c <= Last; c++)
            {
                int a = heights[r - 1, c - 1], b = heights[r - 1, c], d = heights[r, c - 1], e = heights[r, c];
                var min = Math.Min(Math.Min(a, b), Math.Min(d, e));
                var max = Math.Max(Math.Max(a, b), Math.Max(d, e));
                var ground = min == 0 ? 2 : max <= 2 ? 0 : min >= 3 ? 1 : 4;
                var river = 0;
                if (rivers.TryGetValue((r, c), out river))
                {
                    ground = river;
                }

                var shape = Terrain.ShapeFor(a, b, d, e);
                grids[0].SetValue(r, c, (byte)e);
                grids[1].SetValue(r, c, (byte)ground);
                grids[3].SetValue(r, c, (byte)(shape < 0 ? Terrain.FlatShape : shape));
                var palm = ground is 0 or 1 && random.Next(100) < (ground == 0 ? 7 : 5);
                grids[2].SetValue(r, c, palm ? Palm : NoBuilding);
                grids[4].SetValue(r, c, (byte)(river > 0 ? 0 : random.Next(palm ? 8 : 240)));
                grids[5].SetValue(r, c, 0);
                grids[6].SetValue(r, c, 0);
                grids[7].SetValue(r, c, NoBuilding);
                grids[8].SetValue(r, c, NoBuilding);
            }
        }
    }

    /// <summary>
    /// Location quality for a generated island (not original): neutral at sea, rising towards the interior
    /// with some noise, in the value range seen in the shipped maps.
    /// </summary>
    public static void GenerateLocation(IReadOnlyList<LegacyMapGrid> grids, LocationMap location, int seed)
    {
        ArgumentNullException.ThrowIfNull(grids);
        ArgumentNullException.ThrowIfNull(location);
        var noise = new Noise(new Random(seed + 1), 18);
        for (var r = 0; r < Size; r += 2)
        {
            for (var c = 0; c < Size; c += 2)
            {
                var land = 0;
                var samples = 0;
                for (var dr = -8; dr <= 8; dr += 4)
                {
                    for (var dc = -8; dc <= 8; dc += 4)
                    {
                        int y = Math.Clamp(r + dr, 1, Last), x = Math.Clamp(c + dc, 1, Last);
                        land += grids[1].GetValue(y, x) == 2 ? 0 : 1;
                        samples++;
                    }
                }

                var value = LocationMap.Neutral + (int)(land * 95.0 / samples * (0.5 + noise.At(r, c)));
                location.Set(r, c, (byte)Math.Min(255, value));
            }
        }
    }

    private static int[,] Heights(IslandOptions options, Random random)
    {
        if (options.Tables is { } tables)
        {
            return OriginalHeights.Generate(options.Shape, options.Relief, options.Land, tables, random);
        }

        var broad = new Noise(random, 40);
        var detail = new Noise(random, 12);
        var hills = new Noise(random, 28);
        var bumps = new Noise(random, 7);
        var growth = 0.8 + (0.25 * Math.Clamp(options.Land, 0, 2));
        var blobs = new List<(double Row, double Col, double Radius)>();
        switch (options.Shape)
        {
            case IslandShape.SingleIsland:
                blobs.Add((125, 125, 68 * growth));
                break;
            case IslandShape.Atoll:
                var turn = random.NextDouble() * Math.PI;
                for (var i = 0; i < 11; i++)
                {
                    var angle = turn + (2 * Math.PI * i / 12); // one gap: the entrance of the lagoon
                    blobs.Add((125 + (70 * Math.Sin(angle)), 125 + (70 * Math.Cos(angle)), (19 + random.Next(6)) * growth));
                }

                break;
            default:
                blobs.Add((125, 125, 30 * growth));
                for (var i = 0; i < 400 && blobs.Count < 11; i++)
                {
                    double row = 35 + random.Next(180), col = 35 + random.Next(180);
                    if (blobs.All(b => Math.Sqrt(Math.Pow(b.Row - row, 2) + Math.Pow(b.Col - col, 2)) > b.Radius + 24))
                    {
                        blobs.Add((row, col, (14 + random.Next(16)) * growth));
                    }
                }

                break;
        }

        var steepness = new[] { 5.0, 9.0, 15.0 }[Math.Clamp(options.Relief, 0, 2)];
        var heights = new int[Size, Size];
        for (var r = Border; r < Size - Border; r++)
        {
            for (var c = Border; c < Size - Border; c++)
            {
                var land = blobs.Max(b => 1 - (Math.Sqrt(Math.Pow(b.Row - r, 2) + Math.Pow(b.Col - c, 2)) / b.Radius));
                land += (0.45 * (broad.At(r, c) - 0.5)) + (0.3 * (detail.At(r, c) - 0.5));
                if (land > 0.04)
                {
                    var height = 1 + (Math.Min(land, 0.6) * steepness * (0.35 + (1.3 * hills.At(r, c))));
                    height += Math.Max(0, height - 2) * 0.9 * (bumps.At(r, c) - 0.5); // small steps inland, flat beaches
                    heights[r, c] = Math.Clamp((int)height, 1, Terrain.MaxHeight);
                }
            }
        }

        Soften(heights);
        return heights;
    }

    /// <summary>Lowers vertices until neighbours differ by at most one level (two sweeps suffice).</summary>
    private static void Soften(int[,] heights)
    {
        for (var r = 1; r < Size; r++)
        {
            for (var c = 1; c < Size; c++)
            {
                heights[r, c] = Math.Min(heights[r, c], Math.Min(heights[r - 1, c], heights[r, c - 1]) + 1);
            }
        }

        for (var r = Size - 2; r >= 0; r--)
        {
            for (var c = Size - 2; c >= 0; c--)
            {
                heights[r, c] = Math.Min(heights[r, c], Math.Min(heights[r + 1, c], heights[r, c + 1]) + 1);
            }
        }
    }

    /// <summary>Smooth value noise in 0..1 with the given feature size.</summary>
    private sealed class Noise
    {
        private readonly double[,] _lattice;
        private readonly int _step;

        public Noise(Random random, int step)
        {
            _step = step;
            var count = (Size / step) + 2;
            _lattice = new double[count, count];
            for (var i = 0; i < count; i++)
            {
                for (var j = 0; j < count; j++)
                {
                    _lattice[i, j] = random.NextDouble();
                }
            }
        }

        public double At(int row, int col)
        {
            int i = row / _step, j = col / _step;
            var u = Smooth((double)(row % _step) / _step);
            var v = Smooth((double)(col % _step) / _step);
            var top = _lattice[i, j] + ((_lattice[i, j + 1] - _lattice[i, j]) * v);
            var bottom = _lattice[i + 1, j] + ((_lattice[i + 1, j + 1] - _lattice[i + 1, j]) * v);
            return top + ((bottom - top) * u);
        }

        private static double Smooth(double t) => t * t * (3 - (2 * t));
    }
}
