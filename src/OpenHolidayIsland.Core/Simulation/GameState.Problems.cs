namespace OpenHolidayIsland.Core.Simulation;

/// <summary>What the problem list of the modern interface points out (not in the original).</summary>
public enum ProblemKind
{
    /// <summary>An island has more beds than seats in planes and ships.</summary>
    Transport,

    /// <summary>An island has more beds than a utility (power, water, waste) can serve.</summary>
    Supply,

    /// <summary>A building has no road within reach.</summary>
    NoRoad,

    /// <summary>A building lost money last month.</summary>
    Loss,

    /// <summary>A building is hardly used.</summary>
    FewGuests,

    /// <summary>A building is run down.</summary>
    PoorCondition,
}

/// <summary>
/// One entry of the problem list: where it is, the building concerned (if any), what there is and what would be
/// needed (beds against seats or capacity; percent for the building problems). <see cref="SupplyType"/> names the
/// utility of a <see cref="ProblemKind.Supply"/> problem.
/// </summary>
public sealed record Problem(ProblemKind Kind, int Row, int Col, PlacedBuilding? Building, long Have, long Need, int SupplyType = -1);

public sealed partial class GameState
{
    /// <summary>Utilization below this counts as few guests.</summary>
    public const int FewGuestsPercent = 25;

    /// <summary>Condition below this counts as run down.</summary>
    public const int PoorConditionPercent = 40;

    // The utilities by price category: power station, waterworks, sewage plant (see PriceCategory).
    private static readonly (int Category, int Type)[] Utilities = [(7, 32), (8, 33), (9, 28)];

    /// <summary>
    /// The player's problems, most serious first: islands whose beds outrun transport or a utility (as the
    /// settlement caps the guests by those capacities), then the player's buildings without a road, with a loss,
    /// with few guests or in poor condition. Buildings that have not been through a settlement yet are left out
    /// of the figures that need one.
    /// </summary>
    public IReadOnlyList<Problem> Problems()
    {
        var problems = new List<Problem>();
        var map = Islands;
        var islands = SurveyIslands();
        var mine = EnumerateBuildings().Where(b => b.Owner == PlayerOwner).ToList();
        foreach (var group in mine.Where(b => b.Info.IsLodging).GroupBy(b => IslandOf(map, b)).Where(g => g.Key >= 0))
        {
            var island = islands[group.Key];
            var first = group.First();
            if (island.Facilities[TransportCategory] < island.Beds)
            {
                problems.Add(new Problem(ProblemKind.Transport, first.Row, first.Col, null, island.Facilities[TransportCategory], island.Beds));
            }

            foreach (var (category, type) in Utilities)
            {
                if (island.Facilities[category] < island.Beds)
                {
                    problems.Add(new Problem(ProblemKind.Supply, first.Row, first.Col, null, island.Facilities[category], island.Beds, type));
                }
            }
        }

        foreach (var building in mine)
        {
            // Settled once: the books of the building are written.
            var settled = building.LastIncome != 0 || building.LastCost != 0;
            if (building.Info.Category != BuildingCategory.Nature && Connection(building) == 0)
            {
                problems.Add(new Problem(ProblemKind.NoRoad, building.Row, building.Col, building, 0, 1));
            }

            if (settled && building.MonthlyProfit < 0)
            {
                problems.Add(new Problem(ProblemKind.Loss, building.Row, building.Col, building, building.MonthlyProfit, 0));
            }

            if (settled && building.Utilisation < FewGuestsPercent)
            {
                problems.Add(new Problem(ProblemKind.FewGuests, building.Row, building.Col, building, building.Utilisation, FewGuestsPercent));
            }

            if (building.Condition < PoorConditionPercent)
            {
                problems.Add(new Problem(ProblemKind.PoorCondition, building.Row, building.Col, building, building.Condition, PoorConditionPercent));
            }
        }

        return problems.OrderBy(p => p.Kind).ThenBy(p => p.Kind == ProblemKind.Loss ? p.Have : 0).ToList();
    }
}
