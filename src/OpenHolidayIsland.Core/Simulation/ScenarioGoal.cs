using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

public enum GoalKind
{
    None,
    Money,
    Guests,
    Surfers,
    LuxuryGuests,
    GreenIsland,
    Opponents,
    UnitedIsland,
    Campers,
    Survive,
    Wonders,
    Challenge,
}

public enum GoalStatus
{
    Open,
    Won,
    Lost,
}

/// <summary>
/// One of the scenarios the executable knows. <paramref name="Number"/> is the original's (DS:006E): 0 is the
/// standard game, 7 the tutorial, 8..13 came with the expansion. <paramref name="EndYear"/> is the January in which
/// the time is up (for <see cref="GoalKind.Survive"/>: in which the game is won).
/// </summary>
public sealed record ScenarioDefinition(string File, int Number, GoalKind Kind, long Target, int EndYear, int Opponents, string WinningFilm)
{
    /// <summary>The films at the end of the standard game and of a lost game (1070:1358 of the expansion).</summary>
    public const string StandardFilm = "ABrente.avi";

    public const string LostFilm = "ABPleite.avi";

    private const int FirstExpansionNumber = 8;

    // Never on offer in the scenarios that strike them (1000:21A0, expansion 1010:0201 and 01D5).
    private static readonly int[] Showpieces = [111, 113, 121, 126, 37, 60, 30, 29, 125, 35, 108, 110];
    private static readonly int[] Stadiums = [111, 113, 121];

    /// <summary>The scenarios in the order of SZENARIO.TXT (1010:16D0 files, 1010:1984 events and opponents).</summary>
    public static IReadOnlyList<ScenarioDefinition> All { get; } =
    [
        new("GELD", 1, GoalKind.Money, 500_000_000, 2017, 1, "ABgeld.avi") { Struck = Showpieces },
        new("URLAUBER", 2, GoalKind.Guests, 10_000, 2017, 3, "ABleute.avi"),
        new("KOENIG", 3, GoalKind.Opponents, 0, 2017, 7, "ABking.avi"),
        new("LUXUS", 4, GoalKind.LuxuryGuests, 4_000, 2027, 2, "ABluxus.avi") { Struck = Showpieces },
        new("SURFER", 5, GoalKind.Surfers, 4_000, 2007, 3, "ABsurfer.avi"),
        new("OEKO", 6, GoalKind.GreenIsland, 1_000, 2017, 0, "ABoeko.avi") { Struck = Showpieces },
        new("WELTWUND", 8, GoalKind.UnitedIsland, 1, 2016, 4, "ABFries.avi") { Struck = Showpieces },
        new("CAMPER", 9, GoalKind.Campers, 5_000, 2011, 3, "ABCamper.avi"),
        new("BBONLY", 10, GoalKind.Survive, 0, 2021, 7, "ABBBonly.avi") { NoHotels = true },
        new("PRWUNDER", 11, GoalKind.Wonders, 9, 2026, 4, "ABPRWund.avi") { Struck = Stadiums },
        new("HURRYUP", 12, GoalKind.Survive, 0, 2001, 0, "ABHurry.avi") { Struck = Showpieces },
        new("CHALLENG", 13, GoalKind.Challenge, 0, 2026, 5, "ABChalle.avi") { Struck = Showpieces },
    ];

    public IReadOnlyList<int> Struck { get; init; } = [];

    /// <summary>"B &amp; B only": nobody builds hotels.</summary>
    public bool NoHotels { get; init; }

    public bool IsExpansion => Number >= FirstExpansionNumber;

    /// <summary>Line of the title in SZENARIO.TXT; the description follows it. Line 12 is the standard game.</summary>
    public int TextLine => IsExpansion ? 13 + (2 * (Number - FirstExpansionNumber)) : 2 * (Number - 1);

    /// <summary>EREIGN1.DAT .. EREIGN12.DAT; the expansion's lists skip the tutorial.</summary>
    public string EventFile => $"EREIGN{(IsExpansion ? Number - 1 : Number)}.DAT";

    public static ScenarioDefinition? Find(string scenarioPath)
    {
        ArgumentNullException.ThrowIfNull(scenarioPath);
        var name = Path.GetFileNameWithoutExtension(scenarioPath.Replace('\\', '/'));
        return All.FirstOrDefault(d => d.File.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>The aim of a game, with its texts from TEXTE/SZENARIO.TXT.</summary>
public sealed record ScenarioGoal(GoalKind Kind, string Title, string Description, long Target, int EndYear)
{
    /// <summary>The standard game ends in this year (1008:056D).</summary>
    private const int LastStandardYear = 2056;

    public static ScenarioGoal Standard { get; } = new(GoalKind.None, "Standardspiel", string.Empty, 0, LastStandardYear);

    /// <summary>Null for the standard game and unknown maps.</summary>
    public ScenarioDefinition? Scenario { get; init; }

    /// <summary>Number of computer players of the scenario (1010:1984).</summary>
    public int Opponents => Scenario?.Opponents ?? 0;

    /// <summary>
    /// The goal of a file. A saved game is not named after its scenario, so <paramref name="number"/> (the
    /// file's <c>DS:006E</c>) decides when the name is unknown.
    /// </summary>
    public static ScenarioGoal For(GameDataInstallation installation, string scenarioPath, int number = 0)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var definition = ScenarioDefinition.Find(scenarioPath)
            ?? (number > 0 ? ScenarioDefinition.All.FirstOrDefault(d => d.Number == number) : null);
        if (definition is not { } d)
        {
            return Standard with { Title = Path.GetFileNameWithoutExtension(scenarioPath.Replace('\\', '/')) };
        }

        var texts = installation.ReadTextLines("SZENARIO.TXT");
        var known = texts is not null && texts.Count > d.TextLine + 1 && texts[d.TextLine].Trim().Length > 0;
        return new ScenarioGoal(
            d.Kind,
            known ? texts![d.TextLine].Trim() : d.File,
            known ? texts![d.TextLine + 1].Trim() : string.Empty,
            d.Target,
            d.EndYear)
        {
            Scenario = d,
        };
    }
}
