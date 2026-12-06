using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

/// <summary>
/// Writes save games for trying out the game flow by hand: "Test-Ablauf" (a rich player with a resort and the
/// next events arranged day by day) and "Test-Ziel" (Money-Maker a few days before it is won).
/// </summary>
internal static class TestSave
{
    private const long Rich = 150_000_000;

    public static void Write(string install, string directory)
    {
        Directory.CreateDirectory(directory);
        Flow(install, Path.Combine(directory, "Test-Ablauf.ohsave"));
        Goal(install, Path.Combine(directory, "Test-Ziel.ohsave"));
    }

    private static (GameSession Session, GameRules Rules) Open(string install, string scenario)
    {
        var session = GameSession.Start(install, scenario);
        return (session, GameRules.Load(session.Installation, GraphicsTables.Load(session.Installation), session.BuildingCatalog));
    }

    private static string Scenario(string install, string name) =>
        GameDataInstallation.Open(install).EnumerateScenarios()
            .Single(s => s.Contains(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Saves the game, lets <paramref name="change"/> edit the file and loads it again.</summary>
    private static GameState Edit(string install, GameState state, Action<SaveData> change)
    {
        using var stream = new MemoryStream();
        state.Save(stream);
        stream.Position = 0;
        var data = SaveData.Read(stream);
        change(data);
        var (session, rules) = Open(install, data.Scenario);
        return GameState.Load(session, rules, data);
    }

    private static void Days(GameState state, int days)
    {
        for (var i = 0; i < days; i++)
        {
            state.AdvanceDay();
        }
    }

    private static void Flow(string install, string path)
    {
        var scenario = Scenario(install, "KOENIG");
        var (session, rules) = Open(install, scenario);
        var state = new GameState(session, rules);
        state.AdvanceDay();
        state = Edit(install, state, d => d.Money = Rich * 2);

        var centre = MapOverview.FindDensestCell(state.Session);
        (BuildingCategory Category, int Count)[] resort =
        [
            (BuildingCategory.Airport, 2), (BuildingCategory.House, 6), (BuildingCategory.Hotel, 5),
            (BuildingCategory.Gastronomy, 4), (BuildingCategory.Shop, 3), (BuildingCategory.Sport, 3),
            (BuildingCategory.Attraction, 2), (BuildingCategory.Nature, 3), (BuildingCategory.Utility, 3),
        ];
        var built = 0;
        foreach (var (category, count) in resort)
        {
            var types = state.BuildMenuTypes((int)category);
            for (var i = 0; i < count && types.Count > 0; i++)
            {
                if (BuildNear(state, types[i % types.Count], centre))
                {
                    built++;
                }
            }
        }

        Days(state, 100); // construction, a few settlements and some work for the computer players
        BuildNear(state, state.BuildMenuTypes((int)BuildingCategory.Hotel)[^1], centre); // a site under construction

        var rival = state.EnumerateBuildings().Where(b => b.Owner > GameState.PlayerOwner && b.Info.IsLodging)
            .OrderBy(b => Math.Abs(b.Row - centre.Row) + Math.Abs(b.Col - centre.Col)).First();
        var loser = state.Opponents.Where(o => !o.Bankrupt && o.Owner != rival.Owner && o.Buildings > 0)
            .OrderByDescending(o => o.Buildings).First().Owner;
        var today = state.Date.DayNumber - new DateOnly(1996, 1, 1).DayNumber;
        state = Edit(install, state, d =>
        {
            d.Money = Rich;
            d.Catastrophes = true;
            d.Insured = true;
            d.Wonders.Add(29); // an Easter Island statue waiting to be placed
            d.Schedule.RemoveAll(s => s.Event < 0);
            d.Schedule.Add(new ScheduledEvent(today + 2, -1, 1)
            {
                Owner = rival.Owner,
                Row = rival.Row,
                Col = rival.Col,
                Cost = rival.Info.Price / 4,
            });
            var broke = d.Opponents!.Single(o => o.Owner == loser);
            broke.Money = -3 * d.MaxDebt;
            broke.CreditExhausted = true;
        });

        (EventKind Kind, int Group, int Day, string What)[] plan =
        [
            (EventKind.Contest, 8, 6, "Auktion Tennis-Open (Sieger darf das Tennisstadion bauen)"),
            (EventKind.Auction, 9, 10, "Ankündigung Stonehenge, Auktion 30 Tage später"),
            (EventKind.Contest, 85, 18, "Auktion Miss-Holiday-Wahl"),
            (EventKind.Contest, 7, 28, "Auktion Surf-WM"),
            (EventKind.Catastrophe, 5, 48, "Ölpest"),
            (EventKind.Catastrophe, 6, 70, "Erdbeben"),
            (EventKind.Catastrophe, 43, 90, "Sturmflut"),
        ];
        Console.WriteLine($"{path}");
        Console.WriteLine($"  Start {state.Date:dd.MM.yyyy}, {built} eigene Neubauten um Feld {centre.Row},{centre.Col}");
        Console.WriteLine($"  Tag   2: Verkauf eines Gebäudes von Besitzer {rival.Owner} bei {rival.Row},{rival.Col}");
        Console.WriteLine($"  nächste Monatsabrechnung: Besitzer {loser} geht pleite, 5 Tage später Auktion der Konkursmasse");
        foreach (var (kind, group, day, what) in plan)
        {
            var index = state.Events.ToList().FindIndex(e => e.Kind == kind && e.MessageBefore == group);
            if (index >= 0)
            {
                state.Arrange(index, day);
                Console.WriteLine($"  Tag {day,3}: {what}");
            }
            else
            {
                Console.WriteLine($"  fehlt in der Ereignisliste: {what}");
            }
        }

        using var file = File.Create(path);
        state.Save(file);
    }

    private static void Goal(string install, string path)
    {
        var (session, rules) = Open(install, Scenario(install, "GELD"));
        var state = new GameState(session, rules);
        Days(state, 40);
        state = Edit(install, state, d =>
        {
            d.Date = new DateOnly(1996, 12, 24);
            d.Money = 600_000_000;
        });
        using var file = File.Create(path);
        state.Save(file);
        Console.WriteLine($"{path}\n  Money-Maker, {state.Date:dd.MM.yyyy}: am 1. Januar ist das Ziel erreicht");
    }

    private static bool BuildNear(GameState state, int type, (int Row, int Col) centre)
    {
        for (var radius = 0; radius < 60; radius++)
        {
            for (var dr = -radius; dr <= radius; dr++)
            {
                for (var dc = -radius; dc <= radius; dc++)
                {
                    if (Math.Max(Math.Abs(dr), Math.Abs(dc)) != radius)
                    {
                        continue;
                    }

                    var target = state.ResolveOrientation(type, centre.Row + dr, centre.Col + dc, (_, r, c) => (r, c));
                    if (target.Result == BuildResult.Ok && state.Build(target.Type, target.Row, target.Col) == BuildResult.Ok)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
