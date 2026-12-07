using System.Globalization;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>The final account at the end of a game: the points and the entry in the high score table.</summary>
public sealed record GameEnd(bool Won, int Points, long Worth, long Guests, bool Entered, int Place);

public sealed partial class GameUi
{
    // gewonn.mid and pleite.mid, next to the closing films in the data segment (1070:1358)
    private const string EndLoopMusic = "ENDELOOP.MID";
    private const string EndFilm = "ABEnde.avi";

    private string _endMusic = string.Empty;

    private readonly HighscoreTable?[] _highscores = new HighscoreTable?[2];

    /// <summary>The result of the game that has just ended; null while it is running.</summary>
    public GameEnd? End { get; private set; }

    /// <summary>The expansion's table exists with a base game that has the file (HIGHSCO2).</summary>
    public bool HasExpansionHighscores => Installation.Files.FileExists($"{Installation.RootPrefix}{GameDataInstallation.UpgradeDirectory}/HIGHSCO2.WAV");

    /// <summary>The table of the base game (HIGHSCOR) or of the expansion (HIGHSCO2); kept in the save folder.</summary>
    public HighscoreTable Highscores(bool expansion) =>
        _highscores[expansion ? 1 : 0] ??= HighscoreTable.Load(HighscoreFile(expansion));

    private string HighscoreFile(bool expansion) => Path.Combine(SaveDirectory, expansion ? "highsco2.dat" : "highscor.dat");

    /// <summary>
    /// The place of a goal in the tables: the standard game is goal 0 of the base table, scenarios 1 to 6 are its goals
    /// 1 to 6 and the expansion's scenarios 8 to 13 are goals 1 to 6 of the second table (1008:0297, 1040:1BDF). The
    /// tutorial (7) has none.
    /// </summary>
    public static (bool Expansion, int Goal)? HighscoreSlot(ScenarioDefinition? scenario) => scenario?.Number switch
    {
        null or 0 => (false, 0),
        >= 1 and <= 6 => (false, scenario.Number),
        >= 8 and <= 13 => (true, scenario.Number - 7),
        _ => null,
    };

    /// <summary>Opens the table of the running game (or the base game's).</summary>
    public void ShowHighscores()
    {
        var slot = State is { } state ? HighscoreSlot(state.Goal.Scenario) : null;
        Open(() => new HighscoreWindow(this)).Show(slot?.Expansion ?? false, slot?.Goal ?? 0);
    }

    // 1008:0512: a won game enters the table with the name, the date, the points and the worth.
    private GameEnd RecordEnd(GameState state, bool won)
    {
        var guests = state.History.TakeLast(12).Sum(h => (long)h.Guests);
        var points = won ? state.Score : 0;
        var entered = false;
        var place = -1;
        if (won && HighscoreSlot(state.Goal.Scenario) is { } slot)
        {
            var table = Highscores(slot.Expansion);
            var date = DateTime.Now.ToString("d.M.yy", CultureInfo.InvariantCulture);
            place = table.Add(slot.Goal, new HighscoreEntry(PlayerName, date, points, Number(state.TotalWorth)));
            entered = place >= 0;
            if (entered)
            {
                try
                {
                    table.Save(HighscoreFile(slot.Expansion));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    ShowMessage($"High-Score nicht gespeichert: {ex.Message}");
                }
            }
        }

        return End = new GameEnd(won, points, state.TotalWorth, guests, entered, place);
    }

    /// <summary>Ends the running game as won or lost, as the check of the goal does in January (for tests and tools).</summary>
    public void ShowEndOfGame(bool won)
    {
        if (State is { } state)
        {
            ShowEnd(state, won);
        }
    }

    /// <summary>The "Schluss" form (1068): the result, the points and the way to the table.</summary>
    private void ShowEnd(GameState state, bool won)
    {
        var end = RecordEnd(state, won);
        _endMusic = won ? "GEWONN.MID" : "PLEITE.MID";
        Open(() => new FinalWindow(this)).Show(state.Goal.Title, GoalMessage(state.Goal, won), end);
    }

    /// <summary>Opens the auction of a wonder at once (for the headless checks of the tools).</summary>
    public void ShowDebugAuction(int group)
    {
        if (State is { } state && state.DebugOpenAuction(group) && state.PendingAuction is { } auction)
        {
            Open(() => new AuctionWindow(this)).Show(auction);
        }
    }
}
