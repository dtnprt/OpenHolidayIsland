using System.Globalization;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Static data of one placeable building type (HAUSNR + HAUSDATA + HAUSPREI).</summary>
public sealed record BuildingInfo(
    int Type,
    string Name,
    int Rows,
    int Cols,
    int Pieces,
    int BuildDays,
    int Capacity,
    long Price,
    long MonthlyCost,
    long MonthlyIncome,
    int Kind)
{
    // changed only by the debug menu
    public int BuildDays { get; internal set; } = BuildDays;

    public int Capacity { get; internal set; } = Capacity;

    public long Price { get; internal set; } = Price;

    public long MonthlyCost { get; internal set; } = MonthlyCost;

    /// <summary>Construction time as shown in the build menu: amount and unit (0/1 day(s), 2/3 week(s), 4/5 month(s)).</summary>
    public int BuildAmount { get; init; }

    public int BuildUnit { get; init; }

    /// <summary>HAUSDATA "Kategorie (Sterne)".</summary>
    public int Stars { get; init; }

    /// <summary>HAUSDATA "Veränderung der Lagequalität" in percent.</summary>
    public int LocationEffect { get; init; } = 100;

    /// <summary>HAUSDATA field 6: 0 on offer from the start, 2 later (by an event), 3 never.</summary>
    public int Availability { get; init; }

    /// <summary>HAUSDATA field 7: ground the original builds this on, 0 sand, 1 grass, 2 either.</summary>
    public int Ground { get; init; } = 2;

    /// <summary>
    /// HAUSDATA field 8: the slopes it may stand on, 0 only flat, 1 any but the steep shapes 8..11, 2 only the simple
    /// slopes 0..3, 4..7 harbours, 8 flat ground without palms (1030:04E3).
    /// </summary>
    public int Slope { get; init; }

    public BuildingCategory Category => Enum.IsDefined((BuildingCategory)Kind) ? (BuildingCategory)Kind : BuildingCategory.Scenery;

    public int Cells => Rows * Cols;

    /// <summary>HAUSDATA "Gebäudeart": 0 houses and 1 hotels have beds; -1 is scenery (palms, bridges, sites).</summary>
    public bool IsLodging => Kind is 0 or 1;

    public bool IsScenery => Kind < 0;

    /// <summary>
    /// Harbour types 88..107 come in groups of four orientations (SO, NO, NW, SW); the direction is the side of the
    /// footprint that lies on water (SO = highest row, NO = lowest column, NW = lowest row, SW = highest column).
    /// Returns -1 for other buildings.
    /// </summary>
    public int HarborDirection => Type is >= FirstHarborType and <= LastHarborType ? (Type - FirstHarborType) % 4 : -1;

    public const int FirstHarborType = 88;
    public const int LastHarborType = 107;

    public int Variations => Math.Max(1, Pieces / Math.Max(1, Cells));
}

/// <summary>Building category: HAUSDATA field "Gebäudeart".</summary>
public enum BuildingCategory
{
    Scenery = -1,
    House = 0,
    Hotel = 1,
    Gastronomy = 2,
    Shop = 3,
    Sport = 4,
    Attraction = 5,
    Nature = 6,
    Rental = 8,
    Airport = 9,
    Harbor = 10,
    Utility = 11,
}

/// <summary>One build menu category; every entry lists the types of the four view directions (-1 = none).</summary>
public sealed record BuildMenuCategory(string Name, IReadOnlyList<int> Types)
{
    public IReadOnlyList<IReadOnlyList<int>> Directions { get; init; } = [];
}

/// <summary>
/// Rules and prices loaded from the original data files. Footprint: HAUSNR fields 3 (rows) and 4
/// (columns); a multi-cell building stores its piece number in the variant layer as
/// <c>(col - col0) * rows + (row - row0)</c>. Prices: HAUSPREI.DAT; build menu: BAUMENU.DAT.
/// </summary>
public sealed class GameRules
{
    public const int ConstructionSiteType = 31;
    public const int PalmType = 12;

    private GameRules(
        IReadOnlyList<BuildingInfo?> buildings,
        IReadOnlyList<BuildMenuCategory> menu,
        EconomyParameters economy)
    {
        Buildings = buildings;
        Economy = economy;
        Menu = menu;
    }

    /// <summary>Indexed by building type (null if the type has no usable data).</summary>
    public IReadOnlyList<BuildingInfo?> Buildings { get; }

    public IReadOnlyList<BuildMenuCategory> Menu { get; }

    public EconomyParameters Economy { get; internal set; }

    /// <summary>The build table of the computer players (COMPBAU.DAT).</summary>
    public IReadOnlyList<OpponentChoice> OpponentChoices { get; private init; } = OpponentRules.Default;

    /// <summary>The sabotage catalogue (SABOTAGE.TXT).</summary>
    public IReadOnlyList<SabotageEntry> Sabotage { get; private init; } = [];

    /// <summary>Settlement weights of ABRECHNE.DAT.</summary>
    public EconomyWeights Weights { get; internal set; } = EconomyWeights.Default;

    public BuildingInfo? Get(int type) =>
        type >= 0 && type < Buildings.Count ? Buildings[type] : null;

    public static GameRules Load(
        GameDataInstallation installation,
        GraphicsTables tables,
        LegacyBuildingCatalog catalog)
    {
        var prices = ReadPrices(installation);
        var names = installation.ReadTextLines("HAUSNAME.TXT");
        var menu = ReadMenu(installation);
        var economy = EconomyParameters.Load(installation);
        var factor = economy.CurrencyFactor;
        var list = new List<BuildingInfo?>();
        foreach (var type in tables.BuildingTypes)
        {
            if (type.Index >= catalog.Entries.Count || type.Index >= prices.Count)
            {
                list.Add(null);
                continue;
            }

            var data = catalog.Entries[type.Index];
            var (price, cost, income) = prices[type.Index];
            list.Add(new BuildingInfo(
                type.Index,
                names is not null && type.Index < names.Count && names[type.Index].Length > 0 ? names[type.Index] : data.Name,
                Math.Max(1, type.Field3),
                Math.Max(1, type.Field4),
                Math.Max(1, type.VariantCount),
                (int)data.Values[0],
                (int)data.MonthlyCapacity,
                price * factor,
                cost * factor,
                income * factor,
                (int)data.Values[5])
            {
                BuildAmount = (int)data.Values[1],
                BuildUnit = (int)data.Values[2],
                Stars = (int)data.Values[4],
                LocationEffect = (int)data.Values[9],
                Availability = (int)data.Values[6],
                Ground = (int)data.Values[7],
                Slope = (int)data.Values[8],
            });
        }

        return new GameRules(list, menu, economy)
        {
            Weights = EconomyWeights.Load(installation),
            OpponentChoices = OpponentRules.Load(installation),
            Sabotage = SabotageEntry.Load(installation, factor),
        };
    }

    private static List<(long Price, long Cost, long Income)> ReadPrices(GameDataInstallation installation)
    {
        using var stream = installation.OpenDataFile("HAUSPREI.DAT");
        var doc = LegacyNumericTableReader.Read(stream, LegacyTextEncodings.Windows1252, 3);
        return doc.Rows.Select(r => ((long)r.Values[0], (long)r.Values[1], (long)r.Values[2])).ToList();
    }

    private static List<BuildMenuCategory> ReadMenu(GameDataInstallation installation)
    {
        using var stream = installation.OpenDataFile("BAUMENU.DAT");
        using var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252);
        var result = new List<BuildMenuCategory>();
        string? name = null;
        var types = new List<int>();
        var directions = new List<IReadOnlyList<int>>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var text = line.Trim();
            if (text.EndsWith(':'))
            {
                if (name is not null)
                {
                    result.Add(new BuildMenuCategory(name, types) { Directions = directions });
                }

                name = text[..^1];
                types = [];
                directions = [];
                continue;
            }

            var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (name is null || tokens.Length == 0 ||
                !int.TryParse(tokens[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
            {
                continue;
            }

            // Four columns = the same building seen from four rotations.
            var columns = tokens.Take(4).Select(token =>
                int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : -1).ToArray();
            var first = columns.FirstOrDefault(v => v >= 0, -1);
            if (first >= 0 && !types.Contains(first))
            {
                types.Add(first);
                directions.Add(columns);
            }
        }

        if (name is not null)
        {
            result.Add(new BuildMenuCategory(name, types) { Directions = directions });
        }

        return result;
    }
}
