namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The view the map is seen in (DS:007C, 0..3, a quarter turn each). Like the original, the figures are kept for
/// the view: moving figures take their picture and their points within a cell from tables per view, and the scenes
/// at buildings stand on the cell that is seen at the same place of the turned building. Turning the map puts
/// every figure right at once (seg18:7A14).
/// </summary>
public sealed partial class GameState
{
    private const int Views = 4;

    // DS:3430: the rail of ANIMDAT3 drawn for a rail of view 0 (planes, helicopter).
    private static readonly int[][] ViewRails =
    [
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15],
        [6, 7, 0, 1, 2, 3, 4, 5, 6, 14, 2, 0, 9, 4, 15, 12],
        [4, 5, 6, 7, 0, 1, 2, 3, 4, 15, 8, 6, 14, 2, 12, 9],
        [2, 3, 4, 5, 6, 7, 0, 1, 11, 12, 6, 4, 15, 0, 9, 14],
    ];

    // DS:34E0: the lane of the cars drawn for a lane of view 0.
    private static readonly int[][] ViewWays =
    [
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39],
        [2, 3, 1, 0, 6, 7, 8, 9, 10, 11, 4, 5, 14, 15, 17, 16, 19, 18, 12, 13, 22, 23, 21, 20, 26, 27, 25, 24, 30, 31, 33, 32, 35, 34, 28, 29, 38, 39, 37, 36],
        [1, 0, 3, 2, 8, 9, 10, 11, 4, 5, 6, 7, 17, 16, 18, 19, 13, 12, 14, 15, 21, 20, 23, 22, 25, 24, 27, 26, 33, 32, 34, 35, 29, 28, 30, 31, 37, 36, 39, 38],
        [3, 2, 0, 1, 10, 11, 4, 5, 6, 7, 8, 9, 18, 19, 12, 13, 15, 14, 17, 16, 23, 22, 20, 21, 27, 26, 24, 25, 34, 35, 28, 29, 31, 30, 33, 32, 39, 38, 36, 37],
    ];

    // DS:34B0: cell of a scene from the building's origin, three rows per view.
    private static readonly (int Row, int Col)[][] ActivityCells =
    [
        [(1, 1), (2, 2), (3, 3)], [(0, 1), (0, 2), (0, 3)], [(0, 0), (0, 0), (0, 0)], [(1, 0), (2, 0), (3, 0)],
    ];

    // DS:31E0 for the big harbours 0x68..0x6B and DS:3A58 for the show 0x7B/0x7C, per view.
    private static readonly (int Row, int Col)[][] CraneCells =
    [
        [(0, 2), (2, 1), (1, 2), (2, 0)], [(0, 2), (0, 1), (1, 2), (0, 0)], [(0, 0), (0, 1), (1, 0), (0, 0)], [(0, 0), (2, 1), (1, 0), (2, 0)],
    ];

    private static readonly (int Row, int Col)[][] ShowCells = [[(0, 1), (1, 0)], [(0, 1), (0, 0)], [(0, 0), (0, 0)], [(0, 0), (1, 0)]];

    // DS:3356 (+ kind * 2): first picture of the runway lights 0x35..0x3A per view.
    private static readonly int[][] RunwayLightFrames =
    [
        [478, 482, 486, 490, 494, 498], [482, 478, 490, 486, 498, 494], [478, 482, 486, 490, 494, 498], [482, 478, 490, 486, 498, 494],
    ];

    // seg20:0745 / 0A14 / 0CE3 / 0E6D: offset of the runway lights 0x35..0x38 per view and remaining step.
    private static readonly (int X, int Y)[][][] RunwayLightSteps =
    [
        [[(0, 14), (24, 1), (16, 5), (8, 9)], [(28, 14), (4, 1), (12, 4), (20, 9)], [(7, 11), (22, 2)], [(26, 12), (11, 3)]],
        [[(28, 14), (4, 1), (12, 4), (20, 9)], [(24, 1), (0, 14), (8, 9), (16, 5)], [(25, 11), (10, 2)], [(23, 3), (8, 12)]],
        [[(24, 1), (0, 14), (8, 9), (16, 5)], [(4, 1), (28, 14), (20, 9), (12, 4)], [(22, 2), (7, 11)], [(11, 3), (26, 12)]],
        [[(4, 1), (28, 14), (20, 9), (12, 4)], [(0, 14), (24, 1), (16, 5), (8, 9)], [(10, 2), (25, 11)], [(8, 12), (23, 3)]],
    ];

    // DS:3CD4: in one view all whales swim the same way.
    private static readonly (int Row, int Col)[] WhaleSteps = [(-1, 1), (-1, -1), (1, -1), (1, 1)];

    /// <summary>The view the figures are kept for, 0..3 (the renderer's rotation).</summary>
    public int View { get; private set; }

    /// <summary>Turns the figures to another view (seg18:7A14).</summary>
    public void SetView(int view)
    {
        view &= Views - 1;
        if (view == View)
        {
            return;
        }

        View = view;
        foreach (var figure in _figures.ToArray())
        {
            Reorient(figure);
        }
    }

    /// <summary>DS:33F0: the picture of a direction in the current view.</summary>
    private int Look(int direction) => ((direction & 7) + 8 - (2 * View)) % 8;

    // Kinds of scenes standing at a building, by row of DS:34B0 (seg18:7A14).
    private static int ScenePair(int kind) => kind switch
    {
        0x1a or 0x1b or 0x28 or 0x31 or 0x3b or 0x3f or 0x44 or 0x45 or (>= 0x47 and <= 0x4c) => 0,
        (>= 0x1c and <= 0x1f) or 0x32 or 0x34 or 0x3c or 0x3d or 0x40 or (>= 0x4d and <= 0x50) => 1,
        0x3e => 2,
        _ => -1,
    };

    private void Reorient(Figure figure)
    {
        var pair = ScenePair(figure.Kind);
        if (pair >= 0 || figure.Kind is 0x33 or 0x41)
        {
            if (BuildingAt(figure.Row, figure.Col) is not { } building)
            {
                return;
            }

            var (dr, dc) = pair >= 0
                ? ActivityCells[View][pair]
                : figure.Kind == 0x33
                    ? CraneCells[View][Math.Clamp(building.Type - BigHarbourFirst, 0, 3)]
                    : ShowCells[View][Math.Clamp(building.Type - ShowFirst, 0, 1)];
            figure.Row = building.Row + dr;
            figure.Col = building.Col + dc;
            return;
        }

        switch (figure.Kind)
        {
            case >= FigureKind.PlaneA and <= FigureKind.PlaneC:
                PlacePlane(figure);
                break;
            case >= FigureKind.Car1 and <= FigureKind.Car6 when Ways is not null:
                CarFrame(figure);
                break;
            case FigureKind.BoatBlue or FigureKind.BoatRed:
                PlaceBoat(figure);
                break;
            case >= FigureKind.Ship1 and <= FigureKind.Ship3:
                PlaceShip(figure);
                break;
            case FigureKind.Helicopter:
                PlaceHelicopter(figure);
                break;
            case >= 0x35 and <= 0x3a:
                RunwayLightOffset(figure);
                figure.Frame = RunwayLightFrames[View][figure.Kind - 0x35] + figure.Step;
                break;
        }
    }
}
