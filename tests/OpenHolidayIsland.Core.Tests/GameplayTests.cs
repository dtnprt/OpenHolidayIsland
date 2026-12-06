using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class SabotageCatalogTests
{
    [Fact]
    public void Entries_are_blocks_of_six_lines_after_two_headings()
    {
        string[] lines =
        [
            "Anwendbar auf:", "Kosten:",
            "Piranhas", "SApiranh.bmp", "Fische.", "Pools", "50000", "    9   64   70  255  255  255",
        ];

        // the block is name, picture, description, target, price, types
        var entry = Assert.Single(SabotageEntry.Read(lines, 10));

        Assert.Equal(("Piranhas", "SApiranh", 500_000L), (entry.Name, entry.Picture, entry.Cost));
        Assert.Equal([9, 64, 70], entry.Types);
    }
}

/// <summary>Auctions, catastrophes, contests and sabotage on a local installation (skipped without one).</summary>
public sealed class GameplayTests
{
    private static GameState? Start(string name, int seed = 1996)
    {
        var root = Environment.GetEnvironmentVariable("OPENHOLIDAYISLAND_DATA");
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); string.IsNullOrEmpty(root) && dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd");
            root = Directory.Exists(candidate) ? candidate : null;
        }

        if (string.IsNullOrEmpty(root))
        {
            return null;
        }

        var scenario = GameDataInstallation.Open(root).EnumerateScenarios()
            .Single(s => s.Contains(name, StringComparison.OrdinalIgnoreCase));
        var session = GameSession.Start(root, scenario);
        var rules = GameRules.Load(session.Installation, GraphicsTables.Load(session.Installation), session.BuildingCatalog);
        var state = new GameState(session, rules, seed);
        state.AdvanceDay();
        return state;
    }

    [Theory]
    [InlineData(Difficulty.Hard, 9_000_000, 180_000, 100, 100)]
    [InlineData(Difficulty.Hard, 4_500_000, 90_000, 50, 50)]
    [InlineData(Difficulty.Medium, 9_000_000, 180_000, 100, 90)]
    [InlineData(Difficulty.Easy, 9_000_000, 180_000, 100, 70)]
    [InlineData(Difficulty.Easy, 0, 0, 0, 0)]
    [InlineData(Difficulty.Easy, 900_000_000, 1_000_000, 200, 70)]
    public void Final_account_is_a_third_each_of_worth_guests_and_reputation_less_the_level_deduction(Difficulty level, long worth, long guests, int reputation, int expected)
    {
        // 1010:0FAA: worth / 90,000, guests / 1,800 and the reputation, each at most 100, then 10 less (medium) or 10
        // and 20 less (easy), none below half
        Assert.Equal(expected, GameState.ScoreOf(worth, guests, reputation, level));
    }


    private static void Days(GameState state, int days)
    {
        for (var i = 0; i < days; i++)
        {
            state.AdvanceDay();
        }
    }

    private static int EventIndex(GameState state, EventKind kind, int group) =>
        state.Events.ToList().FindIndex(e => e.Kind == kind && e.MessageBefore == group);

    private static Auction Wait(GameState state, int days)
    {
        for (var i = 0; i < days && state.PendingAuction is null; i++)
        {
            state.AdvanceDay();
        }

        return Assert.IsType<Auction>(state.PendingAuction);
    }

    private static void BidUntilTheHammerFalls(GameState state, Auction auction)
    {
        for (var tick = 0; tick < 100_000 && !auction.Closed; tick++)
        {
            if (auction.Leader != GameState.PlayerOwner && auction.NextPrice <= state.Money)
            {
                state.BidInAuction();
            }

            state.TickAuction();
        }

        Assert.True(auction.Closed);
    }

    private static (int Row, int Col) Spot(GameState state, int type)
    {
        for (var r = 1; r <= 249; r++)
        {
            for (var c = 1; c <= 249; c++)
            {
                if (state.CanBuild(type, r, c) == BuildResult.Ok)
                {
                    return (r, c);
                }
            }
        }

        throw new InvalidOperationException($"No room for type {type}.");
    }

    [Fact]
    public void A_won_wonder_can_be_placed_once()
    {
        if (Start("URLAUBER") is not { } state)
        {
            return;
        }

        state.Borrow(state.MaxDebt);
        state.Arrange(EventIndex(state, EventKind.Auction, 9), 1); // Stonehenge
        var auction = Wait(state, 60);
        var opening = auction.Price;
        var money = state.Money;
        Assert.Equal(BuildResult.Ok, state.BidInAuction());
        Assert.Equal(opening + (opening / 20), auction.Price);

        BidUntilTheHammerFalls(state, auction);

        Assert.Equal(GameState.PlayerOwner, auction.Leader);
        Assert.Equal(money - auction.Price, state.Money);
        Assert.Contains(30, state.Wonders);
        var (row, col) = Spot(state, 30);
        Assert.Equal(BuildResult.Ok, state.Build(30, row, col));
        Assert.Empty(state.Wonders);
    }

    [Fact]
    public void Rivals_get_what_the_player_leaves_and_never_pay_beyond_their_limit()
    {
        if (Start("KOENIG") is not { } state)
        {
            return;
        }

        state.Arrange(EventIndex(state, EventKind.Contest, 8), 1); // tennis
        var auction = Wait(state, 3);
        var opening = auction.Price;
        Assert.All(Enumerable.Range(2, 7), o => Assert.InRange(auction.LimitOf(o), 0, opening * 3));

        state.LeaveAuction();

        Assert.True(auction.Leader >= 2);
        Assert.True(auction.Price <= auction.LimitOf(auction.Leader));
        Assert.Null(state.PendingAuction);
    }

    [Fact]
    public void A_contest_stadium_fills_up_and_empties_again()
    {
        if (Start("URLAUBER") is not { } state)
        {
            return;
        }

        state.Borrow(state.MaxDebt);
        state.Arrange(EventIndex(state, EventKind.Contest, 8), 1);
        BidUntilTheHammerFalls(state, Wait(state, 3));
        var (row, col) = Spot(state, 111);
        state.Build(111, row, col);
        Days(state, 12);

        Assert.Equal(112, state.BuildingAt(row, col)!.Type);

        Days(state, 70);

        Assert.Equal(111, state.BuildingAt(row, col)!.Type);
        Assert.Empty(state.Contests);
    }

    [Fact]
    public void A_flood_takes_the_low_ground_and_the_insurance_pays_afterwards()
    {
        if (Start("URLAUBER") is not { } state)
        {
            return;
        }

        state.CatastrophesEnabled = true;
        state.Insured = true;
        var before = state.EnumerateBuildings().Count;
        var news = new List<NewsItem>();
        state.NewsPublished += news.Add;
        state.Arrange(EventIndex(state, EventKind.Catastrophe, 43), 1);

        Days(state, 20);

        Assert.True(state.EnumerateBuildings().Count < before);
        Assert.Contains(news, n => n.Group == 43);
        Assert.Contains(news, n => n.Group == 44);
    }

    [Fact]
    public void A_bomb_destroys_a_rival_building_unless_the_saboteur_fails()
    {
        var results = new HashSet<SabotageResult>();
        for (var seed = 1; seed <= 12 && results.Count < 3; seed++)
        {
            if (Start("KOENIG", seed) is not { } state)
            {
                return;
            }

            state.Borrow(state.MaxDebt);
            var target = state.EnumerateBuildings().First(b => b.Owner > GameState.PlayerOwner);
            var money = state.Money;

            var result = state.Sabotage(SabotageKind.Bomb, target.Row, target.Col);

            results.Add(result);
            Assert.Equal(money - state.Rules.Sabotage[1].Cost, state.Money);
            Assert.Equal(result == SabotageResult.Done, state.BuildingAt(target.Row, target.Col) is null);
        }

        Assert.Contains(SabotageResult.Done, results);
        Assert.Contains(SabotageResult.Caught, results);
    }

    [Fact]
    public void A_building_offered_for_sale_goes_to_a_rival()
    {
        if (Start("KOENIG") is not { } state)
        {
            return;
        }

        var (row, col) = Spot(state, 0);
        state.Build(0, row, col);
        Days(state, 40);
        var building = state.BuildingAt(row, col)!;
        var money = state.Money;

        Assert.Equal(BuildResult.Ok, state.OfferForSale(building));
        Assert.True(state.IsOnSale(building));
        Days(state, 6);

        Assert.True(building.Owner >= 2);
        Assert.False(state.IsOnSale(building));
    }

    [Fact]
    public void Money_maker_never_offers_the_wonders()
    {
        if (Start("GELD") is not { } state)
        {
            return;
        }

        Assert.DoesNotContain(
            Enumerable.Range(0, state.Rules.Menu.Count).SelectMany(state.BuildMenuTypes),
            t => t is 29 or 30 or 35 or 37 or 60 or 108 or 110 or 111 or 113 or 121 or 125 or 126);
    }

    [Fact]
    public void Running_effects_survive_saving()
    {
        if (Start("KOENIG", 3) is not { } state)
        {
            return;
        }

        state.Borrow(state.MaxDebt);
        foreach (var target in state.EnumerateBuildings().Where(b => b.Owner > GameState.PlayerOwner).Take(6))
        {
            state.Sabotage(SabotageKind.StinkBomb, target.Row, target.Col);
        }

        using var saved = new MemoryStream();
        state.Save(saved);
        saved.Position = 0;
        var data = SaveData.Read(saved);

        Assert.Equal(state.ActiveSabotage, data.Sabotage);
    }
}
