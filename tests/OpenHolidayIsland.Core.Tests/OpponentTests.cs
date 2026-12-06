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
            .First(i => i is { Rows: 1, Cols: 1, Ground: 2, IsScenery: false, HarborDirection: < 0, Price: > 0 })!;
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
}
