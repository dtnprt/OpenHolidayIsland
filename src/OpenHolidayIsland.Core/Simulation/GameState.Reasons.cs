namespace OpenHolidayIsland.Core.Simulation;

/// <summary>A part of the settlement that decides how many guests or customers a building gets.</summary>
public enum GuestFactor
{
    /// <summary>Rent or price against what the building's stars are worth.</summary>
    Price,

    /// <summary>Island quality: utilities, leisure, nature (lodging only).</summary>
    IslandQuality,

    /// <summary>Gastronomy, shops and rentals for the guests of this rent class (lodging only).</summary>
    ClassOffer,

    /// <summary>Too much of this offer for the guests of the island.</summary>
    Competition,

    Reputation,

    Advertising,

    Economy,

    /// <summary>Planes and ships cannot bring everybody who wants to come (lodging only).</summary>
    Transport,
}

/// <summary>What a factor cost a building: percentage points of its utilisation compared with a neutral value.</summary>
public sealed record GuestReason(GuestFactor Factor, int Lost);

/// <summary>Guests or customers a building can expect at the next settlement, of its capacity, and why not more.</summary>
public sealed record GuestOutlook(int Expected, int Capacity, IReadOnlyList<GuestReason> Reasons);

public sealed partial class GameState
{
    /// <summary>
    /// Why a building gets fewer guests than it could (modern interface, not original): the demand of the settlement
    /// (phases 0x10 and 0x3A) worked out again with one factor at a time set to neutral; the difference is what that
    /// factor costs in percentage points of the utilisation. Planes and ships share their seats as the settlement does. Factors that cost nothing are left out; the
    /// costliest come first.
    /// </summary>
    public IReadOnlyList<GuestReason> GuestReasons(PlacedBuilding building) => Outlook(building).Reasons;

    /// <inheritdoc cref="GuestReasons"/>
    public GuestOutlook Outlook(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        var map = Islands;
        var id = IslandOf(map, building);
        if (id < 0 || building.Owner <= 0)
        {
            return new GuestOutlook(0, building.Info.Capacity, []);
        }

        var island = SurveyIslands()[id];
        RateIsland(island);
        var byRentClass = new long[RentClasses];
        foreach (var lodging in island.Lodging)
        {
            byRentClass[lodging.PriceClass] += lodging.Visitors;
        }

        island.Guests = byRentClass.Sum();
        island.GuestsByClass = MixGuests(byRentClass);

        var attraction = Attraction(building, island, null);
        var expected = Percentage(building.Info.Capacity, attraction);
        var reasons = new List<GuestReason>();
        foreach (var factor in Enum.GetValues<GuestFactor>().Where(f => f != GuestFactor.Transport))
        {
            var lost = Attraction(building, island, factor) - attraction;
            if (lost > 0)
            {
                reasons.Add(new GuestReason(factor, lost));
            }
        }

        // planes and ships share their seats among everybody who wants to come to the island (Share in Accommodate)
        if (building.Info.IsLodging && attraction > 0)
        {
            var wanted = island.Lodging.Sum(b => (long)Percentage(b.Info.Capacity, Attraction(b, island, null)));
            var seats = island.Facilities[TransportCategory];
            if (wanted > seats)
            {
                var lost = attraction - (int)(attraction * seats / wanted);
                if (lost > 0)
                {
                    reasons.Add(new GuestReason(GuestFactor.Transport, lost));
                    expected = (int)(expected * seats / wanted);
                }
            }
        }

        return new GuestOutlook(expected, building.Info.Capacity, reasons.OrderByDescending(r => r.Lost).ToList());
    }

    // WantedGuests / WantedCustomers as a percentage of the capacity, with one factor neutral (50 is neutral for Scale).
    private int Attraction(PlacedBuilding building, Island island, GuestFactor? neutral)
    {
        int Apply(GuestFactor factor, int weight, int value, int input) =>
            factor == neutral ? value : Weights.Scale(weight, value, input);

        int Input(int weight, long value) => Weights.Normalise(weight, (int)Math.Min(value, int.MaxValue));
        var info = building.Info;
        var owner = building.Owner;
        if (info.IsLodging)
        {
            var s = Apply(GuestFactor.IslandQuality, WeightIndex.HouseIslandQuality, Neutral, island.Quality);
            s = Apply(GuestFactor.ClassOffer, WeightIndex.HouseStarQuality, s, island.StarQuality[building.PriceClass]);
            s = Apply(GuestFactor.Reputation, WeightIndex.HouseReputation, s, Input(WeightIndex.HouseReputation, ReputationOf(owner)));
            s = Apply(GuestFactor.Advertising, WeightIndex.HouseAdvertising, s, Input(WeightIndex.HouseAdvertising, AdvertisingOf(owner)));
            s = Apply(GuestFactor.Economy, WeightIndex.HouseEconomy, s, Input(WeightIndex.HouseEconomy, EconomyState));
            var attraction = Weights.Scale(WeightIndex.HouseSurroundings, EconomyWeights.UtilisationBase, s);
            return Apply(GuestFactor.Price, WeightIndex.HouseRent, attraction, building.Satisfaction);
        }

        var category = PriceCategory(info);
        int quality, reputation, advertising, economy;
        switch (SettlementClass(info))
        {
            case 1:
                var total = EconomyWeights.Pressure(island.CommerceCapacity(category), island.Guests);
                var inClass = EconomyWeights.Pressure(island.Commerce[category, building.PriceClass], island.GuestsByClass[building.PriceClass]);
                quality = Apply(GuestFactor.Competition, WeightIndex.ClassPressure, Neutral, Input(WeightIndex.ClassPressure, total));
                quality = Apply(GuestFactor.Competition, WeightIndex.ClassClassPressure, quality, Input(WeightIndex.ClassClassPressure, inClass));
                (reputation, advertising, economy) = (WeightIndex.ClassReputation, WeightIndex.ClassAdvertising, WeightIndex.ClassEconomy);
                break;
            case 2:
                var pressure = EconomyWeights.Pressure(island.Facilities[category], island.Guests);
                quality = Apply(GuestFactor.Competition, WeightIndex.RestPressure, Neutral, Input(WeightIndex.RestPressure, pressure));
                (reputation, advertising, economy) = (WeightIndex.RestReputation, WeightIndex.RestAdvertising, WeightIndex.RestEconomy);
                break;
            default:
                return 0;
        }

        quality = Apply(GuestFactor.Reputation, reputation, quality, Input(reputation, ReputationOf(owner)));
        quality = Apply(GuestFactor.Advertising, advertising, quality, Input(advertising, AdvertisingOf(owner)));
        quality = Apply(GuestFactor.Economy, economy, quality, Input(economy, EconomyState));
        var result = Apply(GuestFactor.Price, WeightIndex.OtherPrice, EconomyWeights.UtilisationBase, building.Satisfaction);
        return Weights.Scale(WeightIndex.OtherSurroundings, result, quality);
    }
}
