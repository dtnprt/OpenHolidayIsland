namespace OpenHolidayIsland.Core.Simulation;

/// <summary>What the problem list of the modern interface points out (not in the original).</summary>
public enum ProblemKind
{
    /// <summary>Planes and ships cannot carry all the guests who want to come to an island.</summary>
    Transport,

    /// <summary>A utility or leisure offer of an island is too small for its beds and lowers the island quality.</summary>
    Supply,

    /// <summary>A building has no road near enough and loses stars.</summary>
    NoRoad,

    /// <summary>A building is run down and loses stars.</summary>
    PoorCondition,

    /// <summary>A building lost money last month.</summary>
    Loss,

    /// <summary>A building is hardly used.</summary>
    FewGuests,
}

/// <summary>
/// One entry of the problem list: where it is, the building concerned (if any), what there is and what would be
/// needed, and what it costs in percent (<see cref="Penalty"/>: guests turned away, island quality or stars lost).
/// <see cref="Category"/> is the price category of a <see cref="ProblemKind.Supply"/> problem (3 sport,
/// 4 attractions, 5 nature, 7 power, 8 water, 9 waste).
/// </summary>
public sealed record Problem(ProblemKind Kind, int Row, int Col, PlacedBuilding? Building, long Have, long Need, int Penalty, int Category = -1);

public sealed partial class GameState
{
    /// <summary>Utilization below this counts as few guests (the red of the colour layer).</summary>
    public const int FewGuestsPercent = 30;

    /// <summary>Stars a building loses to its road or its wear, listed from this many percent on.</summary>
    public const int ListedStarLoss = 15;

    /// <summary>Island quality lost to one offer, listed from this many percent on (it hits every building there).</summary>
    public const int ListedIslandLoss = 5;

    // Island offers that the island quality compares with the beds (RateIsland), with their ABRECHNE.DAT entry.
    private static readonly (int Category, int Weight)[] IslandOffers =
    [
        (7, WeightIndex.IslandEnergy), (8, WeightIndex.IslandWater), (9, WeightIndex.IslandWaste),
        (4, WeightIndex.IslandAttraction), (3, WeightIndex.IslandSport), (5, WeightIndex.IslandNature),
    ];

    /// <summary>The building type that stands for a utility category in the problem list.</summary>
    public static int UtilityType(int category) => category switch { 7 => 32, 8 => 33, 9 => 28, _ => -1 };

    /// <summary>
    /// The player's problems, measured the way the monthly settlement measures them: guests that planes and ships
    /// cannot bring, island quality lost to small utilities and leisure offers, stars lost to a far road or wear,
    /// then losses and empty buildings. Islands come first, then buildings; within a kind the costliest first.
    /// Losses and utilisation need a settlement, so buildings that have not had one are left out of those.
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
            AddTransport(problems, island, first);
            foreach (var (category, weight) in IslandOffers)
            {
                var input = island.Facilities[category] * 50 / Math.Max(1, island.Beds);
                var penalty = 100 - Weights.Scale(weight, 100, Weights.Normalise(weight, (int)Math.Min(input, int.MaxValue)));
                if (penalty >= ListedIslandLoss)
                {
                    // Neutral where the input is in the middle of its range: that much capacity is "enough".
                    var w = Weights[weight];
                    var enough = ((w.Min + w.Max) / 2) * island.Beds / 50;
                    problems.Add(new Problem(ProblemKind.Supply, first.Row, first.Col, null, island.Facilities[category], enough, penalty, category));
                }
            }
        }

        foreach (var building in mine)
        {
            var first = building.Info.IsLodging ? WeightIndex.HouseDecay : WeightIndex.OtherDecay;
            var connection = Connection(building);
            var road = StarLoss(first + 1, connection, ConnectionByDistance[1]);
            if (road >= ListedStarLoss)
            {
                problems.Add(new Problem(ProblemKind.NoRoad, building.Row, building.Col, building, connection, ConnectionByDistance[1], road));
            }

            var wear = StarLoss(first, building.Wear, PlacedBuilding.MaxWear);
            if (wear >= ListedStarLoss)
            {
                problems.Add(new Problem(ProblemKind.PoorCondition, building.Row, building.Col, building, building.Condition, 100, wear));
            }

            // Settled once: the books of the building are written.
            var settled = building.LastIncome != 0 || building.LastCost != 0;
            if (settled && building.MonthlyProfit < 0)
            {
                problems.Add(new Problem(ProblemKind.Loss, building.Row, building.Col, building, building.MonthlyProfit, 0, 0));
            }

            if (settled && building.Utilisation < FewGuestsPercent)
            {
                problems.Add(new Problem(ProblemKind.FewGuests, building.Row, building.Col, building, building.Utilisation, FewGuestsPercent, 100 - building.Utilisation));
            }
        }

        return problems
            .OrderBy(p => p.Kind)
            .ThenByDescending(p => p.Kind == ProblemKind.Loss ? -p.Have : p.Penalty)
            .ToList();
    }

    // Guests who would come (their demand of the last settlement) against the seats in planes and ships; before any
    // settlement only an island without any seats is a problem.
    private static void AddTransport(List<Problem> problems, Island island, PlacedBuilding at)
    {
        var seats = island.Facilities[TransportCategory];
        var wanted = island.Lodging.Sum(b => (long)b.Demand);
        if (wanted == 0 && seats == 0)
        {
            wanted = island.Beds;
        }

        if (seats < wanted)
        {
            problems.Add(new Problem(ProblemKind.Transport, at.Row, at.Col, null, seats, wanted, (int)((wanted - seats) * 100 / wanted)));
        }
    }

    // Percent of the stars a value costs against the best value, as Stars() scales them.
    private int StarLoss(int weight, int value, int best)
    {
        var full = Weights.Scale(weight, 100, Weights.Normalise(weight, best));
        return full <= 0 ? 0 : 100 - (Weights.Scale(weight, 100, Weights.Normalise(weight, value)) * 100 / full);
    }
}
