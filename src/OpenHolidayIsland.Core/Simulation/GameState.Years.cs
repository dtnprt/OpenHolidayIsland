namespace OpenHolidayIsland.Core.Simulation;

/// <summary>"Schwierigkeitsgrad" of the start dialog (DS:008C).</summary>
public enum Difficulty
{
    Easy,
    Medium,
    Hard,
}

/// <summary>
/// Difficulty, yearly maintenance and the scenario goals, as the original does them (1078:3271, 1008:4F64,
/// 1008:0297 won, 1008:042B lost).
/// </summary>
public sealed partial class GameState
{
    private const int Players = 9;
    private const int OpponentAdvertising = 7;
    private const int OpponentRenovationYears = 1;
    private const int LuxuryRent = 320;
    private const int SurfRentalType = 109;
    private const int GreenIslandQuality = 71;
    private const int CampSiteType = 0;
    private const int CountedIslandArea = 42; // smaller scraps of land do not count (1008:033B of the expansion)

    private readonly int[] _reputation = [.. Enumerable.Repeat(Neutral, Players)];
    // Advertising of the other owners; the player's level is AdvertisingLevel.
    private readonly int[] _advertising = [0, 0, .. Enumerable.Repeat(OpponentAdvertising, Players - 2)];
    private int _greenQuality = Neutral;
    private long _lastMonthResult;

    public Difficulty Difficulty { get; private set; }

    /// <summary>Upper limit of the loan; grows every year.</summary>
    public long MaxDebt { get; private set; }

    /// <summary>Cash plus the value of the buildings minus the loan (1008:0C6E).</summary>
    public long TotalWorth => NetWorth + OwnBuildingValue();

    /// <summary>MODATYP's maximum debt doubled, plain or halved; cash and loan start at half of the result.</summary>
    private void StartAccounts(Difficulty difficulty)
    {
        Difficulty = difficulty;

        // The parameters of the map file replace those of MODATYP.DAT when it is loaded (1010:0D4C): every shipped
        // file holds 2 000 000 units, twice the value of MODATYP, so easy starts with 20 million DM as in the original.
        var limit = _session.Scenario.State?.MaxDebt is { } units ? units * Economy.CurrencyFactor : Economy.MaxDebt;
        MaxDebt = difficulty switch
        {
            Difficulty.Easy => limit * 2,
            Difficulty.Medium => limit,
            _ => limit / 2,
        };
        Money = MaxDebt / 2;
        Loan = MaxDebt / 2;
    }

    /// <summary>A saved game keeps the player's cash, loan and credit limit (in currency units in the file).</summary>
    private void ResumeAccounts(Data.LegacyScenarioState saved)
    {
        var player = saved.OwnerStates[PlayerOwner - 1];
        Money = player.Money * Economy.CurrencyFactor;
        Loan = player.Loan * Economy.CurrencyFactor;
        if (saved.MaxDebt is { } limit)
        {
            MaxDebt = limit * Economy.CurrencyFactor;
        }
    }

    /// <summary>
    /// Takes over what a scenario file says about its buildings (condition, rent or turnover, stars) and about
    /// the owners (advertising, reputation). The player's cash and loan are set by the difficulty instead, as
    /// the original does when it starts a scenario (1000:3769).
    /// </summary>
    private void ApplyScenarioState()
    {
        if (_session.Scenario.State is not { } state)
        {
            return;
        }

        for (var owner = PlayerOwner; owner < Players; owner++)
        {
            var start = state.OwnerStates[owner - 1];
            _reputation[owner] = start.Reputation;
            _advertising[owner] = start.Advertising;
        }

        AdvertisingLevel = _advertising[PlayerOwner];
        Insured = state.Insured;
        PlanFirstMonth(state.MonthStep, state.MonthStatistics);
        foreach (var record in state.Buildings)
        {
            if (BuildingAt(record.Row, record.Col) is not { } building || building.Type != record.Type
                || building.Row != record.Row || building.Col != record.Col)
            {
                continue;
            }

            building.Wear = Math.Min(record.Condition, PlacedBuilding.MaxWear);
            building.Charge = record.Charge;
            // The guests of the month and what they brought, as the next settlement would work it out.
            var info = building.Info;
            building.Visitors = Math.Min(record.Staying, Math.Max(0, info.Capacity));
            building.Utilisation = info.IsLodging
                ? (info.Capacity > 0 ? building.Visitors * 100 / info.Capacity : 0)
                : Math.Min(record.Occupancy, 100);
            if (building.Visitors > 0 || building.Utilisation > 0)
            {
                var units = info.IsLodging ? building.Visitors * building.Charge : ((building.Utilisation * building.Charge) + 50) / 100;
                building.LastIncome = units * Economy.CurrencyFactor;
                building.LastCost = info.MonthlyCost;
            }

            Appraise(building);
            building.CurrentStars = record.Stars;
        }

        // Sites still under construction finish on their day; the file starts with the newest.
        foreach (var site in state.Sites.Reverse())
        {
            if (Rules.Get(site.Type) is not null
                && _session.RuntimeGrids[BuildingLayer].GetValue(site.Row, site.Col) == GameRules.ConstructionSiteType
                && !_constructions.Any(c => c.Row == site.Row && c.Col == site.Col))
            {
                _constructions.Add(new Construction(site.Type, site.Row, site.Col, Math.Max(1, site.DaysLeft)));
            }
        }
    }

    /// <summary>Automatic renovation and the yearly rise of the credit limit (1008:4F64).</summary>
    private void YearlyMaintenance()
    {
        foreach (var building in EnumerateBuildings())
        {
            var interval = building.Owner switch
            {
                PlayerOwner => RenovationLevel,
                > PlayerOwner => OpponentRenovationYears,
                _ => 0,
            };
            if (interval <= 0 || Date.Year % interval != 0)
            {
                continue;
            }

            if (building.Owner == PlayerOwner)
            {
                Book(LedgerItem.Misc, -RenovationCost(building));
            }

            building.Wear = PlacedBuilding.MaxWear;
        }

        MaxDebt += Difficulty switch { Difficulty.Easy => 100_000, Difficulty.Medium => 50_000, _ => 10_000 } * Economy.CurrencyFactor;
    }

    /// <summary>Checked every January (1008:0297 won, 1008:042B lost; expansion 1008:0555 and 075F).</summary>
    private void CheckGoal()
    {
        if (GoalStatus != GoalStatus.Open || _history.Count <= 1)
        {
            return;
        }

        if (GoalReached())
        {
            GoalStatus = GoalStatus.Won;
        }
        else if (Goal.Kind is GoalKind.None or GoalKind.Survive ? IsBankrupt : Date.Year >= Goal.EndYear)
        {
            GoalStatus = GoalStatus.Lost;
        }
    }

    /// <summary>
    /// The points of the final account (1010:0FAA): a third each of the worth (100 points at 9,000,000 DM), the guests
    /// of the last year (100 points at 180,000) and the reputation, then 10 points less on the easy level (1010:105B)
    /// and 20 or 10 points less on the easy or medium level (1010:1098); no deduction takes more than half.
    /// </summary>
    public int Score => ScoreOf(
        TotalWorth / Economy.CurrencyFactor,
        _history.TakeLast(12).Sum(h => (long)h.Guests),
        Reputation,
        Difficulty);

    /// <summary>The final account for a worth in DM, the guests of the last year and a reputation (see <see cref="Score"/>).</summary>
    public static int ScoreOf(long worth, long guests, int reputation, Difficulty difficulty)
    {
        var points = (int)Math.Clamp(
            (Math.Clamp(worth / 90_000, 0, 100) + Math.Clamp(guests / 1800, 0, 100) + Math.Clamp(reputation, 0, 100)) / 3,
            0,
            100);

        // the first deduction (1010:105B) applies to a flag that is set on the easy level only (1060:0637 also sets it
        // for a dialog option that is not known yet)
        static int Less(int points, int amount) => Math.Max(points - amount, points / 2);
        return difficulty switch
        {
            Difficulty.Easy => Less(Less(points, 10), 20),
            Difficulty.Medium => Less(points, 10),
            _ => points,
        };
    }

    private bool IsBankrupt => TotalWorth <= -MaxDebt && _lastMonthResult < 0;

    /// <summary>
    /// How far the game is from its goal, 0 to 100 (not original; the measures are those of <see cref="GoalReached"/>). The
    /// standard game and the survival scenarios count the years until the end.
    /// </summary>
    public int GoalPercent
    {
        get
        {
            var guestsOfTheYear = _history.TakeLast(12).Sum(h => (long)h.Guests);
            var own = _buildings.Values.Where(b => b.Owner == PlayerOwner).ToList();
            var (current, target) = Goal.Kind switch
            {
                GoalKind.Money => (TotalWorth, Goal.Target),
                GoalKind.Guests => (guestsOfTheYear, Goal.Target * 12),
                GoalKind.LuxuryGuests => (own.Where(b => b.Info.IsLodging && b.Charge > LuxuryRent).Sum(b => (long)b.Visitors), Goal.Target),
                GoalKind.Surfers => (own.Where(b => b.Type == SurfRentalType).Sum(b => (long)b.Visitors), Goal.Target),
                GoalKind.Opponents => ((long)_opponents.Count(o => o.Bankrupt), (long)Math.Max(1, _opponents.Count)),
                GoalKind.GreenIsland => (Math.Min(guestsOfTheYear * 100 / Math.Max(1, Goal.Target * 12), _greenQuality * 100 / GreenIslandQuality), 100L),
                GoalKind.UnitedIsland => ((long)Islands.Areas.Count(a => a >= CountedIslandArea), Goal.Target),
                GoalKind.Campers => (own.Where(b => b.Type == CampSiteType).Sum(b => (long)b.Visitors), Goal.Target),
                GoalKind.Wonders => ((long)own.Count(b => Wonderworks.Contains(b.Type) && b.Utilisation >= Tuning.WonderUsePercent), Goal.Target),
                _ => ((long)(Date.Year - (_history.Count > 0 ? _history[0].Date.Year : Date.Year)), (long)Math.Max(1, Goal.EndYear - (_history.Count > 0 ? _history[0].Date.Year : Date.Year))),
            };
            return (int)Math.Clamp(target <= 0 ? 0 : current * 100 / target, 0, 100);
        }
    }

    private bool GoalReached()
    {
        var guestsOfTheYear = _history.TakeLast(12).Sum(h => (long)h.Guests);
        var own = _buildings.Values.Where(b => b.Owner == PlayerOwner);
        return Goal.Kind switch
        {
            GoalKind.None or GoalKind.Survive => Date.Year >= Goal.EndYear,
            GoalKind.Money => TotalWorth >= Goal.Target,
            GoalKind.Guests => guestsOfTheYear >= Goal.Target * 12,
            GoalKind.LuxuryGuests => own.Where(b => b.Info.IsLodging && b.Charge > LuxuryRent).Sum(b => (long)b.Visitors) >= Goal.Target,
            GoalKind.Surfers => own.Where(b => b.Type == SurfRentalType).Sum(b => (long)b.Visitors) >= Goal.Target,
            GoalKind.Opponents => _opponents.Count > 0 && _opponents.All(o => o.Bankrupt),
            GoalKind.GreenIsland => guestsOfTheYear >= Goal.Target * 12 && _greenQuality >= GreenIslandQuality,
            GoalKind.UnitedIsland => Islands.Areas.Count(a => a >= CountedIslandArea) == Goal.Target,
            GoalKind.Campers => own.Where(b => b.Type == CampSiteType).Sum(b => (long)b.Visitors) >= Goal.Target,
            GoalKind.Wonders => own.Count(b => Wonderworks.Contains(b.Type) && b.Utilisation >= Tuning.WonderUsePercent) >= Goal.Target,
            GoalKind.Challenge => LeadsEveryIsland(),
            _ => false,
        };
    }

    // On every island more than half of the guests in houses and hotels are the player's (1008:03FC of the
    // expansion).
    private bool LeadsEveryIsland()
    {
        var map = Islands;
        var all = new long[map.Count];
        var mine = new long[map.Count];
        foreach (var building in _buildings.Values.Where(b => b.Info.IsLodging))
        {
            if (map.At(building.Row, building.Col) is var island && island >= 0)
            {
                all[island] += building.Visitors;
                mine[island] += building.Owner == PlayerOwner ? building.Visitors : 0;
            }
        }

        return map.Count > 0 && Enumerable.Range(0, map.Count).All(i => mine[i] > all[i] / 2);
    }
}
