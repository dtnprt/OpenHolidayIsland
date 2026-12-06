namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// A finished building (origin = top-left cell of the footprint) with its running figures. The fields follow the
/// building records of the original; money is kept in its currency units (the screen shows them times the
/// currency factor).
/// </summary>
public sealed class PlacedBuilding
{
    /// <summary>Condition of a new or renovated building.</summary>
    public const int MaxWear = 127;

    public required BuildingInfo Info { get; init; }

    public required int CurrencyFactor { get; init; }

    public required int Row { get; init; }

    public required int Col { get; init; }

    public int Type => Info.Type;

    public string Name => Info.Name;

    /// <summary>Owner layer value: 0 nobody, 1 the player, 2..8 the other players.</summary>
    public int Owner { get; set; }

    /// <summary>Condition as the original stores it, <see cref="MaxWear"/> (new) down to 0.</summary>
    public int Wear { get; set; } = MaxWear;

    /// <summary>"Zustand" in percent.</summary>
    public int Condition => ((Wear * 100) + (MaxWear / 2)) / MaxWear;

    /// <summary>Monthly rent per guest (lodging) or monthly turnover at full utilisation, in currency units.</summary>
    public long Charge { get; set; }

    public long DefaultCharge { get; init; }

    /// <summary>Rent per guest and week (lodging) or price per customer, in DM, as shown on screen.</summary>
    public double Price => Shown(Charge);

    public double DefaultPrice => Shown(DefaultCharge);

    /// <summary>Price per customer and day in tenths ("Groschen") of buildings that are not houses or hotels.</summary>
    public long PricePerCustomer => Charge * 100 / (Math.Max(1, Info.Capacity) * 30L);

    /// <summary>Quality stars of the last settlement.</summary>
    public int CurrentStars { get; set; }

    /// <summary>How content guests are with the rent or price, 0..100.</summary>
    public int Satisfaction { get; set; }

    /// <summary>Price class 0..9 (rent class for lodging).</summary>
    public int PriceClass { get; set; }

    /// <summary>Guests (lodging) or customers of the last month.</summary>
    public int Visitors { get; set; }

    /// <summary>Guests who would like to stay, or customers who would like to come.</summary>
    public int Demand { get; set; }

    /// <summary>"Auslastung" in percent.</summary>
    public int Utilisation { get; set; }

    public long LastIncome { get; set; }

    public long LastCost { get; set; }

    public long MonthlyProfit => LastIncome - LastCost;

    private double Shown(long charge) => charge <= 0
        ? 0
        : Info.IsLodging
            ? charge * CurrencyFactor / 4.0
            : charge * 100 / (Math.Max(1, Info.Capacity) * 30L) / 10.0;
}
