using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class OpponentTests
{
    private static BuildingInfo Info(int type, int kind) => new(type, "x", 1, 1, 1, 0, 10, 100, 10, 20, kind);

    [Fact]
    public void Build_table_rows_select_by_kind_or_type()
    {
        var rows = OpponentRules.Read(new StringReader("-1  9 10 -1 -1 -1 -1\n-1 -1 -1 32 32 32 32\nKommentar\n"));

        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].Allows(Info(100, 10)));
        Assert.False(rows[0].Allows(Info(0, 0)));
        Assert.True(rows[1].Allows(Info(32, 11)));
        Assert.False(rows[1].Allows(Info(33, 11)));
    }

    private static string? Install()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd");
            if (Directory.Exists(candidate))
            {
                return Environment.GetEnvironmentVariable("OPENHOLIDAYISLAND_DATA") is { Length: > 0 } path ? path : candidate;
            }
        }

        return Environment.GetEnvironmentVariable("OPENHOLIDAYISLAND_DATA");
    }

    private static (GameSession Session, GameRules Rules) Load(string root, string name)
    {
        var scenario = GameDataInstallation.Open(root).EnumerateScenarios()
            .Single(s => s.Contains(name, StringComparison.OrdinalIgnoreCase));
        var session = GameSession.Start(root, scenario);
        var tables = GraphicsTables.Load(session.Installation);
        return (session, GameRules.Load(session.Installation, tables, session.BuildingCatalog));
    }

    [Theory]
    [InlineData("GELD", 1)]
    [InlineData("URLAUBER", 3)]
    [InlineData("KOENIG", 7)]
    [InlineData("OEKO", 0)]
    public void Scenarios_bring_their_number_of_computer_players(string name, int expected)
    {
        if (Install() is not { } root)
        {
            return;
        }

        var (session, rules) = Load(root, name);

        Assert.Equal(expected, new GameState(session, rules).Opponents.Count);
    }

    [Fact]
    public void Computer_players_build_and_pay_without_touching_the_players_land()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var (session, rules) = Load(root, "KOENIG");
        var state = new GameState(session, rules);
        var before = state.EnumerateBuildings();
        var own = before.Where(b => b.Owner == GameState.PlayerOwner).Select(b => (b.Row, b.Col, b.Type)).ToList();
        var theirs = before.Count(b => b.Owner > GameState.PlayerOwner);
        var money = state.Opponents.Sum(o => o.Money - o.Loan);

        for (var day = 0; day < 720; day++)
        {
            state.AdvanceDay();
        }

        var after = state.EnumerateBuildings();
        Assert.True(after.Count(b => b.Owner > GameState.PlayerOwner) > theirs + 20, $"{theirs} -> {after.Count(b => b.Owner > 1)}");
        Assert.Equal(own, after.Where(b => b.Owner == GameState.PlayerOwner).Select(b => (b.Row, b.Col, b.Type)));
        Assert.NotEqual(money, state.Opponents.Sum(o => o.Money - o.Loan));

        using var saved = new MemoryStream();
        state.Save(saved);
        saved.Position = 0;
        var loaded = GameState.Load(Load(root, "KOENIG").Session, rules, SaveData.Read(saved));
        Assert.Equal(state.Opponents, loaded.Opponents);
    }

    [Fact]
    public void A_computer_player_levels_a_sloping_site_before_it_builds()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var (session, rules) = Load(root, "GELD");
        var state = new GameState(session, rules);
        var info = Enumerable.Range(0, 108).Select(rules.Get)
            .First(i => i is { Rows: 1, Cols: 1, Ground: 2, IsScenery: false, HarborDirection: < 0, Price: > 0, Slope: not (1 or 2) })!;
        var grids = session.RuntimeGrids;
        bool Clear(int row, int col)
        {
            for (var r = row - 3; r <= row + 3; r++)
            {
                for (var c = col - 3; c <= col + 3; c++)
                {
                    if (grids[2].GetValue(r, c) is not (0xff or GameRules.PalmType) || state.IsRoad(r, c) || grids[5].GetValue(r, c) != 0)
                    {
                        return false;
                    }
                }
            }

            var corners = new[] { grids[0].GetValue(row - 1, col - 1), grids[0].GetValue(row - 1, col), grids[0].GetValue(row, col - 1), grids[0].GetValue(row, col) };
            return corners.Min() >= 1 && (corners.Min() + corners.Max()) / 2 is > 0 and < 10;
        }

        var site = Enumerable.Range(10, 230).SelectMany(r => Enumerable.Range(10, 230).Select(c => (Row: r, Col: c)))
            .First(p => state.CanBuild(info.Type, p.Row, p.Col) == BuildResult.NotFlat && Clear(p.Row, p.Col));

        using var saved = new MemoryStream();
        state.Save(saved);
        saved.Position = 0;
        var data = SaveData.Read(saved);
        var opponent = data.Opponents![0];
        opponent.Strategy = OpponentStrategy.Build;
        opponent.Step = OpponentStep.Build;
        opponent.Type = info.Type;
        opponent.Position = new MapPoint(site.Row, site.Col);
        opponent.BuildTries = 0;
        var (again, _) = Load(root, "GELD");
        var loaded = GameState.Load(again, rules, data);
        loaded.Tuning.OpponentStepsPerDay = 1;
        for (var day = 0; day < 20 && again.RuntimeGrids[5].GetValue(site.Row, site.Col) == 0; day++)
        {
            loaded.AdvanceDay();
        }

        Assert.Equal(opponent.Owner, again.RuntimeGrids[5].GetValue(site.Row, site.Col));
        Assert.Equal(Terrain.FlatShape, again.RuntimeGrids[3].GetValue(site.Row, site.Col));
    }
    [Fact]
    public void A_computer_player_takes_a_free_site_on_any_ground_and_loses_the_turn_when_the_building_fails()
    {
        if (Install() is not { } root)
        {
            return;
        }

        // 10A8:0F67 only wants the cells free; the ground rule of the building then fails (error 0x11) and the
        // player looks for a road again. Most attempts of the original end like that.
        var (session, rules) = Load(root, "GELD");
        var probe = new GameState(session, rules);
        var info = Enumerable.Range(0, 108).Select(rules.Get)
            .First(i => i is { Rows: 1, Cols: 1, Ground: 0, IsScenery: false, HarborDirection: < 0, Price: > 0 })!;
        var grids = session.RuntimeGrids;
        bool Grass(int row, int col)
        {
            for (var r = row - 9; r <= row + 9; r++)
            {
                for (var c = col - 9; c <= col + 9; c++)
                {
                    if (grids[1].GetValue(r, c) != 1 || grids[2].GetValue(r, c) is not (0xff or GameRules.PalmType))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        var anchor = Enumerable.Range(20, 210).SelectMany(r => Enumerable.Range(20, 210).Select(c => new MapPoint(r, c)))
            .First(p => Grass(p.Row, p.Col));

        using var saved = new MemoryStream();
        probe.Save(saved);
        saved.Position = 0;
        var data = SaveData.Read(saved);
        var opponent = data.Opponents![0];
        opponent.Strategy = OpponentStrategy.Build;
        opponent.Step = OpponentStep.FindSite;
        opponent.Type = info.Type;
        opponent.Anchor = anchor;
        opponent.NewSettlement = true;
        var (again, _) = Load(root, "GELD");
        var loaded = GameState.Load(again, rules, data);
        loaded.Tuning.OpponentStepsPerDay = 1;
        var buildings = loaded.EnumerateBuildings().Count(b => b.Owner == opponent.Owner);

        Opponent Now()
        {
            using var stream = new MemoryStream();
            loaded.Save(stream);
            stream.Position = 0;
            return SaveData.Read(stream).Opponents![0];
        }

        loaded.AdvanceDay();
        var chosen = Now();
        Assert.Equal(OpponentStep.Build, chosen.Step);
        Assert.Equal(1, again.RuntimeGrids[1].GetValue(chosen.Position.Row, chosen.Position.Col));

        var money = loaded.Opponents[0].Money;
        loaded.AdvanceDay();
        Assert.Equal(OpponentStep.FindRoad, Now().Step);
        Assert.Equal(buildings, loaded.EnumerateBuildings().Count(b => b.Owner == opponent.Owner));
        Assert.Equal(money, loaded.Opponents[0].Money);
    }
    [Fact]
    public void A_game_saved_by_the_original_brings_the_working_memory_of_its_computer_players()
    {
        if (Install() is not { } root)
        {
            return;
        }

        // KOENIG.HIS is a saved game like any other: seven computer players, each in some step of its routine.
        var (session, rules) = Load(root, "KOENIG");
        var section = session.Scenario.State!.OpponentSection!;
        Assert.Equal([2, 3, 4, 5, 6, 7, 8], section.Players.Select(p => p.Owner));
        Assert.Equal(9, section.Players[0].Plan); // looking for its first island
        Assert.True(section.Players[1].FirstBuilding);
        Assert.Subset(section.BuildingTable.ToHashSet(), new HashSet<int> { 40, 41, 42, 43, 32, 33, 28 });
        Assert.All(section.Players, p => Assert.InRange(p.Point.Row, 0, 250));

        var state = new GameState(session, rules, resume: true);
        using var saved = new MemoryStream();
        state.Save(saved);
        saved.Position = 0;
        var data = SaveData.Read(saved);
        Assert.Equal(section.Turn + 1, data.OpponentTurn);
        Assert.Equal(OpponentStep.FindFirstIsland, data.Opponents![0].Step);
        Assert.Equal(OpponentStep.ChooseType, data.Opponents[1].Step);
        Assert.True(data.Opponents[1].NewSettlement);
        Assert.Equal(section.Players[3].RoadEnds.Count, data.Opponents[3].RoadEnds.Count);
    }

    [Fact]
    public void The_construction_sites_of_a_saved_game_are_read_with_building_cell_and_days_left()
    {
        if (Install() is not { } root)
        {
            return;
        }

        var path = Directory.EnumerateFiles(root, "KOENIG.HIS", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive }).First();
        var file = File.ReadAllBytes(path).ToList();

        // Behind the island, lodging and business lists comes the list of sites (13 bytes: -, x, y, days, type, class).
        var position = LegacyScenarioState.ListOffset;
        foreach (var size in new[] { 0x364, 0x2c, 0x1b })
        {
            position += 2 + (BitConverter.ToUInt16([.. file.GetRange(position, 2)]) * size);
        }

        Assert.Equal(0, BitConverter.ToUInt16([.. file.GetRange(position, 2)]));
        file[position] = 1;
        file.InsertRange(position + 2, [0, 120, 0, 77, 0, 19, 0, 42, 0, 0, 0, 0, 0]);

        var state = LegacyScenarioState.TryRead(file.ToArray())!;
        Assert.Equal([new LegacySiteState(42, 120, 77, 19)], state.Sites);
        Assert.Equal(7, state.OpponentSection!.Players.Count);
    }
    [Fact]
    public void A_saved_game_keeps_its_own_event_table_and_a_scenario_start_reads_the_event_file()
    {
        if (Install() is not { } root)
        {
            return;
        }

        // The table inside KOENIG.HIS differs from EREIGN2.DAT; the original replaces it only when a scenario starts.
        var (session, rules) = Load(root, "KOENIG");
        var rows = session.Scenario.State!.EventRows;
        Assert.Equal(41, rows.Count);
        Assert.Equal((4325, 4340, 6), (rows[21].From, rows[21].To, rows[21].Kind));
        Assert.Equal((5, 3), (rows[9].Kind, rows[10].Kind)); // the rows of a sale and a bankruptcy

        var resumed = new GameState(session, rules, resume: true);
        Assert.Equal(4325, resumed.Events[21].From);
        Assert.Equal("Neueshaus", resumed.Events[21].Name);

        var started = new GameState(Load(root, "KOENIG").Session, rules);
        Assert.Equal(3325, started.Events[21].From);
    }
}
