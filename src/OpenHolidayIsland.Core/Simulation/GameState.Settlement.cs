using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The monthly settlement, reconstructed from the original code (1008:1BF7 and its helpers; weights from
/// ABRECHNE.DAT, constants from MODATYP.DAT). Phase numbers in the comments are those of the original;
/// see ANALYSE.md. All values are integers in currency units and all divisions truncate.
/// <para><b>Not original</b>: the road connection of a building is derived from the distance to the nearest
/// road.</para>
/// </summary>
public sealed partial class GameState
{
    private const int Neutral = 50;

    /// <summary>The state of the economy: the original computes a wave but only ever evaluates it at day 0.</summary>
    private const int EconomyState = 127;

    private const int RentClasses = 10;
    private const int PriceCategoryCount = 10;
    private const int CommerceGroups = 3;

    // Contests and stadiums: the settlement leaves their customers alone.
    private const int FirstEventBuilding = 111;
    private const int LastEventBuilding = 124;

    // MODATYP "Angeschlossenumrechnung" for road distances -1 (none), 0, 1, 2, 3, 4 (DS:6508).
    private static readonly int[] ConnectionByDistance = [0, 100, 100, 80, 55, 30];
    private const int LastConnectingGround = 58;
    private IslandMap? _islandCache;

    // The wonders of the world: finishing one lifts the owner's reputation (1078:203D, set DS:1458).
    private static readonly int[] Wonderworks = [29, 30, 35, 37, 60, 108, 110, 125, 126];

    public EconomyWeights Weights => Rules.Weights;

    /// <summary>1 = commerce, evaluated per price class; 2 = other facilities; 0 = neither, e.g. lodging (table DS:1341).</summary>
    private static int SettlementClass(BuildingInfo info) => info.Category switch
    {
        BuildingCategory.Gastronomy or BuildingCategory.Shop or BuildingCategory.Rental => 1,
        BuildingCategory.Sport or BuildingCategory.Attraction or BuildingCategory.Nature or
            BuildingCategory.Airport or BuildingCategory.Harbor or BuildingCategory.Utility => 2,
        _ => 0,
    };

    /// <summary>Price category (order of MinPreis/MaxPreis) of a building that is not a house or hotel (1010:2493).</summary>
    private static int PriceCategory(BuildingInfo info) => info.Category switch
    {
        BuildingCategory.Gastronomy => 0,
        BuildingCategory.Shop => 1,
        BuildingCategory.Rental => 2,
        BuildingCategory.Sport => 3,
        BuildingCategory.Attraction => 4,
        BuildingCategory.Nature => 5,
        BuildingCategory.Airport or BuildingCategory.Harbor => 6,
        BuildingCategory.Utility => info.Type switch { 32 => 7, 33 => 8, 28 => 9, _ => 10 },
        _ => 10,
    };

    private const int TransportCategory = 6;

    private int ReputationOf(int owner) => owner is > 0 and < Players ? _reputation[owner] : Neutral;

    private int AdvertisingOf(int owner) => owner switch
    {
        PlayerOwner => AdvertisingLevel,
        > PlayerOwner and < Players => _advertising[owner],
        _ => 0,
    };

    private IslandMap Islands => _islandCache ??= IslandMap.Compute(_session.RuntimeGrids[HeightLayer]);

    /// <summary>
    /// Road connection value (1030:1706): the rings 1 to 4 cells around the footprint are searched for a road,
    /// airport or harbour on the same island (1030:15D2); the first ring with one counts.
    /// </summary>
    public int Connection(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        return Connection(building.Info, building.Row, building.Col);
    }

    /// <inheritdoc cref="Connection(PlacedBuilding)"/>
    public int Connection(BuildingInfo info, int row, int col)
    {
        ArgumentNullException.ThrowIfNull(info);
        var island = Islands.At(row, col);
        int bottom = row + info.Rows - 1, right = col + info.Cols - 1;
        for (var distance = 1; distance < ConnectionByDistance.Length - 1; distance++)
        {
            for (var r = row - distance; r <= bottom + distance; r++)
            {
                var edge = r == row - distance || r == bottom + distance;
                var step = edge ? 1 : right - col + (2 * distance);
                for (var c = col - distance; c <= right + distance; c += step)
                {
                    if (Connects(r, c, island))
                    {
                        return ConnectionByDistance[distance + 1];
                    }
                }
            }
        }

        return ConnectionByDistance[0];
    }

    private bool Connects(int row, int col, int island)
    {
        if (!Inside(row, col) || Islands.At(row, col) != island)
        {
            return false;
        }

        var ground = _session.RuntimeGrids[GroundLayer].GetValue(row, col);
        if (ground is >= FirstRoadValue and <= LastConnectingGround)
        {
            return true;
        }

        return Rules.Get(_session.RuntimeGrids[BuildingLayer].GetValue(row, col))?.Category
            is BuildingCategory.Airport or BuildingCategory.Harbor;
    }

    /// <summary>The "Sterne" of a building: its category value changed by condition, road connection and location (phases 0x0C, 0x36).</summary>
    public int Stars(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        return Stars(building.Info, building.Wear, Connection(building), Location.At(building.Row, building.Col));
    }

    private int Stars(BuildingInfo info, int wear, int connection, int location)
    {
        var first = info.IsLodging ? WeightIndex.HouseDecay : WeightIndex.OtherDecay;
        var stars = Weights.Scale(first, info.Stars, Weights.Normalise(first, wear));
        stars = Weights.Scale(first + 1, stars, Weights.Normalise(first + 1, connection));
        return Weights.Scale(first + 2, stars, Weights.Normalise(first + 2, location));
    }

    /// <summary>
    /// What a new building would get on a site (modern build preview): road connection, location value, and its
    /// quality ("Sterne") as the settlement would rate it there, beside the value of its type (which a good
    /// location and road can raise and a bad one lower).
    /// </summary>
    public BuildPreview Preview(BuildingInfo info, int row, int col)
    {
        ArgumentNullException.ThrowIfNull(info);
        var connection = Connection(info, row, col);
        var location = Location.At(row, col);
        return new BuildPreview(connection, location, Stars(info, PlacedBuilding.MaxWear, connection, location), info.Stars);
    }

    /// <summary>Stars, price class and satisfaction with the rent or price (phases 0x0C/0x0E and 0x36/0x38).</summary>
    private void Appraise(PlacedBuilding building)
    {
        building.CurrentStars = Stars(building);
        if (building.Info.IsLodging)
        {
            building.PriceClass = Weights.RentClass(building.Charge);
            building.Satisfaction = EconomyWeights.Satisfaction(Weights.RentReference(building.CurrentStars), building.Charge);
        }
        else
        {
            var category = PriceCategory(building.Info);
            var price = building.PricePerCustomer;
            building.PriceClass = Weights.PriceClass(category, price);
            building.Satisfaction = EconomyWeights.Satisfaction(Weights.PriceReference(category, building.CurrentStars), price);
        }
    }

    /// <summary>What one island offers and asks for during a settlement.</summary>
    private sealed class Island
    {
        public List<PlacedBuilding> Lodging { get; } = [];

        public List<PlacedBuilding> Others { get; } = [];

        public int Area { get; init; }

        public int Green { get; set; }

        public int Built { get; set; }

        public long Beds { get; set; }

        public long[] BedsByClass { get; } = new long[RentClasses];

        /// <summary>Capacity of gastronomy, shops and rentals per price class.</summary>
        public long[,] Commerce { get; } = new long[CommerceGroups, RentClasses];

        /// <summary>Capacity of the other buildings per price category.</summary>
        public long[] Facilities { get; } = new long[PriceCategoryCount + 1];

        public int Quality { get; set; } = Neutral;

        public int[] StarQuality { get; } = [.. Enumerable.Repeat(Neutral, RentClasses)];

        public long Guests { get; set; }

        public long[] GuestsByClass { get; set; } = new long[RentClasses];

        public long CommerceCapacity(int group) => Enumerable.Range(0, RentClasses).Sum(c => Commerce[group, c]);

        /// <summary>Green quality: palms and nature against everything built, per land area.</summary>
        public int GreenQuality => Area <= 0 ? Neutral : (int)Math.Clamp(((Green - Built) * 50L / Area) + Neutral, 0, 100);
    }

    private List<Island> SurveyIslands()
    {
        var grids = _session.RuntimeGrids;
        var map = Islands;
        var islands = map.Areas.Select(a => new Island { Area = a }).ToList();
        for (var r = FirstCell; r <= LastCell; r++)
        {
            for (var c = FirstCell; c <= LastCell; c++)
            {
                if (map.At(r, c) is not (>= 0 and var id))
                {
                    continue;
                }

                int type = grids[BuildingLayer].GetValue(r, c);
                if (type == GameRules.PalmType || (type != NoBuilding && Rules.Get(type)?.Category == BuildingCategory.Nature))
                {
                    islands[id].Green++;
                }
                else if (type != NoBuilding || IsRoad(r, c))
                {
                    islands[id].Built++;
                }
            }
        }

        foreach (var ((row, col), dead) in _greenDrift)
        {
            if (map.At(row, col) is >= 0 and var id)
            {
                islands[id].Green += dead;
            }
        }

        foreach (var ((row, col), drift) in _builtDrift)
        {
            if (map.At(row, col) is >= 0 and var id)
            {
                islands[id].Built += drift;
            }
        }

        foreach (var building in EnumerateBuildings())
        {
            var id = IslandOf(map, building);
            if (id < 0)
            {
                continue;
            }

            var island = islands[id];
            var info = building.Info;
            if (info.IsLodging)
            {
                island.Lodging.Add(building);
                island.Beds += info.Capacity;
                island.BedsByClass[Weights.RentClass(building.Charge)] += info.Capacity;
            }
            else
            {
                island.Others.Add(building);
                var category = PriceCategory(info);
                switch (SettlementClass(info))
                {
                    case 1:
                        island.Commerce[category, building.PriceClass] += info.Capacity;
                        break;
                    case 2:
                        island.Facilities[category] += info.Capacity;
                        break;
                }
            }
        }

        return islands;
    }

    private static int IslandOf(IslandMap map, PlacedBuilding building)
    {
        for (var dr = 0; dr < building.Info.Rows; dr++)
        {
            for (var dc = 0; dc < building.Info.Cols; dc++)
            {
                if (map.At(building.Row + dr, building.Col + dc) is >= 0 and var id)
                {
                    return id;
                }
            }
        }

        return -1;
    }

    /// <summary>Island quality and star quality per rent class (phase 8, 1008:0F37).</summary>
    private void RateIsland(Island island)
    {
        var green = island.GreenQuality;
        if (island.Beds <= 0)
        {
            island.Quality = green;
            return;
        }

        // The original means to average the commerce price level here, but its loop leaves only the last
        // price class: 9 if anything is in it, otherwise neutral.
        var commercePrice = Enumerable.Range(0, CommerceGroups).Any(g => island.Commerce[g, 9] > 0) ? 9 : Neutral;
        var quality = Weights.Scale(WeightIndex.IslandGreen, Neutral, green);
        quality = Influence(WeightIndex.IslandCommercePrice, quality, commercePrice);
        (int Weight, int Category)[] facilities =
        [
            (WeightIndex.IslandAttraction, 4), (WeightIndex.IslandSport, 3), (WeightIndex.IslandNature, 5),
            (WeightIndex.IslandEnergy, 7), (WeightIndex.IslandWater, 8), (WeightIndex.IslandWaste, 9),
        ];
        foreach (var (weight, category) in facilities)
        {
            quality = Influence(weight, quality, island.Facilities[category] * 50 / island.Beds);
        }

        island.Quality = quality;
        for (var i = 0; i < RentClasses; i++)
        {
            var beds = island.BedsByClass[i];
            if (beds <= 0)
            {
                continue;
            }

            // The per-class commerce price level (first input) is never written by the original: neutral.
            var stars = Influence(WeightIndex.StarCommercePrice, Neutral, Neutral);
            for (var g = 0; g < CommerceGroups; g++)
            {
                stars = Influence(WeightIndex.StarGastronomy + g, stars, island.Commerce[g, i] * 50 / beds);
            }

            island.StarQuality[i] = stars;
        }
    }

    private int Influence(int weight, int value, long input) =>
        Weights.Scale(weight, value, Weights.Normalise(weight, (int)Math.Min(input, int.MaxValue)));

    /// <summary>How many guests would like to stay in a house or hotel (phase 0x10).</summary>
    private int WantedGuests(PlacedBuilding building, Island island)
    {
        var surroundings = Weights.Scale(WeightIndex.HouseIslandQuality, Neutral, island.Quality);
        surroundings = Weights.Scale(WeightIndex.HouseStarQuality, surroundings, island.StarQuality[building.PriceClass]);
        surroundings = Influence(WeightIndex.HouseReputation, surroundings, ReputationOf(building.Owner));
        surroundings = Influence(WeightIndex.HouseAdvertising, surroundings, AdvertisingOf(building.Owner));
        surroundings = Influence(WeightIndex.HouseEconomy, surroundings, EconomyState);
        var attraction = Weights.Scale(WeightIndex.HouseSurroundings, EconomyWeights.UtilisationBase, surroundings);
        attraction = Weights.Scale(WeightIndex.HouseRent, attraction, building.Satisfaction);
        return Percentage(building.Info.Capacity, attraction);
    }

    /// <summary>How many customers would like to visit one of the other buildings (phase 0x3A).</summary>
    private int WantedCustomers(PlacedBuilding building, Island island)
    {
        var info = building.Info;
        var category = PriceCategory(info);
        int quality, reputation, advertising, economy;
        switch (SettlementClass(info))
        {
            case 1:
                var total = EconomyWeights.Pressure(island.CommerceCapacity(category), island.Guests);
                var inClass = EconomyWeights.Pressure(island.Commerce[category, building.PriceClass], island.GuestsByClass[building.PriceClass]);
                quality = Influence(WeightIndex.ClassPressure, Neutral, total);
                quality = Influence(WeightIndex.ClassClassPressure, quality, inClass);
                (reputation, advertising, economy) = (WeightIndex.ClassReputation, WeightIndex.ClassAdvertising, WeightIndex.ClassEconomy);
                break;
            case 2:
                quality = Influence(WeightIndex.RestPressure, Neutral, EconomyWeights.Pressure(island.Facilities[category], island.Guests));
                (reputation, advertising, economy) = (WeightIndex.RestReputation, WeightIndex.RestAdvertising, WeightIndex.RestEconomy);
                break;
            default:
                return 0;
        }

        quality = Influence(reputation, quality, ReputationOf(building.Owner));
        quality = Influence(advertising, quality, AdvertisingOf(building.Owner));
        quality = Influence(economy, quality, EconomyState);
        var attraction = Weights.Scale(WeightIndex.OtherPrice, EconomyWeights.UtilisationBase, building.Satisfaction);
        attraction = Weights.Scale(WeightIndex.OtherSurroundings, attraction, quality);
        return Percentage(info.Capacity, attraction);
    }

    private static int Percentage(int capacity, int percent) => Math.Clamp((int)(((capacity * (long)percent) + 50) / 100), 0, Math.Max(0, capacity));

    /// <summary>Shares <paramref name="available"/> among the demands, handing out the remainders as they add up.</summary>
    private static void Share(IReadOnlyList<PlacedBuilding> buildings, long available, long demanded)
    {
        long carry = 0;
        foreach (var building in buildings)
        {
            long share = building.Demand;
            if (available != demanded)
            {
                if (demanded <= 0)
                {
                    share = 0;
                }
                else
                {
                    var product = building.Demand * available;
                    share = product / demanded;
                    carry += product % demanded;
                    if (carry >= demanded)
                    {
                        share++;
                        carry -= demanded;
                    }
                }
            }

            building.Visitors = (int)Math.Clamp(share, 0, Math.Max(0, building.Info.Capacity));
        }
    }

    /// <summary>Guests want to stay; ships and planes bring as many as they can carry (phases 0x0C..0x18).</summary>
    private void Accommodate(Island island, bool share = true)
    {
        foreach (var building in island.Lodging)
        {
            Appraise(building);
            if (share)
            {
                building.Demand = WantedGuests(building, island);
            }
        }

        if (share) // otherwise the guests of the scenario file stay (it was saved after step 0x16)
        {
            var wanted = island.Lodging.Sum(b => (long)b.Demand);
            Share(island.Lodging, Math.Min(wanted, island.Facilities[TransportCategory]), wanted);
        }

        var byRentClass = new long[RentClasses];
        foreach (var building in island.Lodging)
        {
            byRentClass[building.PriceClass] += building.Visitors;
        }

        island.Guests = byRentClass.Sum();
        island.GuestsByClass = MixGuests(byRentClass);
    }

    /// <summary>Guests of one rent class also shop in neighbouring price classes (1078:0780).</summary>
    private long[] MixGuests(long[] byRentClass)
    {
        var divisor = Economy.GuestMixDivisor;
        var result = new long[RentClasses];
        long carry = 0;
        for (var target = 0; target < RentClasses; target++)
        {
            for (var source = 0; source < RentClasses; source++)
            {
                var product = Economy.GuestMix[(target * RentClasses) + source] * byRentClass[source];
                result[target] += product / divisor;
                carry += product % divisor;
                if (carry >= divisor)
                {
                    result[target]++;
                    carry -= divisor;
                }
            }
        }

        return result;
    }

    /// <summary>Customers of the other buildings (phases 0x36..0x48).</summary>
    private void Serve(Island island)
    {
        // The price classes were already sorted in with last month's values; sort them again with the new ones.
        Array.Clear(island.Commerce);
        foreach (var building in island.Others)
        {
            Appraise(building);
            if (SettlementClass(building.Info) == 1)
            {
                island.Commerce[PriceCategory(building.Info), building.PriceClass] += building.Info.Capacity;
            }
        }

        var counted = island.Others
            .Where(b => SettlementClass(b.Info) != 0 && b.Type is < FirstEventBuilding or > LastEventBuilding)
            .ToList();
        foreach (var building in counted)
        {
            building.Demand = WantedCustomers(building, island);
        }

        // Commerce: guests who find no room in their price class move on to the next cheaper one.
        for (var group = 0; group < CommerceGroups; group++)
        {
            long carry = 0;
            for (var level = RentClasses - 1; level >= 0; level--)
            {
                var members = counted.Where(b => SettlementClass(b.Info) == 1 && PriceCategory(b.Info) == group && b.PriceClass == level).ToList();
                var demanded = members.Sum(b => (long)b.Demand);
                var available = island.GuestsByClass[level] + carry;
                var served = Math.Min(available, demanded);
                carry = available - served;
                Share(members, served, demanded);
            }
        }

        foreach (var members in counted.Where(b => SettlementClass(b.Info) == 2).GroupBy(b => PriceCategory(b.Info)))
        {
            var list = members.ToList();
            var demanded = list.Sum(b => (long)b.Demand);
            // Transport and utilities serve every guest up to their capacity, whatever the demand.
            var limit = members.Key >= TransportCategory ? island.Facilities[members.Key] : demanded;
            Share(list, Math.Min(island.Guests, limit), demanded);
        }
    }

    private (long Guests, long[] ByClass)[]? _lodgingGuests;
    private long _lodgingIncome, _lodgingCosts, _lodgingBeds, _lodgingGuestCount;

    /// <summary>The 7th: guests choose their lodgings, rent and upkeep of the lodgings are booked (phases 0x06..0x20).</summary>
    private void SettleLodging(MonthSums saved = default)
    {
        var islands = SurveyIslands();
        foreach (var island in islands)
        {
            RateIsland(island);
            Accommodate(island, share: !saved.GuestsKnown);
        }

        _lodgingGuests = islands.Select(i => (i.Guests, i.GuestsByClass)).ToArray();
        (_lodgingIncome, _lodgingCosts, _lodgingBeds, _lodgingGuestCount) = BookBuildings(lodging: true, saved: saved);
        Guests = (int)_lodgingGuestCount;
    }

    /// <summary>The 16th: customers of everything else, their results, wear, reputation, prices (phases 0x32..0x84).</summary>
    private void SettleBuildings(MonthSums saved = default)
    {
        var islands = SurveyIslands();
        var stored = _lodgingGuests is { } known && known.Length == islands.Count ? known : null;
        for (var i = 0; i < islands.Count; i++)
        {
            RateIsland(islands[i]);
            if (stored is null)
            {
                Accommodate(islands[i]); // no 7th has passed yet (a scenario that starts later in the month)
            }
            else
            {
                (islands[i].Guests, islands[i].GuestsByClass) = stored[i];
            }

            Serve(islands[i]);
        }

        if (stored is null)
        {
            (_lodgingIncome, _lodgingCosts, _lodgingBeds, _lodgingGuestCount) = BookBuildings(lodging: true, book: false);
        }

        var (income, costs, _, _) = BookBuildings(lodging: false, saved: saved);
        income += _lodgingIncome;
        costs += _lodgingCosts;
        var beds = _lodgingBeds;
        var guests = _lodgingGuestCount;
        Guests = (int)guests;
        _greenQuality = islands.Sum(i => (long)i.Area) is > 0 and var land
            ? (int)(islands.Sum(i => (long)i.GreenQuality * i.Area) / land)
            : Neutral;
        Decay();
        UpdateReputations();
        AdjustOpponentPrices();
        CloseBankruptOpponents();
        _lodgingGuests = null;
        LastReport = new MonthlyReport(Date, income, costs, (int)beds, Guests, beds == 0 ? 0 : (double)guests / beds);
    }

    /// <summary>Works out and books the result of the lodgings or of all other buildings of every owner.</summary>
    private (long Income, long Costs, long Beds, long Guests) BookBuildings(bool lodging, bool book = true, MonthSums saved = default)
    {
        long income = 0, costs = 0, beds = 0, guests = 0;
        foreach (var building in EnumerateBuildings().Where(b => b.Info.IsLodging == lodging))
        {
            var info = building.Info;
            building.Utilisation = info.Capacity > 0 ? (int)(building.Visitors * 100L / info.Capacity) : 0;

            // Lodging earns rent per guest, everything else its turnover times the utilisation (0x1A, 0x4A).
            var units = info.IsLodging ? building.Visitors * building.Charge : ((building.Utilisation * building.Charge) + 50) / 100;
            building.LastIncome = units * Economy.CurrencyFactor;
            building.LastCost = info.MonthlyCost;
            if (building.Owner != PlayerOwner)
            {
                if (book && OpponentOf(building.Owner) is { Bankrupt: false } opponent)
                {
                    Charge(opponent, saved.Income is null ? building.LastIncome : 0);
                    Charge(opponent, saved.Upkeep is null ? -building.LastCost : 0);
                }

                continue;
            }

            var item = IncomeItem(info.Category);
            if (book && saved.Income is null)
            {
                Book(item, building.LastIncome);
            }

            if (book && saved.Upkeep is null)
            {
                Book(item + (LedgerItem.CostHouses - LedgerItem.IncomeHouses), -building.LastCost);
            }

            income += saved.Income is null ? building.LastIncome : 0;
            costs += saved.Upkeep is null ? building.LastCost : 0;
            if (info.IsLodging)
            {
                beds += info.Capacity;
                guests += building.Visitors;
            }
        }

        if (book)
        {
            var (inc, cost) = BookSavedSums(lodging, saved);
            income += inc;
            costs += cost;
        }

        return (income, costs, beds, guests);
    }

    /// <summary>Phases 0x50 and 0x52.</summary>
    private void Decay()
    {
        foreach (var building in EnumerateBuildings())
        {
            var kind = building.Info.IsLodging ? 0 : SettlementClass(building.Info);
            if ((building.Info.IsLodging || kind > 0) && building.Wear > 0 && _random.Next(100) < Economy.DecayProbabilityPercent[kind])
            {
                building.Wear--;
            }
        }
    }

    /// <summary>
    /// Reputation moves slowly towards how content customers are with the prices and how much there is to do
    /// per bed (phases 0x58..0x5C).
    /// </summary>
    private void UpdateReputations()
    {
        for (var owner = PlayerOwner; owner < Players; owner++)
        {
            var own = _buildings.Values.Where(b => b.Owner == owner).ToList();
            if (own.Count == 0 && owner != PlayerOwner)
            {
                continue;
            }

            long beds = own.Where(b => b.Info.IsLodging).Sum(b => (long)b.Info.Capacity);
            var others = own.Where(b => !b.Info.IsLodging).ToList();
            long capacity = others.Sum(b => (long)b.Info.Capacity);
            var content = capacity > 0 ? (int)(others.Sum(b => (long)b.Info.Capacity * b.Satisfaction) / capacity) : Neutral;
            var offer = beds > 0 ? (int)Math.Clamp(capacity * 5 / beds, 0, 100) : Neutral;
            var value = Weights.Mix(WeightIndex.ReputationPrice, Weights.Normalise(WeightIndex.ReputationPrice, content), _reputation[owner]);
            _reputation[owner] = Weights.Mix(WeightIndex.ReputationCommerce, offer, value);
        }
    }

    private void CelebrateWonder(PlacedBuilding building)
    {
        StartContest(building);

        if (building.Owner is > 0 and < Players && Wonderworks.Contains(building.Type))
        {
            _reputation[building.Owner] = Math.Min(100, _reputation[building.Owner] + 30);
        }
    }

    // ------------------------------------------------------------------ prices

    /// <summary>Everyone but the player raises prices when full and lowers them when guests complain (0x82, 0x84).</summary>
    private void AdjustOpponentPrices()
    {
        foreach (var building in _buildings.Values.Where(b => b.Owner != PlayerOwner && b.DefaultCharge > 0))
        {
            var full = building.Info.IsLodging ? building.Visitors == building.Info.Capacity : building.Utilisation == 100;
            if (full)
            {
                building.Charge = Raised(building);
            }
            else if (building.Satisfaction < 100)
            {
                building.Charge = Lowered(building);
            }
        }
    }

    private static long Raised(PlacedBuilding building)
    {
        var value = building.Charge;
        var info = building.Info;
        if (info.IsLodging)
        {
            return value switch { < 80 => value + 4, < 200 => value + 8, < 400 => value + 20, < 1561 => value + 40, _ => 1600 };
        }

        var raised = value switch
        {
            < 640 => value + 40,
            < 2_560 => value + 160,
            < 10_240 => value + 640,
            < 40_960 => value + 2_560,
            < 163_840 => value + 10_240,
            _ => Math.Min(value + 40_960, 1_000_000),
        };
        var fixedLimit = info.Category is BuildingCategory.Airport or BuildingCategory.Harbor or BuildingCategory.Utility ||
            info.Type is >= FirstEventBuilding and <= LastEventBuilding;
        return Math.Min(raised, building.DefaultCharge * (fixedLimit ? 1 : 3));
    }

    private static long Lowered(PlacedBuilding building)
    {
        var value = building.Charge;
        if (building.Info.IsLodging)
        {
            return value switch { > 400 => value - 40, > 200 => value - 20, > 80 => value - 8, > 3 => value - 4, _ => 0 };
        }

        return value switch
        {
            <= 640 => Math.Max(0, value - 40),
            <= 2_560 => value - 160,
            <= 10_240 => value - 640,
            <= 40_960 => value - 2_560,
            <= 163_840 => value - 10_240,
            _ => value - 40_960,
        };
    }
}

/// <summary>Road connection (0..100), location value (0..255, neutral 127) and quality of a building on a site.</summary>
public readonly record struct BuildPreview(int Connection, int Location, int Stars, int BaseStars);
