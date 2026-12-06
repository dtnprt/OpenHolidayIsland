using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The lanes of the cars (HOLIDAY.EXE builds them at start; every saved game and scenario holds a copy of the
/// two tables): 40 ways of 47 points (x, y in the cell, the picture direction and a flag), and for every road
/// tile and direction the way a car takes into it. The installation's first scenario file is the source; the
/// tables are not kept in the program.
/// </summary>
public sealed class VehicleWays
{
    private const int WayBytes = 7520;
    private const int PointStride = 4;
    private const int WayStride = 0xbc;
    private const int NextBytes = 404;
    private const int BlockBetween = 64040;

    // The four road directions of the original (DS:3C2E, 20 bytes, directly before the tables) as saved:
    // (+1,0) (-1,0) (0,-1) (0,+1) and a zero entry.
    private static readonly byte[] Signature = [1, 0, 0, 0, 0xff, 0xff, 0, 0, 0, 0, 0xff, 0xff, 0, 0, 1, 0, 0, 0, 0, 0];

    private readonly byte[] _ways;
    private readonly byte[] _next;

    private VehicleWays(byte[] ways, byte[] next)
    {
        _ways = ways;
        _next = next;
    }

    /// <summary>Reads the tables from a scenario file of the installation; null if none has them.</summary>
    public static VehicleWays? Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        foreach (var path in installation.EnumerateScenarios())
        {
            try
            {
                using var stream = installation.Files.OpenRead(path);
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                if (TryRead(memory.ToArray()) is { } ways)
                {
                    return ways;
                }
            }
            catch (IOException)
            {
                // try the next file
            }
        }

        return null;
    }

    public static VehicleWays? TryRead(ReadOnlySpan<byte> file)
    {
        var at = file.IndexOf(Signature);
        if (at < 0)
        {
            return null;
        }

        var start = at + Signature.Length + BlockBetween;
        if (start + WayBytes + NextBytes > file.Length)
        {
            return null;
        }

        return new VehicleWays(file.Slice(start, WayBytes).ToArray(), file.Slice(start + WayBytes, NextBytes).ToArray());
    }

    /// <summary>Byte <paramref name="field"/> (0 x, 1 y, 2 picture direction, 3 flag) of point <paramref name="point"/> of a way.</summary>
    public int Way(int way, int point, int field)
    {
        var offset = (way * WayStride) + (point * PointStride) + field;
        return offset >= 0 && offset < _ways.Length ? _ways[offset] : 0;
    }

    /// <summary>The way a car takes into a cell of road ground <paramref name="ground"/> going in direction <paramref name="direction"/> (0..3).</summary>
    public int Next(int ground, int direction)
    {
        var offset = ((ground - 10) * 4) + direction;
        return offset >= 0 && offset < _next.Length ? _next[offset] : 0;
    }
}
