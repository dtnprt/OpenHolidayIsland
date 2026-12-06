using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Global rule constants of the original game: <c>DATA/MODATYP.DAT</c> (label line followed by the value)
/// plus the currency factor of <c>TEXTE/SONSTIGE.TXT</c>. All money values are stored here already
/// multiplied by the currency factor, i.e. in the DM amounts the game displays
/// (verified: kiosk price 15 000, upkeep 8 000, living costs 2 000, debt 10 000 000).
/// </summary>
public sealed record EconomyParameters
{
    public int CurrencyFactor { get; init; } = 10;

    public int RenovationCostPercent { get; init; } = 5;

    public int AdvertisingCostFactor { get; init; } = 5;

    public long LoanStep { get; init; } = 500_000;

    public long MaxDebt { get; init; } = 10_000_000;

    public int InterestPercentPerYear { get; init; } = 6;

    public long RaiseWaterToLandCost { get; init; } = 1_000_000;

    public long RaiseLandCost { get; init; } = 50_000;

    public long SinkLandToWaterCost { get; init; } = 200_000;

    public long SinkLandCost { get; init; } = 50_000;

    public long RoadDemolishCost { get; init; } = 10_000;

    public long RoadCost { get; init; } = 20_000;

    public long PalmDemolishCost { get; init; } = 500;

    public long FoundationCost { get; init; } = 10_000;

    public long LivingCostPerMonth { get; init; } = 2_000;

    /// <summary>Monthly chance in percent that a building loses one point of condition: lodging, commerce, rest.</summary>
    public IReadOnlyList<int> DecayProbabilityPercent { get; init; } = [25, 25, 25];

    /// <summary>
    /// "Klassenmischung": how the guests of each rent class spread over the price classes, row = price class,
    /// column = rent class. Each column adds up to <see cref="GuestMixDivisor"/>.
    /// </summary>
    public IReadOnlyList<int> GuestMix { get; init; } = DefaultGuestMix;

    public int GuestMixDivisor { get; init; } = 20;

    private static int[] DefaultGuestMix { get; } =
    [
        14, 4, 2, 0, 0, 0, 0, 0, 0, 0,
        4, 10, 4, 2, 0, 0, 0, 0, 0, 0,
        2, 4, 8, 4, 2, 0, 0, 0, 0, 0,
        0, 2, 4, 8, 4, 2, 0, 0, 0, 0,
        0, 0, 2, 4, 8, 4, 2, 0, 0, 0,
        0, 0, 0, 2, 4, 8, 4, 2, 0, 0,
        0, 0, 0, 0, 2, 4, 8, 4, 2, 0,
        0, 0, 0, 0, 0, 2, 4, 8, 4, 2,
        0, 0, 0, 0, 0, 0, 2, 4, 10, 4,
        0, 0, 0, 0, 0, 0, 0, 2, 4, 14,
    ];

    public static EconomyParameters Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var factor = 10;
        if (installation.ReadTextLines("SONSTIGE.TXT") is { } texts)
        {
            for (var i = 0; i + 1 < texts.Count; i++)
            {
                if (texts[i].Trim().Equals("Waehrungsfaktor", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(texts[i + 1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var f))
                {
                    factor = f;
                }
            }
        }

        // A label line is followed by one or more lines of numbers.
        var values = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
        if (installation.TryOpenDataFile("MODATYP.DAT", out var stream) && stream is not null)
        {
            using (stream)
            using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
            {
                List<long>? current = null;
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    var text = line.Trim();
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    if (long.TryParse(tokens[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    {
                        foreach (var token in tokens)
                        {
                            if (long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
                            {
                                current?.Add(number);
                            }
                        }
                    }
                    else
                    {
                        current = [];
                        values.TryAdd(text.Trim('_', ' '), current);
                    }
                }
            }
        }

        var d = new EconomyParameters();
        List<long> List(string prefix) =>
            values.FirstOrDefault(v => v.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Value ?? [];
        long Money(string key, long fallback) => List(key) is [var v, ..] ? v * factor : fallback / 10 * factor;
        int Plain(string key, int fallback) => List(key) is [var v, ..] ? (int)v : fallback;
        IReadOnlyList<int> Table(string prefix, int length, IReadOnlyList<int> fallback) =>
            List(prefix) is var v && v.Count == length ? v.Select(n => (int)n).ToArray() : fallback;
        return new EconomyParameters
        {
            CurrencyFactor = factor,
            RenovationCostPercent = Plain("Renovierungskosten", d.RenovationCostPercent),
            AdvertisingCostFactor = Plain("Werbungskosten", d.AdvertisingCostFactor),
            LoanStep = Money("Kreditgroesse", d.LoanStep),
            MaxDebt = Money("MaxSchulden", d.MaxDebt),
            InterestPercentPerYear = Plain("Zinssatz in Prozent im Jahr", d.InterestPercentPerYear),
            RaiseWaterToLandCost = Money("LandausWasserhebekosten", d.RaiseWaterToLandCost),
            RaiseLandCost = Money("Landhebekosten", d.RaiseLandCost),
            SinkLandToWaterCost = Money("LandinWassersenkkosten", d.SinkLandToWaterCost),
            SinkLandCost = Money("Landsenkkosten", d.SinkLandCost),
            RoadDemolishCost = Money("Strassenabrisskosten", d.RoadDemolishCost),
            RoadCost = Money("Strassenbaukosten", d.RoadCost),
            PalmDemolishCost = Money("Palmenabrisskosten", d.PalmDemolishCost),
            FoundationCost = Money("Fundamentbaukosten", d.FoundationCost),
            LivingCostPerMonth = Money("Lebenshaltungskosten im Monat", d.LivingCostPerMonth),
            GuestMix = Table("Klassenmischung :", 100, d.GuestMix),
            GuestMixDivisor = Math.Max(1, Plain("Klassenmischungdivisor", d.GuestMixDivisor)),
            DecayProbabilityPercent = Table("Verfallwahrscheinlichkeit", 3, d.DecayProbabilityPercent),
        };
    }
}
