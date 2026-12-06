using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.World;

/// <summary>The eleven 5x5 tables of MAPERSTE.DAT (rows: relief, columns: amount of land).</summary>
public sealed class IslandHeightTables
{
    public const int Count = 11;
    public const int Min = 0;

    private readonly int[,,] _values = new int[Count, 5, 5];

    public int this[int table, int relief, int land] => _values[table, Math.Clamp(relief, 0, 4), Math.Clamp(land, 0, 4)];

    /// <summary>Reads DATA/MAPERSTE.DAT the way the original's Pascal Read/ReadLn do; null if it is missing.</summary>
    public static IslandHeightTables? Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        try
        {
            using var stream = installation.OpenDataFile("MAPERSTE.DAT");
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return Parse(memory.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static IslandHeightTables Parse(byte[] text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var tables = new IslandHeightTables();
        var p = 0;
        void ReadLine()
        {
            while (p < text.Length && text[p] != (byte)'\n')
            {
                p++;
            }

            if (p < text.Length)
            {
                p++;
            }
        }

        int ReadInt()
        {
            while (p < text.Length && text[p] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            {
                p++;
            }

            var negative = false;
            if (p < text.Length && text[p] is (byte)'-' or (byte)'+')
            {
                negative = text[p++] == (byte)'-';
            }

            var value = 0;
            while (p < text.Length && text[p] is >= (byte)'0' and <= (byte)'9')
            {
                value = (value * 10) + (text[p++] - (byte)'0');
            }

            return negative ? -value : value;
        }

        ReadLine();
        for (var t = 0; t < Count; t++)
        {
            for (var r = 0; r < 5; r++)
            {
                for (var c = 0; c < 5; c++)
                {
                    tables._values[t, r, c] = (short)ReadInt();
                }

                ReadLine();
            }

            ReadLine();
        }

        _ = CultureInfo.InvariantCulture;
        return tables;
    }
}

/// <summary>
/// The height field of a new island as the original builds it (seg23:3c5c, 412c, 41b5, 3904, 4fd1): random
/// quadrilaterals are raised corner by corner, a smoothing pass removes spikes and holes. The numbers come
/// from <see cref="IslandHeightTables"/>.
/// </summary>
public sealed class OriginalHeights
{
    private const int Side = 251;
    private const int TopHeight = 0x14;
    private const int AtollIndexVariation1 = 9;

    // MAPERSTE tables
    private const int IgMinEmpty = 0;
    private const int IgMinRadius = 1;
    private const int GiRadius = 2;
    private const int GiEmpty1 = 3;
    private const int GiEmpty2 = 4;
    private const int AtCount1 = 5;
    private const int AtCount2 = 6;
    private const int AtSize1 = 7;
    private const int AtSize2 = 8;
    private const int AtVariation1 = 9;
    private const int AtVariation2 = 10;

    // DS:3CF4 / DS:3D54: boxes (minA, minB, maxA, maxB) of the twelve corners of the atoll's ring and its inner field
    private static readonly int[][] AtollBox =
    [
        [180, 180, 220, 220], [190, 125, 249, 180], [190, 70, 249, 125], [180, 30, 220, 70],
        [125, 1, 180, 60], [70, 1, 125, 60], [30, 30, 70, 70], [1, 70, 60, 125], [1, 125, 60, 180],
        [30, 180, 70, 220], [70, 190, 125, 249], [125, 190, 180, 249],
    ];

    private static readonly int[] AtollInner = [55, 55, 195, 195];

    private readonly int[,] _h = new int[Side, Side];
    private readonly short[] _a = new short[101 * 101];
    private readonly short[] _b = new short[101 * 101];
    private readonly IslandHeightTables _tables;
    private readonly int _relief;
    private readonly int _land;
    private readonly Random _random;

    private OriginalHeights(IslandHeightTables tables, int relief, int land, Random random)
    {
        _tables = tables;
        _relief = relief;
        _land = land;
        _random = random;
    }

    public static int[,] Generate(IslandShape shape, int relief, int land, IslandHeightTables tables, Random random)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(random);
        var generator = new OriginalHeights(tables, relief, land, random);
        switch (shape)
        {
            case IslandShape.Atoll:
                generator.Atoll();
                break;
            case IslandShape.Archipelago:
                generator.Group(20);
                break;
            default:
                generator.One();
                break;
        }

        generator.Smooth();
        return generator._h;
    }

    private int T(int table) => _tables[table, _relief, _land];

    private int Rnd(int n) => n <= 0 ? 0 : _random.Next(n);

    private int H(int x, int y) => x is >= 0 and < Side && y is >= 0 and < Side ? _h[x, y] : 0;

    private ref short Aw(int i, int j) => ref Cell(_a, i, j);

    private ref short Bw(int i, int j) => ref Cell(_b, i, j);

    private short _dummy;

    private ref short Cell(short[] field, int i, int j)
    {
        if (i is >= -50 and <= 50 && j is >= -50 and <= 50)
        {
            return ref field[((i + 50) * 101) + j + 50];
        }

        _dummy = 0;
        return ref _dummy;
    }

    private void Raise(int x, int y)
    {
        _h[x, y]++;
        if (H(x, y) - H(x + 1, y) == 2)
        {
            Raise(x + 1, y);
        }

        if (H(x, y) - H(x, y + 1) == 2)
        {
            Raise(x, y + 1);
        }

        if (H(x, y) - H(x - 1, y) == 2)
        {
            Raise(x - 1, y);
        }

        if (H(x, y) - H(x, y - 1) == 2)
        {
            Raise(x, y - 1);
        }
    }

    /// <summary>True if the corner was raised (not too high, not too near the edge).</summary>
    private bool Lift(int x, int y)
    {
        var v = H(x, y);
        if (v < TopHeight && v <= 248 - x && v <= y - 2 && v <= x - 2 && v <= 248 - y && x is > 0 and < Side - 1 && y is > 0 and < Side - 1)
        {
            Raise(x, y);
            return true;
        }

        return false;
    }

    private void Lower(int x, int y)
    {
        _h[x, y]--;
        if (H(x + 1, y) - H(x, y) == 2)
        {
            Lower(x + 1, y);
        }

        if (H(x, y + 1) - H(x, y) == 2)
        {
            Lower(x, y + 1);
        }

        if (H(x - 1, y) - H(x, y) == 2)
        {
            Lower(x - 1, y);
        }

        if (H(x, y - 1) - H(x, y) == 2)
        {
            Lower(x, y - 1);
        }
    }

    private void Line(int a0, int a1, int b0, int b1)
    {
        if (Math.Abs(b1 - a1) > Math.Abs(b0 - a0))
        {
            if (a1 > b1)
            {
                (a0, b0) = (b0, a0);
                (a1, b1) = (b1, a1);
            }

            var slope = (double)(b0 - a0) / (b1 - a1);
            var t = (double)a0;
            Aw(a0, a1) = 1;
            for (var k = a1 + 1; k <= b1; k++)
            {
                t += slope;
                Aw((short)Math.Round(t), k) = 1;
            }
        }
        else
        {
            if (a0 > b0)
            {
                (a0, b0) = (b0, a0);
                (a1, b1) = (b1, a1);
            }

            var slope = (double)(b1 - a1) / (b0 - a0);
            var t = (double)a1;
            Aw(a0, a1) = 1;
            for (var k = a0 + 1; k <= b0; k++)
            {
                t += slope;
                Aw(k, (short)Math.Round(t)) = 1;
            }
        }
    }

    /// <summary>A random quadrilateral of radius <paramref name="r"/> around (a, b), every corner in it raised by one.</summary>
    private void Quad(int a, int b, int r)
    {
        r = Math.Min(r, 50);
        if (!(a > r && b > r && 250 - r > a && 250 - r > b))
        {
            return;
        }

        for (var i = -r; i <= r; i++)
        {
            for (var j = -r; j <= r; j++)
            {
                Aw(i, j) = 0;
                Bw(i, j) = (short)H(i + a, j + b);
            }
        }

        int n0 = -(Rnd(r) + 1), n1 = -(Rnd(r) + 1);
        int e0 = Rnd(r) + 1, e1 = -(Rnd(r) + 1);
        int w0 = -(Rnd(r) + 1), w1 = Rnd(r) + 1;
        int s0 = Rnd(r) + 1, s1 = Rnd(r) + 1;
        Line(n0, n1, w0, w1);
        Line(e0, e1, s0, s1);
        Line(n0, n1, e0, e1);
        Line(w0, w1, s0, s1);
        for (var j = -r; j <= r; j++)
        {
            var i = -r;
            while (i <= r && Aw(i, j) == 0)
            {
                i++;
            }

            if (i < r)
            {
                var lo = i;
                i = r;
                while (Aw(i, j) == 0 && i > lo)
                {
                    i--;
                }

                for (var k = lo; k <= i; k++)
                {
                    Aw(k, j) = 1;
                }
            }
        }

        for (var i = -r; i <= r; i++)
        {
            for (var j = -r; j <= r; j++)
            {
                while (true)
                {
                    var current = H(i + a, j + b);
                    if (Aw(i, j) + Bw(i, j) > current && current < TopHeight && Lift(i + a, j + b))
                    {
                        continue;
                    }

                    break;
                }
            }
        }
    }

    private static int Along(int from, int to, int percent) =>
        (short)(ushort)((ushort)(to - from) * (uint)percent) / 100 + from;

    private void Atoll()
    {
        var pa = new int[13];
        var pb = new int[13];
        for (var k = 0; k < 12; k++)
        {
            pa[k] = (short)(AtollBox[k][0] + Rnd(AtollBox[k][2] - AtollBox[k][0]));
            pb[k] = (short)(AtollBox[k][1] + Rnd(AtollBox[k][3] - AtollBox[k][1]));
        }

        pa[12] = pa[0];
        pb[12] = pb[0];
        for (var k = 0; k < 12; k++)
        {
            for (int c = 1, n = T(AtCount1); c <= n; c++)
            {
                var p = Rnd(101);
                var half = (short)T(AtVariation1) / 2;
                var a = (short)(Along(pa[k], pa[k + 1], p) + Rnd(T(AtVariation1)) - half);
                var b = (short)(Along(pb[k], pb[k + 1], p) + Rnd(T(AtVariation1)) - half);
                Quad(a, b, Rnd(T(AtSize1)) + 1);
            }

            for (int c = 1, n = T(AtCount2); c <= n; c++)
            {
                var p = Rnd(101);
                var half = (short)T(AtVariation1) / 2;
                var a = (short)(Along(pa[k], pa[k + 1], p) + Rnd(T(AtVariation2)) - half);
                var b = (short)(Along(pb[k], pb[k + 1], p) + Rnd(T(AtVariation2)) - half);
                Quad(a, b, Rnd(T(AtSize2)) + 1);
            }
        }

        var inner = Rnd(30) + 20;
        for (var c = 1; c <= inner; c++)
        {
            var a = (short)(AtollInner[0] + (Rnd(101) * (AtollInner[2] - AtollInner[0]) / 100));
            var b = (short)(AtollInner[1] + (Rnd(101) * (AtollInner[3] - AtollInner[1]) / 100));
            Quad(a, b, Rnd(3) + 2);
        }

        _ = AtollIndexVariation1;
    }

    private void Circle(int cx, int cy, int radius, int chance, int maxRadius)
    {
        var r2 = (long)radius * radius;
        maxRadius = Math.Min(39, maxRadius);
        for (var i = cx - radius; i <= cx + radius; i++)
        {
            for (var j = cy - radius; j <= cy + radius; j++)
            {
                var d = ((long)(j - cy) * (j - cy)) + ((long)(i - cx) * (i - cx));
                if (d > r2 || Rnd(chance) != 0)
                {
                    continue;
                }

                var r = (short)(Rnd(maxRadius - 4) + 4);
                if (r is >= 1 and <= 49)
                {
                    Quad(i, j, r);
                }
            }
        }
    }

    private void Group(int count)
    {
        for (var c = 1; c <= count; c++)
        {
            int cx = Rnd(200) + 25, cy = Rnd(200) + 25;
            var radius = (short)(T(IgMinRadius) + Rnd(10));
            var chance = (short)(T(IgMinEmpty) + Rnd(15));
            Circle(cx, cy, radius, chance, 15);
        }
    }

    private void One()
    {
        Circle(125, 125, T(GiRadius), T(GiEmpty1), 35);
        int cx = Rnd(50) + 100, cy = Rnd(50) + 100;
        Circle(cx, cy, T(GiRadius) - 30, T(GiEmpty2), 20);
    }

    /// <summary>Spikes are lowered and holes raised, first forwards, then backwards.</summary>
    private void Smooth()
    {
        void Cell(int x, int y)
        {
            var l = (4 * H(x, y)) - H(x - 1, y) - H(x, y - 1) - H(x + 1, y) - H(x, y + 1);
            if (l >= 3)
            {
                if (H(x, y) > 0)
                {
                    Lower(x, y);
                }
            }
            else if (l <= -3)
            {
                Lift(x, y);
            }
        }

        for (var x = 1; x <= 249; x++)
        {
            for (var y = 1; y <= 249; y++)
            {
                Cell(x, y);
            }
        }

        for (var x = 249; x >= 1; x--)
        {
            for (var y = 249; y >= 1; y--)
            {
                Cell(x, y);
            }
        }
    }
}
