using System.Buffers.Binary;
using System.Globalization;

namespace OpenHolidayIsland.Core.Data;

/// <summary>
/// One read of the original's load routine: <paramref name="Name"/> is the data segment address it fills
/// (hex), or routine and field offset for a field of an object, or a list's name.
/// </summary>
public readonly record struct LegacyFileSection(string Name, int Offset, int Length);

/// <summary>
/// Where every byte of a <c>.HIS</c> or <c>.MAP</c> file goes. The original reads the file as a flat sequence
/// (<c>FUN_1048_2a19</c>, 26 routines); only the lists and the road lists of the computer players vary in
/// length. The sections follow that sequence without gaps and end exactly at the end of the file.
/// </summary>
public sealed class LegacyFileLayout
{
    public const string Islands = "islands";
    public const string Lodging = "lodging";
    public const string OtherBuildings = "other";
    public const string Sites = "sites";

    public const int IslandSize = 0x364;
    public const int LodgingSize = 0x2c;
    public const int OtherSize = 0x1b;
    public const int SiteSize = 0xd;

    /// <summary>Road ends of one computer player: two times three lists of 256 bytes.</summary>
    public const int RoadListsSize = 0x600;

    /// <summary>Records of <c>1010:08D7</c> (moving figures of the map), 10 bytes each.</summary>
    public const int MoverCount = 16;

    private const int VersionSize = 6;

    private const string Head =
        "0067=1 009E=2 6330=4 6334=4 6338=4 0054=1 0055=1 0057=1 0058=1 0059=1 005A=1 005B=1 0061=1 0060=1 " +
        "005C=1 005D=1 005E=1 005F=1 0063=1 0064=1 0065=1 0066=1 0074=8 007C=1 0086=1 0087=1 008A=2 008E=2 " +
        "0090=2 0092=2 0094=2 0096=4 009A=2 00A2=2 00A4=2 00A6=1 0102=800 0902=900 54FA=1 5500=F619 5504=F619 " +
        "5508=F619 550C=F619 5510=F619 5514=F619 5518=F619 551C=F619 5520=F619 5524=3E04 5528=F714 552C=2 " +
        "552E=1 5530=4 5534=2 5536=A7C 5FB2=1 5FB4=2 5FB6=2 5FB8=2 5FBA=2 5FBC=2 5FBE=1 6042=4 6046=4 604C=4 " +
        "6050=4 6054=1 6056=2 6058=2 605A=4 605E=2 6062=2 6064=2 6066=2 6068=2 606A=2 606C=2 606E=2 6070=2 " +
        "6072=2 6074=2 6076=2 6078=2 607A=2 607C=2 607E=2 6080=1 6081=1 6082=1 6084=2 6086=2 6088=2 608A=1 " +
        "608C=2 608E=2 6090=29F 0056=1 12BC=2 12BE=2 008C=2 6344=4 6348=4 634C=1 5530=4 5534=2 5FBA=2 5FBC=2 " +
        "006E=1 006F=1 0071=1 0072=1 ";

    private const string Parameters =
        "133C=1 1478=1 1479=1 1334=8 64BF=1 64C0=1 64C2=4 64C6=4 64CA=4 64CE=4 64D2=4 64D6=4 64DA=4 64DE=4 " +
        "64E2=4 64E6=4 64EA=4 64F2=4 64F6=4 64FA=4 64FE=4 6502=C8 6506=1 6508=6 650E=3 6512=16C 645A=11 ";

    private const string Middle =
        "004C=1 4A88=2 4A84=4 4A8A=4 4A8E=4 4A92=4 4A96=2C 4AC2=2C 4AEE=180 4C6E=98 4C72=98 4C76=98 4C7A=98 " +
        "3C2E=14 6FD6=FA28 6FDA=1D60 6FDE=194 6FE2=BA0 6FF4=2 6FEE=2 6FF0=2 6548=2 654A=4 6596=2 656E=2 " +
        "6598=1 6599=1 659A=1 659C=4 65A0=2 65A2=4 65A6=4 1018:34A0+180=C 1018:34A0+184=780 1018:34A0+1AC=1 " +
        "1018:34A0+1AD=1 1018:34A0+1AE=18 1018:34A0+1C6=18 1018:34A0+1DE=C 1018:34A0+1EA=1 1018:34A0+1EB=1 " +
        "1018:34A0+1EC=1 1018:34A0+1ED=18 1018:34A0+1F9=1 1018:34A0+1FE=1 651A=18 ";

    private const string Opponents =
        "7062=10 7072=10 7082=10 7092=8 709A=8 70A2=1C 70A6=1C 70AA=1C 70AE=7 70B2=E 70B6=E 70BA=E 70BE=E " +
        "70C2=4 70C6=7 70CA=7 70CE=7 70D2=7 70D6=7 70DA=7 70DE=54 ";

    private const string Tail =
        "70EA=215 70EE=5B 70F2=100 667E=4C 6682=A0 6686=B4 668A=10 668E=10 6692=140 6696=1B0 669A=140 " +
        "669E=1B0 66A2=2 66A4=2 66A6=2 66A8=2 66AA=2 66AC=2 66AE=2 66B0=2 66B2=2 66B4=2 66B6=2 66B8=2 66BA=2 " +
        "66BC=1 66BD=1 66BE=1 66BF=1 66C0=1 66C1=1 66C2=318 66C6=240 6536=854 653A=4 653E=2 6540=4 " +
        "1070:3BF8+188=1 1070:3BF8+191=74 1070:3BF8+205=1 1070:3BF8+206=4 1070:3BF8+20A=4 1070:3BF8+20E=1 " +
        "1070:3BF8+696=1 1070:3BF8+24B=3C28 1030:0413+4=1 1030:0413+5=1 1030:0413+6=2 7044=2 7046=2 7048=2 " +
        "704A=2 704C=1 6664=2 667C=1 6638=2 663A=1CD8 664A=4 662E=1 664E=1 6662=1 6663=1 1020:2B1D+408=4 " +
        "1020:2B1D+1B8=2 1020:2B1D+1BA=2 1020:2B1D+1BC=2 1020:2B1D+1BE=2 1020:2B1D+1C0=2 1020:2B1D+1C2=2 " +
        "1020:2B1D+1C4=2 1020:2B1D+1C6=2 1020:2B1D+1C8=4 1020:2B1D+1CC=1 1020:2B1D+1CD=1 1020:2B1D+1CE=1 " +
        "1020:2B1D+1CF=1 1020:2B1D+1D0=1 1020:2B1D+1D1=1 1020:2B1D+1D2=4 1020:2B1D+1D6=2 1020:2B1D+1D8=2 " +
        "1020:2B1D+1DA=1 1020:2B1D+51B=1 6F20=19B 6F24=88 6F28=8 6F30=20 6F50=20 6F70=20 6F90=20 6FB0=2 " +
        "6FB2=2 704E=1 704F=1 10B8:50DE+198=1 10B8:50DE+199=1 10B8:50DE+19A=1 10B8:50DE+19B=2 10B8:50DE+19D=2 " +
        "10B8:50DE+19F=1 10B8:50DE+1A0=2 10B8:50DE+1A2=2 10B8:50DE+213=1 10B8:50DE+1A4=1 10B8:50DE+1A5=1 " +
        "10B8:50DE+1A6=1 10B8:50DE+1A7=1 10B8:50DE+1B0=4 10B8:50DE+1B4=4 10B8:50DE+1B8=4 10B8:50DE+1BC=2 " +
        "10B8:50DE+1BE=2 10B8:50DE+1C0=2 10B8:50DE+1C2=2 10B8:50DE+1C4=2 10B8:50DE+1C6=2 10B8:50DE+1C8=2 " +
        "10B8:50DE+1CA=2 10B8:50DE+1CC=4 10B8:50DE+1D0=2 10B8:50DE+212=1 705A=32 705A.local=15E 7050=4 7054=1 " +
        "7056=4 705E=18 ";

    private readonly List<LegacyFileSection> _sections = [];
    private readonly Dictionary<string, LegacyFileSection> _byName = new(StringComparer.Ordinal);

    private LegacyFileLayout()
    {
    }

    public IReadOnlyList<LegacyFileSection> Sections => _sections;

    /// <summary>
    /// The section of a name. A few addresses (the view origin among them) are read twice; the later read is
    /// the one that stays in memory and the one returned here.
    /// </summary>
    public LegacyFileSection this[string name] => _byName[name];

    public int Length => _sections[^1].Offset + _sections[^1].Length;

    /// <summary>Null when the file is shorter or longer than its own lists and player number say.</summary>
    public static LegacyFileLayout? TryRead(ReadOnlySpan<byte> file) =>
        TryReadPrefix(file) is { } layout && layout.Length == file.Length ? layout : null;

    /// <summary>The same for the start of a longer buffer: whatever follows the last section is not looked at.</summary>
    public static LegacyFileLayout? TryReadPrefix(ReadOnlySpan<byte> file)
    {
        var layout = new LegacyFileLayout();
        var position = 0;

        if (!layout.Add("version", VersionSize, file, ref position)
            || !layout.AddFixed(Head, file, ref position)
            || !layout.AddList(Islands, IslandSize, file, ref position)
            || !layout.AddList(Lodging, LodgingSize, file, ref position)
            || !layout.AddList(OtherBuildings, OtherSize, file, ref position)
            || !layout.AddList(Sites, SiteSize, file, ref position)
            || !layout.AddFixed(Parameters, file, ref position))
        {
            return null;
        }

        for (var mover = 0; mover < MoverCount; mover++)
        {
            if (!layout.Add($"mover{mover}", 10, file, ref position))
            {
                return null;
            }
        }

        if (!layout.AddFixed(Middle, file, ref position) || !layout.AddFixed(Opponents, file, ref position))
        {
            return null;
        }

        // DS:1479 is the number of owners in play; the player (1) has no road lists.
        int owners = file[layout["1479"].Offset];
        for (var owner = 2; owner <= owners; owner++)
        {
            if (!layout.Add($"roads{owner}", RoadListsSize, file, ref position))
            {
                return null;
            }
        }

        return layout.AddFixed(Tail, file, ref position) ? layout : null;
    }

    private bool Add(string name, int length, ReadOnlySpan<byte> file, ref int position)
    {
        if (length > file.Length - position)
        {
            return false;
        }

        var section = new LegacyFileSection(name, position, length);
        _sections.Add(section);
        _byName[name] = section;
        position += length;
        return true;
    }

    private bool AddFixed(string table, ReadOnlySpan<byte> file, ref int position)
    {
        foreach (var entry in table.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var split = entry.IndexOf('=', StringComparison.Ordinal);
            var length = int.Parse(entry.AsSpan(split + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (!Add(entry[..split], length, file, ref position))
            {
                return false;
            }
        }

        return true;
    }

    // A list is its number of records (u16), then the records.
    private bool AddList(string name, int size, ReadOnlySpan<byte> file, ref int position)
    {
        if (!Add(name + ".count", 2, file, ref position))
        {
            return false;
        }

        int count = BinaryPrimitives.ReadUInt16LittleEndian(file[(position - 2)..]);
        return Add(name, count * size, file, ref position);
    }
}
