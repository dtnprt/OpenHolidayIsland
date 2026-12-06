using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.World;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Tests;

/// <summary>
/// The scenarios of both discs. Those that need the expansion look for an extended installation
/// (data/cd-ext) and pass without doing anything if there is none.
/// </summary>
public sealed class ExpansionTests
{
    private static string? Install()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd-ext");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static GameState Start(string root, string file)
    {
        var installation = GameDataInstallation.Open(root);
        var scenario = installation.EnumerateScenarios()
            .Single(s => Path.GetFileNameWithoutExtension(s).Equals(file, StringComparison.OrdinalIgnoreCase));
        var session = GameSession.Start(root, scenario);
        return new GameState(session, GameRules.Load(installation, GraphicsTables.Load(session.Installation), session.BuildingCatalog));
    }

    private static int Offered(GameState state) =>
        Enumerable.Range(0, state.Rules.Menu.Count).Sum(c => state.BuildMenuTypes(c).Count);

    [Fact]
    public void Scenarios_name_their_texts_and_events_like_the_executable()
    {
        Assert.Equal(12, ScenarioDefinition.All.Count);
        Assert.Equal("EREIGN6.DAT", EventDefinition.FileFor("SZENARIO/oeko.his"));
        Assert.Equal("EREIGN7.DAT", EventDefinition.FileFor("UPGRADE\\WELTWUND.HIS"));
        Assert.Equal("EREIGN12.DAT", EventDefinition.FileFor("UPGRADE/CHALLENG.HIS"));
        Assert.Equal("EREIGNIS.DAT", EventDefinition.FileFor("MAPS/TUTORIAL.MAP"));
        Assert.Equal(13, ScenarioDefinition.Find("WELTWUND.HIS")!.TextLine);
        Assert.Equal(23, ScenarioDefinition.Find("CHALLENG.HIS")!.TextLine);
    }

    [Fact]
    public void Every_scenario_has_its_film()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var files = GameDataInstallation.Open(root).Files;
        foreach (var film in ScenarioDefinition.All.Select(d => d.WinningFilm).Append(ScenarioDefinition.StandardFilm).Append(ScenarioDefinition.LostFilm))
        {
            Assert.True(files.TryOpenRead("FILMHI/" + film, out var stream), film);
            stream!.Dispose();
        }
    }

    [Theory]
    [InlineData("GELD", "Money-Maker", 1, 82)]
    [InlineData("URLAUBER", null, 3, 52)]
    [InlineData("KOENIG", null, 7, 52)]
    [InlineData("LUXUS", null, 2, 82)]
    [InlineData("SURFER", null, 3, 52)]
    [InlineData("OEKO", null, 0, 82)]
    [InlineData("WELTWUND", "Nordfriesland", 4, 82)]
    [InlineData("CAMPER", "Campers Dream", 3, 52)]
    [InlineData("BBONLY", "B & B only", 7, 52)]
    [InlineData("PRWUNDER", "PR-Wunder", 4, 82)]
    [InlineData("HURRYUP", "Hurry Up", 0, 82)]
    [InlineData("CHALLENG", "Challenge", 5, 81)]
    public void Every_scenario_starts_with_its_own_menu_and_opponents(string file, string? title, int opponents, int rows)
    {
        if (Install() is not { } root)
        {
            return;
        }

        var state = Start(root, file);

        if (title is not null)
        {
            Assert.StartsWith(title, state.Goal.Title, StringComparison.OrdinalIgnoreCase);
        }

        Assert.NotEmpty(state.Goal.Description);
        Assert.Equal(opponents, state.Opponents.Count);
        var menu = state.Session.Scenario.State!.BuildMenu!;
        Assert.Equal(rows, menu.Sum(c => c.Count));
        var struck = state.Goal.Scenario!.Struck;
        Assert.DoesNotContain(Enumerable.Range(0, menu.Count).SelectMany(state.BuildMenuTypes), struck.Contains);
        Assert.True(Offered(state) > 20);
        Assert.NotEmpty(state.Events);

        for (var day = 0; day < 400; day++)
        {
            state.AdvanceDay();
        }

        Assert.Equal(GoalStatus.Open, state.GoalStatus);
    }

    [Fact]
    public void Bed_and_breakfast_only_has_no_hotels()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var state = Start(root, "BBONLY");
        Assert.Empty(state.BuildMenuTypes((int)BuildingCategory.Hotel));
        Assert.NotEmpty(state.BuildMenuTypes((int)BuildingCategory.House));
        var hotels = state.EnumerateBuildings().Count(b => b.Info.Category == BuildingCategory.Hotel);
        for (var day = 0; day < 720; day++)
        {
            state.AdvanceDay();
        }

        Assert.True(state.EnumerateBuildings().Count(b => b.Info.Category == BuildingCategory.Hotel) <= hotels);
    }

    [Theory]
    [InlineData("WELTWUND", 4)]
    [InlineData("CHALLENG", 5)]
    public void Island_goals_start_with_the_stored_number_of_islands(string file, int islands)
    {
        if (Install() is not { } root)
        {
            return;
        }

        var heights = Start(root, file).Session.RuntimeGrids[0];
        Assert.Equal(islands, OpenHolidayIsland.Core.World.IslandMap.Compute(heights).Areas.Count(a => a >= 42));
    }

    [Fact]
    public void A_wonder_leaves_the_menu_once_the_player_has_built_it()
    {
        if (Install() is not { } root)
        {
            return;
        }

        const int EasterIsland = 29;
        var state = Reload(root, Start(root, "PRWUNDER"), d => d.Money = 1_000_000_000);
        var category = (int)state.Rules.Get(EasterIsland)!.Category;
        Assert.Contains(EasterIsland, state.BuildMenuTypes(category));
        var spot = (from row in Enumerable.Range(1, 249)
                    from col in Enumerable.Range(1, 249)
                    where state.CanBuild(EasterIsland, row, col) == BuildResult.Ok
                    select (row, col)).First();

        Assert.Equal(BuildResult.Ok, state.Build(EasterIsland, spot.row, spot.col));

        foreach (var game in new[] { state, Reload(root, state, _ => { }) })
        {
            Assert.DoesNotContain(EasterIsland, game.BuildMenuTypes(category));
            Assert.Equal(BuildResult.UnknownType, game.CanBuild(EasterIsland, 100, 100));
        }
    }

    [Fact]
    public void The_end_of_a_game_is_told_with_the_sentences_of_SCHLUSS_TXT()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var ui = new GameUi(root, Path.Combine(Path.GetTempPath(), "openholidayisland-tests", Guid.NewGuid().ToString("N")));
        var north = Start(root, "WELTWUND").Goal;
        var money = Start(root, "GELD").Goal;
        Assert.EndsWith("vereinigt.", ui.GoalMessage(north, true), StringComparison.Ordinal);
        Assert.NotEqual(ui.GoalMessage(north, false), ui.GoalMessage(money, false));
        Assert.Contains("DM", ui.GoalMessage(money, false), StringComparison.Ordinal);
    }

    private static GameState Reload(string root, GameState state, Action<SaveData> change)
    {
        using var stream = new MemoryStream();
        state.Save(stream);
        stream.Position = 0;
        var data = SaveData.Read(stream);
        change(data);
        var session = GameSession.Start(root, data.Scenario);
        return GameState.Load(session, GameRules.Load(session.Installation, GraphicsTables.Load(session.Installation), session.BuildingCatalog), data);
    }
}
