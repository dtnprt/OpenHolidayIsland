namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The cars of the businesses (kinds 0x11..0x16) on the lanes of the original (seg18:4c55 ff.): a car is in a
/// way (<see cref="Figure.Phase"/>) at a point (<see cref="Figure.Step"/>); the flag of the point says what
/// happens there: leave the cell, check the road ahead, change to a turning way. The two places of each
/// cell (DS cell maps) say which way is taken, so cars keep apart.
/// </summary>
public sealed partial class GameState
{
    private const int CarFirstFrame = 0x9b;
    private const int CarReach = 30;
    private const int MaxCarsPerBusiness = 4;
    private const int Free = 0xff;
    private static readonly int[] CarBusinessTypes = [0x1a, 0x0a, 0x1b];
    private static readonly (int Row, int Col)[] RoadSteps = [(1, 0), (-1, 0), (0, -1), (0, 1)];

    // Ground of the cell where a car starts -> its way (seg18 byGround).
    private static readonly Dictionary<int, int> StartWay = new()
    {
        [10] = 2,
        [0xc] = 2,
        [0xe] = 2,
        [0x10] = 2,
        [0x19] = 2,
        [0x1b] = 2,
        [0x1d] = 2,
        [0x1f] = 2,
        [0xb] = 0,
        [0xd] = 0,
        [0xf] = 0,
        [0x1a] = 0,
        [0x1c] = 0,
        [0x1e] = 0,
        [0x11] = 4,
        [0x20] = 4,
        [0x12] = 6,
        [0x21] = 6,
        [0x13] = 8,
        [0x22] = 8,
        [0x14] = 10,
        [0x23] = 10,
        [0x15] = 0xc,
        [0x24] = 0xc,
        [0x33] = 0xc,
        [0x16] = 0xe,
        [0x25] = 0xe,
        [0x34] = 0xe,
        [0x17] = 0x11,
        [0x26] = 0x11,
        [0x35] = 0x11,
        [0x18] = 0x12,
        [0x27] = 0x12,
        [0x36] = 0x12,
    };

    // Way -> (direction to look for the road, way of the turn round in the cell), -1: none.
    private static readonly (int Direction, int Way)[] TurnRound =
    [
        (0, 0x18), (1, 0x19), (2, 0x1a), (3, 0x1b), (-1, 0), (-1, 0), (-1, 0), (-1, 0),
        (-1, 0), (-1, 0), (-1, 0), (-1, 0), (0, 0x1c), (1, 0x1d), (2, 0x1e), (3, 0x1f),
        (0, 0x20), (1, 0x21), (3, 0x22), (2, 0x23), (3, 0x24), (2, 0x25), (0, 0x26), (1, 0x27),
    ];

    // End of a turning way (flag 0xff with a direction 4..0x13) -> (way, point) to go on with.
    private static readonly (int Way, int Point)[] Continue =
    [
        (1, 0xf), (0, 0xf), (3, 0xf), (2, 0xe), (0xd, 0xf), (0xc, 0xf), (0xf, 0xf), (0xe, 0xf),
        (0x11, 0xe), (0x10, 0xe), (0x13, 0xe), (0x12, 0xf), (0x15, 0xf), (0x14, 0xf), (0x17, 0xf), (0x16, 0xf),
    ];

    private readonly Dictionary<(int Row, int Col), (int First, int Second)> _lanes = [];
    private VehicleWays? _vehicleWays;
    private bool _vehicleWaysLoaded;

    private VehicleWays? Ways
    {
        get
        {
            if (!_vehicleWaysLoaded)
            {
                _vehicleWaysLoaded = true;
                _vehicleWays = VehicleWays.Load(_session.Installation);
            }

            return _vehicleWays;
        }
    }

    private (int First, int Second) Lane(int row, int col) => _lanes.TryGetValue((row, col), out var v) ? v : (Free, Free);

    private int GroundAt(int row, int col) => Inside(row, col) ? _session.RuntimeGrids[GroundLayer].GetValue(row, col) : 0;

    private bool RoadAhead(Figure car, int direction)
    {
        var (dr, dc) = RoadSteps[direction];
        int row = car.Row + dr, col = car.Col + dc;
        var ground = GroundAt(row, col);
        if (ground < 10)
        {
            return false;
        }

        return ground <= LastRoadValue || _session.RuntimeGrids[BuildingLayer].GetValue(row, col) is RiverBridgeObject or SeaBridgeObject;
    }

    private void CarLeave(Figure car)
    {
        _lanes[(car.Row, car.Col)] = (Free, Free);
    }

    private void CarEnter(Figure car)
    {
        var (first, second) = Lane(car.Row, car.Col);
        if (first == Free)
        {
            first = car.Phase;
        }
        else if (second == Free)
        {
            second = car.Phase;
        }

        _lanes[(car.Row, car.Col)] = (first, second);
    }

    private bool LaneFits(Figure car, int direction, int p1, int p2, int p3, int p4, int p5, int p6)
    {
        var (dr, dc) = RoadSteps[direction];
        var (m0, m1) = Lane(car.Row + dr, car.Col + dc);
        var ok = false;
        if (m1 == Free)
        {
            ok = m0 == p5 || m0 == p6;
            if (m0 == p4 || m0 == p3 || m0 == p2 || m0 == p1)
            {
                ok = true;
            }
        }

        if (m0 == Free && (m1 == p6 || m1 == p5 || m1 == p4 || m1 == p3 || m1 == p2 || m1 == p1))
        {
            ok = true;
        }

        return ok;
    }

    /// <summary>Is the way on in <paramref name="direction"/> blocked by traffic that does not fit the car's lane (seg18:5386)?</summary>
    private bool CarBlocked(Figure car, int direction)
    {
        var (dr, dc) = RoadSteps[direction];
        int row = car.Row + dr, col = car.Col + dc;
        var (m0, m1) = Lane(row, col);
        if (m0 == Free && m1 == Free)
        {
            return false;
        }

        var g = GroundAt(row, col);
        return car.Phase switch
        {
            0 or 9 or 10 or 0xc or 0x10 or 0x16 => !LaneFits(car, direction, 0x17, 0x11, g is 0x12 or 0x21 ? 6 : 0xd, 0xb, 5, 1),
            1 or 5 or 6 or 0xd or 0x11 or 0x17 => !LaneFits(car, direction, 0x16, 0x10, g is 0x14 or 0x23 ? 10 : 0xc, 9, 7, 0),
            2 or 4 or 0xb or 0xe or 0x13 or 0x15 => !LaneFits(car, direction, 0x14, 0x12, g is 0x13 or 0x22 ? 8 : 0xf, 7, 5, 3),
            3 or 7 or 8 or 0xf or 0x12 or 0x14 => !LaneFits(car, direction, 0x15, 0x13, g is 0x11 or 0x20 ? 4 : 0xe, 0xb, 9, 2),
            _ => false,
        };
    }

    private void CarReserve(Figure car, int direction)
    {
        var ways = Ways!;
        var (dr, dc) = RoadSteps[direction];
        int row = car.Row + dr, col = car.Col + dc;
        var (first, second) = Lane(row, col);
        var g = GroundAt(row, col);
        if (first == Free)
        {
            if (g > 9)
            {
                first = ways.Next(g, direction);
            }
        }
        else if (second == Free && g > 9)
        {
            second = ways.Next(g, direction);
        }

        _lanes[(row, col)] = (first, second);
        _lanes[(car.Row, car.Col)] = (Free, Free);
    }

    private void CarSwitch(Figure car, int ahead, int way)
    {
        if (!RoadAhead(car, ahead))
        {
            if (way is 5 or 7 or 9 or 0xb && _figureRandom.Next(100) >= 0x3c)
            {
                return;
            }

            CarLeave(car);
            car.Phase = way;
            CarEnter(car);
        }
        else
        {
            var (m0, m1) = Lane(car.Row, car.Col);
            if (((m0 == Free && m1 == car.Phase) || (m1 == Free && m0 == car.Phase)) && _figureRandom.Next(100) < 0x32)
            {
                CarLeave(car);
                car.Phase = way;
                CarEnter(car);
            }
        }
    }

    private static int WayDirection(int way) => way switch
    {
        0 or 9 or 10 or 0xc or 0x10 or 0x16 => 0,
        1 or 5 or 6 or 0xd or 0x11 or 0x17 => 1,
        2 or 4 or 0xb or 0xe or 0x13 or 0x15 => 2,
        3 or 7 or 8 or 0xf or 0x12 or 0x14 => 3,
        _ => -1,
    };

    private void CarFrame(Figure car)
    {
        var ways = Ways!;
        var direction = ways.Way(car.Phase, car.Step, 2);
        if (direction < 8)
        {
            car.Frame = CarFirstFrame + ((car.Kind - FigureKind.Car1) * 8) + Look(direction);
        }

        var lane = car.Phase is >= 0 and < 40 ? ViewWays[View][car.Phase] : car.Phase; // DS:34E0
        car.OffsetX = ways.Way(lane, car.Step, 0);
        car.OffsetY = ways.Way(lane, car.Step, 1);
        if (GroundAt(car.Row, car.Col) is 0x60 or 0x61 or 99 or 100)
        {
            car.OffsetY -= 9;
        }
    }

    /// <summary>One step of a car along its way (seg18 MoveVehicle).</summary>
    /// <summary>
    /// A car that has to wait honks where it can be heard and gives up now and then (1068:68F1): one time in a
    /// hundred it is taken off the road. True if it was.
    /// </summary>
    private bool Honk(Figure car)
    {
        if (Math.Abs(car.Row - FigureFocus.Row) > SceneReach || Math.Abs(car.Col - FigureFocus.Col) > SceneReach)
        {
            return false;
        }

        if (_figureRandom.Next(100) == 1)
        {
            CarLeave(car);
            _figures.Remove(car);
            return true;
        }

        var sound = (int)car.Kind switch
        {
            0x11 => "HUPE3",
            >= 0x12 and <= 0x14 => "HUPE",
            _ => _figureRandom.Next(3) == 1 ? "BIKE38B" : "CHIKLI8B",
        };
        Hear(sound, car.Row, car.Col);
        return false;
    }

    private void MoveCar(Figure car)
    {
        if (Ways is not { } ways || !_figures.Contains(car))
        {
            return;
        }

        car.Step++;
        var ground = GroundAt(car.Row, car.Col);
        switch (ways.Way(car.Phase, car.Step, 3))
        {
            case 1:
                if (car.Phase < TurnRound.Length && TurnRound[car.Phase].Direction >= 0 && !RoadAhead(car, TurnRound[car.Phase].Direction))
                {
                    CarLeave(car);
                    car.Phase = TurnRound[car.Phase].Way;
                    car.Step = 0;
                }

                var direction = WayDirection(car.Phase);
                if (direction >= 0)
                {
                    if (!CarBlocked(car, direction))
                    {
                        CarReserve(car, direction);
                    }
                    else if (car.Step != 0)
                    {
                        car.Step--;
                        if (Honk(car))
                        {
                            return;
                        }
                    }
                }

                break;
            case 2:
                if (ground is 0xc or 0xd or 0x10 or 0x1b or 0x1c or 0x1f && !CarBlocked(car, 3))
                {
                    CarSwitch(car, 0, 7);
                }

                break;
            case 3:
                if (ground is 0xc or 0xf or 0x10 or 0x1b or 0x1e or 0x1f && (!RoadAhead(car, 0) || !CarBlocked(car, 2)))
                {
                    CarSwitch(car, 0, 4);
                }

                break;
            case 4:
                if (ground is 0xe or 0xf or 0x10 or 0x1d or 0x1e or 0x1f && !CarBlocked(car, 2))
                {
                    CarSwitch(car, 1, 0xb);
                }

                break;
            case 5:
                if (ground is 0xd or 0xe or 0x10 or 0x1c or 0x1d or 0x1f && (!RoadAhead(car, 1) || !CarBlocked(car, 3)))
                {
                    CarSwitch(car, 1, 8);
                }

                break;
            case 6:
                if (ground is 0xe or 0xd or 0x10 or 0x1d or 0x1c or 0x1f && !CarBlocked(car, 0))
                {
                    CarSwitch(car, 2, 9);
                }

                break;
            case 7:
                if (ground is 0xd or 0xc or 0x10 or 0x1c or 0x1b or 0x1f && (!RoadAhead(car, 2) || !CarBlocked(car, 1)))
                {
                    CarSwitch(car, 2, 6);
                }

                break;
            case 8:
                if (ground is 0xc or 0xf or 0x10 or 0x1b or 0x1e or 0x1f && !CarBlocked(car, 1))
                {
                    CarSwitch(car, 3, 5);
                }

                break;
            case 9:
                if (ground is 0xe or 0xf or 0x10 or 0x1d or 0x1e or 0x1f && (!RoadAhead(car, 3) || !CarBlocked(car, 0)))
                {
                    CarSwitch(car, 3, 10);
                }

                break;
            case 0xff:
                var exit = ways.Way(car.Phase, car.Step, 2);
                if (exit <= 3)
                {
                    if (RoadAhead(car, exit))
                    {
                        var (dr, dc) = RoadSteps[exit];
                        car.Row += dr;
                        car.Col += dc;
                        car.Phase = ways.Next(GroundAt(car.Row, car.Col), exit);
                    }
                    else
                    {
                        Explode(car.Row, car.Col, sound: false); // the original leaves a puff at a dead end
                        CarLeave(car);
                        _figures.Remove(car);
                        return;
                    }

                    car.Step = 0;
                }
                else if (exit <= 0x13)
                {
                    car.Phase = Continue[exit - 4].Way;
                    car.Step = Continue[exit - 4].Point;
                }

                break;
        }

        CarFrame(car);
    }

    /// <summary>
    /// The vehicles of a business follow its utilisation, one for every twenty percent (seg2:15dd): more
    /// are put on a road close to it, fewer are taken away.
    /// </summary>
    private void AdjustCars()
    {
        if (Ways is null)
        {
            return;
        }

        foreach (var b in _buildings.Values.Where(b => CarBusinessTypes.Contains(b.Type) &&
                     Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) < CarReach).ToList())
        {
            var own = _figures.Where(f => f.Kind is >= FigureKind.Car1 and <= FigureKind.Car6 && f.GoalRow == b.Row && f.GoalCol == b.Col).ToList();
            var wanted = Math.Clamp((b.Utilisation - 1) / 20, 0, MaxCarsPerBusiness);
            if (own.Count < wanted)
            {
                AddCar(b);
            }
            else if (own.Count > wanted + 1 && own.Count > 0)
            {
                CarLeave(own[^1]);
                _figures.Remove(own[^1]);
            }
        }
    }

    private void AddCar(PlacedBuilding home)
    {
        for (var r = 1; r <= 10; r++)
        {
            for (var row = home.Row - r; row <= home.Row + 1 + r; row++)
            {
                for (var col = home.Col - r; col <= home.Col + 1 + r; col++)
                {
                    var edge = row == home.Row - r || row == home.Row + 1 + r || col == home.Col - r || col == home.Col + 1 + r;
                    if (!edge || !IsRoad(row, col) || Lane(row, col) != (Free, Free) || !StartWay.TryGetValue(GroundAt(row, col), out var way))
                    {
                        continue;
                    }

                    var car = new Figure
                    {
                        Kind = FigureKind.Car1 + _figureRandom.Next(6),
                        Row = row,
                        Col = col,
                        GoalRow = home.Row,
                        GoalCol = home.Col,
                        Centered = true,
                        Phase = way,
                    };
                    CarEnter(car);
                    CarFrame(car);
                    _figures.Add(car);
                    return;
                }
            }
        }
    }
}
