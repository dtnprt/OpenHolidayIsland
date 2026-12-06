namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The first, broken month of a scenario as the original runs it. Its bookings belong to fixed steps of a counter
/// that runs five steps a day (six on the day the game is loaded) and starts again on the 1st: step 0x20 books the
/// lodgings, 0x4E everything else. A scenario file carries the counter and the sums gathered so far, so the original
/// books on other days in the first month (OEKO, saved on 11 January at step 0x1F: on the 11th and the 20th) and books
/// the saved sums for steps that had already run (OEKO: no rent and 1 651 000 DM upkeep for the hotels).
/// </summary>
public sealed partial class GameState
{
    private const int StepsPerDay = 5;
    private const int StepsOnFirstDay = 6;
    private const int LodgingStep = 0x20;
    private const int GuestsStep = 0x16;
    private const int LodgingIncomeStep = 0x1a;
    private const int LodgingUpkeepStep = 0x1c;
    private const int BuildingsStep = 0x4e;
    private const int BuildingsIncomeStep = 0x4a;
    private const int BuildingsUpkeepStep = 0x4c;

    private FirstMonth? _firstMonth;

    /// <summary>The month the scenario starts in, while its bookings are still to come.</summary>
    public FirstMonth? StartMonth => _firstMonth;

    private void PlanFirstMonth(int? step, long[][]? statistics)
    {
        _firstMonth = null;
        if (step is not { } s || statistics is null)
        {
            return;
        }

        var last = DateTime.DaysInMonth(Date.Year, Date.Month);
        int Day(int k)
        {
            if (k <= s)
            {
                return 0; // already done before the file was saved
            }

            var after = k - s - 1;
            var day = Date.Day + (after < StepsOnFirstDay ? 0 : 1 + ((after - StepsOnFirstDay) / StepsPerDay));
            return day <= last ? day : 0; // the counter starts again on the 1st before it gets there
        }

        _firstMonth = new FirstMonth
        {
            Month = Date.Month,
            LodgingDay = Day(LodgingStep),
            BuildingsDay = Day(BuildingsStep),
            Step = s,
            Statistics = statistics,
        };
    }

    /// <summary>Runs the bookings of the first month that are due by <paramref name="day"/>; false when the first month is over.</summary>
    private bool SettleFirstMonth(int day)
    {
        if (_firstMonth is not { } first || first.Month != Date.Month)
        {
            _firstMonth = null;
            return false;
        }

        if (first.LodgingDay > 0 && first.LodgingDay <= day)
        {
            first.LodgingDay = 0;
            SettleLodging(Saved(first, lodging: true));
        }

        if (first.BuildingsDay > 0 && first.BuildingsDay <= day)
        {
            first.BuildingsDay = 0;
            SettleBuildings(Saved(first, lodging: false));
        }

        return true;
    }

    private static MonthSums Saved(FirstMonth first, bool lodging)
    {
        var (income, upkeep) = lodging ? (LodgingIncomeStep, LodgingUpkeepStep) : (BuildingsIncomeStep, BuildingsUpkeepStep);
        int incomeField = lodging ? 0 : 2, upkeepField = lodging ? 4 : 6;
        long[][]? Fields(int field) => [first.Statistics[field], first.Statistics[field + 1]];
        return new MonthSums(
            first.Step >= income ? Fields(incomeField) : null,
            first.Step >= upkeep ? Fields(upkeepField) : null,
            lodging && first.Step >= GuestsStep);
    }

    /// <summary>Books the saved sums (fields of the original's statistics) for all owners; returns the player's income and costs.</summary>
    private (long Income, long Costs) BookSavedSums(bool lodging, MonthSums saved)
    {
        long income = 0, costs = 0;
        var first = lodging ? LedgerItem.IncomeHouses : LedgerItem.IncomeGastronomy;
        for (var owner = PlayerOwner; owner < Players; owner++)
        {
            for (var k = 0; k < 2; k++)
            {
                var gain = saved.Income is { } inc ? inc[k][owner - 1] * Economy.CurrencyFactor : 0;
                var cost = saved.Upkeep is { } up ? up[k][owner - 1] * Economy.CurrencyFactor : 0;
                if (owner == PlayerOwner)
                {
                    if (saved.Income is not null)
                    {
                        Book(first + k, gain);
                        income += gain;
                    }

                    if (saved.Upkeep is not null)
                    {
                        Book(first + k + (LedgerItem.CostHouses - LedgerItem.IncomeHouses), -cost);
                        costs += cost;
                    }
                }
                else if (OpponentOf(owner) is { Bankrupt: false } opponent)
                {
                    Charge(opponent, gain - cost);
                }
            }
        }

        return (income, costs);
    }
}

/// <summary>
/// Saved sums of a booking: per field pair (houses/hotels or gastronomy/the rest) and owner; null = work it out.
/// <paramref name="GuestsKnown"/>: the guests of the lodgings come from the file.
/// </summary>
public readonly record struct MonthSums(long[][]? Income, long[][]? Upkeep, bool GuestsKnown = false);

/// <summary>Bookings of the month a scenario starts in (kept in save games while they are due).</summary>
public sealed class FirstMonth
{
    public int Month { get; set; }

    /// <summary>Day of the lodging and of the other booking; 0 = none in this month.</summary>
    public int LodgingDay { get; set; }

    public int BuildingsDay { get; set; }

    public int Step { get; set; }

    public long[][] Statistics { get; set; } = [];
}
