using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The computer players, reconstructed from the original code (segment 10A8; see ANALYSE.md): each looks for
/// what its island lacks compared with the beds, picks a building of that kind from COMPBAU.DAT, places it
/// along one of its roads, extends its road net five cells at a time, borrows when out of cash, now and then
/// pulls down a building that loses money and settles further islands when there is no room left.
/// <para>
/// <b>Not original</b>: how many steps they get per day; levelling land and bridges are left out.
/// </para>
/// </summary>
public sealed partial class GameState
{

    private const int AvailableLater = 2;

    private static readonly (int Row, int Col)[] Directions = [(0, 1), (1, 0), (0, -1), (-1, 0)];

    private readonly List<Opponent> _opponents = [];
    private Random _opponentRandom = new();
    private List<Island>? _opponentSurvey;
    private long _opponentTurn;
    private bool _opponentsChangedMap;

    /// <summary>The computer players of this game.</summary>
    public IReadOnlyList<OpponentSummary> Opponents => _opponents
        .Select(o => new OpponentSummary(
            o.Owner,
            o.Money,
            o.Loan,
            TotalWorthOf(o),
            _buildings.Values.Count(b => b.Owner == o.Owner),
            _buildings.Values.Where(b => b.Owner == o.Owner && b.Info.IsLodging).Sum(b => b.Info.Capacity),
            o.Bankrupt))
        .ToList();

    /// <summary>
    /// Sets up owners 2 and up. Their accounts come from the scenario file; without one they start like the
    /// player (not original).
    /// </summary>
    private void StartOpponents(int count, int seed)
    {
        _opponents.Clear();
        _opponentRandom = new Random(seed ^ 0x10a8);
        for (var owner = PlayerOwner + 1; owner <= PlayerOwner + Math.Clamp(count, 0, Players - 2); owner++)
        {
            var stored = _session.Scenario.State?.OwnerStates[owner - 1];
            var anywhere = new MapPoint(_opponentRandom.Next(200) + 25, _opponentRandom.Next(200) + 25);
            var start = FirstLandOf(owner) ?? anywhere;
            _opponents.Add(new Opponent
            {
                Owner = owner,
                Money = stored is null ? MaxDebt / 2 : stored.Money * Economy.CurrencyFactor,
                Loan = stored is null ? MaxDebt / 2 : stored.Loan * Economy.CurrencyFactor,
                Position = start,
                Anchor = start,
                RoadStart = start,
            });
        }
    }

    /// <summary>
    /// Takes over the computer players' working memory from a game saved by the original (10A8:32EC): strategy, step of
    /// the building routine, chosen class and building, points, counters, road lists, the turn counter and the
    /// buildings unlocked for them.
    /// </summary>
    private void ResumeOpponents(Data.LegacyOpponentSection section)
    {
        foreach (var saved in section.Players)
        {
            if (OpponentOf(saved.Owner) is not { } o)
            {
                continue;
            }

            o.Strategy = saved.Strategy switch
            {
                0 or 1 => OpponentStrategy.Build,
                4 => OpponentStrategy.Wait,
                5 => OpponentStrategy.Maintain,
                _ => OpponentStrategy.Manage,
            };
            o.Step = saved.Plan switch
            {
                0 => OpponentStep.ChooseNeed,
                1 => OpponentStep.ChooseType,
                2 => OpponentStep.FindRoad,
                3 => OpponentStep.FindSite,
                4 => OpponentStep.Build,
                5 or 6 => OpponentStep.Level,
                7 => OpponentStep.LayRoad,
                8 => OpponentStep.MoveIsland,
                9 => OpponentStep.FindFirstIsland,
                10 => OpponentStep.PlanRoad,
                _ => OpponentStep.ChooseNeed,
            };
            o.Need = saved.Class is >= 0 and <= (int)OpponentNeed.Lodging ? (OpponentNeed)saved.Class : OpponentNeed.Lodging;
            o.Type = saved.Building;
            o.Position = Clamp(saved.Point);
            o.Anchor = Clamp(saved.Spot);
            o.RoadStart = Clamp(saved.RoadPoint);
            o.Direction = saved.RoadDirection;
            o.NewSettlement = saved.FirstBuilding;
            o.FirstRoad = saved.FirstRoad;
            o.RoadTries = saved.RoadTries;
            o.BuildTries = saved.BuildTries;
            o.IslandTries = saved.IslandTries;
            o.PlanTries = saved.RoadPlanTries;
            o.Waited = saved.Waited;
            o.MaintenanceTurns = saved.MaintenanceTurns;
            o.LevelHeight = saved.LevelHeight;
            o.Bankrupt = saved.Bankrupt;
            o.CreditExhausted = saved.CreditRefused;
            o.SettlementEnds = saved.SettlementEnds.Select(e => new RoadEnd(e.Row, e.Col, e.Direction)).ToList();
            o.RoadEnds = saved.RoadEnds.Select(e => new RoadEnd(e.Row, e.Col, e.Direction)).ToList();
        }

        // The original counts first and then picks owner turn % n + 2.
        _opponentTurn = section.Turn + 1;
        foreach (var type in section.BuildingTable)
        {
            if (Rules.Get(type) is { Availability: AvailableLater } && !_unlocked.Contains(type))
            {
                _unlocked.Add(type);
            }
        }

        static MapPoint Clamp((int Row, int Col) point) =>
            new(Math.Clamp(point.Row, FirstCell, LastCell), Math.Clamp(point.Col, FirstCell, LastCell));
    }

    // A computer player who already owns something in the scenario starts looking from there (10B0:0011 of the
    // expansion).
    private MapPoint? FirstLandOf(int owner)
    {
        var owners = _session.RuntimeGrids[OwnerLayer];
        for (var row = FirstCell; row <= LastCell; row++)
        {
            for (var col = FirstCell; col <= LastCell; col++)
            {
                if (owners.GetValue(row, col) == owner)
                {
                    return new MapPoint(row, col);
                }
            }
        }

        return null;
    }

    private Opponent? OpponentOf(int owner) => _opponents.FirstOrDefault(o => o.Owner == owner);

    private long[] OpponentWorths() => _opponents.Select(TotalWorthOf).ToArray();

    private long TotalWorthOf(Opponent opponent) => opponent.Money - opponent.Loan + BuildingValue(opponent.Owner);

    /// <summary>
    /// Books on a computer player's account. On the harder levels their expenses are lower by a sixth or a
    /// third (1078:01E7).
    /// </summary>
    private void Charge(Opponent opponent, long amount)
    {
        if (amount < 0)
        {
            amount -= Difficulty switch { Difficulty.Medium => amount / 6, Difficulty.Hard => amount / 3, _ => 0 };
        }

        opponent.Money += amount;
    }

    private void RunOpponents()
    {
        if (_opponents.Count == 0)
        {
            return;
        }

        _opponentSurvey = null;
        var steps = Tuning.OpponentStepsPerDay > 0 ? Tuning.OpponentStepsPerDay : OpponentStepsOn(Date.Day);
        for (var i = 0; i < steps; i++)
        {
            var opponent = _opponents[(int)(_opponentTurn++ % _opponents.Count)];
            if (!opponent.Bankrupt)
            {
                Act(opponent);
            }
        }

        if (_opponentsChangedMap)
        {
            _opponentsChangedMap = false;
            MapChanged?.Invoke();
        }
    }

    // Counter values of the month that do the accounts (1008:4F54); every other one is a computer player's step.
    private static readonly HashSet<int> AccountingSteps =
    [
        0x02, 0x04, 0x06, 0x08, 0x0A, 0x0C, 0x0E, 0x10, 0x12, 0x14, 0x16, 0x18, 0x1A, 0x1C, 0x1D, 0x1E, 0x20, 0x22, 0x24, 0x26, 0x28, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3A, 0x3C, 0x3E, 0x40, 0x42, 0x44, 0x46, 0x47, 0x48, 0x4A, 0x4C, 0x4E, 0x50, 0x52, 0x58, 0x5A, 0x5C, 0x64, 0x78, 0x82, 0x84, 0x8B,
    ];

    /// <summary>
    /// The original runs its month routine six times a day whatever the speed: the first call counts down the building
    /// sites, the other five advance a counter that starts at 0 on the 1st (DS:4A84); a counter value without
    /// accounting gives the next computer player a step (10A8:302E). That makes about 3.4 steps a day; the counter in
    /// saved games (DS:70C2) agrees: 2998 steps after 891 days of KOENIG.
    /// </summary>
    public static int OpponentStepsOn(int day) =>
        Enumerable.Range((day - 1) * 5, 5).Count(n => !AccountingSteps.Contains(n));

    private void Act(Opponent o)
    {
        switch (o.Strategy)
        {
            case OpponentStrategy.Build:
                BuildingStep(o);
                break;
            case OpponentStrategy.Manage:
                Finance(o);
                if (!o.CreditExhausted || o.Money >= 0)
                {
                    o.Strategy = _opponentRandom.Next(1000) == 0 ? OpponentStrategy.Maintain : OpponentStrategy.Build;
                }
                else
                {
                    o.Strategy = _opponentRandom.Next(100) == 0 ? OpponentStrategy.Maintain : OpponentStrategy.Wait;
                }

                break;
            case OpponentStrategy.Wait:
                if (++o.Waited > 10)
                {
                    o.Waited = 0;
                    o.Strategy = OpponentStrategy.Manage;
                }

                break;
            case OpponentStrategy.Maintain:
                if (++o.MaintenanceTurns > 1)
                {
                    o.MaintenanceTurns = 0;
                    Maintain(o);
                }

                break;
        }
    }

    /// <summary>Borrows while out of cash and pays back what it can spare (10A8:2A60).</summary>
    private void Finance(Opponent o)
    {
        var step = Economy.LoanStep;
        while (o.Money < 0 && !o.CreditExhausted)
        {
            if (o.Loan > MaxDebt - step)
            {
                o.CreditExhausted = true;
            }
            else
            {
                o.Money += step;
                o.Loan += step;
            }
        }

        while (step > 0 && o.Money > step && o.Loan >= step)
        {
            Charge(o, -step); // the discount of the harder levels applies to repayments as well
            o.Loan -= step;
            o.CreditExhausted = false;
        }
    }

    /// <summary>Pulls down the least used building that costs more than it brings in (10A8:2ADE, 2D5A).</summary>
    private void Maintain(Opponent o)
    {
        PlacedBuilding? worst = null;
        var least = 100L;
        foreach (var building in EnumerateBuildings().Where(b => b.Owner == o.Owner && b.Info.Capacity > 0))
        {
            var use = building.Visitors * 100L / building.Info.Capacity;
            if (building.LastIncome < building.Info.MonthlyCost && use < least)
            {
                (worst, least) = (building, use);
            }
        }

        if (worst is null)
        {
            o.Strategy = OpponentStrategy.Wait;
            return;
        }

        if (_opponentRandom.Next(100) < 20)
        {
            AnnounceSale(worst);
        }
        else
        {
            RemoveBuilding(worst.Info, worst.Row, worst.Col);
            _opponentSurvey = null;
            _opponentsChangedMap = true;
        }

        o.Strategy = OpponentStrategy.Manage;
    }

    // ------------------------------------------------------------------ building routine (10A8:2463)

    private void BuildingStep(Opponent o)
    {
        switch (o.Step)
        {
            case OpponentStep.FindFirstIsland:
                if (Wander(o, 20, 100, (island, _) => island >= 0 && Islands.Areas[island] >= Tuning.OpponentIslandArea))
                {
                    Settle(o);
                    o.Step = OpponentStep.ChooseType;
                }

                break;
            case OpponentStep.ChooseNeed:
                o.Need = o.FirstRoad ? OpponentNeed.Transport : ChooseNeed(o);
                o.Step = OpponentStep.ChooseType;
                break;
            case OpponentStep.ChooseType:
                var candidates = CandidateTypes(o.Need);
                if (candidates.Count == 0)
                {
                    o.Step = OpponentStep.ChooseNeed;
                    o.Strategy = OpponentStrategy.Wait;
                }
                else
                {
                    o.Type = candidates[_opponentRandom.Next(candidates.Count)];
                    o.RoadTries = 0;
                    o.Step = OpponentStep.FindRoad;
                }

                break;
            case OpponentStep.FindRoad:
                // After four tries per cell of the building, at most 32, a road is built instead (10A8:2463).
                if (++o.RoadTries > Math.Min(8, Rules.Get(o.Type)?.Cells ?? 8) * 4)
                {
                    o.PlanTries = 0;
                    o.Step = OpponentStep.PlanRoad;
                    o.Strategy = OpponentStrategy.Manage;
                }
                else if (FindAnchor(o))
                {
                    o.Step = OpponentStep.FindSite;
                }

                break;
            case OpponentStep.FindSite:
                o.Step = FindSite(o) ? OpponentStep.Build : OpponentStep.FindRoad;
                break;
            case OpponentStep.Build:
                BuildChosen(o);
                break;
            case OpponentStep.Level:
                if (Level(o))
                {
                    o.Step = OpponentStep.Build;
                }

                break;
            case OpponentStep.PlanRoad:
                if (++o.PlanTries > 20)
                {
                    o.PlanTries = 0;
                    o.IslandTries = 0;
                    o.Step = OpponentStep.MoveIsland;
                }
                else if (PlanRoad(o))
                {
                    o.Step = OpponentStep.LayRoad;
                }

                break;
            case OpponentStep.LayRoad:
                if (LayRoad(o))
                {
                    o.PlanTries = 0;
                    o.FirstRoad = false;
                    o.Step = OpponentStep.ChooseNeed;
                    o.Strategy = OpponentStrategy.Manage;
                }
                else
                {
                    o.Step = OpponentStep.PlanRoad;
                }

                break;
            case OpponentStep.MoveIsland:
                var home = Islands.At(o.Position.Row, o.Position.Col);
                if (Wander(o, 15, 50, (island, _) => island >= 0 && island != home && Islands.Areas[island] >= Tuning.OpponentIslandArea)
                    || ++o.IslandTries >= 100)
                {
                    o.IslandTries = 0;
                    Settle(o);
                    o.Step = OpponentStep.ChooseType;
                }

                break;
        }
    }

    private static void Settle(Opponent o)
    {
        o.Need = OpponentNeed.Transport;
        o.NewSettlement = true;
        o.FirstRoad = true;
        o.SettlementEnds.Clear();
    }

    /// <summary>
    /// The first thing the island is short of, measured against its beds (10A8:0987): transport for every
    /// bed, supply, culture, sport and trade for three fifths of them, nature also where there is little
    /// green; otherwise houses and hotels. Buildings under construction count.
    /// </summary>
    private OpponentNeed ChooseNeed(Opponent o)
    {
        var id = Islands.At(o.Position.Row, o.Position.Col);
        if (id < 0)
        {
            return o.Need;
        }

        var island = (_opponentSurvey ??= SurveyIslands())[id];
        var share = island.Beds * 3 / 5;
        long Pending(OpponentNeed need) => _constructions
            .Where(c => _session.RuntimeGrids[OwnerLayer].GetValue(c.Row, c.Col) == o.Owner)
            .Select(c => Rules.Get(c.Type))
            .Where(i => i is not null && NeedOf(i) == need)
            .Sum(i => (long)i!.Capacity);
        long Commerce(int group) => island.CommerceCapacity(group);
        bool Short(OpponentNeed need, long offered, int slack, long limit) =>
            Pending(need) + offered + _opponentRandom.Next(slack) <= limit;

        if (Pending(OpponentNeed.Transport) + island.Facilities[TransportCategory] <= island.Beds)
        {
            return OpponentNeed.Transport;
        }

        (OpponentNeed Need, long Offered, int Slack, long Limit)[] order =
        [
            (OpponentNeed.Energy, island.Facilities[7], 50, share),
            (OpponentNeed.Water, island.Facilities[8], 50, share),
            (OpponentNeed.Waste, island.Facilities[9], 50, share),
            (OpponentNeed.Nature, island.GreenQuality, 20, 51),
            (OpponentNeed.Nature, island.Facilities[5], 40, share),
            (OpponentNeed.Attraction, island.Facilities[4], 40, share),
            (OpponentNeed.Shop, Commerce(1), 40, share),
            (OpponentNeed.Sport, island.Facilities[3], 40, share),
            (OpponentNeed.Rental, Commerce(2), 40, share),
            (OpponentNeed.Gastronomy, Commerce(0), 40, share),
        ];
        foreach (var (need, offered, slack, limit) in order)
        {
            if (Short(need, offered, slack, limit))
            {
                return need;
            }
        }

        return OpponentNeed.Lodging;
    }

    private static OpponentNeed? NeedOf(BuildingInfo info) => info.Category switch
    {
        BuildingCategory.Airport or BuildingCategory.Harbor => OpponentNeed.Transport,
        BuildingCategory.Utility => info.Type switch { 32 => OpponentNeed.Energy, 33 => OpponentNeed.Water, 28 => OpponentNeed.Waste, _ => null },
        BuildingCategory.Nature => OpponentNeed.Nature,
        BuildingCategory.Attraction => OpponentNeed.Attraction,
        BuildingCategory.Shop => OpponentNeed.Shop,
        BuildingCategory.Sport => OpponentNeed.Sport,
        BuildingCategory.Gastronomy => OpponentNeed.Gastronomy,
        BuildingCategory.Rental => OpponentNeed.Rental,
        BuildingCategory.House or BuildingCategory.Hotel => OpponentNeed.Lodging,
        _ => null,
    };

    /// <summary>Types of the COMPBAU row that are on offer: from the start (HAUSDATA) or unlocked by an event.</summary>
    private List<int> CandidateTypes(OpponentNeed need)
    {
        var choice = Rules.OpponentChoices[(int)need];
        return Rules.Buildings
            .Where(i => i is not null && !i.IsScenery && i.Type != GameRules.ConstructionSiteType && i.Price > 0
                && (i.Availability == 0 || (i.Availability == AvailableLater && _unlocked.Contains(i.Type)))
                && !(Goal.Scenario?.NoHotels == true && i.Category == BuildingCategory.Hotel)
                && choice.Allows(i))
            .Select(i => i!.Type)
            .ToList();
    }

    /// <summary>A random walk from the current position until <paramref name="found"/> holds.</summary>
    private bool Wander(Opponent o, int stride, int tries, Func<int, MapPoint, bool> found)
    {
        var point = o.Position;
        for (var i = 0; i < tries; i++)
        {
            if (found(Islands.At(point.Row, point.Col), point))
            {
                o.Position = point;
                return true;
            }

            var (dr, dc) = Directions[_opponentRandom.Next(Directions.Length)];
            var length = _opponentRandom.Next(stride);
            point = new MapPoint(
                Math.Clamp(point.Row + (dr * length), FirstCell, LastCell),
                Math.Clamp(point.Col + (dc * length), FirstCell, LastCell));
        }

        return false;
    }

    /// <summary>Walks to a road of the same island, or anywhere on it in a new settlement (10A8:0E30).</summary>
    private bool FindAnchor(Opponent o)
    {
        var island = Islands.At(o.Position.Row, o.Position.Col);
        if (island < 0)
        {
            return false;
        }

        var (row, col) = (o.Position.Row, o.Position.Col);
        for (var i = 0; i < 100; i++)
        {
            row = Math.Clamp(row - 2 + _opponentRandom.Next(5), FirstCell, LastCell);
            col = Math.Clamp(col - 2 + _opponentRandom.Next(5), FirstCell, LastCell);
            if (Islands.At(row, col) == island && (o.NewSettlement || IsRoad(row, col)))
            {
                o.Anchor = new MapPoint(row, col);
                return true;
            }
        }

        return false;
    }

    /// <summary>Tries 51 spots around the anchor (10A8:1309).</summary>
    private bool FindSite(Opponent o)
    {
        if (Rules.Get(o.Type) is not { } info)
        {
            return false;
        }

        var island = Islands.At(o.Anchor.Row, o.Anchor.Col);
        for (var i = 0; i <= 50; i++)
        {
            var row = o.Anchor.Row - info.Rows - 7 + _opponentRandom.Next(17);
            var col = o.Anchor.Col - info.Cols - 7 + _opponentRandom.Next(17);
            if (Islands.At(row, col) == island && SuitsOpponent(o, info, row, col))
            {
                o.Position = new MapPoint(row, col);
                o.BuildTries = 0;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a computer player takes a spot (10A8:1269). It only wants the cells free (<see cref="SiteFree"/>); in an
    /// established settlement also an own road alongside, a good location for lodging and no own lodging next to an
    /// airport or supply. Ground and slope are left to the building itself, which then fails and costs a turn
    /// (most attempts of the original fail like that).
    /// </summary>
    private bool SuitsOpponent(Opponent o, BuildingInfo info, int row, int col)
    {
        if (!SiteFree(info, row, col))
        {
            return false;
        }

        if (o.NewSettlement)
        {
            return true;
        }

        if (!RoadAlongside(o.Owner, info, row, col))
        {
            return false;
        }

        if (o.Need == OpponentNeed.Lodging && Location.At(row, col) < Tuning.OpponentLodgingLocation)
        {
            return false;
        }

        // Airports and supply stay away from the player's own houses.
        return info.Category is not (BuildingCategory.Airport or BuildingCategory.Utility) || !OwnLodgingNear(o.Owner, info, row, col);
    }

    // Objects a computer player counts as free: none, a palm and 0x24 (DS:1358).
    private const int OpponentFreeObject = 0x24;

    // Harbour types the computer players put only where the highest corner is at height 1 (10A8:0F67).
    private const int FirstShoreType = 0x58;
    private const int LastShoreType = 0x6B;

    /// <summary>
    /// The footprint lies on the map, holds no building but palms and no road, river or bridge (10A8:0F67). The sea
    /// passes: a building on the wrong ground fails when it is built.
    /// </summary>
    private bool SiteFree(BuildingInfo info, int row, int col)
    {
        var grids = _session.RuntimeGrids;
        for (var r = row; r < row + info.Rows; r++)
        {
            for (var c = col; c < col + info.Cols; c++)
            {
                if (!Inside(r, c))
                {
                    return false;
                }

                var existing = grids[BuildingLayer].GetValue(r, c);
                if ((existing != NoBuilding && existing != GameRules.PalmType && existing != OpponentFreeObject)
                    || grids[GroundLayer].GetValue(r, c) >= FirstRoadValue
                    || (info.Type is >= FirstShoreType and <= LastShoreType && CornerRange(r, c).High != 1))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool OwnRoad(int owner, int row, int col) =>
        IsRoad(row, col) && _session.RuntimeGrids[OwnerLayer].GetValue(row, col) == owner;

    /// <summary>An own road has to run along one whole side, at most three cells away (10A8:0CB6).</summary>
    private bool RoadAlongside(int owner, BuildingInfo info, int row, int col)
    {
        var across = Enumerable.Range(row - 1, info.Rows + 2)
            .All(r => Enumerable.Range(col - 3, info.Cols + 6).Any(c => OwnRoad(owner, r, c)));
        return across || Enumerable.Range(col - 1, info.Cols + 2)
            .All(c => Enumerable.Range(row - 3, info.Rows + 6).Any(r => OwnRoad(owner, r, c)));
    }

    private bool OwnLodgingNear(int owner, BuildingInfo info, int row, int col)
    {
        for (var r = row - 2; r <= row + info.Rows + 1; r++)
        {
            for (var c = col - 2; c <= col + info.Cols + 1; c++)
            {
                if (BuildingAt(r, c) is { } other && other.Owner == owner && other.Info.IsLodging)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Builds at the chosen spot. Computer players do not check their cash; they borrow afterwards.</summary>
    private void BuildChosen(Opponent o)
    {
        var (row, col) = (o.Position.Row, o.Position.Col);
        var result = Rules.Get(o.Type) is { } known ? CanBuild(known.Type, row, col, o.Owner) : BuildResult.UnknownType;
        if (result != BuildResult.Ok)
        {
            o.LevelHeight = null;
            o.Step = ++o.BuildTries <= 1 && Levelable(Rules.Get(o.Type), result, row, col) ? OpponentStep.Level : OpponentStep.FindRoad;
            return;
        }

        var info = Rules.Get(o.Type)!;
        var cost = BuildCost(info, row, col);

        Charge(o, -cost);
        Erect(info, row, col, o.Owner);
        _opponentSurvey = null;
        _opponentsChangedMap = true;
        if (o.FirstRoad && o.Need == OpponentNeed.Transport)
        {
            SeedSettlement(o, info, row, col);
        }

        o.Strategy = OpponentStrategy.Manage;
        if (o.NewSettlement)
        {
            o.NewSettlement = false;
            o.PlanTries = 0;
            o.Step = OpponentStep.PlanRoad;
        }
        else
        {
            o.Step = OpponentStep.ChooseNeed;
        }
    }

    /// <summary>
    /// A site is levelled when its corners are uneven or its slope does not suit the building (errors 0x0C and 0x14
    /// of 1030:04E3); levelling also gives the cells the ground of their new height.
    /// </summary>
    private bool Levelable(BuildingInfo? info, BuildResult result, int row, int col) =>
        info is { HarborDirection: < 0 } && result == BuildResult.NotFlat && (info.Slope is not (1 or 2) || Uneven(info, row, col));

    private bool Uneven(BuildingInfo info, int row, int col)
    {
        var top = CornerRange(row, col).High;
        for (var r = row; r < row + info.Rows; r++)
        {
            for (var c = col; c < col + info.Cols; c++)
            {
                if (Inside(r, c) && CornerRange(r, c).High != top)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// One step of levelling the site (10A8:173B): first the height halfway between the lowest and the highest corner,
    /// if the building's ground goes with it (sand up to 2, grass from 3); then one corner, from a random start, one
    /// level towards it. True when the site is level or the work has to stop.
    /// </summary>
    private bool Level(Opponent o)
    {
        if (Rules.Get(o.Type) is not { } info)
        {
            return true;
        }

        var heights = _session.RuntimeGrids[HeightLayer];
        var (row, col) = (o.Position.Row, o.Position.Col);
        if (o.LevelHeight is not { } target)
        {
            int low = int.MaxValue, high = 0;
            for (var r = row - 1; r <= row + info.Rows - 1; r++)
            {
                for (var c = col - 1; c <= col + info.Cols - 1; c++)
                {
                    if (r >= 0 && c >= 0 && r <= LastCell && c <= LastCell)
                    {
                        low = Math.Min(low, heights.GetValue(r, c));
                        high = Math.Max(high, heights.GetValue(r, c));
                    }
                }
            }

            var middle = (low + high) / 2;
            var fits = info.Ground switch { SandGround => middle <= 2, GrassGround => middle >= 3, _ => true };
            if (middle is > 0 and < 10 && fits)
            {
                o.LevelHeight = middle;
                return false;
            }

            return true;
        }

        var width = info.Rows + 1;
        var depth = info.Cols + 1;
        var dr = _opponentRandom.Next(width);
        for (var i = 0; i < width; i++)
        {
            var dc = _opponentRandom.Next(depth);
            for (var j = 0; j < depth; j++)
            {
                var (r, c) = (row - 1 + dr, col - 1 + dc);
                if (r >= FirstCell && c >= FirstCell && r <= LastCell && c <= LastCell)
                {
                    int holder = _session.RuntimeGrids[OwnerLayer].GetValue(r, c);
                    if (holder != 0 && holder != o.Owner)
                    {
                        o.LevelHeight = null;
                        return true;
                    }

                    int h = heights.GetValue(r, c);
                    if (h != target)
                    {
                        var done = ChangeHeight(r, c, h < target ? 1 : -1, o.Owner, apply: true) != BuildResult.Ok;
                        _opponentsChangedMap = true;
                        if (done)
                        {
                            o.LevelHeight = null;
                        }

                        return done;
                    }
                }

                dc = (dc + 17) % depth;
            }

            dr = (dr + 17) % width;
        }

        o.LevelHeight = null;
        return true;
    }

    /// <summary>Notes the free cells around the first building as places for the first road (10A8:14B2).</summary>
    private void SeedSettlement(Opponent o, BuildingInfo info, int row, int col)
    {
        o.SettlementEnds.Clear();
        for (var r = row - 2; r <= row + info.Rows + 1; r++)
        {
            for (var c = col - 2; c <= col + info.Cols + 1; c++)
            {
                if (CanBuildRoad(r, c, o.Owner) == BuildResult.Ok)
                {
                    o.SettlementEnds.AddRange(Enumerable.Range(0, Directions.Length).Select(d => new RoadEnd(r, c, d)));
                }
            }
        }
    }

    /// <summary>Takes road ends off the list until one can be continued (10A8:1F44).</summary>
    private bool PlanRoad(Opponent o)
    {
        var ends = o.FirstRoad ? o.SettlementEnds : o.RoadEnds;
        for (var i = 0; i < 10 && ends.Count > 0; i++)
        {
            var index = _opponentRandom.Next(ends.Count);
            var end = ends[index];
            ends.RemoveAt(index);
            var (dr, dc) = Directions[end.Direction];
            if (CanBuildRoad(end.Row + dr, end.Col + dc, o.Owner, (dr, dc)) != BuildResult.Ok
                || (o.FirstRoad && !SlopeTakesRoad(end.Row, end.Col, (dr, dc))))
            {
                continue;
            }

            if (o.FirstRoad && CanBuildRoad(end.Row, end.Col, o.Owner) == BuildResult.Ok)
            {
                PaveRoad(end.Row, end.Col, o.Owner);
                Charge(o, -Economy.RoadCost);
            }

            o.RoadStart = new MapPoint(end.Row, end.Col);
            o.Direction = end.Direction;
            return true;
        }

        return false;
    }

    /// <summary>Lays up to five cells of road and notes where it can go on (10A8:1B0A).</summary>
    private bool LayRoad(Opponent o)
    {
        var (dr, dc) = Directions[o.Direction];
        var (row, col) = (o.RoadStart.Row, o.RoadStart.Col);
        var laid = 0;
        while (laid < Tuning.OpponentRoadSegment && CanBuildRoad(row + dr, col + dc, o.Owner, (dr, dc)) == BuildResult.Ok)
        {
            row += dr;
            col += dc;
            PaveRoad(row, col, o.Owner);
            Charge(o, -Economy.RoadCost);
            laid++;
        }

        if (laid == 0)
        {
            return false;
        }

        _opponentSurvey = null;
        _opponentsChangedMap = true;
        o.Position = new MapPoint(row, col);

        void Remember(int r, int c, params int[] turns) =>
            o.RoadEnds.AddRange(turns.Select(t => new RoadEnd(r, c, (o.Direction + t) % Directions.Length)));

        // roads only turn off on level ground (10A8:1B0A)
        void TurnOff(int r, int c)
        {
            if (_session.RuntimeGrids[ShapeLayer].GetValue(r, c) == FlatShape)
            {
                Remember(r, c, 1, 3);
            }
        }

        Remember(row, col, 0);
        if (o.FirstRoad)
        {
            Remember(o.RoadStart.Row, o.RoadStart.Col, 2);
            TurnOff(row, col);
            TurnOff(o.RoadStart.Row, o.RoadStart.Col);
        }
        else if (laid > 1)
        {
            TurnOff(row, col);
        }

        return true;
    }

    // ------------------------------------------------------------------ accounts

    /// <summary>Interest, living and advertising of the computer players on the 1st.</summary>
    private void SettleOpponentMonth()
    {
        foreach (var o in _opponents.Where(o => !o.Bankrupt))
        {
            var interest = Interest(o.Loan);
            var beds = _buildings.Values.Where(b => b.Owner == o.Owner && b.Info.IsLodging).Sum(b => (long)b.Info.Capacity);
            var advertising = AdvertisingOf(o.Owner) * beds * Economy.AdvertisingCostFactor * Economy.CurrencyFactor;
            Charge(o, -interest);
            Charge(o, -Economy.LivingCostPerMonth);
            Charge(o, -advertising);
        }
    }

    /// <summary>A computer player whose worth falls below the maximum debt is out (1008:0002, phase 0x64).</summary>
    private void CloseBankruptOpponents()
    {
        foreach (var o in _opponents.Where(o => !o.Bankrupt && TotalWorthOf(o) < -MaxDebt).ToList())
        {
            o.Bankrupt = true;
            AnnounceBankruptcy(o.Owner);
        }
    }
}
