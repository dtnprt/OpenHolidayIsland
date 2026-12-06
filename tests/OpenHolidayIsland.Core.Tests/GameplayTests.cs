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
    public void A_plane_landing_on_soft_soap_slides_off_the_runway_and_explodes()
    {
        var tried = false;
        foreach (var scenario in new[] { "KOENIG", "LUXUS", "URLAUBER", "SURFER", "GELD", "OEKO" })
        {
            for (var seed = 1; seed <= 12; seed++)
            {
                if (Start(scenario, seed) is not { } state)
                {
                    return;
                }

                var airport = state.EnumerateBuildings()
                    .FirstOrDefault(b => b.Info.Category == BuildingCategory.Airport && b.Owner > GameState.PlayerOwner);
                if (airport is null)
                {
                    break;
                }

                state.Borrow(state.MaxDebt);
                if (state.Sabotage(SabotageKind.SoftSoap, airport.Row, airport.Col) != SabotageResult.Done)
                {
                    continue;
                }

                tried = true;
                var news = new List<NewsItem>();
                state.NewsPublished += news.Add;
                airport.Utilisation = 100;
                state.FigureFocus = (airport.Row, airport.Col);
                Figure? slide = null;
                (int Row, int Col) last = default;
                for (var i = 0; i < 200000 && (slide is null || state.Figures.Contains(slide)); i++)
                {
                    state.AnimateFigures();
                    slide ??= state.Figures.FirstOrDefault(f => f.Kind is >= FigureKind.PlaneA and <= FigureKind.PlaneC && f.Direction is 0x3d or 0x3e);
                    if (slide is not null && state.Figures.Contains(slide))
                    {
                        last = slide.Direction == 0x3d ? (slide.Row - 1, slide.Col) : (slide.Row, slide.Col - 1);
                    }
                }

                Assert.NotNull(slide);
                Assert.DoesNotContain(slide, state.Figures);
                Assert.Contains(state.Figures, f => f.Kind == FigureKind.Explosion && (f.Row, f.Col) == last); // one cell past the runway
                Assert.NotEqual(airport, state.BuildingAt(last.Row, last.Col));
                state.AdvanceDay();
                Assert.Contains(news, n => n.Group == 66);
                Assert.DoesNotContain(state.ActiveSabotage, a => a.Kind == SabotageKind.SoftSoap);
                return;
            }
        }

        Assert.True(tried, "no rival airport to soap");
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

    private static (int Row, int Col) OpenSea(GameState state)
    {
        var grids = state.Session.RuntimeGrids;
        for (var r = 60; r < 200; r++)
        {
            for (var c = 60; c < 200; c++)
            {
                if (grids[1].GetValue(r, c) == 2 && grids[3].GetValue(r, c) == 16)
                {
                    return (r, c);
                }
            }
        }

        return (0, 0);
    }

    [Fact]
    public void A_shark_fin_swims_where_the_saboteur_let_it_loose_and_leaves_with_him()
    {
        if (Start("KOENIG") is not { } state)
        {
            return;
        }

        state.Borrow(state.MaxDebt);
        var (row, col) = OpenSea(state);
        Assert.Equal(SabotageResult.Done, state.Sabotage(SabotageKind.Shark, row, col));

        Days(state, 3);
        Assert.Contains(state.Figures, f => f.Kind == FigureKind.Shark && f.Row == row && f.Col == col);

        Days(state, 125); // the shark stays for 120 days
        Assert.DoesNotContain(state.Figures, f => f.Kind == FigureKind.Shark);
    }

    [Fact]
    public void Whales_turn_up_near_the_view_and_keep_to_open_water()
    {
        if (Start("KOENIG") is not { } state)
        {
            return;
        }

        state.FigureFocus = OpenSea(state);
        var seen = false;
        for (var i = 0; i < 3000; i++)
        {
            state.AnimateFigures();
            foreach (var whale in state.Figures.Where(f => f.Kind == FigureKind.Whale))
            {
                seen = true;
                Assert.Equal(2, state.Session.RuntimeGrids[1].GetValue(whale.Row, whale.Col));
            }
        }

        Assert.True(seen);
    }

    [Fact]
    public void Boats_leave_the_harbours_near_the_view_and_stay_on_the_water()
    {
        foreach (var scenario in new[] { "KOENIG", "LUXUS", "URLAUBER", "SURFER" })
        {
            if (Start(scenario) is not { } state)
            {
                return;
            }

            var harbor = state.EnumerateBuildings().FirstOrDefault(b => b.Info.Category == BuildingCategory.Harbor);
            if (harbor is null)
            {
                continue;
            }

            state.FigureFocus = (harbor.Row, harbor.Col);
            var seen = 0;
            for (var i = 0; i < 4000; i++)
            {
                state.AnimateFigures();
                foreach (var boat in state.Figures.Where(f => f.Kind is FigureKind.BoatBlue or FigureKind.BoatRed))
                {
                    seen++;
                    Assert.Equal(2, state.Session.RuntimeGrids[1].GetValue(boat.Row, boat.Col));
                    Assert.InRange(boat.Frame, 0x123, 0x12b + 7);
                }
            }

            Assert.True(seen > 100, $"{scenario}: boats seen {seen}");
            return;
        }
    }

    [Fact]
    public void Planes_come_from_a_corner_land_wait_take_off_and_leave_with_a_shadow()
    {
        foreach (var scenario in new[] { "KOENIG", "LUXUS", "URLAUBER", "SURFER", "GELD" })
        {
            if (Start(scenario) is not { } state)
            {
                return;
            }

            var airport = state.EnumerateBuildings().FirstOrDefault(b => b.Info.Category == BuildingCategory.Airport);
            if (airport is null)
            {
                continue;
            }

            airport.Utilisation = 100;
            state.FigureFocus = (airport.Row, airport.Col);
            var phases = new HashSet<int>();
            Figure? first = null;
            var highest = 0;
            var gone = false;
            for (var i = 0; i < 100000 && !gone; i++)
            {
                state.AnimateFigures();
                first ??= state.Figures.FirstOrDefault(f => f.Kind is >= FigureKind.PlaneA and <= FigureKind.PlaneC);
                if (first is null)
                {
                    continue;
                }

                if (!state.Figures.Contains(first))
                {
                    gone = true;
                    Assert.DoesNotContain(first.Partner, state.Figures);
                    break;
                }

                phases.Add(first.Direction);
                highest = Math.Max(highest, first.Altitude);
                Assert.Contains(first.Partner, state.Figures);
                Assert.Equal(0, first.Partner!.Altitude);
            }

            Assert.True(gone && highest > 100, $"{scenario}: gone {gone}, highest {highest}, phases {string.Join(',', phases)}");
            Assert.Contains(phases, p => p is 0x1b or 0x23); // waited on the ground
            Assert.Contains(0x1e, phases); // left for a corner
            return;
        }

        Assert.Fail("no scenario has an airport");
    }

    [Fact]
    public void The_first_month_books_on_the_steps_of_the_scenario_file()
    {
        if (Start("OEKO") is not { } state)
        {
            return;
        }

        // Saved on 11 January at step 0x1F: lodging at once (0x20) with the saved sums, the rest on the 20th (0x4E).
        // Start has run the 11th: the hotels' upkeep the file had gathered was booked, no rent.
        Assert.Equal((0, 20), (state.StartMonth!.LodgingDay, state.StartMonth.BuildingsDay));
        Assert.Equal(-1_651_000, state.CurrentYear[LedgerItem.CostHotels]);
        Assert.Equal(0, state.CurrentYear[LedgerItem.IncomeHotels]);
        Assert.Equal(0, state.Guests);

        var money = state.Money;
        while (state.Date.Day < 20)
        {
            state.AdvanceDay();
        }

        Assert.True(state.Money < money);
        Assert.Equal(0, state.StartMonth.BuildingsDay);
        while (state.Date.Month == 1)
        {
            state.AdvanceDay();
        }

        Assert.Null(state.StartMonth);
    }

    [Fact]
    public void Ships_come_from_a_corner_wait_in_the_harbour_and_sail_back()
    {
        foreach (var scenario in new[] { "KOENIG", "LUXUS", "URLAUBER", "SURFER", "GELD", "OEKO" })
        {
            if (Start(scenario) is not { } state)
            {
                return;
            }

            var harbor = state.EnumerateBuildings().FirstOrDefault(b => b.Info.Category == BuildingCategory.Harbor);
            if (harbor is null)
            {
                continue;
            }

            harbor.Utilisation = 100;
            state.FigureFocus = (harbor.Row, harbor.Col);
            var waited = false;
            var corner = false;
            for (var i = 0; i < 100000 && !waited; i++)
            {
                state.AnimateFigures();
                foreach (var ship in state.Figures.Where(f => f.Kind is >= FigureKind.Ship1 and <= FigureKind.Ship3))
                {
                    corner |= ship.HomeRow is 0 or 250 && ship.HomeCol is 0 or 250;
                    waited |= ship.Wait > 0 && Math.Abs(ship.Row - harbor.Row) <= 3 && Math.Abs(ship.Col - harbor.Col) <= 3;
                }
            }

            Assert.True(corner && waited, $"{scenario}: from a corner {corner}, waited at the harbour {waited}");
            return;
        }

        Assert.Fail("no scenario has a harbour");
    }

    [Fact]
    public void Cars_of_a_busy_business_drive_along_the_roads()
    {
        foreach (var scenario in new[] { "KOENIG", "LUXUS", "URLAUBER", "SURFER", "GELD", "OEKO" })
        {
            if (Start(scenario) is not { } state)
            {
                return;
            }

            var business = state.EnumerateBuildings().FirstOrDefault(b => b.Type is 0x1a or 0x0a or 0x1b);
            if (business is null)
            {
                continue;
            }

            business.Utilisation = 90;
            state.FigureFocus = (business.Row, business.Col);
            var moved = false;
            (int, int, int, int)? last = null;
            for (var i = 0; i < 2000; i++)
            {
                state.AnimateFigures();
                var car = state.Figures.FirstOrDefault(f => f.Kind is >= FigureKind.Car1 and <= FigureKind.Car6);
                if (car is null)
                {
                    continue;
                }

                var now = (car.Row, car.Col, car.OffsetX, car.OffsetY);
                moved |= last is { } l && l != now;
                last = now;
                Assert.True(state.IsRoad(car.Row, car.Col), $"{scenario}: car off the road at {car.Row},{car.Col}");
            }

            Assert.True(moved, $"{scenario}: no car moved");
            return;
        }

        Assert.Fail("no scenario has a vehicle business");
    }

    [Theory]
    [InlineData("KOENIG")]
    [InlineData("LUXUS")]
    [InlineData("URLAUBER")]
    [InlineData("SURFER")]
    [InlineData("GELD")]
    [InlineData("OEKO")]
    public void Every_scenario_runs_for_two_years_with_figures_and_opponents(string scenario)
    {
        if (Start(scenario) is not { } state)
        {
            return;
        }

        var (row, col) = state.EnumerateBuildings().Select(b => (b.Row, b.Col)).FirstOrDefault();
        state.FigureFocus = (row, col);
        for (var day = 0; day < 730; day++)
        {
            state.AdvanceDay();
            for (var i = 0; i < 10; i++)
            {
                state.AnimateFigures();
            }

            Assert.InRange(state.Figures.Count, 0, 400);
        }

        Assert.True(state.Date.Year >= 1997, $"{scenario}: {state.Date}");
        Assert.All(state.Figures, f => Assert.True(f.Row is >= 0 and <= 250 && f.Col is >= 0 and <= 250));
    }

    [Fact]
    public void Busy_buildings_send_their_little_scenes_and_they_end_by_themselves()
    {
        if (Start("URLAUBER") is not { } state)
        {
            return;
        }

        foreach (var b in state.EnumerateBuildings())
        {
            b.Utilisation = 100;
            b.Visitors = b.Info.Capacity;
        }

        var center = state.EnumerateBuildings().First();
        state.FigureFocus = (center.Row, center.Col);
        var kinds = new HashSet<int>();
        for (var i = 0; i < 600; i++)
        {
            state.AnimateFigures();
            foreach (var f in state.Figures.Where(f => f.Kind is 0x04 or (>= 0x1a and <= 0x1f) or (>= 0x27 and <= 0x4c)))
            {
                kinds.Add(f.Kind);
                Assert.True(f.Frame > 0, $"kind {f.Kind:x} without a picture");
            }
        }

        Assert.NotEmpty(kinds);
    }
}
