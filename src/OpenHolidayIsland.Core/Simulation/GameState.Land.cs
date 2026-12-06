using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Roads and terraforming.</summary>
public sealed partial class GameState
{
    private const int FirstRoadValue = 10;
    private const int LastRoadValue = 54;
    private const int RoadBlockSize = 15;
    private const int GrassGround = 1;
    private const int SandGround = 0;
    private const int TransitionGround = 4;

    /// <summary>Surface (ground type) per road block of 15 tiles in STRASPOS: sand, grass, grass-sand.</summary>
    private static readonly int[] RoadSurfaces = [SandGround, GrassGround, TransitionGround];

    private static bool IsRoadValue(int ground) => ground is >= FirstRoadValue and <= LastRoadValue;

    public bool IsRoad(int row, int col) =>
        Inside(row, col) && IsRoadValue(_session.RuntimeGrids[GroundLayer].GetValue(row, col));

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

        if (Array.IndexOf(RoadSurfaces, (int)grids[GroundLayer].GetValue(row, col)) < 0)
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
        var block = Array.IndexOf(RoadSurfaces, (int)grids[GroundLayer].GetValue(row, col));
        grids[GroundLayer].SetValue(row, col, (byte)(FirstRoadValue + (block * RoadBlockSize)));
        SetCell(row, col, NoBuilding, 0);
        if (owner > PlayerOwner)
        {
            grids[OwnerLayer].SetValue(row, col, (byte)owner);
        }

        RefreshRoadTiles(row, col);
    }

    public bool RemoveRoad(int row, int col)
    {
        if (!IsRoad(row, col) || Money < Economy.RoadDemolishCost ||
            _session.RuntimeGrids[OwnerLayer].GetValue(row, col) > PlayerOwner)
        {
            return false;
        }

        var grids = _session.RuntimeGrids;
        var block = (grids[GroundLayer].GetValue(row, col) - FirstRoadValue) / RoadBlockSize;
        grids[GroundLayer].SetValue(row, col, (byte)RoadSurfaces[block]);
        Book(LedgerItem.Misc, -Economy.RoadDemolishCost);
        RefreshRoadTiles(row, col);
        MapChanged?.Invoke();
        return true;
    }

    /// <summary>Takes a road away without anybody paying for it (sabotage).</summary>
    private void RipUpRoad(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        var block = (grids[GroundLayer].GetValue(row, col) - FirstRoadValue) / RoadBlockSize;
        grids[GroundLayer].SetValue(row, col, (byte)RoadSurfaces[block]);
        grids[OwnerLayer].SetValue(row, col, 0);
        RefreshRoadTiles(row, col);
        _opponentSurvey = null;
        MapChanged?.Invoke();
    }

    /// <summary>The ground value the auto-tiling would give an existing road cell (for validation).</summary>
    public int ExpectedRoadValue(int row, int col)
    {
        var block = (_session.RuntimeGrids[GroundLayer].GetValue(row, col) - FirstRoadValue) / RoadBlockSize;
        return FirstRoadValue + (block * RoadBlockSize) + RoadOffset(row, col);
    }

    /// <summary>Re-picks the tile variant of a road cell and its four neighbours from their connections.</summary>
    private void RefreshRoadTiles(int row, int col)
    {
        foreach (var (r, c) in new[] { (row, col), (row - 1, col), (row + 1, col), (row, col - 1), (row, col + 1) })
        {
            if (IsRoad(r, c))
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

        bool up = IsRoad(row - 1, col), down = IsRoad(row + 1, col);
        bool left = IsRoad(row, col - 1), right = IsRoad(row, col + 1);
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
    public BuildResult ChangeHeight(int row, int col, int delta, bool apply = true)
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

            if (grids[OwnerLayer].GetValue(r, c) > PlayerOwner)
            {
                return BuildResult.NotYours;
            }

            if (grids[GroundLayer].GetValue(r, c) >= 55)
            {
                return BuildResult.BadGround;
            }
        }

        long cost = 0;
        foreach (var ((r, c), h) in plan)
        {
            int old = heights.GetValue(r, c);
            cost += delta > 0
                ? (old == 0 ? Economy.RaiseWaterToLandCost : Economy.RaiseLandCost)
                : (h == 0 ? Economy.SinkLandToWaterCost : Economy.SinkLandCost);
        }

        if (cost > Money)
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

        foreach (var (r, c) in cells)
        {
            RefreshTerrainCell(r, c);
        }

        Book(LedgerItem.Misc, -cost);
        Spent?.Invoke(row, col, cost);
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
        var old = grids[GroundLayer].GetValue(row, col);
        int ground;
        if (min == 0)
        {
            ground = SeaGround;
        }
        else if (old is GrassGround or TransitionGround or SandGround)
        {
            ground = old;
        }
        else
        {
            ground = max <= 2 ? SandGround : min <= 2 ? TransitionGround : GrassGround;
        }

        grids[GroundLayer].SetValue(row, col, (byte)ground);
        if (min == 0 && grids[BuildingLayer].GetValue(row, col) == GameRules.PalmType)
        {
            SetCell(row, col, NoBuilding, 0);
        }
    }
}
