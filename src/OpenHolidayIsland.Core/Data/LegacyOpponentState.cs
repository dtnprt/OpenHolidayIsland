using System.Buffers.Binary;

namespace OpenHolidayIsland.Core.Data;

/// <summary>A road end in the lists of a computer player: cell and direction 0..3 (y+, x+, y-, x-).</summary>
public sealed record LegacyRoadEnd(int Row, int Col, int Direction);

/// <summary>
/// The working memory of one computer player as the original saves it (10A8:32EC): what it is about, the step of
/// its building routine, the chosen class and building, its points on the map, its counters and road lists.
/// Rows are the original's x, columns its y.
/// </summary>
public sealed record LegacyOpponentState(
    int Owner,
    int Strategy,
    int Plan,
    int Class,
    int Building,
    (int Row, int Col) Point,
    (int Row, int Col) Spot,
    (int Row, int Col) RoadPoint,
    int RoadDirection,
    bool FirstBuilding,
    bool FirstRoad,
    int RoadTries,
    int BuildTries,
    int IslandTries,
    int RoadPlanTries,
    int Waited,
    int MaintenanceTurns,
    int? LevelHeight,
    bool Bankrupt,
    bool CreditRefused,
    IReadOnlyList<LegacyRoadEnd> SettlementEnds,
    IReadOnlyList<LegacyRoadEnd> RoadEnds);

/// <summary>The computer players' section of a saved game and the building table they choose from.</summary>
public sealed record LegacyOpponentSection(long Turn, IReadOnlyList<LegacyOpponentState> Players, IReadOnlyList<int> BuildingTable);

internal static class LegacyOpponentReader
{
    // The section ends a fixed distance before the end of the file; before its fixed tail (the building table
    // DS:70EA and the rest) stand 1536 bytes of road lists per computer player (verified in all 13 shipped files
    // and the saved games).
    private const int TableFromEnd = 30_526;
    private const int ListsSize = 1536;
    private const int FixedPart = 341;
    private const int ListHalf = 768;
    private const int TableClasses = 11;
    private const int TableRow = 41;

    // Offsets inside the section (the order of 10A8:32EC).
    private const int WaitWords = 0;        // DS:7062, word per player 1..8
    private const int SellWords = 16;       // DS:7072
    private const int LevelWords = 32;      // DS:7082
    private const int LevelHeights = 48;    // DS:7092, byte per player 1..8
    private const int Points = 64;          // DS:70A2, x and y per computer player
    private const int Spots = 92;           // DS:70A6
    private const int RoadPoints = 120;     // DS:70AA
    private const int RoadDirections = 148; // DS:70AE, byte per computer player
    private const int TurnCounter = 211;    // DS:70C2
    private const int Plans = 215;          // DS:70C6
    private const int States = 222;         // DS:70CA
    private const int Classes = 229;        // DS:70CE
    private const int Firsts = 236;         // DS:70D2
    private const int NewRoads = 243;       // DS:70D6
    private const int Buildings = 250;      // DS:70DA
    private const int Counters = 257;       // DS:70DE, 12 bytes per computer player

    // In the account block: bankrupt flags (DS:6F24 + 0x7F + p) and refused credit (DS:6F27 + p).
    private const int BankruptOffset = 0x19b + 0x7f;
    private const int RefusedOffset = 0x223 - 1;

    public static LegacyOpponentSection? TryRead(ReadOnlySpan<byte> file, int accounts, int opponents)
    {
        var start = file.Length - TableFromEnd - (opponents * ListsSize) - FixedPart;
        if (opponents is < 1 or > 7 || start < LegacyScenarioState.ListOffset || accounts + RefusedOffset + 9 > file.Length)
        {
            return null;
        }

        var section = file[start..];
        var players = new List<LegacyOpponentState>();
        for (var p = 2; p <= opponents + 1; p++)
        {
            var i = p - 2;
            static (int, int) PointAt(ReadOnlySpan<byte> section, int offset, int i) => (
                BinaryPrimitives.ReadInt16LittleEndian(section[(offset + (4 * i))..]),
                BinaryPrimitives.ReadInt16LittleEndian(section[(offset + (4 * i) + 2)..]));
            static int Word(ReadOnlySpan<byte> section, int offset, int p) => BinaryPrimitives.ReadUInt16LittleEndian(section[(offset + (2 * (p - 1)))..]);
            var counters = section.Slice(Counters + (12 * i), 12);
            var lists = section.Slice(FixedPart + (i * ListsSize), ListsSize);
            players.Add(new LegacyOpponentState(
                p,
                section[States + i],
                section[Plans + i],
                section[Classes + i],
                section[Buildings + i],
                PointAt(section, Points, i),
                PointAt(section, Spots, i),
                PointAt(section, RoadPoints, i),
                section[RoadDirections + i] & 3,
                section[Firsts + i] != 0,
                section[NewRoads + i] != 0,
                counters[2],
                counters[4],
                counters[8],
                counters[10],
                Word(section, WaitWords, p),
                Word(section, SellWords, p),
                Word(section, LevelWords, p) == 1 ? section[LevelHeights + p - 1] : null,
                file[accounts + BankruptOffset + p] != 0,
                file[accounts + RefusedOffset + p] != 0,
                ReadList(lists[..ListHalf]),
                ReadList(lists[ListHalf..])));
        }

        var table = new List<int>();
        var rows = section.Slice(FixedPart + (opponents * ListsSize), TableClasses * TableRow);
        for (var c = 0; c < TableClasses; c++)
        {
            var row = rows.Slice(c * TableRow, TableRow);
            for (var k = 1; k <= Math.Min((int)row[0], TableRow - 1); k++)
            {
                table.Add(row[k]);
            }
        }

        return new LegacyOpponentSection(BinaryPrimitives.ReadUInt32LittleEndian(section[TurnCounter..]), players, table.Distinct().ToList());
    }

    // Three lists of 256 bytes (direction, x, y), each with its length in the first byte (seg7:0C62).
    private static List<LegacyRoadEnd> ReadList(ReadOnlySpan<byte> lists)
    {
        var result = new List<LegacyRoadEnd>();
        int count = lists[0];
        if (lists[256] != count || lists[512] != count)
        {
            return result;
        }

        for (var k = 1; k <= count; k++)
        {
            result.Add(new LegacyRoadEnd(lists[256 + k], lists[512 + k], lists[k] & 3));
        }

        return result;
    }
}
