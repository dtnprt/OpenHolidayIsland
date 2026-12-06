namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The big ships (kinds 0x22..0x24) as the original moves them (seg18:0324, seg20:0002..04f9): a busy harbour
/// sends one now and then; it comes from the nearest corner of the map over the open sea, along the rails of
/// ANIMDAT4.DAT like the boats, sounds its horn at the harbour, waits there and goes back to its corner. A ship that
/// runs into land turns away (DS:3C74) for some cells. <see cref="Figure.Wait"/> is its state (0 sailing, else the
/// ticks left in the harbour) and <see cref="Figure.Legs"/> the cells left on an evasive course.
/// </summary>
public sealed partial class GameState
{
    private const int ShipInHarbour = 100;
    private const int FirstHarbour = 0x58;
    private const int LastHarbour = 0x6b;

    // DS:3A02 by harbour orientation: where in front of the harbour the ship stops
    private static readonly (int Row, int Col)[] HarbourBerth = [(2, 0), (0, -1), (-1, 0), (0, 2)];

    // DS:3C74: eight orders of trying turns (in eighths) to get away from land
    private static readonly int[][] EvasiveTurns =
    [
        [1, -1, 2, -2, 3, -3], [2, -2, 1, -1, 3, -3], [3, -3, 1, -1, 2, -2], [-1, 2, -2, 3, -3, 1],
        [-1, 2, 1, -2, 3, -3], [1, 3, -2, 2, -3, -1], [2, -2, -1, 1, 3, -3], [-3, 3, -2, 2, -1, 1],
    ];

    private static int Eighth(int direction) => ((direction % 8) + 8) % 8;

    // outside the playable map the original sees open sea (seg1:3e0d, seg1:3e8d)
    private bool SeaCell(int row, int col) =>
        !Inner(row, col) || (_session.RuntimeGrids[GroundLayer].GetValue(row, col) == SeaGround &&
                             _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape);

    private bool ShipFree(int row, int col, bool figures) =>
        SeaCell(row, col) && BuildingObject(row, col) == NoBuilding &&
        (!figures || !_figures.Any(f => f.Row == row && f.Col == col && f.Kind is FigureKind.Whale or FigureKind.Shark or (>= FigureKind.Ship1 and <= FigureKind.Ship3) or FigureKind.BoatBlue or FigureKind.BoatRed));

    /// <summary>seg18:0324 for 0x22..0x24: a ship for the harbour whose origin is (row, col) starts at a corner.</summary>
    private void AddShip(int kind, int row, int col)
    {
        if (BoatPaths().Length < 128)
        {
            return;
        }

        var obj = BuildingObject(row, col);
        var (cr, cc) = NearestCorner(row, col);
        var berth = HarbourBerth[obj & 3];
        _figures.Add(new Figure
        {
            Kind = kind,
            Row = cr,
            Col = cc,
            HomeRow = cr,
            HomeCol = cc,
            GoalRow = row + berth.Row,
            GoalCol = col + berth.Col,
            Centered = true,
            Frame = ShipFirstFrame + ((kind - FigureKind.Ship1) * 8),
        });
    }

    /// <summary>seg20:0002: the side the harbour lies on decides how the ship lies at the berth.</summary>
    private int HarbourSide(Figure ship)
    {
        bool Harbour(int r, int c) => BuildingObject(r, c) is > 0x57 and < 0x6c;
        if (Harbour(ship.Row + 1, ship.Col) || Harbour(ship.Row - 1, ship.Col))
        {
            return 2;
        }

        return Harbour(ship.Row, ship.Col - 1) || Harbour(ship.Row, ship.Col + 1) ? 0 : -1;
    }

    private bool ShipBlocked(Figure ship, bool figures)
    {
        var (dr, dc) = Steps[ship.Direction];
        return !ShipFree(ship.Row + dr, ship.Col + dc, figures);
    }

    /// <summary>seg20:04f9: turn to a course with ten cells of open sea; false if the ship is to go.</summary>
    private bool ShipEvade(Figure ship)
    {
        var order = EvasiveTurns[_figureRandom.Next(8)];
        var found = false;
        foreach (var turn in order)
        {
            var direction = Eighth(ship.Direction + turn);
            var (dr, dc) = Steps[direction];
            var open = true;
            for (var s = 0; s <= 9 && open; s++)
            {
                open = SeaCell(ship.Row + (dr * s), ship.Col + (dc * s)) && Inner(ship.Row + (dr * s), ship.Col + (dc * s));
            }

            if (open)
            {
                ship.Legs = 9;
                ship.Direction = direction;
                found = true;
                break;
            }
        }

        var second = EvasiveTurns[_figureRandom.Next(8)];
        if (!found)
        {
            if (!SeaCell(ship.Row, ship.Col) || !Inner(ship.Row, ship.Col))
            {
                return false;
            }

            ship.Legs = 4;
            ship.Direction = Eighth(ship.Direction + second[0]);
        }

        return _figureRandom.Next(50) != 1;
    }

    /// <summary>One tick of a ship; false once it is gone.</summary>
    private bool MoveShip(Figure ship)
    {
        var paths = BoatPaths();
        if (paths.Length < 128)
        {
            return false;
        }

        if (ship.Wait == 0)
        {
            if (++ship.Step > 15)
            {
                ship.Step = 0;
                ship.Row += Steps[ship.Direction].Row;
                ship.Col += Steps[ship.Direction].Col;
            }

            var point = paths[(ship.Direction * 16) + ship.Step];
            if (point[0] == RailEndX && point[1] == RailEndY)
            {
                if (ship.Legs == 0)
                {
                    var direction = GoalDirection[GoalIndex(ship)];
                    if (direction < 0)
                    {
                        if (ship.Row == ship.HomeRow && ship.Col == ship.HomeCol)
                        {
                            return false;
                        }

                        if (ship.Row == ship.GoalRow && ship.Col == ship.GoalCol)
                        {
                            (ship.GoalRow, ship.GoalCol) = (ship.HomeRow, ship.HomeCol);
                            ship.Wait = ShipInHarbour;
                            var side = HarbourSide(ship);
                            if (side < 0)
                            {
                                return false;
                            }

                            ship.Direction = side;
                            Hear("NEBEL48B", ship.Row, ship.Col);
                        }
                    }
                    else
                    {
                        ship.Direction = direction;
                        ship.Step = PathStart[direction];
                    }

                    if (ship.Wait == 0 && ShipBlocked(ship, true) && !ShipEvade(ship))
                    {
                        return false;
                    }
                }
                else if (ShipBlocked(ship, false))
                {
                    return false;
                }
                else
                {
                    var (nr, nc) = (ship.Row + Steps[ship.Direction].Row, ship.Col + Steps[ship.Direction].Col);
                    if (nr is < 1 or > 249 || nc is < 1 or > 249)
                    {
                        return false;
                    }

                    ship.Legs--;
                }
            }
        }
        else
        {
            ship.Wait--;
        }

        PlaceShip(ship);
        return true;
    }

    /// <summary>seg18:6CBA: picture and points of a ship in the current view.</summary>
    private void PlaceShip(Figure ship)
    {
        var paths = BoatPaths();
        var step = Math.Clamp(ship.Step, 0, 15);
        if ((ship.Direction * 16) + step >= paths.Length || ship.Direction is < 0 or > 7)
        {
            return;
        }

        var at = paths[(Look(ship.Direction) * 16) + step];
        ship.Frame = ShipFirstFrame + ((ship.Kind - FigureKind.Ship1) * 8) + Look(paths[(ship.Direction * 16) + step][2]);
        ship.OffsetX = at[0];
        ship.OffsetY = at[1];
    }
}
