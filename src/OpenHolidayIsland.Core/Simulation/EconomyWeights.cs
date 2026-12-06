using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>One entry of ABRECHNE.DAT: weight A/B and the input range.</summary>
public readonly record struct Weight(int A, int B, int Min, int Max);

/// <summary>Entry numbers of ABRECHNE.DAT in file order.</summary>
public static class WeightIndex
{
    public const int HouseDecay = 0;
    public const int HouseConnection = 1;
    public const int HouseLocation = 2;
    public const int HouseIslandQuality = 3;
    public const int HouseStarQuality = 4;
    public const int HouseReputation = 5;
    public const int HouseAdvertising = 6;
    public const int HouseEconomy = 7;
    public const int HouseRent = 8;
    public const int HouseSurroundings = 9;
    public const int OtherDecay = 10;
    public const int OtherConnection = 11;
    public const int OtherLocation = 12;
    public const int ClassPressure = 13;
    public const int ClassClassPressure = 14;
    public const int ClassReputation = 15;
    public const int ClassAdvertising = 16;
    public const int ClassEconomy = 17;
    public const int RestPressure = 18;
    public const int RestReputation = 19;
    public const int RestAdvertising = 20;
    public const int RestEconomy = 21;
    public const int OtherPrice = 22;
    public const int OtherSurroundings = 23;
    public const int IslandGreen = 24;
    public const int IslandCommercePrice = 25;
    public const int IslandAttraction = 26;
    public const int IslandSport = 27;
    public const int IslandNature = 28;
    public const int IslandEnergy = 29;
    public const int IslandWater = 30;
    public const int IslandWaste = 31;
    public const int StarCommercePrice = 32;
    public const int StarGastronomy = 33;
    public const int StarShops = 34;
    public const int StarRentals = 35;
    public const int ReputationPrice = 36;
    public const int ReputationCommerce = 37;
    public const int Count = 38;
}

/// <summary>
/// The settlement arithmetic of the original, reconstructed from its code (see ANALYSE.md). All values are
/// integers and all divisions truncate. The weights come from ABRECHNE.DAT.
/// </summary>
public sealed class EconomyWeights
{
    /// <summary>Starting value of both utilisation formulas; the byte DS:004C, 80 in every shipped map.</summary>
    public const int UtilisationBase = 80;

    /// <summary>Price categories in the order of MinPreis/MaxPreis.</summary>
    public const int PriceCategories = 11;

    private readonly Weight[] _weights;

    public EconomyWeights(IReadOnlyList<Weight> weights, int minRent, int maxRent, IReadOnlyList<int> minPrice, IReadOnlyList<int> maxPrice)
    {
        ArgumentNullException.ThrowIfNull(weights);
        ArgumentNullException.ThrowIfNull(minPrice);
        ArgumentNullException.ThrowIfNull(maxPrice);
        if (weights.Count != WeightIndex.Count || minPrice.Count != PriceCategories || maxPrice.Count != PriceCategories)
        {
            throw new InvalidDataException("ABRECHNE.DAT does not have the expected number of entries.");
        }

        _weights = [.. weights];
        MinRent = minRent;
        MaxRent = maxRent;
        MinPrice = [.. minPrice];
        MaxPrice = [.. maxPrice];
    }

    public int MinRent { get; }

    public int MaxRent { get; }

    public IReadOnlyList<int> MinPrice { get; }

    public IReadOnlyList<int> MaxPrice { get; }

    public Weight this[int index] => _weights[index];

    /// <summary>A copy with one entry replaced (debug menu).</summary>
    public EconomyWeights With(int index, Weight weight)
    {
        var weights = _weights.ToArray();
        weights[index] = weight;
        return new EconomyWeights(weights, MinRent, MaxRent, MinPrice, MaxPrice);
    }

    /// <summary>The values of the original German ABRECHNE.DAT, used when the file is missing.</summary>
    public static EconomyWeights Default { get; } = CreateDefault();

    /// <summary>Input mapped to 0..100 over the entry's range (1008:0D10).</summary>
    public int Normalise(int index, int value)
    {
        var w = _weights[index];
        if (w.Min == 0 && w.Max == 100)
        {
            return Math.Clamp(value, 0, 100);
        }

        return Math.Clamp((value - w.Min) * 100 / Math.Max(1, w.Max - w.Min), 0, 100);
    }

    /// <summary>x scaled by an influence y around the neutral value 50 with weight A/B (1008:0DE9).</summary>
    public int Scale(int index, int x, int y)
    {
        var w = _weights[index];
        return (int)Math.Clamp((((long)(w.B - w.A) * x) + ((long)w.A * x * y / 50)) / Math.Max(1, w.B), 0, 100);
    }

    /// <summary>Moves <paramref name="current"/> towards <paramref name="target"/> by A/B of the difference (1008:0EA1).</summary>
    public int Mix(int index, int target, int current)
    {
        var w = _weights[index];
        var divisor = Math.Max(1, w.B);
        return (int)Math.Clamp(current + ((((long)(target - current) * w.A) + (w.B / 2)) / divisor), 0, 100);
    }

    /// <summary>Rent class 0..9 of a monthly rent in currency units (1008:097F).</summary>
    public int RentClass(long rent) => ClassOf(rent, MinRent, MaxRent);

    /// <summary>Price class 0..9 of a price per customer within its category (1008:0907).</summary>
    public int PriceClass(int category, long price) => ClassOf(price, MinPrice[category], MaxPrice[category]);

    private static int ClassOf(long value, int min, int max) =>
        (int)Math.Clamp((value - min) * 10 / Math.Max(1, max - min), 0, 9);

    public int RentReference(int quality) => MinRent + ((MaxRent - MinRent) * quality / 100);

    public int PriceReference(int category, int quality) =>
        MinPrice[category] + ((MaxPrice[category] - MinPrice[category]) * quality / 100);

    /// <summary>
    /// How content customers are with a price: 50 at the reference price, 100 at half of it, 0 from twice the
    /// reference on (1008:0776 / 0863).
    /// </summary>
    public static int Satisfaction(int reference, long price)
    {
        var x = price <= 0 ? 100 : reference * 50L / price;
        return (int)(x >= 50 ? Math.Min(x, 100) : Math.Clamp((x - 25) * 2, 0, 100));
    }

    /// <summary>Demand against supply, 50 when they are equal (1008:06B6).</summary>
    public static int Pressure(long supply, long demand) =>
        supply <= 0 ? 0 : (int)Math.Clamp(demand * 50 / supply, 0, 100);

    public static EconomyWeights Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (!installation.TryOpenDataFile("ABRECHNE.DAT", out var stream) || stream is null)
        {
            return Default;
        }

        using (stream)
        using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
        {
            return Read(reader);
        }
    }

    public static EconomyWeights Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        // Only the lines consisting of numbers matter; labels and {comments} are skipped.
        var rows = new List<int[]>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var numbers = new int[tokens.Length];
            var numeric = tokens.Length > 0;
            for (var i = 0; i < tokens.Length && numeric; i++)
            {
                numeric = int.TryParse(tokens[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i]);
            }

            if (numeric)
            {
                rows.Add(numbers);
            }
        }

        var weights = rows.TakeWhile(r => r.Length == 4).Take(WeightIndex.Count).Select(r => new Weight(r[0], r[1], r[2], r[3])).ToList();
        var rest = rows.Skip(weights.Count).ToList();
        if (rest.Count < 4)
        {
            throw new InvalidDataException("ABRECHNE.DAT is incomplete.");
        }

        return new EconomyWeights(weights, rest[0][0], rest[1][0], rest[2], rest[3]);
    }

    private static EconomyWeights CreateDefault()
    {
        // A, B, Min, Max for the 38 entries.
        int[] table =
        [
            1, 2, 0, 255, 1, 2, 0, 180, 2, 3, 0, 255, 1, 2, 0, 100, 1, 4, 0, 100, 1, 3, 10, 200, 1, 1, -7, 7, 1, 3, 0, 255,
            1, 1, 0, 100, 2, 3, 0, 100, 1, 2, 0, 255, 1, 2, 0, 200, 1, 2, 0, 255, 1, 1, -100, 100, 1, 1, -100, 100,
            1, 3, 10, 200, 1, 1, -7, 7, 1, 3, 0, 255, 1, 3, -100, 100, 1, 3, 10, 200, 1, 1, -7, 7, 1, 2, 0, 255,
            1, 1, 0, 100, 2, 3, 0, 100, 1, 2, 0, 100, 1, 3, 0, 100, 1, 5, 0, 100, 1, 5, 0, 100, 1, 5, 0, 100,
            1, 4, 0, 200, 1, 4, 0, 200, 1, 4, 0, 200, 1, 3, 0, 100, 1, 3, 0, 100, 1, 3, 0, 100, 1, 3, 0, 100,
            1, 12, 0, 100, 1, 12, 0, 100,
        ];
        return new EconomyWeights(
            [.. table.Chunk(4).Select(c => new Weight(c[0], c[1], c[2], c[3]))],
            0,
            800,
            new int[PriceCategories],
            [2000, 1000, 1000, 500, 1000, 100, 200, 4, 4, 4, 0]);
    }
}
