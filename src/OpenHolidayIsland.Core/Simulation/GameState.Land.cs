using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Roads and terraforming.</summary>
public sealed partial class GameState
{
    private const int FirstRoadValue = 10;
    private const int LastRoadValue = 58;
    private const int LastPlainRoadValue = 54;
    private const int FirstRiverValue = 59;
    private const int LastRiverValue = 62;
    private const int FirstSeaBridgeValue = 95;
    private const int LastSeaBridgeValue = 100;
    private const int RiverBridgeObject = 11;
    private const int SeaBridgeObject = 52;

    /// <summary>The road laid over a river cell 0x3B..0x3E: tile and variant of the bridge (1080:232a).</summary>
    private static readonly (int Ground, int Variant)[] RiverBridges = [(55, 0), (57, 2), (56, 1), (58, 3)];
    private const int RoadBlockSize = 15;
    private const int GrassGround = 1;
    private const int SandGround = 0;
    private const int TransitionGround = 4;

    /// <summary>Surface (ground type) per road block of 15 tiles in STRASPOS: sand, grass, grass-sand.</summary>
    private static readonly int[] RoadSurfaces = [SandGround, GrassGround, TransitionGround];

    private static bool IsRoadValue(int ground) => ground is >= FirstRoadValue and <= LastRoadValue;

    public bool IsRoad(int row, int col) =>
        Inside(row, col) && IsRoadValue(_session.RuntimeGrids[GroundLayer].GetValue(row, col));

    /// <summary>Road, river bridge or sea bridge: what a road tile connects to (1080:232a).</summary>
    private bool IsPaved(int row, int col) =>
        IsRoad(row, col) || (Inside(row, col) &&
            _session.RuntimeGrids[GroundLayer].GetValue(row, col) is >= FirstSeaBridgeValue and <= LastSeaBridgeValue);

    public BuildResult CanBuildRoad(int row, int col) => CanBuildRoad(row, col, PlayerOwner);

    /// <summary>
    /// A road drawn along <paramref name="step"/> (rows, columns): a slope takes it only up or down, a road
    /// across the slope has no tile (1080:2831).
    /// </summary>
    private bool SlopeTakesRoad(int row, int col, (int Row, int Col) step)
    {
        var shape = _session.RuntimeGrids[ShapeLayer].GetValue(row, col);
        return shape > 3 || (shape % 2 == 0 ? step.Col == 0 : step.Row == 0); // shapes 0, 2 rise along the rows
    }

    private BuildResult CanBuildRoad(int row, int col, int owner, (int Row, int Col)? step = null)
    {
        if (!Inside(row, col))
        {
            return BuildResult.OutOfMap;
        }

        var grids = _session.RuntimeGrids;
        if (IsRoad(row, col))
        {
            return BuildResult.RoadInTheWay;
        }

        var surface = (int)grids[GroundLayer].GetValue(row, col);
        if (surface is >= FirstRiverValue and <= LastRiverValue)
        {
            // A river is crossed at a right angle only (1080:2831): rivers 0x3B/0x3C run across the columns.
            if (step is { } across && (surface <= FirstRiverValue + 1 ? across.Col != 0 : across.Row != 0))
            {
                return BuildResult.BadGround;
            }
        }
        else if (Array.IndexOf(RoadSurfaces, surface) < 0)
        {
            return BuildResult.BadGround;
        }

        var shape = grids[ShapeLayer].GetValue(row, col);
        if ((shape != FlatShape && shape > 3) || (step is { } along && !SlopeTakesRoad(row, col, along)))
        {
            return BuildResult.NotFlat;
        }

        if (!IsFree(row, col, true, owner))
        {
            return BuildResult.Occupied;
        }

        return owner == PlayerOwner && Money < Economy.RoadCost ? BuildResult.NotEnoughMoney : BuildResult.Ok;
    }

    /// <summary>Builds one cell of road; <paramref name="step"/> is the direction while the player draws a line.</summary>
    public BuildResult BuildRoad(int row, int col, (int Row, int Col)? step = null)
    {
        var result = CanBuildRoad(row, col, PlayerOwner, step);
        if (result != BuildResult.Ok)
        {
            return result;
        }

        PaveRoad(row, col, 0);
        Book(LedgerItem.Misc, -Economy.RoadCost);
        MapChanged?.Invoke();
        return BuildResult.Ok;
    }

    /// <summary>Turns a cell into road; roads of computer players carry their owner.</summary>
    private void PaveRoad(int row, int col, int owner)
    {
        var grids = _session.RuntimeGrids;
        var surface = (int)grids[GroundLayer].GetValue(row, col);
        if (surface is >= FirstRiverValue and <= LastRiverValue)
        {
            var (ground, variant) = RiverBridges[surface - FirstRiverValue];
            grids[GroundLayer].SetValue(row, col, (byte)ground);
            SetCell(row, col, RiverBridgeObject, variant);
            if (owner > PlayerOwner)
            {
                grids[OwnerLayer].SetValue(row, col, (byte)owner);
            }

            RefreshRoadTiles(row, col);
            return;
        }

        var block = Array.IndexOf(RoadSurfaces, surface);
        grids[GroundLayer].SetValue(row, col, (byte)(FirstRoadValue + (block * RoadBlockSize)));
        SetCell(row, col, NoBuilding, 0);
        if (owner > PlayerOwner)
        {
            grids[OwnerLayer].SetValue(row, col, (byte)owner);
        }

        RefreshRoadTiles(row, col);
    }

    private static bool IsSea(int ground) => ground is SeaGround or SeaOnly;

    private bool SeaCellFree(int row, int col)
    {
        if (!Inside(row, col))
        {
            return false;
        }

        var grids = _session.RuntimeGrids;
        var shape = grids[ShapeLayer].GetValue(row, col);
        return IsSea(grids[GroundLayer].GetValue(row, col)) && (shape == FlatShape || shape <= 3);
    }

    /// <summary>
    /// A bridge over the sea from a water cell on one shore to the water cell on the opposite shore (1080:3216 on
    /// water): it follows the main direction of the drag, both ends must be slopes facing each other.
    /// </summary>
    public BuildResult BuildBridge((int Row, int Col) from, (int Row, int Col) to)
    {
        var alongRows = Math.Abs(to.Row - from.Row) > Math.Abs(to.Col - from.Col);
        var dir = alongRows ? Math.Sign(to.Row - from.Row) : Math.Sign(to.Col - from.Col);
        if (dir == 0 || !SeaCellFree(from.Row, from.Col))
        {
            return BuildResult.BadGround;
        }

        (int Row, int Col) At(int i) => alongRows ? (from.Row + (i * dir), from.Col) : (from.Row, from.Col + (i * dir));
        var limit = alongRows ? Math.Abs(to.Row - from.Row) : Math.Abs(to.Col - from.Col);
        var far = 0;
        while (far < limit && SeaCellFree(At(far + 1).Row, At(far + 1).Col))
        {
            far++;
        }

        var grids = _session.RuntimeGrids;
        int s1 = grids[ShapeLayer].GetValue(from.Row, from.Col), s2 = grids[ShapeLayer].GetValue(At(far).Row, At(far).Col);
        if (!((s1 == 0 && s2 == 2) || (s1 == 2 && s2 == 0) || (s1 == 1 && s2 == 3) || (s1 == 3 && s2 == 1)))
        {
            return BuildResult.NotFlat;
        }

        var cells = new List<(int Row, int Col)>();
        for (var i = 0; i <= limit && SeaCellFree(At(i).Row, At(i).Col); i++)
        {
            var (r, c) = At(i);
            if (grids[OwnerLayer].GetValue(r, c) is var holder && holder != 0 && holder != PlayerOwner)
            {
                return BuildResult.Occupied;
            }

            cells.Add((r, c));
        }

        var paid = cells.Count(p => grids[OwnerLayer].GetValue(p.Row, p.Col) == 0);
        if (Money < paid * Economy.RoadCost)
        {
            return BuildResult.NotEnoughMoney;
        }

        foreach (var (r, c) in cells)
        {
            LayBridgeCell(r, c);
            grids[OwnerLayer].SetValue(r, c, PlayerOwner);
        }

        Book(LedgerItem.Misc, -paid * Economy.RoadCost);
        MapChanged?.Invoke();
        return BuildResult.Ok;
    }

    /// <summary>Tile of one bridge cell (1080:261a): ramp ends, otherwise a straight piece or the plain deck.</summary>
    private void LayBridgeCell(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        var shape = grids[ShapeLayer].GetValue(row, col);
        if (shape <= 3)
        {
            grids[GroundLayer].SetValue(row, col, (byte)(FirstSeaBridgeValue + shape));
            SetCell(row, col, SeaBridgeObject, shape);
            return;
        }

        bool Along(int r)
        {
            if (!Inside(r, col))
            {
                return false;
            }

            var variant = grids[VariantLayer].GetValue(r, col);
            var ground = grids[GroundLayer].GetValue(r, col);
            return variant is 0 or 2 or 4 && ground is >= FirstSeaBridgeValue and <= LastSeaBridgeValue;
        }

        var straight = Along(row + 1) || Along(row - 1);
        grids[GroundLayer].SetValue(row, col, (byte)(straight ? 99 : 100));
        SetCell(row, col, SeaBridgeObject, straight ? 4 : 5);
    }

    public bool IsSeaBridge(int row, int col) =>
        Inside(row, col) && _session.RuntimeGrids[GroundLayer].GetValue(row, col) is >= FirstSeaBridgeValue and <= LastSeaBridgeValue;

    /// <summary>
    /// Takes down the whole sea bridge a cell belongs to, in the direction of its variant; it costs nothing
    /// (the original counts the price but never books it).
    /// </summary>
    public bool RemoveSeaBridge(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        if (!IsSeaBridge(row, col) || grids[OwnerLayer].GetValue(row, col) > PlayerOwner)
        {
            return false;
        }

        int variant = grids[VariantLayer].GetValue(row, col);
        int r0 = row, c0 = col, r1 = row, c1 = col;
        if (variant is 2 or 4)
        {
            while (IsSeaBridge(r0 - 1, col)) { r0--; }
        }
        else if (variant is 3 or 5)
        {
            while (IsSeaBridge(row, c1 + 1)) { c1++; }
        }

        if (variant is 0 or 4)
        {
            while (IsSeaBridge(r1 + 1, col)) { r1++; }
        }
        else if (variant is 1 or 5)
        {
            while (IsSeaBridge(row, c0 - 1)) { c0--; }
        }

        for (var r = r0; r <= r1; r++)
        {
            for (var c = c0; c <= c1; c++)
            {
                if (IsSeaBridge(r, c))
                {
                    grids[GroundLayer].SetValue(r, c, SeaGround);
                    SetCell(r, c, NoBuilding, 0);
                    grids[OwnerLayer].SetValue(r, c, 0);
                }
            }
        }

        MapChanged?.Invoke();
        return true;
    }

    public bool RemoveRoad(int row, int col)
    {
        if (!IsRoad(row, col) || Money < Economy.RoadDemolishCost ||
            _session.RuntimeGrids[OwnerLayer].GetValue(row, col) > PlayerOwner)
        {
            return false;
        }

        var grids = _session.RuntimeGrids;
        RestoreGround(row, col);
        Book(LedgerItem.Misc, -Economy.RoadDemolishCost);
        RefreshRoadTiles(row, col);
        MapChanged?.Invoke();
        return true;
    }

    /// <summary>The ground under a road cell: its surface, or the river a bridge crosses.</summary>
    private void RestoreGround(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        var ground = (int)grids[GroundLayer].GetValue(row, col);
        if (ground > LastPlainRoadValue)
        {
            grids[GroundLayer].SetValue(row, col, (byte)(FirstRiverValue + Array.FindIndex(RiverBridges, b => b.Ground == ground)));
            SetCell(row, col, NoBuilding, 0);
            return;
        }

        grids[GroundLayer].SetValue(row, col, (byte)RoadSurfaces[(ground - FirstRoadValue) / RoadBlockSize]);
    }

    /// <summary>Takes a road away without anybody paying for it (sabotage).</summary>
    private void RipUpRoad(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        RestoreGround(row, col);
        grids[OwnerLayer].SetValue(row, col, 0);
        RefreshRoadTiles(row, col);
        _opponentSurvey = null;
        MapChanged?.Invoke();
    }

    /// <summary>The ground value the auto-tiling would give an existing road cell (for validation).</summary>
    public int ExpectedRoadValue(int row, int col)
    {
        if (_session.RuntimeGrids[GroundLayer].GetValue(row, col) > LastPlainRoadValue)
        {
            return _session.RuntimeGrids[GroundLayer].GetValue(row, col);
        }

        var block = (_session.RuntimeGrids[GroundLayer].GetValue(row, col) - FirstRoadValue) / RoadBlockSize;
        return FirstRoadValue + (block * RoadBlockSize) + RoadOffset(row, col);
    }

    /// <summary>Re-picks the tile variant of a road cell and its four neighbours from their connections.</summary>
    private void RefreshRoadTiles(int row, int col)
    {
        foreach (var (r, c) in new[] { (row, col), (row - 1, col), (row + 1, col), (row, col - 1), (row, col + 1) })
        {
            if (IsRoad(r, c) && _session.RuntimeGrids[GroundLayer].GetValue(r, c) <= LastPlainRoadValue)
            {
                _session.RuntimeGrids[GroundLayer].SetValue(r, c, (byte)ExpectedRoadValue(r, c));
            }
        }
    }

    /// <summary>
    /// Index inside a 15-tile STRASPOS block, derived from the connected neighbours:
    /// 0 col straight, 1 row straight, 2-5 T junctions, 6 cross, 7-10 curves, 11-14 slopes.
    /// Verified against the road tiles of all shipped scenarios.
    /// </summary>
    private int RoadOffset(int row, int col)
    {
        var shape = _session.RuntimeGrids[ShapeLayer].GetValue(row, col);
        if (shape <= 3)
        {
            return 11 + shape;
        }

        bool up = IsPaved(row - 1, col), down = IsPaved(row + 1, col);
        bool left = IsPaved(row, col - 1), right = IsPaved(row, col + 1);
        return (up, down, left, right) switch
        {
            (true, true, true, true) => 6,
            (true, false, true, true) => 2,
            (true, true, false, true) => 3,
            (false, true, true, true) => 4,
            (true, true, true, false) => 5,
            (true, false, true, false) => 7,
            (true, false, false, true) => 8,
            (false, true, false, true) => 9,
            (false, true, true, false) => 10,
            (true, _, false, false) or (_, true, false, false) => 1,
            _ => 0,
        };
    }

    // ------------------------------------------------------------------ terraforming

    /// <summary>
    /// Raises (+1) or lowers (-1) the south corner of a cell, i.e. vertex (row, col) of the height layer.
    /// Neighbouring vertices follow so that no slope gets steeper than one level.
    /// </summary>
    public BuildResult ChangeHeight(int row, int col, int delta, bool apply = true) =>
        ChangeHeight(row, col, delta, PlayerOwner, apply);

    /// <summary>The same for any owner; a computer player pays without checking its cash (1118:2C83).</summary>
    private BuildResult ChangeHeight(int row, int col, int delta, int owner, bool apply)
    {
        var grids = _session.RuntimeGrids;
        var heights = grids[HeightLayer];
        var plan = Inside(row, col) ? Terrain.PlanVertexChange(heights, row, col, delta) : null;
        if (plan is null)
        {
            return BuildResult.OutOfMap;
        }

        var cells = new HashSet<(int Row, int Col)>();
        foreach (var (r, c) in plan.Keys)
        {
            cells.Add((r, c));
            cells.Add((r, c + 1));
            cells.Add((r + 1, c));
            cells.Add((r + 1, c + 1));
        }

        foreach (var (r, c) in cells)
        {
            if (IsRoad(r, c))
            {
                return BuildResult.RoadInTheWay;
            }

            var building = grids[BuildingLayer].GetValue(r, c);
            if (building != NoBuilding && building != GameRules.PalmType)
            {
                return BuildResult.Occupied;
            }

            if (grids[OwnerLayer].GetValue(r, c) is not 0 and var other && other != owner)
            {
                return BuildResult.NotYours;
            }

            if (grids[GroundLayer].GetValue(r, c) >= 55)
            {
                return BuildResult.BadGround;
            }
        }

        // Palms on the touched cells go and are paid for (1118:0291, 1118:12C7).
        var palms = cells.Where(p => grids[BuildingLayer].GetValue(p.Row, p.Col) == GameRules.PalmType).ToList();
        long cost = palms.Count * Economy.PalmDemolishCost;
        foreach (var ((r, c), h) in plan)
        {
            int old = heights.GetValue(r, c);
            cost += delta > 0
                ? (old == 0 ? Economy.RaiseWaterToLandCost : Economy.RaiseLandCost)
                : (h == 0 ? Economy.SinkLandToWaterCost : Economy.SinkLandCost);
        }

        if (owner == PlayerOwner && cost > Money)
        {
            return BuildResult.NotEnoughMoney;
        }

        if (!apply)
        {
            return BuildResult.Ok;
        }

        foreach (var ((r, c), h) in plan)
        {
            heights.SetValue(r, c, (byte)h);
        }

        foreach (var (r, c) in palms)
        {
            SetCell(r, c, NoBuilding, grids[VariantLayer].GetValue(r, c) / PalmStages);
        }

        foreach (var (r, c) in cells)
        {
            RefreshTerrainCell(r, c);
        }

        if (owner == PlayerOwner)
        {
            Book(LedgerItem.Misc, -cost);
            Spent?.Invoke(row, col, cost);
        }
        else if (OpponentOf(owner) is { } opponent)
        {
            Charge(opponent, -cost);
        }

        MapChanged?.Invoke();
        return BuildResult.Ok;
    }

    private void RefreshTerrainCell(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        var h = grids[HeightLayer];
        int a = h.GetValue(row - 1, col - 1), b = h.GetValue(row - 1, col);
        int c = h.GetValue(row, col - 1), d = h.GetValue(row, col);
        var shape = Terrain.ShapeFor(a, b, c, d);
        if (shape < 0)
        {
            return;
        }

        grids[ShapeLayer].SetValue(row, col, (byte)shape);
        var min = Math.Min(Math.Min(a, b), Math.Min(c, d));
        var max = Math.Max(Math.Max(a, b), Math.Max(c, d));
        if (min == 0 && grids[BuildingLayer].GetValue(row, col) == GameRules.PalmType)
        {
            SetCell(row, col, NoBuilding, 0);
        }

        // An empty cell takes the ground of its height, as in the original: sea at 0, sand up to 2, grass from 3, between
        // them the border, whose variant says which side is low.
        if (grids[GroundLayer].GetValue(row, col) >= FirstRoadValue || grids[BuildingLayer].GetValue(row, col) != NoBuilding)
        {
            return;
        }

        var ground = min switch
        {
            0 => SeaGround,
            1 or 2 => max < 3 ? SandGround : TransitionGround,
            _ => GrassGround,
        };
        grids[GroundLayer].SetValue(row, col, (byte)ground);
        if (ground == TransitionGround)
        {
            grids[VariantLayer].SetValue(row, col, (byte)(min == 1 ? 1 : 0));
        }
    }
}
