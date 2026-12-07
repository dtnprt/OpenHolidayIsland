using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

public enum BuildResult
{
    Ok,
    UnknownType,
    OutOfMap,
    BadGround,
    NotFlat,
    Occupied,
    RoadInTheWay,
    NotYours,
    NotEnoughMoney,
}

public sealed record Construction(int Type, int Row, int Col, int DaysLeft);

public sealed record MonthlyReport(
    DateOnly Month,
    long Income,
    long Costs,
    int Beds,
    int Guests,
    double Occupancy);

/// <summary>One point of the finance graphs, taken on the 1st of every month.</summary>
public sealed record HistoryPoint(DateOnly Date, long Money, long Loan, int Guests, int Beds, int Reputation, long BuildingValue)
{
    public long NetWorth => Money - Loan;

    public long TotalWorth => NetWorth + BuildingValue;

    /// <summary>Total worth of the computer players in this month (owner 2 first); empty in older saves.</summary>
    public long[] Opponents { get; init; } = [];
}

/// <summary>
/// Mutable game state on top of a loaded scenario: money, calendar, buildings, construction, roads and terrain.
/// <para>
/// Taken from the original (data files, screenshots and code): all prices (HAUSPREI/MODATYP times the
/// currency factor), loan, interest, living, advertising, insurance and renovation costs, the difficulty
/// levels, the monthly settlement (see <c>GameState.Settlement.cs</c>) and the scenario goals.
/// </para>
/// <para>
/// <b>Not original:</b> all of a month's settlement happens on one day (the original spreads its phases over
/// several ticks), interest on the 1st and buildings on the 16th.
/// </para>
/// </summary>
public sealed partial class GameState
{
    /// <summary>Cash at the start on the easiest level.</summary>
    public const long StartingMoney = 10_000_000;

    /// <summary>The original starts with as much debt as cash (FINANZEN window).</summary>
    public const long StartingLoan = 10_000_000;

    public const int PlayerOwner = 1;

    private const int HeightLayer = 0;
    private const int GroundLayer = 1;
    private const int BuildingLayer = 2;
    private const int ShapeLayer = 3;
    private const int VariantLayer = 4;
    private const int OwnerLayer = 5;
    private const byte NoBuilding = 0xff;
    private const int FlatShape = Terrain.FlatShape;
    private const int FirstCell = LegacyMapGrid.FirstPlayableCoordinate;
    private const int LastCell = LegacyMapGrid.LastPlayableCoordinate;
    private const int SeaGround = 2;
    private const int SeaOnly = 3;
    private const int LodgingSettlementDay = 7;
    private const int BuildingSettlementDay = 16;

    private readonly GameSession _session;
    private readonly List<Construction> _constructions = [];
    private readonly Dictionary<(int Row, int Col), PlacedBuilding> _buildings = [];
    private readonly List<HistoryPoint> _history = [];
    private readonly Random _random;
    private readonly int _seed;

    /// <param name="resume">
    /// The file is a game saved by the original (from its <c>MAPS</c> folder): goal, difficulty, cash, loan and
    /// credit limit come from the file instead of being set up as at the start of a scenario.
    /// </param>
    public GameState(GameSession session, GameRules rules, int seed = 1996, ScenarioGoal? goal = null, Difficulty difficulty = Difficulty.Easy, int? opponents = null, bool resume = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        Rules = rules;
        _random = new Random(seed);
        _seed = seed;
        var saved = resume ? session.Scenario.State : null;
        Goal = goal ?? ScenarioGoal.For(session.Installation, session.ScenarioPath, saved?.ScenarioNumber ?? 0);
        MapChanged += () => _islandCache = null;
        StartAccounts(saved?.DifficultyLevel is { } level ? (Difficulty)level : difficulty);
        if (saved is not null)
        {
            ResumeAccounts(saved);
        }

        Date = _session.Scenario.State?.StartDay is { } day ? new DateOnly(1995, 12, 31).AddDays(day) : new DateOnly(1995, 12, 31);
        StartedFromFile = _session.Scenario.State?.StartDay is not null;
        ScanBuildings();
        ApplyScenarioState();
        TakeOverGreen();
        StartOpponents(opponents ?? saved?.Opponents ?? Goal.Opponents, seed);
        if (saved?.OpponentSection is { } section)
        {
            ResumeOpponents(section);
        }

        ScheduleEvents(saved?.EventRows);
        RecordHistory();
    }

    public GameSession Session => _session;

    public World.LocationMap Location => _session.Location;

    public GameRules Rules { get; }

    public EconomyParameters Economy => Rules.Economy;

    public ScenarioGoal Goal { get; }

    public GoalStatus GoalStatus { get; private set; }

    public long Money { get; private set; }

    public long Loan { get; private set; }

    /// <summary>Cash minus debt (the bottom line of the FINANZEN window).</summary>
    public long NetWorth => Money - Loan;

    /// <summary>Reputation 0..100 ("Ruf" graph).</summary>
    public int Reputation
    {
        get => _reputation[PlayerOwner];
        private set => _reputation[PlayerOwner] = value;
    }

    /// <summary>Guests of the player's houses and hotels.</summary>
    public int Guests { get; private set; }

    public DateOnly Date { get; private set; }

    /// <summary>The scenario file carried its own day (the original shows that day at the start, not 1 January).</summary>
    public bool StartedFromFile { get; }

    /// <summary>Advertising level 0 ("keine") .. 7 ("maximal").</summary>
    public int AdvertisingLevel { get; private set; }

    /// <summary>Automatic renovation 0 ("keine"), 1 yearly .. 5 every five years.</summary>
    public int RenovationLevel { get; private set; }

    public bool Insured { get; set; }

    /// <summary>Level times beds times "Werbungskosten" (1008:05D9).</summary>
    public long AdvertisingCost => (long)AdvertisingLevel * OwnBeds() * Economy.AdvertisingCostFactor * Economy.CurrencyFactor;

    /// <summary>A 120th of the value of the player's buildings (1008:062C).</summary>
    public long InsuranceCost => Insured ? OwnBuildingValue() / Economy.CurrencyFactor / 120 * Economy.CurrencyFactor : 0;

    public Ledger CurrentYear { get; private set; } = new();

    public Ledger LastYear { get; private set; } = new();

    public IReadOnlyList<HistoryPoint> History => _history;

    public IReadOnlyList<Construction> Constructions => _constructions;

    public MonthlyReport? LastReport { get; private set; }

    public event Action? MapChanged;

    /// <summary>A sound of a figure close to what the player sees (the original plays them only for visible figures).</summary>
    public event Action<string>? FigureSound;

    /// <summary>Money spent at a map cell (row, col, amount); the original shows it as a floating label.</summary>
    public event Action<int, int, long>? Spent;

    public event Action<PlacedBuilding>? ConstructionFinished;

    public void SetAdvertising(int level) => AdvertisingLevel = Math.Clamp(level, 0, 7);

    public void SetRenovation(int level) => RenovationLevel = Math.Clamp(level, 0, 5);

    // ------------------------------------------------------------------ loan

    /// <summary>Takes a loan; limited by the maximum debt. Returns the amount actually borrowed.</summary>
    public long Borrow(long amount)
    {
        amount = Math.Clamp(amount, 0, Math.Max(0, MaxDebt - Loan));
        Money += amount;
        Loan += amount;
        return amount;
    }

    /// <summary>Repays up to <paramref name="amount"/>, limited by cash and outstanding debt; returns the amount repaid.</summary>
    public long Repay(long amount)
    {
        amount = Math.Clamp(amount, 0, Math.Min(Math.Max(0, Money), Loan));
        Money -= amount;
        Loan -= amount;
        return amount;
    }

    // ------------------------------------------------------------------ buildings

    public BuildResult CanBuild(int type, int row, int col) => CanBuild(type, row, col, PlayerOwner);

    /// <summary>Only the player's money is checked; computer players borrow after the fact.</summary>
    private BuildResult CanBuild(int type, int row, int col, int owner)
    {
        var info = Rules.Get(type);
        if (info is null || type == GameRules.ConstructionSiteType)
        {
            return BuildResult.UnknownType;
        }

        if (owner == PlayerOwner && _spent.Contains(type) && !_wonders.Contains(type))
        {
            return BuildResult.UnknownType;
        }

        if (info.HarborDirection >= 0)
        {
            return CanBuildHarbor(info, row, col, owner);
        }

        // In the order of the original: road, occupied, the highest corner the same for all cells, ground, slope.
        var grids = _session.RuntimeGrids;
        int? height = null;
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                int r = row + dr, c = col + dc;
                if (!Inside(r, c))
                {
                    return BuildResult.OutOfMap;
                }

                var ground = grids[GroundLayer].GetValue(r, c);
                if (IsRoadValue(ground))
                {
                    return BuildResult.RoadInTheWay;
                }

                if (!IsFree(r, c, type != GameRules.PalmType, owner))
                {
                    return BuildResult.Occupied;
                }

                if (type != GameRules.PalmType)
                {
                    var (_, top) = CornerRange(r, c);
                    if ((height ??= top) != top)
                    {
                        return BuildResult.NotFlat;
                    }
                }

                if (!SuitsGround(info, ground))
                {
                    return BuildResult.BadGround;
                }

                if (type != GameRules.PalmType && !SuitsSlope(info, grids[ShapeLayer].GetValue(r, c)))
                {
                    return BuildResult.NotFlat;
                }

                if (info.Slope == 8 && grids[BuildingLayer].GetValue(r, c) == GameRules.PalmType)
                {
                    return BuildResult.Occupied;
                }
            }
        }

        return owner == PlayerOwner && Money < BuildCost(info, row, col) ? BuildResult.NotEnoughMoney : BuildResult.Ok;
    }

    private static bool SuitsSlope(BuildingInfo info, int shape) => info.Slope switch
    {
        1 => shape is < 8 or > 11,
        2 => shape <= 3,
        _ => shape == FlatShape,
    };

    private (int Low, int High) CornerRange(int row, int col)
    {
        var heights = _session.RuntimeGrids[HeightLayer];
        int At(int r, int c) => r >= FirstCell && c >= FirstCell ? heights.GetValue(r, c) : 0; // the edge is sea
        int a = At(row - 1, col - 1), b = At(row - 1, col), c = At(row, col - 1), d = At(row, col);
        return (Math.Min(Math.Min(a, b), Math.Min(c, d)), Math.Max(Math.Max(a, b), Math.Max(c, d)));
    }

    /// <summary>
    /// The price plus the foundation for every sloping cell, if the building may stand on any ground
    /// ("Fundamentbaukosten", 1030:04E3).
    /// </summary>
    public long BuildCost(BuildingInfo info, int row, int col)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (info.Ground != 2 || info.Type == GameRules.PalmType || info.HarborDirection >= 0)
        {
            return info.Price;
        }

        var slopes = 0;
        for (var r = row; r < row + info.Rows; r++)
        {
            for (var c = col; c < col + info.Cols; c++)
            {
                if (Inside(r, c) && CornerRange(r, c) is var (low, high) && high > low)
                {
                    slopes++;
                }
            }
        }

        return info.Price + (slopes * Economy.FoundationCost);
    }

    /// <summary>
    /// HAUSDATA field 7 says what a building stands on: 0 sand, 1 grass, 2 anything but the sea, 3 the sea
    /// (1030:04E3, for the player and the computer players alike).
    /// </summary>
    private static bool SuitsGround(BuildingInfo info, int ground) => info.Ground switch
    {
        SandGround or GrassGround => ground == info.Ground,
        SeaOnly => ground == SeaGround,
        _ => ground != SeaGround && ground < FirstRoadValue,
    };

    /// <summary>
    /// Harbours straddle the coast: the cells on the water side of the footprint must be sea, all others flat free
    /// sand or grass, all at the same height (verified against harbours in the shipped maps).
    /// </summary>
    private BuildResult CanBuildHarbor(BuildingInfo info, int row, int col, int owner)
    {
        var grids = _session.RuntimeGrids;
        int? landHeight = null;
        var waterHeights = new List<int>();
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                int r = row + dr, c = col + dc;
                if (!Inside(r, c))
                {
                    return BuildResult.OutOfMap;
                }

                var onWater = info.HarborDirection switch
                {
                    0 => dr == info.Rows - 1,
                    1 => dc == 0,
                    2 => dr == 0,
                    _ => dc == info.Cols - 1,
                };

                int ground = grids[GroundLayer].GetValue(r, c);
                if (onWater ? ground != SeaGround : ground > 1)
                {
                    return BuildResult.BadGround;
                }

                if (!onWater && grids[ShapeLayer].GetValue(r, c) != FlatShape)
                {
                    return BuildResult.NotFlat;
                }

                int h = grids[HeightLayer].GetValue(r, c);
                if (onWater)
                {
                    waterHeights.Add(h);
                }
                else
                {
                    landHeight ??= h;
                    if (h != landHeight)
                    {
                        return BuildResult.NotFlat;
                    }
                }

                if (!IsFree(r, c, true, owner))
                {
                    return BuildResult.Occupied;
                }
            }
        }

        if (landHeight is { } land && waterHeights.Any(w => w > land || land - w > 1))
        {
            return BuildResult.NotFlat;
        }

        return owner == PlayerOwner && Money < info.Price ? BuildResult.NotEnoughMoney : BuildResult.Ok;
    }

    /// <summary>
    /// For harbours the player picks a size class and the game chooses the orientation that fits the coast at the
    /// cursor. <paramref name="anchor"/> maps a type and cursor cell to the footprint's top-left cell.
    /// Returns the first valid orientation, otherwise the first one with the most useful error.
    /// </summary>
    public (int Type, int Row, int Col, BuildResult Result) ResolveOrientation(
        int type,
        int cursorRow,
        int cursorCol,
        Func<int, int, int, (int Row, int Col)> anchor)
    {
        var info = Rules.Get(type);
        if (info is null || info.HarborDirection < 0)
        {
            var (r0, c0) = anchor(type, cursorRow, cursorCol);
            return (type, r0, c0, CanBuild(type, r0, c0));
        }

        var first = type - info.HarborDirection;
        (int Type, int Row, int Col, BuildResult Result)? fallback = null;
        for (var i = 0; i < 4; i++)
        {
            var (r, c) = anchor(first + i, cursorRow, cursorCol);
            var result = CanBuild(first + i, r, c);
            if (result == BuildResult.Ok)
            {
                return (first + i, r, c, result);
            }

            if (fallback is null || result is BuildResult.NotEnoughMoney)
            {
                fallback = (first + i, r, c, result);
            }
        }

        return fallback!.Value;
    }

    public BuildResult Build(int type, int row, int col)
    {
        var result = CanBuild(type, row, col);
        if (result != BuildResult.Ok)
        {
            return result;
        }

        var info = Rules.Get(type)!;
        var cost = BuildCost(info, row, col);
        Book(LedgerItem.NewBuildings, -info.Price);
        Money -= cost - info.Price; // the original books the foundation nowhere (1078:1D90)
        UseUp(info);
        Erect(info, row, col, PlayerOwner);
        Spent?.Invoke(row, col, cost);
        MapChanged?.Invoke();
        return BuildResult.Ok;
    }

    /// <summary>Marks the footprint and puts up the building or its construction site.</summary>
    private void Erect(BuildingInfo info, int row, int col, int owner)
    {
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                _session.RuntimeGrids[OwnerLayer].SetValue(row + dr, col + dc, (byte)owner);
            }
        }

        if (info.BuildDays <= 0)
        {
            if (PlaceBuilding(info, row, col) is { } placed)
            {
                CelebrateWonder(placed);
            }
        }
        else
        {
            var site = Rules.Get(GameRules.ConstructionSiteType);
            var variations = Math.Max(1, site?.Variations ?? 1);
            for (var dr = 0; dr < info.Rows; dr++)
            {
                for (var dc = 0; dc < info.Cols; dc++)
                {
                    SetCell(row + dr, col + dc, GameRules.ConstructionSiteType, _random.Next(variations));
                }
            }

            _constructions.Add(new Construction(info.Type, row, col, info.BuildDays));
        }
    }

    /// <summary>All finished, non-scenery buildings of the map.</summary>
    public IReadOnlyList<PlacedBuilding> EnumerateBuildings() =>
        _buildings.Values.OrderBy(b => b.Row).ThenBy(b => b.Col).ToList();

    /// <summary>The building covering a cell, or null (empty, scenery or construction site).</summary>
    public PlacedBuilding? BuildingAt(int row, int col)
    {
        if (!Inside(row, col))
        {
            return null;
        }

        int type = _session.RuntimeGrids[BuildingLayer].GetValue(row, col);
        if (type == NoBuilding || Rules.Get(type) is not { } info)
        {
            return null;
        }

        return _buildings.GetValueOrDefault(FindOrigin(info, row, col));
    }

    /// <summary>Whether a building or palm can be removed at the cell, and why not.</summary>
    public BuildResult CanDemolish(int row, int col)
    {
        if (!Inside(row, col))
        {
            return BuildResult.OutOfMap;
        }

        var grids = _session.RuntimeGrids;
        int type = grids[BuildingLayer].GetValue(row, col);
        var info = Rules.Get(type);
        if (type == NoBuilding || info is null || type == GameRules.ConstructionSiteType)
        {
            return BuildResult.UnknownType;
        }

        if (type == GameRules.PalmType)
        {
            return Money < Economy.PalmDemolishCost ? BuildResult.NotEnoughMoney : BuildResult.Ok;
        }

        return grids[OwnerLayer].GetValue(row, col) > PlayerOwner ? BuildResult.NotYours : BuildResult.Ok;
    }

    /// <summary>Removes the (finished) building or palm at a cell. Returns false if nothing was removed.</summary>
    public bool Demolish(int row, int col)
    {
        if (CanDemolish(row, col) != BuildResult.Ok)
        {
            return false;
        }

        var grids = _session.RuntimeGrids;
        int type = grids[BuildingLayer].GetValue(row, col);
        var info = Rules.Get(type)!;
        var palm = type == GameRules.PalmType;
        var (row0, col0) = palm ? (row, col) : FindOrigin(info, row, col);
        if (palm)
        {
            SetCell(row0, col0, NoBuilding, 0);
            grids[OwnerLayer].SetValue(row0, col0, 0);
            Book(LedgerItem.Misc, -Economy.PalmDemolishCost);
        }
        else
        {
            RemoveBuilding(info, row0, col0);
        }

        MapChanged?.Invoke();
        return true;
    }

    private void RemoveBuilding(BuildingInfo info, int row, int col)
    {
        AddRubble(info, row, col);
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                SetCell(row + dr, col + dc, NoBuilding, 0);
                _session.RuntimeGrids[OwnerLayer].SetValue(row + dr, col + dc, 0);
            }
        }

        if (_buildings.Remove((row, col)))
        {
            Location.Influence(row + (info.Rows / 2), col + (info.Cols / 2), info.LocationEffect, remove: true);
        }
        else if (info.IsScenery)
        {
            SceneryEffect(info, row, col, remove: true);
        }
    }

    private void CellEffect(int type, int row, int col, bool remove)
    {
        if (type is GameRules.PalmType or GameRules.ConstructionSiteType && Rules.Get(type) is { } info)
        {
            Location.Influence(row, col, info.LocationEffect, remove);
        }
    }

    /// <summary>Finished scenery acts on the location of its island like any building (1078:0EDA).</summary>
    private void SceneryEffect(BuildingInfo info, int row, int col, bool remove)
    {
        if (info.Type is not (GameRules.PalmType or GameRules.ConstructionSiteType) && Islands.At(row, col) >= 0)
        {
            Location.Influence(row + (info.Rows / 2), col + (info.Cols / 2), info.LocationEffect, remove);
        }
    }

    /// <summary>Missing condition times "Renovierungskosten" times the price, in thousandths (1008:0660).</summary>
    public long RenovationCost(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        var price = building.Info.Price / Economy.CurrencyFactor;
        return (PlacedBuilding.MaxWear - building.Wear) * (long)Economy.RenovationCostPercent * price / 1_000 * Economy.CurrencyFactor;
    }

    public BuildResult Renovate(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (building.Owner != PlayerOwner)
        {
            return BuildResult.NotYours;
        }

        var cost = RenovationCost(building);
        if (cost > Money)
        {
            return BuildResult.NotEnoughMoney;
        }

        Book(LedgerItem.Misc, -cost);
        building.Wear = PlacedBuilding.MaxWear;
        return BuildResult.Ok;
    }

    /// <summary>Changes the rent or price of a building by the original's steps (1010:1AE2..1E05).</summary>
    public void AdjustPrice(PlacedBuilding building, int steps)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (building.Owner != PlayerOwner || building.DefaultCharge <= 0)
        {
            return;
        }

        for (var i = 0; i < Math.Abs(steps); i++)
        {
            building.Charge = steps > 0 ? Raised(building) : Lowered(building);
        }

        Appraise(building);
    }

    /// <summary>Finished non-scenery buildings per type.</summary>
    public Dictionary<int, int> CountBuildings() =>
        _buildings.Values.GroupBy(b => b.Type).ToDictionary(g => g.Key, g => g.Count());

    private int OwnBeds() =>
        _buildings.Values.Where(b => b.Owner == PlayerOwner && b.Info.IsLodging).Sum(b => b.Info.Capacity);

    /// <summary>
    /// Value of the player's buildings (1008:0A56 / 0B0B): the price scaled by the current stars, or by the
    /// condition for buildings without stars, plus the construction sites.
    /// </summary>
    private long OwnBuildingValue() => BuildingValue(PlayerOwner);

    private long BuildingValue(int owner)
    {
        var factor = Economy.CurrencyFactor;
        var finished = _buildings.Values.Where(b => b.Owner == owner).Sum(b => b.Info.Stars > 0
            ? b.Info.Price / factor * b.CurrentStars / b.Info.Stars
            : b.Info.Price / factor * b.Wear / PlacedBuilding.MaxWear);
        var sites = _constructions
            .Where(c => _session.RuntimeGrids[OwnerLayer].GetValue(c.Row, c.Col) == owner)
            .Sum(c => (Rules.Get(c.Type)?.Price ?? 0) / factor);
        return (finished + sites) * factor;
    }

    // ------------------------------------------------------------------ time and economy

    /// <summary>Advances the calendar by one day: finishes construction, settles accounts on the 1st and 16th.</summary>
    public void AdvanceDay()
    {
        LeaveAllAuctions(); // an auction nobody attended is decided among the others
        SettleFirstMonth(Date.Day); // what the original books on the day the scenario was saved
        Date = Date.AddDays(1);

        var finished = false;
        for (var i = _constructions.Count - 1; i >= 0; i--)
        {
            var c = _constructions[i];
            if (c.DaysLeft <= 1)
            {
                _constructions.RemoveAt(i);
                var placed = PlaceBuilding(Rules.Get(c.Type)!, c.Row, c.Col);
                if (placed is not null)
                {
                    CelebrateWonder(placed);
                    if (placed.Owner == PlayerOwner)
                    {
                        ConstructionFinished?.Invoke(placed);
                    }
                }

                finished = true;
            }
            else
            {
                _constructions[i] = c with { DaysLeft = c.DaysLeft - 1 };
            }
        }

        if (GrowPalms() | GrowPalms() || finished) // the palms move in two of the day's steps (3 and 5)
        {
            MapChanged?.Invoke();
        }

        if (Date.Day == 1)
        {
            _firstMonth = null;
            SettleMonthStart();
        }
        else if (SettleFirstMonth(Date.Day))
        {
            // the first month runs on the counter of the scenario file
        }
        else if (Date.Day == LodgingSettlementDay)
        {
            SettleLodging();
        }
        else if (Date.Day == BuildingSettlementDay)
        {
            SettleBuildings();
        }

        RunOpponents();
        RunContests();
        RunSabotage();
        RunEvents();
    }

    /// <summary>A 24th of the loan times the yearly rate, divided by 50, in currency units (1078:0466).</summary>
    public long MonthlyInterest() => Interest(Loan);

    private long Interest(long loan) =>
        loan / Economy.CurrencyFactor / 24 * Economy.InterestPercentPerYear / 50 * Economy.CurrencyFactor;

    private void SettleMonthStart()
    {
        var newYear = Date.Month == 1 && _history.Count > 1;
        if (newYear)
        {
            LastYear = CurrentYear;
            CurrentYear = new Ledger();
            YearlyMaintenance();
        }

        var interest = MonthlyInterest();
        var living = Economy.LivingCostPerMonth + InsuranceCost;
        var advertising = AdvertisingCost;
        Book(LedgerItem.Interest, -interest);
        Book(LedgerItem.Misc, -living);
        Book(LedgerItem.Advertising, -advertising);
        _lastMonthResult = (LastReport is { } report ? report.Income - report.Costs : 0) - interest - living - advertising;
        SettleOpponentMonth();
        RecordHistory();
        if (Date.Month == 1)
        {
            CheckGoal();
        }
    }

    private static LedgerItem IncomeItem(BuildingCategory category) => category switch
    {
        BuildingCategory.House => LedgerItem.IncomeHouses,
        BuildingCategory.Hotel => LedgerItem.IncomeHotels,
        BuildingCategory.Gastronomy => LedgerItem.IncomeGastronomy,
        _ => LedgerItem.IncomeOther,
    };

    private void Book(LedgerItem item, long amount)
    {
        Money += amount;
        CurrentYear.Add(item, amount);
    }

    private void RecordHistory()
    {
        _history.Add(new HistoryPoint(Date, Money, Loan, Guests, OwnBeds(), Reputation, OwnBuildingValue())
        {
            Opponents = OpponentWorths(),
        });
    }

    // ------------------------------------------------------------------ cells

    private static bool Inside(int row, int col) =>
        row >= FirstCell && col >= FirstCell && row <= LastCell && col <= LastCell;

    private bool IsFree(int row, int col, bool palmsMayGo, int owner = PlayerOwner)
    {
        var existing = _session.RuntimeGrids[BuildingLayer].GetValue(row, col);
        return (existing == NoBuilding || (palmsMayGo && existing == GameRules.PalmType)) &&
               _session.RuntimeGrids[OwnerLayer].GetValue(row, col) is var holder && (holder == 0 || holder == owner);
    }

    /// <summary>Registers the buildings already present in the scenario.</summary>
    private void ScanBuildings()
    {
        var buildings = _session.RuntimeGrids[BuildingLayer];
        var variants = _session.RuntimeGrids[VariantLayer];
        for (var r = FirstCell; r <= LastCell; r++)
        {
            for (var c = FirstCell; c <= LastCell; c++)
            {
                int type = buildings.GetValue(r, c);
                if (type == NoBuilding || type == GameRules.PalmType || type == GameRules.ConstructionSiteType ||
                    Rules.Get(type) is not { IsScenery: false } info || variants.GetValue(r, c) % info.Cells != 0)
                {
                    continue;
                }

                Register(info, r, c);
            }
        }
    }

    private PlacedBuilding Register(BuildingInfo info, int row, int col)
    {
        var charge = info.MonthlyIncome / Economy.CurrencyFactor;
        var building = new PlacedBuilding
        {
            Info = info,
            CurrencyFactor = Economy.CurrencyFactor,
            Row = row,
            Col = col,
            Owner = _session.RuntimeGrids[OwnerLayer].GetValue(row, col),
            Charge = charge,
            DefaultCharge = charge,
        };
        _buildings[(row, col)] = building;
        Appraise(building);
        building.CurrentStars = info.Stars; // until the first settlement a building counts with its category
        return building;
    }

    private PlacedBuilding? PlaceBuilding(BuildingInfo info, int row, int col)
    {
        var variation = _random.Next(info.Variations);
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                var piece = (dc * info.Rows) + dr;
                SetCell(row + dr, col + dc, info.Type, (variation * info.Cells) + piece);
            }
        }

        if (info.IsScenery || info.Type == GameRules.PalmType)
        {
            SceneryEffect(info, row, col, remove: false);
            return null;
        }

        Location.Influence(row + (info.Rows / 2), col + (info.Cols / 2), info.LocationEffect);
        return Register(info, row, col);
    }

    private (int Row, int Col) FindOrigin(BuildingInfo info, int row, int col)
    {
        var piece = _session.RuntimeGrids[VariantLayer].GetValue(row, col) % info.Cells;
        return (row - (piece % info.Rows), col - (piece / info.Rows));
    }

    private void SetCell(int row, int col, int type, int variant)
    {
        int old = _session.RuntimeGrids[BuildingLayer].GetValue(row, col);
        if (old != type)
        {
            // Palms and construction sites act on the location cell by cell (1010:129E, 1078:1B5E, 1078:0EDA)
            CellEffect(old, row, col, remove: true);
            CellEffect(type, row, col, remove: false);
        }

        _session.RuntimeGrids[BuildingLayer].SetValue(row, col, (byte)type);
        _session.RuntimeGrids[VariantLayer].SetValue(row, col, (byte)variant);
    }
}
