using System.Text;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class GameStateTests : IDisposable
{
    private readonly string _root;
    private readonly GameSession _session;
    private readonly GameState _state;

    public GameStateTests()
    {
        _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var data = Path.Combine(_root, "DATA");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(Path.Combine(_root, "SZENARIO"));
        void Write(string name, string text) =>
            File.WriteAllText(Path.Combine(data, name), text, LegacyTextEncodings.Windows1252);

        // HAUSNR: variations, rotated partner, first sprite, rows, cols, cells, pieces, atlas.
        // Types 0 (tent) and 1 (hotel 2x2); 88..91 are the four orientations of a 2x1 / 1x2 harbour.
        static (int Rows, int Cols) Shape(int type) => type switch
        {
            1 => (2, 2),
            88 or 90 => (2, 1),
            89 or 91 => (1, 2),
            _ => (1, 1),
        };

        var hausNr = new StringBuilder();
        var hausData = new StringBuilder();
        var hausPrei = new StringBuilder();
        for (var type = 0; type < 108; type++)
        {
            var (rows, cols) = Shape(type);
            hausNr.Append($"{1,5}{0,5}{0,5}{rows,5}{cols,5}{rows * cols,5}{rows * cols,5}{1,5}  {type}:T{type}\r\n");
            // HAUSDATA: build days, amount, unit, capacity, stars, kind, ... location effect. 50 is a pier,
            // 51 a kiosk, 52 a good house.
            hausData.Append(type switch
            {
                1 => "    2     2     1   100     1     1     0     2     0   100 Hotel\r\n",
                50 => "    0     0     1   100    50    10     0     2     0   100 Pier\r\n",
                51 => "    0     0     1   150    50     2     0     2     0   100 Kiosk\r\n",
                52 => "    0     0     1    20    50     0     0     2     0   100 Haus\r\n",
                12 => "    0     0     1     0     0    -1     0     2     0   106 Palme\r\n",
                53 => "    0     0     1    10     1     0     0     2     1   100 Hangbau\r\n",
                31 => "    1     1     0     0     0    -1     0     2     0    90 Baustelle\r\n",
                _ => "    0     0     1    10     1     0     0     2     0   100 Zelt\r\n",
            });
            hausPrei.Append(type switch
            {
                1 => "     50000      1000       100 Hotel\r\n",
                51 => "      1500       800      1700 Kiosk\r\n",
                52 => "      1000        10       100 Haus\r\n",
                _ => "       100        10        5 Zelt\r\n",
            });
        }

        Write("HAUSNR.DAT", hausNr.ToString());
        Write("HAUSPOS.DAT", string.Concat(Enumerable.Repeat(
            "   32   62   62    0    0    0    0    0    1    1    0    0  X\r\n", 5)));
        Write("HAUSDATA.DAT", hausData.ToString());
        Write("HAUSPREI.DAT", hausPrei.ToString());
        Write("BAUMENU.DAT", "Häuser:\r\n     0    -1    -1    -1\r\nHotels:\r\n     1    -1    -1    -1\r\n");
        foreach (var empty in new[] { "GROUNPOS.DAT", "GROUNDNR.DAT", "STRASPOS.DAT", "FLUSSPOS.DAT" })
        {
            Write(empty, "");
        }

        File.WriteAllBytes(Path.Combine(_root, "SZENARIO", "T.HIS"), CreateFlatSandScenario());
        _session = GameSession.Start(_root, "SZENARIO/T.HIS");
        var tables = GraphicsTables.Load(_session.Installation);
        _state = new GameState(_session, GameRules.Load(_session.Installation, tables, _session.BuildingCatalog));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Rules_combine_footprint_prices_and_menu()
    {
        var hotel = _state.Rules.Get(1)!;
        Assert.Equal((2, 2, 4), (hotel.Rows, hotel.Cols, hotel.Pieces));
        Assert.Equal(500000, hotel.Price); // raw 50 000 times the currency factor
        Assert.Equal(2, hotel.BuildDays);
        Assert.True(hotel.IsLodging);
        Assert.Equal(["Häuser", "Hotels"], _state.Rules.Menu.Select(m => m.Name));
    }

    [Fact]
    public void Building_goes_through_construction_and_places_pieces()
    {
        Assert.Equal(BuildResult.Ok, _state.Build(1, 10, 20));
        Assert.Equal(GameState.StartingMoney - 500000, _state.Money);
        Assert.Equal(GameRules.ConstructionSiteType, _session.RuntimeGrids[2].GetValue(11, 21));
        Assert.Equal(BuildResult.Occupied, _state.CanBuild(0, 11, 21));

        _state.AdvanceDay();
        _state.AdvanceDay();

        Assert.Empty(_state.Constructions);
        Assert.Equal(1, _session.RuntimeGrids[2].GetValue(10, 20));
        Assert.Equal(0, _session.RuntimeGrids[4].GetValue(10, 20));
        Assert.Equal(1, _session.RuntimeGrids[4].GetValue(11, 20));
        Assert.Equal(2, _session.RuntimeGrids[4].GetValue(10, 21));
        Assert.Equal(3, _session.RuntimeGrids[4].GetValue(11, 21));
        Assert.Equal(1, _state.CountBuildings()[1]);
    }

    [Fact]
    public void Construction_sites_lower_the_location_until_the_building_stands_and_palms_raise_it()
    {
        for (var row = 0; row < 60; row += 2)
        {
            for (var col = 0; col < 60; col += 2)
            {
                _state.Location.Set(row, col, LocationMap.Neutral); // the test map comes without a location map
            }
        }

        var before = _state.Location.At(10, 20);
        _state.Build(1, 10, 20);
        var during = _state.Location.At(10, 20);
        Assert.True(during < before, $"{during} < {before}");
        _state.AdvanceDay();
        _state.AdvanceDay();
        Assert.True(_state.Location.At(10, 20) > during);

        var empty = _state.Location.At(40, 40);
        Assert.Equal(BuildResult.Ok, _state.Build(GameRules.PalmType, 40, 40));
        Assert.True(_state.Location.At(40, 40) > empty);
        Assert.True(_state.Demolish(40, 40));
        Assert.InRange(_state.Location.At(40, 40), empty - 1, empty + 1);
    }

    [Fact]
    public void Demolish_clears_the_whole_footprint_from_any_cell()
    {
        _state.Build(1, 10, 20);
        _state.AdvanceDay();
        _state.AdvanceDay();

        Assert.True(_state.Demolish(11, 21));

        for (var r = 10; r <= 11; r++)
        {
            for (var c = 20; c <= 21; c++)
            {
                Assert.Equal(0xff, _session.RuntimeGrids[2].GetValue(r, c));
            }
        }
    }

    [Fact]
    public void Build_rejects_water_slopes_map_edge_and_missing_money()
    {
        _session.RuntimeGrids[1].SetValue(30, 30, 2);
        _session.RuntimeGrids[3].SetValue(40, 40, 0);

        Assert.Equal(BuildResult.BadGround, _state.CanBuild(0, 30, 30));
        Assert.Equal(BuildResult.NotFlat, _state.CanBuild(0, 40, 40));
        Assert.Equal(BuildResult.OutOfMap, _state.CanBuild(1, 249, 249));
        for (var i = 0; i < 200; i++)
        {
            _state.Build(1, 2 + ((i / 60) * 2), 2 + ((i % 60) * 2));
        }

        Assert.Equal(BuildResult.NotEnoughMoney, _state.CanBuild(1, 200, 200));
    }

    [Fact]
    public void Interest_and_living_costs_are_booked_on_the_first()
    {
        _state.AdvanceDay();

        Assert.Equal(new DateOnly(1996, 1, 1), _state.Date);
        Assert.Equal(9_948_010, _state.Money); // as seen in the original after the first month
        Assert.Equal(-49_990, _state.CurrentYear[LedgerItem.Interest]);
        Assert.Equal(-2_000, _state.CurrentYear[LedgerItem.Misc]);
    }

    [Fact]
    public void Buildings_settle_on_the_sixteenth()
    {
        _state.Build(0, 50, 50); // instant, no construction time
        while (_state.Date.Day != 16)
        {
            _state.AdvanceDay();
        }

        Assert.NotNull(_state.LastReport);
        Assert.Equal(100, _state.LastReport!.Costs);
        var building = Assert.Single(_state.EnumerateBuildings());
        Assert.Equal(building.LastIncome - 100, building.MonthlyProfit);
    }

    [Fact]
    public void Guests_only_reach_an_island_through_its_harbours()
    {
        _state.Build(52, 50, 50);
        AdvanceTo(16);
        Assert.Equal(0, _state.Guests);

        _state.Build(50, 60, 60);
        AdvanceTo(1);
        AdvanceTo(16);

        var house = _state.BuildingAt(50, 50)!;
        Assert.InRange(_state.Guests, 1, 20);
        Assert.Equal(_state.Guests, house.Visitors);
        Assert.Equal(house.Visitors * 100 / 20, house.Utilisation);
        Assert.Equal(house.Visitors * 100L * 10, house.LastIncome); // guests times monthly rent
    }

    [Fact]
    public void Guests_do_not_cross_the_water_to_another_island()
    {
        for (var c = 1; c <= 249; c++)
        {
            _session.RuntimeGrids[0].SetValue(100, c, 0);
        }

        _state.Build(52, 50, 50);
        _state.Build(50, 150, 150);
        AdvanceTo(16);

        Assert.Equal(0, _state.Guests);
    }

    [Fact]
    public void Shops_earn_their_turnover_in_proportion_to_their_utilisation()
    {
        _state.Build(52, 50, 50);
        _state.Build(50, 60, 60);
        _state.Build(51, 52, 52);
        var kiosk = _state.BuildingAt(52, 52)!;
        Assert.Equal(3.7, kiosk.Price); // 17 000 DM turnover for 150 customers a month

        AdvanceTo(16);

        Assert.InRange(kiosk.Utilisation, 1, 100);
        Assert.Equal(((kiosk.Utilisation * 1700L) + 50) / 100 * 10, kiosk.LastIncome);
        Assert.Equal(8_000, kiosk.LastCost);
        Assert.Equal(kiosk.LastIncome, _state.CurrentYear[LedgerItem.IncomeGastronomy]);
    }

    [Fact]
    public void Prices_move_in_the_steps_of_the_original()
    {
        _state.Build(52, 50, 50);
        var house = _state.BuildingAt(50, 50)!;

        _state.AdjustPrice(house, 1);
        Assert.Equal(108, house.Charge);
        _state.AdjustPrice(house, -2);
        Assert.Equal(92, house.Charge);
        _state.AdjustPrice(house, 100);
        Assert.Equal(1600, house.Charge);
    }

    [Fact]
    public void Advertising_costs_by_level_and_bed()
    {
        _state.Build(52, 50, 50);
        _state.SetAdvertising(3);

        Assert.Equal(3 * 20 * 50, _state.AdvertisingCost);
    }

    [Fact]
    public void Yearly_renovation_restores_the_condition_for_a_fee()
    {
        _state.Build(52, 50, 50);
        var house = _state.BuildingAt(50, 50)!;
        _state.SetRenovation(1);
        while (_state.Date < new DateOnly(1996, 12, 31))
        {
            _state.AdvanceDay();
        }

        house.Wear = 27;
        var fee = _state.RenovationCost(house);
        Assert.Equal(100 * 5 * 1000 / 1000 * 10, fee);
        var limit = _state.MaxDebt;

        _state.AdvanceDay();

        Assert.Equal(PlacedBuilding.MaxWear, house.Wear);
        Assert.Equal(-fee - 2_000, _state.CurrentYear[LedgerItem.Misc]);
        Assert.Equal(limit + 1_000_000, _state.MaxDebt);
    }

    [Theory]
    [InlineData(Difficulty.Easy, 10_000_000, 20_000_000)]
    [InlineData(Difficulty.Medium, 5_000_000, 10_000_000)]
    [InlineData(Difficulty.Hard, 2_500_000, 5_000_000)]
    public void Difficulty_sets_cash_loan_and_credit_limit(Difficulty difficulty, long cash, long limit)
    {
        var state = new GameState(_session, _state.Rules, difficulty: difficulty);

        Assert.Equal((cash, cash, limit), (state.Money, state.Loan, state.MaxDebt));
    }

    [Fact]
    public void Money_goal_is_checked_in_january_and_lost_after_its_years()
    {
        var rich = new GameState(_session, _state.Rules, goal: new ScenarioGoal(GoalKind.Money, "t", "", -1_000_000, 2017));
        rich.AdvanceDay();
        Assert.Equal(GoalStatus.Won, rich.GoalStatus);

        var late = new GameState(_session, _state.Rules, goal: new ScenarioGoal(GoalKind.Money, "t", "", long.MaxValue, 1998));
        while (late.Date < new DateOnly(1997, 12, 31))
        {
            late.AdvanceDay();
        }

        Assert.Equal(GoalStatus.Open, late.GoalStatus);
        late.AdvanceDay();
        Assert.Equal(GoalStatus.Lost, late.GoalStatus);
    }

    [Fact]
    public void Surviving_until_the_last_year_wins()
    {
        var state = new GameState(_session, _state.Rules, goal: new ScenarioGoal(GoalKind.Survive, "t", "", 0, 1997));
        while (state.Date < new DateOnly(1996, 12, 31))
        {
            state.AdvanceDay();
        }

        Assert.Equal(GoalStatus.Open, state.GoalStatus);
        state.AdvanceDay();
        Assert.Equal(GoalStatus.Won, state.GoalStatus);
    }

    private void AdvanceTo(int day)
    {
        do
        {
            _state.AdvanceDay();
        }
        while (_state.Date.Day != day);
    }

    [Fact]
    public void PickCell_accounts_for_terrain_height()
    {
        var renderer = new IsoMapRenderer(
            _session,
            GraphicsTables.Load(_session.Installation),
            new AtlasLibrary(_session.Installation));
        _session.RuntimeGrids[0].SetValue(60, 60, 3);
        var (x, y) = IsoMapRenderer.CellToWorld(60, 60);

        // Centre of the raised tile: 3 levels * 9 px above the flat position.
        Assert.Equal((60, 60), renderer.PickCell(x + 32, y + 16 - 27));
        // The flat-ground inverse ignores the lift and lands on a different cell.
        Assert.NotEqual((60, 60), IsoMapRenderer.WorldToCell(x + 32, y + 16 - 27));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_turned_view_shows_and_picks_the_same_map_cells(int rotation)
    {
        var renderer = new IsoMapRenderer(
            _session,
            GraphicsTables.Load(_session.Installation),
            new AtlasLibrary(_session.Installation))
        { Rotation = rotation };
        foreach (var (r, c) in new[] { (59, 59), (59, 60), (60, 59), (60, 60) })
        {
            _session.RuntimeGrids[0].SetValue(r, c, 3); // all four corners raised: lifted in every view
        }

        Assert.Equal((60, 61), renderer.ViewToMap(renderer.MapToView(60, 61).Row, renderer.MapToView(60, 61).Col));
        Assert.Equal((12, 200), renderer.ViewVertexToMap(renderer.MapVertexToView(12, 200).Row, renderer.MapVertexToView(12, 200).Col));
        Assert.Equal(3, renderer.Lift(60, 60));
        var (x, y) = renderer.MapCellToWorld(60, 60);
        Assert.Equal((60, 60), renderer.PickCell(x + 32, y + 16 - 27));

        // The next map row lies half a tile to the right in the views 0 and 1, to the left in 2 and 3.
        var (nx, _) = renderer.MapCellToWorld(61, 60);
        Assert.Equal(rotation < 2 ? 32 : -32, nx - x);

        // the edges and corners of the map, where turned corner heights fall outside the grid
        foreach (var (r, c) in new[] { (1, 1), (1, 249), (249, 1), (249, 249) })
        {
            var (cx, cy) = renderer.MapCellToWorld(r, c);
            Assert.Null(Record.Exception(() => renderer.Collect(cx - 200, cy - 200, 400, 400)));
        }
    }

    [Fact]
    public void Roads_autotile_from_their_neighbours_and_revert_on_removal()
    {
        var ground = _session.RuntimeGrids[1];
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(70, 70));
        Assert.Equal(10, ground.GetValue(70, 70)); // lone tile: straight along columns

        _state.BuildRoad(70, 71);
        _state.BuildRoad(71, 71);
        Assert.Equal(20, ground.GetValue(70, 71)); // connects down + left: curve
        Assert.Equal(11, ground.GetValue(71, 71)); // dead end pointing up: straight along rows

        _state.BuildRoad(69, 71);
        Assert.Equal(15, ground.GetValue(70, 71)); // up + down + left: T junction
        Assert.Equal(GameState.StartingMoney - (4 * _state.Economy.RoadCost), _state.Money);

        Assert.True(_state.RemoveRoad(70, 70));
        Assert.Equal(0, ground.GetValue(70, 70)); // sand surface restored
        Assert.Equal(11, ground.GetValue(70, 71)); // T became a row straight
        Assert.False(_state.RemoveRoad(70, 70));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 80)]
    [InlineData(3, 55)]
    [InlineData(4, 30)]
    [InlineData(5, 0)]
    public void Connection_depends_on_the_ring_in_which_the_first_road_lies(int distance, int expected)
    {
        _state.Build(52, 50, 50);
        var house = _state.BuildingAt(50, 50)!;
        var width = house.Info.Cols;
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(50, 50 + width - 1 + distance));

        Assert.Equal(expected, _state.Connection(house));
    }

    [Fact]
    public void The_problem_list_measures_what_transport_offers_roads_and_wear_cost()
    {
        _state.Build(52, 50, 50);
        var house = _state.BuildingAt(50, 50)!;
        Assert.True(house.Info.IsLodging);

        var problems = _state.Problems();
        var transport = problems[0]; // islands first
        Assert.Equal(ProblemKind.Transport, transport.Kind);
        Assert.Equal((0, house.Info.Capacity, 100), (transport.Have, transport.Need, transport.Penalty)); // before a settlement: the beds
        var offers = problems.Where(p => p.Kind == ProblemKind.Supply).ToDictionary(p => p.Category);
        Assert.Equal([3, 4, 5, 7, 8, 9], offers.Keys.Order());
        Assert.Equal(25, offers[7].Penalty); // power: A/B = 1/4 of the island quality
        Assert.Equal(2 * house.Info.Capacity, offers[7].Need); // neutral at twice the beds
        Assert.Equal(20, offers[3].Penalty); // sport: A/B = 1/5
        Assert.Equal(house.Info.Capacity, offers[3].Need);
        var road = Assert.Single(problems, p => p.Kind == ProblemKind.NoRoad);
        Assert.Equal((0, 50), (road.Have, road.Penalty)); // no road halves the stars

        Assert.Equal(BuildResult.Ok, _state.BuildRoad(50, 50 + house.Info.Cols + 2)); // third ring: connection 55
        Assert.Equal(20, Assert.Single(_state.Problems(), p => p.Kind == ProblemKind.NoRoad).Penalty);
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(50, 50 + house.Info.Cols + 1)); // second ring: 80, a small loss
        Assert.DoesNotContain(_state.Problems(), p => p.Kind == ProblemKind.NoRoad);

        house.Wear = PlacedBuilding.MaxWear * 9 / 10;
        Assert.DoesNotContain(_state.Problems(), p => p.Kind == ProblemKind.PoorCondition);
        house.Wear = PlacedBuilding.MaxWear / 2;
        var wear = Assert.Single(_state.Problems(), p => p.Kind == ProblemKind.PoorCondition);
        Assert.Equal(house.Condition, wear.Have);
        Assert.InRange(wear.Penalty, 20, 30);
        Assert.DoesNotContain(_state.Problems(), p => p.Kind is ProblemKind.FewGuests or ProblemKind.Loss); // not settled yet
    }

    [Fact]
    public void The_problem_list_gathers_buildings_with_the_same_problem_in_one_line_to_unfold()
    {
        foreach (var col in new[] { 50, 60, 70 })
        {
            Assert.Equal(BuildResult.Ok, _state.Build(52, 50, col));
        }

        _state.Build(52, 80, 50);
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(80, 50 + _state.BuildingAt(80, 50)!.Info.Cols));
        var problems = _state.Problems();
        var closed = Ui.Windows.ProblemsWindow.Lines(problems, new HashSet<ProblemKind>());
        var roads = Assert.Single(closed, l => l.Kind == ProblemKind.NoRoad);
        Assert.Equal(3, roads.Members.Count); // the house at the road is not among them
        Assert.False(roads.Child);
        Assert.All(closed.Where(l => l.Kind != ProblemKind.NoRoad), l => Assert.Single(l.Members)); // islands one by one

        var open = Ui.Windows.ProblemsWindow.Lines(problems, new HashSet<ProblemKind> { ProblemKind.NoRoad });
        Assert.Equal(closed.Count + 3, open.Count);
        var at = open.ToList().IndexOf(open.Single(l => l.Kind == ProblemKind.NoRoad && !l.Child));
        Assert.All(open.Skip(at + 1).Take(3), l => Assert.True(l.Child && l.Members.Count == 1));
    }

    [Fact]
    public void The_build_preview_rates_a_site_as_the_settlement_rates_the_finished_building()
    {
        var info = _state.Rules.Get(52)!;
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(50, 50 + info.Cols));
        var preview = _state.Preview(info, 50, 50);
        Assert.Equal(100, preview.Connection);
        Assert.Equal(info.Stars, preview.BaseStars);

        Assert.Equal(BuildResult.Ok, _state.Build(52, 50, 50));
        var house = _state.BuildingAt(50, 50)!;
        Assert.Equal(_state.Stars(house), preview.Stars);
        Assert.Equal(_state.Location.At(50, 50), preview.Location);
        Assert.True(_state.Preview(info, 80, 80).Stars < preview.Stars); // no road there
    }

    [Fact]
    public void Buildings_that_allow_it_stand_on_a_slope_and_pay_for_the_foundation()
    {
        Assert.Equal(BuildResult.Ok, _state.ChangeHeight(30, 30, 1)); // cell (31, 31) slopes down from its north corner
        Assert.Equal(BuildResult.NotFlat, _state.CanBuild(52, 31, 31)); // HAUSDATA field 8 = 0: only flat ground
        Assert.Equal(BuildResult.NotFlat, _state.CanBuild(1, 30, 30)); // the 2x2 hotel wants flat ground
        var money = _state.Money;
        var booked = _state.CurrentYear[LedgerItem.NewBuildings];
        Assert.Equal(BuildResult.Ok, _state.Build(53, 31, 31));
        Assert.Equal(_state.Rules.Get(53)!.Price + _state.Economy.FoundationCost, money - _state.Money);
        Assert.Equal(-_state.Rules.Get(53)!.Price, _state.CurrentYear[LedgerItem.NewBuildings] - booked); // only the price is booked
    }

    [Fact]
    public void Computer_players_take_the_steps_of_the_month_the_accounts_leave_free()
    {
        Assert.Equal(102, Enumerable.Range(1, 30).Sum(GameState.OpponentStepsOn)); // 150 counter values, 48 accounts
        Assert.Equal(5, GameState.OpponentStepsOn(31));
    }

    [Fact]
    public void A_drawn_road_takes_a_slope_only_up_or_down()
    {
        Assert.Equal(BuildResult.Ok, _state.ChangeHeight(59, 60, 1));
        Assert.Equal(BuildResult.Ok, _state.ChangeHeight(60, 60, 1));
        Assert.Equal(3, _state.Session.RuntimeGrids[3].GetValue(60, 61)); // rises along the columns

        Assert.Equal(BuildResult.NotFlat, _state.BuildRoad(60, 61, (1, 0)));
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(60, 61, (0, 1)));
    }

    private void Channel(int row, int firstCol, int lastCol, bool alongRows = false)
    {
        var grids = _session.RuntimeGrids;
        for (var i = firstCol; i <= lastCol; i++)
        {
            var (r, c) = alongRows ? (i, row) : (row, i);
            grids[1].SetValue(r, c, 2);
            grids[3].SetValue(r, c, 16);
        }

        var (r1, c1) = alongRows ? (firstCol, row) : (row, firstCol);
        var (r2, c2) = alongRows ? (lastCol, row) : (row, lastCol);
        grids[3].SetValue(r1, c1, (byte)(alongRows ? 0 : 3));
        grids[3].SetValue(r2, c2, (byte)(alongRows ? 2 : 1));
    }

    [Fact]
    public void A_sea_bridge_follows_the_original_tiles_between_two_facing_ramps()
    {
        // Values taken from the reference run on GELD.HIS: ramps 98/96 (shape + 95), plain deck 100 variant 5.
        Channel(90, 47, 50);
        var before = _state.Money;

        Assert.Equal(BuildResult.Ok, _state.BuildBridge((90, 47), (90, 50)));

        var grids = _session.RuntimeGrids;
        Assert.Equal([98, 100, 100, 96], Enumerable.Range(47, 4).Select(c => (int)grids[1].GetValue(90, c)));
        Assert.Equal([5, 5], [grids[4].GetValue(90, 48), grids[4].GetValue(90, 49)]);
        Assert.All(Enumerable.Range(47, 4), c => Assert.Equal(52, grids[2].GetValue(90, c)));
        Assert.Equal(before - (4 * _state.Economy.RoadCost), _state.Money);
    }

    [Fact]
    public void Taking_down_a_sea_bridge_removes_all_of_it_for_nothing()
    {
        Channel(95, 60, 66, alongRows: true);
        _state.BuildBridge((60, 95), (66, 95));
        var money = _state.Money;

        Assert.True(_state.RemoveSeaBridge(63, 95));

        var grids = _session.RuntimeGrids;
        Assert.All(Enumerable.Range(60, 7), r => Assert.Equal(2, grids[1].GetValue(r, 95)));
        Assert.All(Enumerable.Range(60, 7), r => Assert.Equal(0, grids[5].GetValue(r, 95)));
        Assert.Equal(money, _state.Money);
    }

    [Fact]
    public void A_sea_bridge_along_the_rows_uses_the_straight_piece()
    {
        Channel(95, 60, 66, alongRows: true);

        Assert.Equal(BuildResult.Ok, _state.BuildBridge((60, 95), (66, 95)));

        var grids = _session.RuntimeGrids;
        Assert.Equal([95, 99, 99, 99, 99, 99, 97], Enumerable.Range(60, 7).Select(r => (int)grids[1].GetValue(r, 95)));
        Assert.Equal(4, grids[4].GetValue(63, 95));
    }

    [Fact]
    public void A_sea_bridge_needs_ramps_that_face_each_other()
    {
        Channel(90, 47, 50);
        _session.RuntimeGrids[3].SetValue(90, 50, 16);

        Assert.Equal(BuildResult.NotFlat, _state.BuildBridge((90, 47), (90, 50)));
    }

    [Fact]
    public void A_road_crosses_a_river_at_a_right_angle_and_turns_it_into_a_bridge()
    {
        var grids = _session.RuntimeGrids;
        grids[1].SetValue(70, 100, 61); // a river running along the rows

        Assert.Equal(BuildResult.BadGround, _state.BuildRoad(70, 100, (1, 0)));
        Assert.Equal(BuildResult.Ok, _state.BuildRoad(70, 100, (0, 1)));

        Assert.Equal(56, grids[1].GetValue(70, 100));
        Assert.Equal(11, grids[2].GetValue(70, 100));
        Assert.Equal(1, grids[4].GetValue(70, 100));
        Assert.True(_state.IsRoad(70, 100));
        Assert.True(_state.RemoveRoad(70, 100));
        Assert.Equal(61, grids[1].GetValue(70, 100));
    }

    [Fact]
    public void Roads_cannot_cross_water_or_buildings()
    {
        _session.RuntimeGrids[1].SetValue(80, 80, 2);
        _state.Build(0, 81, 81);
        _state.AdvanceDay();
        _state.AdvanceDay();

        Assert.Equal(BuildResult.BadGround, _state.CanBuildRoad(80, 80));
        Assert.Equal(BuildResult.Occupied, _state.CanBuildRoad(81, 81));
    }

    [Fact]
    public void Harbour_needs_water_on_its_side_and_orientation_follows_the_coast()
    {
        // Sea along row 100 (columns 100..105), flat sand below it: the water lies to the north-west (lower rows).
        for (var c = 100; c <= 105; c++)
        {
            _session.RuntimeGrids[1].SetValue(100, c, 2);
        }

        // Harbour 1 NW (type 90): 2x1, water on the lowest row.
        Assert.Equal(BuildResult.Ok, _state.CanBuild(90, 100, 101));
        Assert.Equal(BuildResult.BadGround, _state.CanBuild(88, 100, 101)); // SO would need water on row 101

        (int Row, int Col) Anchor(int type, int row, int col) => (row, col);
        var picked = _state.ResolveOrientation(88, 100, 101, Anchor);
        Assert.Equal(90, picked.Type);
        Assert.Equal(BuildResult.Ok, picked.Result);

        Assert.Equal(BuildResult.Ok, _state.Build(picked.Type, picked.Row, picked.Col));
        Assert.Equal(90, _session.RuntimeGrids[2].GetValue(100, 101));
        Assert.Equal(90, _session.RuntimeGrids[2].GetValue(101, 101));
    }

    [Fact]
    public void Loan_starts_at_half_the_limit_and_can_be_repaid_and_borrowed()
    {
        var step = _state.Economy.LoanStep;
        Assert.Equal(GameState.StartingLoan, _state.Loan);
        Assert.Equal(2 * GameState.StartingLoan, _state.MaxDebt);

        Assert.Equal(step, _state.Repay(step));
        Assert.Equal(GameState.StartingMoney - step, _state.Money);
        Assert.Equal(GameState.StartingLoan + step, _state.Borrow(long.MaxValue));
        Assert.Equal(_state.MaxDebt, _state.Loan);
    }

    [Fact]
    public void Repay_is_limited_by_cash_and_debt()
    {
        Assert.Equal(GameState.StartingMoney, _state.Repay(long.MaxValue));
        Assert.Equal(0, _state.Money);
        Assert.Equal(0, _state.Repay(1_000));
    }

    [Fact]
    public void Month_start_adds_a_history_point()
    {
        _state.Build(0, 50, 50);
        Assert.Single(_state.History);

        _state.AdvanceDay();

        Assert.Equal(2, _state.History.Count);
        Assert.Equal(_state.Money, _state.History[^1].Money);
        Assert.Equal(1000, _state.History[^1].BuildingValue);
    }

    [Fact]
    public void Raising_land_keeps_slopes_drawable_and_costs_money()
    {
        var heights = _session.RuntimeGrids[0];
        for (var r = 1; r <= 249; r++)
        {
            for (var c = 1; c <= 249; c++)
            {
                heights.SetValue(r, c, 1);
            }
        }

        Assert.Equal(BuildResult.Ok, _state.ChangeHeight(60, 60, 1));
        Assert.Equal(BuildResult.Ok, _state.ChangeHeight(60, 60, 1));

        Assert.Equal(3, heights.GetValue(60, 60));
        Assert.Equal(2, heights.GetValue(60, 61));
        for (var r = 58; r <= 63; r++)
        {
            for (var c = 58; c <= 63; c++)
            {
                var shape = Terrain.ShapeFor(heights.GetValue(r - 1, c - 1), heights.GetValue(r - 1, c), heights.GetValue(r, c - 1), heights.GetValue(r, c));
                Assert.Equal(shape, _session.RuntimeGrids[3].GetValue(r, c));
            }
        }

        Assert.True(_state.Money < GameState.StartingMoney);
    }

    [Fact]
    public void Saved_games_restore_money_buildings_and_map()
    {
        _state.Build(1, 10, 20);
        _state.AdvanceDay();
        _state.AdvanceDay();
        _state.SetAdvertising(3);
        using var buffer = new MemoryStream();
        _state.Save(buffer);
        buffer.Position = 0;

        var session = GameSession.Start(_root, "SZENARIO/T.HIS");
        var tables = GraphicsTables.Load(session.Installation);
        var loaded = GameState.Load(session, GameRules.Load(session.Installation, tables, session.BuildingCatalog), SaveData.Read(buffer));

        Assert.Equal(_state.Money, loaded.Money);
        Assert.Equal(_state.Date, loaded.Date);
        Assert.Equal(3, loaded.AdvertisingLevel);
        Assert.Equal(1, session.RuntimeGrids[2].GetValue(11, 21));
        Assert.Single(loaded.EnumerateBuildings());
    }

    [Fact]
    public void Palms_come_and_go_and_the_dead_ones_stay_in_the_green_count_across_a_save()
    {
        for (var day = 0; day < 1500; day++)
        {
            _state.AdvanceDay();
        }

        var palms = 0;
        for (var row = 1; row < 250; row++)
        {
            for (var col = 1; col < 250; col++)
            {
                palms += _session.RuntimeGrids[2].GetValue(row, col) == GameRules.PalmType ? 1 : 0;
            }
        }

        Assert.InRange(palms, 1000, 60_000);
        using var buffer = new MemoryStream();
        _state.Save(buffer);
        buffer.Position = 0;
        var data = SaveData.Read(buffer);
        Assert.NotEmpty(data.GreenDrift!);

        var session = GameSession.Start(_root, "SZENARIO/T.HIS");
        var tables = GraphicsTables.Load(session.Installation);
        var loaded = GameState.Load(session, GameRules.Load(session.Installation, tables, session.BuildingCatalog), data);
        using var again = new MemoryStream();
        loaded.Save(again);
        again.Position = 0;
        Assert.Equal(data.GreenDrift!.Sum(d => d[2]), SaveData.Read(again).GreenDrift!.Sum(d => d[2]));
    }

    [Fact]
    public void Saves_of_the_first_version_keep_condition_and_price()
    {
        _state.Build(52, 50, 50);
        using var buffer = new MemoryStream();
        _state.Save(buffer);
        buffer.Position = 0;
        var data = SaveData.Read(buffer);
        data.Version = 1;
        data.Buildings = [new SavedBuilding(50, 50, 80, 40, 300, 0, 0)];

        var session = GameSession.Start(_root, "SZENARIO/T.HIS");
        var tables = GraphicsTables.Load(session.Installation);
        var loaded = GameState.Load(session, GameRules.Load(session.Installation, tables, session.BuildingCatalog), data);

        var house = loaded.BuildingAt(50, 50)!;
        Assert.Equal(80, house.Condition);
        Assert.Equal(300, house.Price);
        Assert.Equal(120, house.Charge);
    }

    [Fact]
    public void EnumerateBuildings_returns_one_entry_per_multi_cell_building()
    {
        _state.Build(1, 10, 20);
        _state.AdvanceDay();
        _state.AdvanceDay();

        var building = Assert.Single(_state.EnumerateBuildings());
        Assert.Equal((1, 10, 20), (building.Type, building.Row, building.Col));
    }

    [Fact]
    public void Minimap_maps_cells_to_pixels_and_back()
    {
        foreach (var (row, col) in new[] { (1, 1), (249, 249), (1, 249), (249, 1), (100, 77) })
        {
            var (x, y) = MapOverview.CellToMinimap(row, col);
            Assert.InRange(x, 0, MapOverview.MinimapWidth - 2);
            Assert.InRange(y, 0, MapOverview.MinimapHeight - 1);
            var (r, c) = MapOverview.MinimapToCell(x, y);
            Assert.InRange(r, row - 1, row + 1);
            Assert.InRange(c, col - 1, col + 1);
        }

        var image = MapOverview.RenderMinimap(_session);
        Assert.Equal((MapOverview.MinimapWidth, MapOverview.MinimapHeight), (image.Width, image.Height));
    }

    private static byte[] CreateFlatSandScenario()
    {
        var gridOffset = LegacyScenarioReader.RuntimeGridOffset;
        var gridSize = LegacyMapGrid.StorageCellCount;
        var bytes = new byte[LegacyScenarioReader.ObjectPoolOffset + LegacyObjectPool.StorageSize];
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        bytes.AsSpan(gridOffset, gridSize).Fill(1);                       // one island
        bytes.AsSpan(gridOffset + (2 * gridSize), gridSize).Fill(0xff); // no buildings
        bytes.AsSpan(gridOffset + (3 * gridSize), gridSize).Fill(16);   // flat
        return bytes;
    }

    [Fact]
    public void Guest_reasons_name_what_keeps_guests_away()
    {
        Assert.Equal(BuildResult.Ok, _state.Build(52, 50, 50));
        var house = _state.BuildingAt(50, 50)!;
        Assert.True(house.Info.IsLodging);
        for (var day = 0; day < 40; day++)
        {
            _state.AdvanceDay();
        }

        // no airport and no harbour: nobody can come
        var reasons = _state.GuestReasons(house);
        Assert.Contains(reasons, r => r.Factor == GuestFactor.Transport && r.Lost > 0);
        Assert.True(reasons.Zip(reasons.Skip(1)).All(p => p.First.Lost >= p.Second.Lost));

        // a rent far above the stars costs guests
        var before = reasons.FirstOrDefault(r => r.Factor == GuestFactor.Price)?.Lost ?? 0;
        house.Charge = house.DefaultCharge * 4;
        for (var day = 0; day < 31; day++)
        {
            _state.AdvanceDay();
        }

        var price = _state.GuestReasons(house).Single(r => r.Factor == GuestFactor.Price).Lost;
        Assert.True(price > before);
        Assert.True(price <= 100);
    }
}
