namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Rows of the original "Bilanz" page, in its order.</summary>
public enum LedgerItem
{
    IncomeHouses,
    IncomeHotels,
    IncomeGastronomy,
    IncomeOther,
    CostHouses,
    CostHotels,
    CostGastronomy,
    CostOther,
    NewBuildings,
    Advertising,
    Interest,
    Misc,
}

/// <summary>Signed sums of one year (income positive, expenses negative).</summary>
public sealed class Ledger
{
    public static readonly int Size = Enum.GetValues<LedgerItem>().Length;

    public long[] Values { get; set; } = new long[Size];

    public long this[LedgerItem item] => Values[(int)item];

    public long Total => Values.Sum();

    public void Add(LedgerItem item, long amount) => Values[(int)item] += amount;
}
