using System.Buffers.Binary;

namespace OpenHolidayIsland.Core.Data;

/// <summary>
/// Record of a finished building: houses and hotels (0x2C bytes) and all other buildings (0x1B bytes).
/// <paramref name="Charge"/> is the monthly rent per guest or the monthly turnover, in currency units;
/// <paramref name="Staying"/> the guests of the month (for a business those sent to it, which may exceed its capacity),
/// <paramref name="Occupancy"/> the utilisation in percent of a business (0 for lodging).
/// </summary>
public sealed record LegacyBuildingState(int Type, int Stars, int Connection, int Row, int Col, int Condition, long Charge, int Staying = 0, int Occupancy = 0);

/// <summary>One of the eight owners; 1 is the player.</summary>
/// <summary>A construction site: the building, its top left cell and the days still to go (list 3, 13 bytes).</summary>
public sealed record LegacySiteState(int Type, int Row, int Col, int DaysLeft);

/// <summary>
/// A row of the event table a file carries (DS:6536, 41 rows of 0x34 bytes, 1010:3084): chance in 65000 (0 once it
/// happened), time window in days, days it has been running, duration, amount, three news groups, building, kind,
/// who and where (x | y &lt;&lt; 16). Rows 9 and 10 are the sale and the bankruptcy, the rows with news 45 the
/// congratulations on the worth.
/// </summary>
public sealed record LegacyEventRow(
    int Chance, int From, int To, int Running, int Duration, long Amount, int Before, int Message, int After, int Building,
    int Kind, int Who, int Place);

public sealed record LegacyOwnerState(int Advertising, int Reputation, long Money, long Loan);

/// <summary>
/// The parts of a <c>.HIS</c> or <c>.MAP</c> file behind the grids that the game starts from: the building lists
/// and the accounts of the owners. The offsets follow the original's load order (see ANALYSE.md).
/// </summary>
public sealed class LegacyScenarioState
{
    /// <summary>File offset of the island list; everything before it has a fixed size.</summary>
    public const int ListOffset = 0x9fad5;

    /// <summary>The account block starts this many bytes before the end of the file.</summary>
    public const int AccountsFromEnd = 1174;

    public const int Owners = 8;

    /// <summary>The day counter (<c>DS:653A</c>, day of 1996, 1 = 1 January) lies this many bytes before the end of the file.</summary>
    public const int DayCounterFromEnd = 24162;

    /// <summary>Categories of the build menu and entries per category.</summary>
    public const int MenuCategories = 12;

    public const int MenuRows = 20;

    private const int ConstructionSize = 0xd;
    private const int EventTableRows = 41;
    private const int EventRowSize = 0x34;
    private const int LastDay = 22_281; // the counter runs on over the years: 31 December 2056, the end of the standard game
    private const int ViewOriginOffset = 0x9ed43; // DS:5530/5532 behind DS:552C (word) and DS:552E (byte)
    private const int DifficultyOffset = 0x9fabc; // DS:008C, word
    private const int ScenarioOffset = 0x9fad1; // DS:006E, byte
    private const int MaxDebtAfterConstructions = 25; // in the parameters behind the lists (1010:0D4C)
    private const int OpponentsAfterConstructions = 1; // DS:1478, first field of those parameters behind a byte
    private const int StepAfterConstructions = 827; // DS:4A84 behind the list of sites; DS:4A88 (day) just before it
    private const int StatisticsAfterStep = 0x68;
    private const int StatisticFields = 12;
    private const int MenuAfterLists = 76916; // the same in all 13 shipped files
    private const int Views = 4;
    private const int IslandSize = 0x364;
    private const int IslandAreaOffset = 0x352; // land cells, then the green and the built counter (1078:0EDA)
    private const int LodgingSize = 0x2c;
    private const int OtherSize = 0x1b;
    private const int LodgingChargeOffset = 0x12;
    private const int LodgingStayingOffset = 0x10;
    private const int OtherChargeOffset = 0x16;
    private const int OtherGuestsOffset = 0x0c;
    private const int OtherOccupancyOffset = 0x15;
    private const int TypeGridOffset = LegacyScenarioReader.RuntimeGridOffset + (2 * GridSide * GridSide);
    private const int GridSide = 251;

    // Inside the account block: 0x19B bytes of economy data, then the 0x88 byte owner block, 8 further bytes
    // and the arrays of money and loans.
    private const int OwnerBlockOffset = 0x19b;
    private const int ReputationOffset = OwnerBlockOffset + 0x30;
    private const int MoneyOffset = OwnerBlockOffset + 0x90;
    private const int LoanOffset = MoneyOffset + 0x20;

    private LegacyScenarioState(
        IReadOnlyList<LegacyBuildingState> buildings,
        IReadOnlyList<LegacyOwnerState> owners,
        IReadOnlyList<IReadOnlyList<IReadOnlyList<int>>>? menu,
        bool insured,
        int? startDay,
        int? monthStep = null,
        long[][]? monthStatistics = null,
        (int Row, int Col)? viewOrigin = null)
    {
        ViewOrigin = viewOrigin;
        MonthStep = monthStep;
        MonthStatistics = monthStatistics;
        Insured = insured;
        StartDay = startDay;
        Buildings = buildings;
        OwnerStates = owners;
        BuildMenu = menu;
    }

    /// <summary>
    /// The build menu the file starts with: per category the rows of four views of one building type (-1: none).
    /// Null if the file holds none.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<IReadOnlyList<int>>>? BuildMenu { get; }

    /// <summary>The disaster insurance is switched on (<c>DS:0072</c>, the byte in front of the island list).</summary>
    public bool Insured { get; }

    /// <summary>Day the file was saved on, counted from 1 January 1996 = 1 (a saved game goes past 366); null if not plausible.</summary>
    public int? StartDay { get; }

    public IReadOnlyList<LegacyBuildingState> Buildings { get; }

    /// <summary>
    /// The month step counter (<c>DS:4A84</c>): five steps a day, reset on the 1st; the step a booking of the month
    /// belongs to is fixed (0x20 lodging, 0x4E all other buildings). Null if the value is not plausible.
    /// </summary>
    public int? MonthStep { get; }

    /// <summary>
    /// The sums of the month gathered so far (<c>DS:4AEE</c>): twelve fields (0/1 rent of houses/hotels, 2/3
    /// turnover of gastronomy/the rest, 4..7 their upkeep, ...) of eight owners, in currency units.
    /// </summary>
    public long[][]? MonthStatistics { get; }

    /// <summary>
    /// The map cell in the upper left corner of the view the file was saved with (<c>DS:5530/5532</c>, view 0):
    /// at 640 x 480 the original shows the top of this cell exactly in the corner of the map. Null if not plausible.
    /// </summary>
    public (int Row, int Col)? ViewOrigin { get; }

    /// <summary>Index 0 is the player.</summary>
    public IReadOnlyList<LegacyOwnerState> OwnerStates { get; }

    /// <summary>
    /// The island records' land area, green and built counter (<c>+0x352/+0x354/+0x356</c>). The original keeps
    /// both counters by adding and taking off and never takes off a palm that dies, so they drift from the map.
    /// </summary>
    public IReadOnlyList<(int Area, int Green, int Built)> IslandGreens { get; private init; } = [];

    /// <summary>The original's scenario number (<c>DS:006E</c>): 0 standard game, 1..6 scenarios, 8..13 expansion.</summary>
    public int ScenarioNumber { get; private init; }

    /// <summary>Difficulty (<c>DS:008C</c>): 0 easy, 1 medium, 2 hard; null if not plausible.</summary>
    public int? DifficultyLevel { get; private init; }

    /// <summary>
    /// The credit limit in currency units (parameters behind the lists, 25 bytes after the construction sites):
    /// the shipped files hold the base of <c>MODATYP.DAT</c>, a saved game the limit of its difficulty after the
    /// yearly rises. Null if not plausible.
    /// </summary>
    public long? MaxDebt { get; private init; }

    /// <summary>
    /// Number of computer players (<c>DS:1478</c>, the second byte behind the construction sites): the shipped
    /// scenarios hold their fixed number, a saved standard game the chosen one. Null if not plausible.
    /// </summary>
    public int? Opponents { get; private init; }

    /// <summary>The event table of the file with its state; empty if it does not fit.</summary>
    public IReadOnlyList<LegacyEventRow> EventRows { get; private init; } = [];

    /// <summary>The construction sites in the order of the file (the newest first).</summary>
    public IReadOnlyList<LegacySiteState> Sites { get; private init; } = [];

    /// <summary>The computer players' working memory (10A8:32EC); null if the file holds none that fits.</summary>
    public LegacyOpponentSection? OpponentSection { get; private init; }

    /// <summary>Null when the file does not have the original's layout (every record must match the type grid).</summary>
    public static LegacyScenarioState? TryRead(ReadOnlySpan<byte> file)
    {
        if (file.Length < ListOffset + AccountsFromEnd)
        {
            return null;
        }

        var accounts = file.Length - AccountsFromEnd;
        var position = ListOffset;
        var greens = new List<(int Area, int Green, int Built)>();
        if (!TrySkip(file, ref position, IslandSize, accounts))
        {
            return null;
        }

        for (var record = ListOffset + 2; record + IslandSize <= position; record += IslandSize)
        {
            greens.Add((BinaryPrimitives.ReadUInt16LittleEndian(file[(record + IslandAreaOffset)..]),
                BinaryPrimitives.ReadUInt16LittleEndian(file[(record + IslandAreaOffset + 2)..]),
                BinaryPrimitives.ReadInt16LittleEndian(file[(record + IslandAreaOffset + 4)..])));
        }

        var buildings = new List<LegacyBuildingState>();
        if (!TryReadBuildings(file, ref position, LodgingSize, LodgingChargeOffset, accounts, buildings)
            || !TryReadBuildings(file, ref position, OtherSize, OtherChargeOffset, accounts, buildings))
        {
            return null;
        }

        var block = file[accounts..];
        var owners = new LegacyOwnerState[Owners];
        for (var i = 0; i < Owners; i++)
        {
            owners[i] = new LegacyOwnerState(
                block[OwnerBlockOffset + i],
                block[ReputationOffset + i],
                BinaryPrimitives.ReadInt32LittleEndian(block[(MoneyOffset + (4 * i))..]),
                BinaryPrimitives.ReadInt32LittleEndian(block[(LoanOffset + (4 * i))..]));
        }

        if (owners.Any(o => o.Advertising > 7 || o.Reputation > 100))
        {
            return null;
        }

        var (step, statistics) = ReadMonth(file[..accounts], position);
        int difficulty = BinaryPrimitives.ReadInt16LittleEndian(file[DifficultyOffset..]);
        return new LegacyScenarioState(buildings, owners, TryReadMenu(file[..accounts], position), file[ListOffset - 1] != 0, ReadDay(file), step, statistics, ReadViewOrigin(file))
        {
            ScenarioNumber = file[ScenarioOffset],
            DifficultyLevel = difficulty is >= 0 and <= 2 ? difficulty : null,
            MaxDebt = ReadParameters(file[..accounts], position, out var opponents),
            Opponents = opponents,
            Sites = ReadSites(file[..accounts], position),
            EventRows = ReadEvents(file),
            OpponentSection = opponents is { } n ? LegacyOpponentReader.TryRead(file, accounts, n) : null,
            IslandGreens = greens,
        };
    }

    private static long? ReadParameters(ReadOnlySpan<byte> file, int position, out int? opponents)
    {
        opponents = null;
        if (!TrySkip(file, ref position, ConstructionSize, file.Length) || position + MaxDebtAfterConstructions + 4 > file.Length)
        {
            return null;
        }

        int count = file[position + OpponentsAfterConstructions];
        opponents = count <= Owners - 1 && file[position + OpponentsAfterConstructions + 1] == count + 1 ? count : null;
        var debt = BinaryPrimitives.ReadInt32LittleEndian(file[(position + MaxDebtAfterConstructions)..]);
        return debt > 0 ? debt : null;
    }

    // The event table stands right before the day counter.
    private static List<LegacyEventRow> ReadEvents(ReadOnlySpan<byte> file)
    {
        var rows = new List<LegacyEventRow>();
        var start = file.Length - DayCounterFromEnd - (EventTableRows * EventRowSize);
        if (start < ListOffset)
        {
            return rows;
        }

        for (var i = 0; i < EventTableRows; i++)
        {
            var row = file.Slice(start + (i * EventRowSize), EventRowSize);
            static int Read(ReadOnlySpan<byte> row, int offset) => BinaryPrimitives.ReadInt32LittleEndian(row[offset..]);
            var kind = Read(row, 0x28);
            if (kind is < 0 or > 7)
            {
                return [];
            }

            rows.Add(new LegacyEventRow(Read(row, 0), Read(row, 4), Read(row, 8), Read(row, 0x0c), Read(row, 0x10), Read(row, 0x14),
                Read(row, 0x18), Read(row, 0x1c), Read(row, 0x20), Read(row, 0x24), kind, Read(row, 0x2c), Read(row, 0x30)));
        }

        return rows;
    }

    // Site records: x and y at 1 and 3, the days left at 5, the building at 7 (1068:32B5, 1078:15D9).
    private static List<LegacySiteState> ReadSites(ReadOnlySpan<byte> file, int position)
    {
        var sites = new List<LegacySiteState>();
        var count = BinaryPrimitives.ReadUInt16LittleEndian(file[position..]);
        if (position + 2 + (count * ConstructionSize) > file.Length)
        {
            return sites;
        }

        for (var i = 0; i < count; i++)
        {
            var record = file.Slice(position + 2 + (i * ConstructionSize), ConstructionSize);
            int row = BinaryPrimitives.ReadUInt16LittleEndian(record[1..]);
            int col = BinaryPrimitives.ReadUInt16LittleEndian(record[3..]);
            if (row < GridSide && col < GridSide)
            {
                sites.Add(new LegacySiteState(record[7], row, col, BinaryPrimitives.ReadInt16LittleEndian(record[5..])));
            }
        }

        return sites;
    }

    private static (int Row, int Col)? ReadViewOrigin(ReadOnlySpan<byte> file)
    {
        int row = BinaryPrimitives.ReadInt16LittleEndian(file[ViewOriginOffset..]);
        int col = BinaryPrimitives.ReadInt16LittleEndian(file[(ViewOriginOffset + 2)..]);
        return row is > 0 and < GridSide && col is > 0 and < GridSide ? (row, col) : null;
    }

    private static (int? Step, long[][]? Statistics) ReadMonth(ReadOnlySpan<byte> file, int position)
    {
        if (!TrySkip(file, ref position, ConstructionSize, file.Length) ||
            position + StepAfterConstructions + StatisticsAfterStep + (StatisticFields * Owners * 4) > file.Length)
        {
            return (null, null);
        }

        var step = BinaryPrimitives.ReadInt32LittleEndian(file[(position + StepAfterConstructions)..]);
        if (step is < 0 or > 400)
        {
            return (null, null);
        }

        var block = file[(position + StepAfterConstructions + StatisticsAfterStep)..];
        var statistics = new long[StatisticFields][];
        for (var field = 0; field < StatisticFields; field++)
        {
            statistics[field] = new long[Owners];
            for (var owner = 0; owner < Owners; owner++)
            {
                statistics[field][owner] = BinaryPrimitives.ReadInt32LittleEndian(block[(((field * Owners) + owner) * 4)..]);
            }
        }

        return (step, statistics);
    }

    private static int? ReadDay(ReadOnlySpan<byte> file)
    {
        var day = BinaryPrimitives.ReadInt32LittleEndian(file[(file.Length - DayCounterFromEnd)..]);
        return day is >= 1 and <= LastDay ? day : null;
    }

    // Behind the building lists follows the list of construction sites and, a fixed distance after it, the
    // build menu: a byte per category with the number of rows, then 12 x 20 rows of four 16-bit types.
    private static List<IReadOnlyList<IReadOnlyList<int>>>? TryReadMenu(ReadOnlySpan<byte> file, int position)
    {
        if (!TrySkip(file, ref position, ConstructionSize, file.Length)
            || position + MenuAfterLists + MenuCategories + (MenuCategories * MenuRows * Views * 2) > file.Length)
        {
            return null;
        }

        var counts = file.Slice(position + MenuAfterLists, MenuCategories);
        var rows = file[(position + MenuAfterLists + MenuCategories)..];
        var menu = new List<IReadOnlyList<IReadOnlyList<int>>>(MenuCategories);
        for (var category = 0; category < MenuCategories; category++)
        {
            if (counts[category] > MenuRows)
            {
                return null;
            }

            var entries = new List<IReadOnlyList<int>>(counts[category]);
            for (var row = 0; row < counts[category]; row++)
            {
                var offset = ((category * MenuRows) + row) * Views * 2;
                var views = new int[Views];
                for (var view = 0; view < Views; view++)
                {
                    views[view] = BinaryPrimitives.ReadInt16LittleEndian(rows[(offset + (view * 2))..]);
                }

                if (views[0] is < 0 or > byte.MaxValue)
                {
                    return null;
                }

                entries.Add(views);
            }

            menu.Add(entries);
        }

        return menu.Any(c => c.Count > 0) ? menu : null;
    }

    private static bool TrySkip(ReadOnlySpan<byte> file, ref int position, int size, int end)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(file[position..]);
        position += 2 + (count * size);
        return position + 2 <= end;
    }

    private static bool TryReadBuildings(
        ReadOnlySpan<byte> file, ref int position, int size, int chargeOffset, int end, List<LegacyBuildingState> result)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(file[position..]);
        position += 2;
        if (position + (count * size) + 2 > end)
        {
            return false;
        }

        for (var i = 0; i < count; i++, position += size)
        {
            var record = file.Slice(position, size);
            int row = BinaryPrimitives.ReadUInt16LittleEndian(record[3..]);
            int col = BinaryPrimitives.ReadUInt16LittleEndian(record[5..]);
            if (row >= GridSide || col >= GridSide || file[TypeGridOffset + (row * GridSide) + col] != record[0])
            {
                return false;
            }

            result.Add(new LegacyBuildingState(
                record[0], record[1], record[2], row, col, record[7],
                BinaryPrimitives.ReadUInt32LittleEndian(record[chargeOffset..]),
                Math.Max(0, (int)BinaryPrimitives.ReadInt16LittleEndian(record[(size == LodgingSize ? LodgingStayingOffset : OtherGuestsOffset)..])),
                size == LodgingSize ? 0 : record[OtherOccupancyOffset]));
        }

        return true;
    }
}
