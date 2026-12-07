using System.IO.Compression;
using System.Text.Json;
using OpenHolidayIsland.Core.World;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Contents of an OpenHolidayIsland save file (gzip-compressed JSON; not the original format).</summary>
public sealed class SaveData
{
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>A small picture of the island for the list of saves: RGB bytes, <see cref="PreviewWidth"/> wide.</summary>
    public byte[]? Preview { get; set; }

    public int PreviewWidth { get; set; }

    public string Scenario { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    public long Money { get; set; }

    public long Loan { get; set; }

    public int Reputation { get; set; }

    public int Guests { get; set; }

    public int Advertising { get; set; }

    public int Renovation { get; set; }

    public bool Insured { get; set; }

    public Difficulty Difficulty { get; set; }

    public long MaxDebt { get; set; }

    /// <summary>Reputation of all owners (version 2).</summary>
    public int[]? Reputations { get; set; }

    public int GreenQuality { get; set; } = 50;

    /// <summary>Dead palms the green counters still hold, as row, column and count.</summary>
    public List<int[]>? GreenDrift { get; set; }

    /// <summary>How far the built counters of a loaded original save were off the map, as row, column and count.</summary>
    public List<int[]>? BuiltDrift { get; set; }

    public long LastMonthResult { get; set; }

    public GoalStatus GoalStatus { get; set; }

    public long[] CurrentYear { get; set; } = [];

    public long[] LastYear { get; set; } = [];

    public List<HistoryPoint> History { get; set; } = [];

    public List<Construction> Constructions { get; set; } = [];

    public List<SavedBuilding> Buildings { get; set; } = [];

    public List<byte[]> Grids { get; set; } = [];

    /// <summary>Location quality map (absent in older saves).</summary>
    public byte[]? Location { get; set; }

    public List<ScheduledEvent> Schedule { get; set; } = [];

    /// <summary>The view the map was seen in, 0..3.</summary>
    public int View { get; set; }

    /// <summary>Bookings still due in the month the scenario started in (absent in older saves).</summary>
    public FirstMonth? FirstMonth { get; set; }

    public List<int> Unlocked { get; set; } = [];

    /// <summary>Once-only buildings the player has built.</summary>
    public List<int> Spent { get; set; } = [];

    public List<int> Wonders { get; set; } = [];

    public List<Contest> Contests { get; set; } = [];

    public List<SabotageAct> Sabotage { get; set; } = [];

    public bool Catastrophes { get; set; }

    public int WorthCheers { get; set; }

    /// <summary>The computer players (absent in older saves).</summary>
    public List<Opponent>? Opponents { get; set; }

    public long OpponentTurn { get; set; }

    public int NextGuestCheer { get; set; }

    /// <summary>What the list of saves shows, without the map (see <see cref="SaveSummary"/>).</summary>
    public static SaveSummary ReadSummary(Stream source)
    {
        using var zip = new GZipStream(source, CompressionMode.Decompress, leaveOpen: true);
        return JsonSerializer.Deserialize<SaveSummary>(zip) ?? throw new InvalidDataException("Empty save file.");
    }

    public static SaveData Read(Stream source)
    {
        using var zip = new GZipStream(source, CompressionMode.Decompress, leaveOpen: true);
        var data = JsonSerializer.Deserialize<SaveData>(zip) ?? throw new InvalidDataException("Empty save file.");
        return data.Version is 1 or CurrentVersion
            ? data
            : throw new InvalidDataException($"Unsupported save version {data.Version}.");
    }
}

/// <summary>The few values of a save the list shows (the rest of the file is skipped).</summary>
public sealed class SaveSummary
{
    public string Scenario { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    public long Money { get; set; }

    public long Loan { get; set; }

    public int Guests { get; set; }

    public byte[]? Preview { get; set; }

    public int PreviewWidth { get; set; }
}

/// <summary>
/// A building in a save file. Version 1 stored the condition in percent and the price as shown on screen;
/// version 2 stores the values of <see cref="PlacedBuilding"/>.
/// </summary>
public sealed record SavedBuilding(
    int Row, int Col, int Condition, int Utilisation, double Price, long Income, long Cost)
{
    public int Wear { get; init; }

    public long Charge { get; init; }

    public int Stars { get; init; }

    public int Satisfaction { get; init; }

    public int PriceClass { get; init; }

    public int Visitors { get; init; }

    public int Demand { get; init; }
}

public sealed partial class GameState
{
    /// <summary>Writes the game; <paramref name="preview"/> is a small picture for the list of saves.</summary>
    public void Save(Stream target, RgbaImage? preview = null)
    {
        var data = new SaveData
        {
            Preview = preview is null ? null : Rgb(preview),
            PreviewWidth = preview?.Width ?? 0,
            Scenario = _session.ScenarioPath,
            Date = Date,
            Money = Money,
            Loan = Loan,
            Reputation = Reputation,
            Guests = Guests,
            Advertising = AdvertisingLevel,
            Renovation = RenovationLevel,
            Insured = Insured,
            FirstMonth = _firstMonth,
            View = View,
            Difficulty = Difficulty,
            MaxDebt = MaxDebt,
            Reputations = _reputation,
            GreenQuality = _greenQuality,
            GreenDrift = [.. _greenDrift.Select(d => new[] { d.Key.Row, d.Key.Col, d.Value })],
            BuiltDrift = [.. _builtDrift.Select(d => new[] { d.Key.Row, d.Key.Col, d.Value })],
            LastMonthResult = _lastMonthResult,
            GoalStatus = GoalStatus,
            CurrentYear = CurrentYear.Values,
            LastYear = LastYear.Values,
            History = _history,
            Constructions = _constructions,
            Buildings = _buildings.Values
                .Select(b => new SavedBuilding(b.Row, b.Col, b.Condition, b.Utilisation, b.Price, b.LastIncome, b.LastCost)
                {
                    Wear = b.Wear,
                    Charge = b.Charge,
                    Stars = b.CurrentStars,
                    Satisfaction = b.Satisfaction,
                    PriceClass = b.PriceClass,
                    Visitors = b.Visitors,
                    Demand = b.Demand,
                })
                .ToList(),
            Grids = _session.RuntimeGrids.Select(g => g.Storage.ToArray()).ToList(),
            Location = Location.Values.ToArray(),
            Schedule = _schedule,
            Unlocked = _unlocked,
            Spent = _spent,
            Wonders = _wonders,
            Opponents = _opponents,
            OpponentTurn = _opponentTurn,
            WorthCheers = _worthCheers,
            Contests = _contests,
            Sabotage = _sabotage,
            Catastrophes = CatastrophesEnabled,
            NextGuestCheer = _nextGuestCheer,
        };
        using var zip = new GZipStream(target, CompressionLevel.Optimal, leaveOpen: true);
        JsonSerializer.Serialize(zip, data);
    }

    private static byte[] Rgb(RgbaImage image)
    {
        var rgb = new byte[image.Width * image.Height * 3];
        for (int i = 0, o = 0; o < rgb.Length; i += 4, o += 3)
        {
            (rgb[o], rgb[o + 1], rgb[o + 2]) = (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2]);
        }

        return rgb;
    }

    /// <summary>Restores a saved game onto a freshly loaded session of <see cref="SaveData.Scenario"/>.</summary>
    public static GameState Load(GameSession session, GameRules rules, SaveData data)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(data);
        if (data.Grids.Count != session.RuntimeGrids.Count ||
            data.Grids.Any(g => g.Length != LegacyMapGrid.StorageCellCount) ||
            data.CurrentYear.Length != Ledger.Size || data.LastYear.Length != Ledger.Size)
        {
            throw new InvalidDataException("Save file does not match the map format.");
        }

        for (var i = 0; i < data.Grids.Count; i++)
        {
            session.RuntimeGrids[i].CopyFrom(data.Grids[i]);
        }

        if (data.Location is { Length: LocationMap.Size })
        {
            session.Location.CopyFrom(data.Location);
        }

        var state = new GameState(session, rules)
        {
            Date = data.Date,
            Money = data.Money,
            Loan = data.Loan,
            Reputation = data.Reputation,
            Guests = data.Guests,
            Insured = data.Insured,
            GoalStatus = data.GoalStatus,
            CurrentYear = new Ledger { Values = data.CurrentYear },
            LastYear = new Ledger { Values = data.LastYear },
        };
        state._firstMonth = data.FirstMonth;
        state.View = data.View & 3;
        state.SetAdvertising(data.Advertising);
        state.SetRenovation(data.Renovation);
        if (data.Opponents is { } opponents)
        {
            state._opponents.Clear();
            state._opponents.AddRange(opponents);
            state._opponentTurn = data.OpponentTurn;
        }

        if (data.Version > 1)
        {
            state.Difficulty = data.Difficulty;
            state.MaxDebt = data.MaxDebt;
            state._greenQuality = data.GreenQuality;
            state._lastMonthResult = data.LastMonthResult;
            Restore(state._greenDrift, data.GreenDrift);
            Restore(state._builtDrift, data.BuiltDrift);

            if (data.Reputations is { Length: Players })
            {
                data.Reputations.CopyTo(state._reputation, 0);
            }
        }
        state._history.Clear();
        state._history.AddRange(data.History);
        state._constructions.AddRange(data.Constructions);
        state._schedule.Clear();
        state._schedule.AddRange(data.Schedule);
        state._unlocked.AddRange(data.Unlocked);
        state._spent.AddRange(data.Spent);
        state._wonders.AddRange(data.Wonders);
        state._worthCheers = data.WorthCheers;
        state._contests.AddRange(data.Contests);
        state._sabotage.AddRange(data.Sabotage);
        state.CatastrophesEnabled = data.Catastrophes;
        state._nextGuestCheer = data.NextGuestCheer > 0 ? data.NextGuestCheer : state._nextGuestCheer;
        foreach (var saved in data.Buildings)
        {
            if (state._buildings.TryGetValue((saved.Row, saved.Col), out var b))
            {
                b.Utilisation = saved.Utilisation;
                b.LastIncome = saved.Income;
                b.LastCost = saved.Cost;
                if (data.Version > 1)
                {
                    b.Wear = saved.Wear;
                    b.Charge = saved.Charge;
                    b.CurrentStars = saved.Stars;
                    b.Satisfaction = saved.Satisfaction;
                    b.PriceClass = saved.PriceClass;
                    b.Visitors = saved.Visitors;
                    b.Demand = saved.Demand;
                }
                else
                {
                    b.Wear = saved.Condition * PlacedBuilding.MaxWear / 100;
                    b.Charge = (long)Math.Round(b.Info.IsLodging
                        ? saved.Price * 4 / b.CurrencyFactor
                        : saved.Price * 10 * Math.Max(1, b.Info.Capacity) * 30 / 100);
                    state.Appraise(b);
                }
            }
        }

        return state;
    }

    private static void Restore(Dictionary<(int Row, int Col), int> drift, List<int[]>? cells)
    {
        drift.Clear();
        foreach (var cell in cells ?? [])
        {
            if (cell is [var row, var col, var count])
            {
                drift[(row, col)] = count;
            }
        }
    }
}
