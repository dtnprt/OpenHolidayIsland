using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Moving figures on the map (whales, sharks, oil slicks). They are decoration: the simulation does not read them.
/// They run on their own random numbers so that watching the sea never changes how a game goes.
/// </summary>
public sealed partial class GameState
{
    // Pictures of ANIMDAT1 (rows) and the sequence tables DS:3BB2 of the original.
    private const int OilFirstFrame = 399;
    private const int WhaleFrameBase = 0x18;
    private const int OilTag = 1;
    private const int SharkTag = 2;
    private const int WhaleTicksPerCell = 28;
    private const int WhaleLife = 700;
    private const int SharkLife = 255;
    private const int OilLife = 30;
    private const int MaxWhales = 2;

    private static readonly int[] FrameSequence =
    [
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34,
        35, 29, 29, 29, 29, 29, 28, 27, 26, 25, 24, 23, 23, 23, 23, 23, 23,
    ];

    // Step of a whale per tour (DS:3CD4, view 0): towards one of the four map sides.
    private static readonly (int Row, int Col)[] WhaleSteps = [(-1, 1), (-1, -1), (1, -1), (1, 1)];

    // Steps (row, column) per direction 0..7 (DS:3660) and the first count of a path in that direction (DS:3C64).
    private static readonly (int Row, int Col)[] Steps = [(-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1)];
    private static readonly int[] PathStart = [8, 8, 8, 8, 7, 7, 7, 7];

    // Direction towards the goal from "goal is above / below / left / right" (DS:3792), -1 = already there.
    private static readonly int[] GoalDirection = [-1, 0, 4, -1, 2, 1, 3, -1, 6, 7, 5, -1, -1, -1, -1, -1];

    private const int BoatFirstFrame = 0x123;
    private const int MaxBoats = 5;
    private const int HarborReach = 24;

    private const int CarFirstFrame = 0x9b;
    private const int CarTicksPerCell = 8;
    private const int CarReach = 30;
    private const int MaxCarsPerBusiness = 4;
    private static readonly int[] CarBusinessTypes = [0x1a, 0x0a, 0x1b];
    private const int ShipFirstFrame = 0x133;
    private const int ShipDistance = 22;
    private const int ShipWait = 150;
    private const int ShipTicksPerCell = 10;
    private const int PlaneFirstFrame = 0x6b;
    private const int ShadowFirstFrame = 0x83;
    private const int PlaneStartAltitude = 220;
    private const int PlaneTicksPerCell = 6;
    private const int PlaneDistance = 40;
    private const int PlaneApproach = 14;

    private int[][]? _boatPaths;

    private readonly List<Figure> _figures = [];
    private readonly Random _figureRandom = new(1996);

    public IReadOnlyList<Figure> Figures => _figures;

    /// <summary>The cell in the middle of what the player sees: whales and the like show up around it.</summary>
    public (int Row, int Col) FigureFocus { get; set; } = (125, 125);

    /// <summary>Lets every figure take one step (the original does this about ten times a second).</summary>
    public void AnimateFigures()
    {
        for (var i = _figures.Count - 1; i >= 0; i--)
        {
            var figure = _figures[i];
            figure.Age++;
            if (figure.Life > 0 && figure.Age >= figure.Life)
            {
                if (figure.Kind == FigureKind.OilSlick1 || figure.Kind is FigureKind.OilSlick2 or FigureKind.OilSlick3)
                {
                    figure.Age = 0; // the slick breathes until the all-clear
                }
                else
                {
                    _figures.RemoveAt(i);
                    continue;
                }
            }

            switch (figure.Kind)
            {
                case FigureKind.Whale:
                    MoveWhale(figure, i);
                    break;
                case >= FigureKind.PlaneA and <= FigureKind.PlaneC:
                    if (!MovePlane(figure))
                    {
                        _figures.RemoveAll(f => f == figure || (f.Kind == figure.Kind + 3 && f.Tag == figure.Tag));
                        i = Math.Min(i, _figures.Count);
                    }

                    break;
                case >= FigureKind.Car1 and <= FigureKind.Car6:
                    MoveCar(figure);
                    break;
                case >= FigureKind.Ship1 and <= FigureKind.Ship3:
                    if (!MoveShip(figure))
                    {
                        _figures.Remove(figure);
                        i = Math.Min(i, _figures.Count);
                    }

                    break;
                case FigureKind.ShadowA or FigureKind.ShadowA + 1 or FigureKind.ShadowA + 2:
                    break;
                case FigureKind.BoatBlue or FigureKind.BoatRed:
                    if (!MoveBoat(figure))
                    {
                        _figures.RemoveAt(i);
                    }

                    break;
                case FigureKind.OilSlick1 or FigureKind.OilSlick2 or FigureKind.OilSlick3:
                    figure.Frame = ((figure.Kind - FigureKind.OilSlick1) * 3) + OilFirstFrame + (figure.Age / 10 % 3);
                    break;
            }
        }

        if (!_figures.Any(f => f.Kind is >= FigureKind.PlaneA and <= FigureKind.PlaneC) && _figureRandom.Next(250) == 0)
        {
            AddPlane();
        }

        if (_figureRandom.Next(40) == 0)
        {
            AdjustCars();
        }

        if (!_figures.Any(f => f.Kind is >= FigureKind.Ship1 and <= FigureKind.Ship3) && _figureRandom.Next(200) == 0)
        {
            AddShip();
        }

        if (_figures.Count(f => f.Kind is FigureKind.BoatBlue or FigureKind.BoatRed) < MaxBoats && _figureRandom.Next(80) == 0)
        {
            AddBoat();
        }

        if (_figures.Count(f => f.Kind == FigureKind.Whale) < MaxWhales && _figureRandom.Next(300) == 0)
        {
            AddWhale();
        }
    }

    private bool OpenWater(int row, int col) =>
        Inside(row, col) && IsOpenSea(row, col) && _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape &&
        !_figures.Any(f => f.Row == row && f.Col == col);

    private void AddWhale()
    {
        for (var tries = 0; tries < 40; tries++)
        {
            int row = FigureFocus.Row + _figureRandom.Next(-14, 15), col = FigureFocus.Col + _figureRandom.Next(-14, 15);
            if (!OpenWater(row, col))
            {
                continue;
            }

            var age = WhaleTicksPerCell - ((row + col) % WhaleTicksPerCell);
            _figures.Add(new Figure
            {
                Kind = FigureKind.Whale,
                Row = row,
                Col = col,
                Age = age,
                Life = age + WhaleLife,
                Frame = FrameSequence[((age + row + col) % WhaleTicksPerCell) + 0x16] + WhaleFrameBase,
            });
            return;
        }
    }

    private void MoveWhale(Figure whale, int index)
    {
        whale.Frame = FrameSequence[(whale.Age % WhaleTicksPerCell) + 0x16] + WhaleFrameBase;
        if (whale.Age % WhaleTicksPerCell != 0)
        {
            return;
        }

        var (dr, dc) = WhaleSteps[(whale.Row + whale.Col) % WhaleSteps.Length];
        int row = whale.Row + dr, col = whale.Col + dc;
        if (OpenWater(row, col))
        {
            whale.Row = row;
            whale.Col = col;
        }
        else
        {
            _figures.RemoveAt(index);
        }
    }

    /// <summary>A shark's fin in the water where a saboteur let it loose.</summary>
    private void AddShark(int row, int col) =>
        _figures.Add(new Figure
        {
            Kind = FigureKind.Shark,
            Row = row,
            Col = col,
            Life = SharkLife * 1000,
            Tag = SharkTag,
            Frame = FrameSequence[((row + col) % 12) + 10] + WhaleFrameBase,
        });

    private void RemoveSharks(int row, int col) =>
        _figures.RemoveAll(f => f.Tag == SharkTag && f.Row == row && f.Col == col);

    /// <summary>Oil spreads over the sea around the point where the tanker broke up.</summary>
    private void AddOilSlicks(int row, int col)
    {
        const int Radius = 6;
        for (var r = row - Radius; r <= row + Radius; r++)
        {
            for (var c = col - Radius; c <= col + Radius; c++)
            {
                if (OpenWater(r, c) && ((r * 7) + (c * 13)) % 3 == 0)
                {
                    _figures.Add(new Figure
                    {
                        Kind = FigureKind.OilSlick1 + ((r + c) % 3),
                        Row = r,
                        Col = c,
                        Life = OilLife,
                        Age = (r * c) % OilLife,
                        Tag = OilTag,
                        Frame = OilFirstFrame,
                    });
                }
            }
        }
    }

    private void RemoveOilSlicks() => _figures.RemoveAll(f => f.Tag == OilTag);

    /// <summary>Points of the paths of boats (ANIMDAT4.DAT): 16 per direction, each x, y and the picture direction.</summary>
    private int[][] BoatPaths()
    {
        if (_boatPaths is not null)
        {
            return _boatPaths;
        }

        try
        {
            using var stream = _session.Installation.OpenDataFile("ANIMDAT4.DAT");
            _boatPaths = [.. Data.LegacyFixedColumnTableReader.Read(stream, 3, 128).Select(r => r.Values.ToArray())];
        }
        catch (FileNotFoundException)
        {
            _boatPaths = [];
        }

        return _boatPaths;
    }

    private bool FreeWater(int row, int col) =>
        Inside(row, col) && _session.RuntimeGrids[GroundLayer].GetValue(row, col) == SeaGround &&
        _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape &&
        _session.RuntimeGrids[BuildingLayer].GetValue(row, col) == NoBuilding &&
        !_figures.Any(f => f.Row == row && f.Col == col && f.Kind is FigureKind.BoatBlue or FigureKind.BoatRed);

    /// <summary>A small boat leaves one of the harbours near the view.</summary>
    private void AddBoat()
    {
        if (BoatPaths().Length == 0)
        {
            return;
        }

        var harbors = _buildings.Values
            .Where(b => b.Info.Category == BuildingCategory.Harbor &&
                        Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) < HarborReach)
            .ToList();
        if (harbors.Count == 0)
        {
            return;
        }

        var harbor = harbors[_figureRandom.Next(harbors.Count)];
        for (var tries = 0; tries < 30; tries++)
        {
            int row = harbor.Row + _figureRandom.Next(-4, 5), col = harbor.Col + _figureRandom.Next(-4, 5);
            if (!FreeWater(row, col))
            {
                continue;
            }

            var boat = new Figure
            {
                Kind = _figureRandom.Next(2) == 0 ? FigureKind.BoatBlue : FigureKind.BoatRed,
                Row = row,
                Col = col,
                Centered = true,
                Direction = _figureRandom.Next(8),
            };
            NewBoatGoal(boat);
            SteerBoat(boat);
            boat.Frame = (boat.Kind == FigureKind.BoatBlue ? BoatFirstFrame : BoatFirstFrame + 8) + boat.Direction;
            _figures.Add(boat);
            return;
        }
    }

    private bool NewBoatGoal(Figure boat)
    {
        for (var tries = 0; tries < 20; tries++)
        {
            int row = boat.Row + _figureRandom.Next(5) - 2, col = boat.Col + _figureRandom.Next(5) - 2;
            if (FreeWater(row, col))
            {
                boat.GoalRow = row;
                boat.GoalCol = col;
                return true;
            }
        }

        return false;
    }

    private void SteerBoat(Figure boat)
    {
        var index = (boat.GoalRow < boat.Row ? 1 : 0) + (boat.Row < boat.GoalRow ? 2 : 0) + (boat.GoalCol < boat.Col ? 4 : 0) + (boat.Col < boat.GoalCol ? 8 : 0);
        var direction = GoalDirection[index];
        if (direction < 0)
        {
            NewBoatGoal(boat);
            return;
        }

        boat.Direction = direction;
        boat.Age = PathStart[direction];
    }

    /// <summary>One tick of a boat along its path: sixteen ticks per cell (the original's ANIMDAT4 path).</summary>
    private bool MoveBoat(Figure boat)
    {
        var paths = BoatPaths();
        if (paths.Length < 128)
        {
            return false;
        }

        // Age counts the points of the path; Life is unused for boats.
        if (boat.Age > 15)
        {
            boat.Age = 0;
            var (dr, dc) = Steps[boat.Direction];
            boat.Row += dr;
            boat.Col += dc;
        }

        var point = paths[(boat.Direction * 16) + boat.Age];
        if (point[0] == 0x1f && point[1] == 0xf)
        {
            SteerBoat(boat);
            var (dr, dc) = Steps[boat.Direction];
            if (!FreeWater(boat.Row + dr, boat.Col + dc))
            {
                if (!NewBoatGoal(boat))
                {
                    return false;
                }

                SteerBoat(boat);
                (dr, dc) = Steps[boat.Direction];
                if (!FreeWater(boat.Row + dr, boat.Col + dc))
                {
                    return false;
                }
            }

            point = paths[(boat.Direction * 16) + boat.Age];
        }

        boat.OffsetX = point[0];
        boat.OffsetY = point[1];
        boat.Frame = point[2] + (boat.Kind == FigureKind.BoatBlue ? BoatFirstFrame : BoatFirstFrame + 8);
        return true;
    }

    private static int PlaneTag;

    /// <summary>A plane comes in to land at an airport near the view; its shadow runs along the ground.</summary>
    private void AddPlane()
    {
        var airports = _buildings.Values
            .Where(b => b.Info.Category == BuildingCategory.Airport &&
                        Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) < HarborReach)
            .ToList();
        if (airports.Count == 0)
        {
            return;
        }

        var airport = airports[_figureRandom.Next(airports.Count)];
        var direction = _figureRandom.Next(8);
        var (dr, dc) = Steps[direction];
        double x = airport.Row - (dr * PlaneDistance), y = airport.Col - (dc * PlaneDistance);
        var shorten = 0;
        while (!Inside((int)x, (int)y) && shorten++ < PlaneDistance)
        {
            x += dr;
            y += dc;
        }

        var tag = ++PlaneTag;
        var kind = FigureKind.PlaneA + _figureRandom.Next(3);
        Figure Make(int k, int altitude) => new()
        {
            Kind = k,
            Direction = direction,
            X = x,
            Y = y,
            Row = (int)Math.Round(x),
            Col = (int)Math.Round(y),
            GoalRow = airport.Row,
            GoalCol = airport.Col,
            Altitude = altitude,
            Tag = tag,
            Frame = ((k < FigureKind.ShadowA ? k - FigureKind.PlaneA : k - FigureKind.ShadowA) * 8) + (k < FigureKind.ShadowA ? PlaneFirstFrame : ShadowFirstFrame) + direction,
        };
        _figures.Add(Make(kind + 3, 0));
        _figures.Add(Make(kind, PlaneStartAltitude));
    }

    /// <summary>Flies one tick; false once it has landed. The shadow follows the plane.</summary>
    private bool MovePlane(Figure plane)
    {
        var (dr, dc) = Steps[plane.Direction];
        var step = 1.0 / PlaneTicksPerCell;
        plane.X += dr * step;
        plane.Y += dc * step;
        var left = Math.Abs(plane.GoalRow - plane.X) + Math.Abs(plane.GoalCol - plane.Y);
        if ((dr != 0 && (plane.GoalRow - plane.X) * dr <= 0) || (dr == 0 && (plane.GoalCol - plane.Y) * dc <= 0))
        {
            return false;
        }

        plane.Altitude = (int)(PlaneStartAltitude * Math.Min(1.0, left / (PlaneApproach * (dr != 0 && dc != 0 ? 2 : 1))));
        Place(plane);
        foreach (var shadow in _figures.Where(f => f.Kind == plane.Kind + 3 && f.Tag == plane.Tag))
        {
            shadow.X = plane.X;
            shadow.Y = plane.Y;
            Place(shadow);
        }

        return true;
    }

    private static void Place(Figure f)
    {
        f.Row = (int)Math.Round(f.X);
        f.Col = (int)Math.Round(f.Y);
        double fr = f.X - f.Row, fc = f.Y - f.Col;
        f.OffsetX = (int)Math.Round(32 * (fr - fc));
        f.OffsetY = (int)Math.Round(16 * (fr + fc));
    }

    private bool ShipWater(int row, int col) =>
        Inside(row, col) && _session.RuntimeGrids[GroundLayer].GetValue(row, col) == SeaGround &&
        _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape &&
        _session.RuntimeGrids[BuildingLayer].GetValue(row, col) == NoBuilding;

    /// <summary>A ship comes in over open water to a harbour (simplified: straight line, no corner start).</summary>
    private void AddShip()
    {
        var harbors = _buildings.Values
            .Where(b => b.Info.Category == BuildingCategory.Harbor &&
                        Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) < HarborReach)
            .ToList();
        if (harbors.Count == 0)
        {
            return;
        }

        var harbor = harbors[_figureRandom.Next(harbors.Count)];
        (int Row, int Col)? goal = null;
        for (var radius = 1; radius <= 3 && goal is null; radius++)
        {
            for (var dr = -radius; dr <= radius && goal is null; dr++)
            {
                for (var dc = -radius; dc <= radius; dc++)
                {
                    if (ShipWater(harbor.Row + dr, harbor.Col + dc))
                    {
                        goal = (harbor.Row + dr, harbor.Col + dc);
                        break;
                    }
                }
            }
        }

        if (goal is not { } g)
        {
            return;
        }

        var first = _figureRandom.Next(8);
        for (var k = 0; k < 8; k++)
        {
            var direction = (first + k) % 8;
            var (dr, dc) = Steps[direction];
            var length = 0;
            while (length < ShipDistance && ShipWater(g.Row - (dr * (length + 1)), g.Col - (dc * (length + 1))))
            {
                length++;
            }

            if (length < 8)
            {
                continue;
            }

            var ship = new Figure
            {
                Kind = FigureKind.Ship1 + _figureRandom.Next(3),
                Direction = direction,
                X = g.Row - (dr * length),
                Y = g.Col - (dc * length),
                GoalRow = g.Row,
                GoalCol = g.Col,
                Centered = true,
                Phase = 0,
            };
            ship.Frame = ShipFirstFrame + ((ship.Kind - FigureKind.Ship1) * 8) + direction;
            Place(ship);
            _figures.Add(ship);
            return;
        }
    }

    /// <summary>Phase 0: arriving, 1..: waiting, -1: leaving. False once it is gone.</summary>
    private bool MoveShip(Figure ship)
    {
        var (dr, dc) = Steps[ship.Direction];
        if (ship.Phase == 0)
        {
            ship.X += dr / (double)ShipTicksPerCell;
            ship.Y += dc / (double)ShipTicksPerCell;
            if ((ship.GoalRow - ship.X) * dr + (ship.GoalCol - ship.Y) * dc <= 0)
            {
                ship.Phase = 1;
            }
        }
        else if (ship.Phase > 0)
        {
            if (++ship.Phase > ShipWait)
            {
                ship.Phase = -1;
                ship.Direction = (ship.Direction + 4) % 8;
                ship.Frame = ShipFirstFrame + ((ship.Kind - FigureKind.Ship1) * 8) + ship.Direction;
            }
        }
        else
        {
            ship.X += dr / (double)ShipTicksPerCell;
            ship.Y += dc / (double)ShipTicksPerCell;
            if (!ShipWater((int)Math.Round(ship.X), (int)Math.Round(ship.Y)) || ++ship.Step > ShipDistance * ShipTicksPerCell)
            {
                return false;
            }
        }

        Place(ship);
        return true;
    }

    private bool CarFree(int row, int col) =>
        IsRoad(row, col) && !_figures.Any(f => f.Kind is >= FigureKind.Car1 and <= FigureKind.Car6 && f.Row == row && f.Col == col);

    /// <summary>
    /// The vehicles of a business follow its utilisation, one for every twenty percent (seg2:15dd): more
    /// are put on a road close to it, fewer are taken away.
    /// </summary>
    private void AdjustCars()
    {
        foreach (var b in _buildings.Values.Where(b => CarBusinessTypes.Contains(b.Type) &&
                     Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) < CarReach).ToList())
        {
            var own = _figures.Where(f => f.Kind is >= FigureKind.Car1 and <= FigureKind.Car6 && f.GoalRow == b.Row && f.GoalCol == b.Col).ToList();
            var wanted = Math.Clamp((b.Utilisation - 1) / 20, 0, MaxCarsPerBusiness);
            if (own.Count < wanted || (own.Count == 0 && wanted > 0))
            {
                AddCar(b);
            }
            else if (own.Count > wanted + 1)
            {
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
                    if (Math.Max(Math.Abs(row - home.Row - 0.5), Math.Abs(col - home.Col - 0.5)) < r || !CarFree(row, col))
                    {
                        continue;
                    }

                    var car = new Figure
                    {
                        Kind = FigureKind.Car1 + _figureRandom.Next(6),
                        Row = row,
                        Col = col,
                        X = row,
                        Y = col,
                        GoalRow = home.Row,
                        GoalCol = home.Col,
                        Centered = true,
                        Direction = -1,
                    };
                    ChooseCarWay(car);
                    _figures.Add(car);
                    return;
                }
            }
        }
    }

    /// <summary>The next road cell: straight on when possible, a turn otherwise, back only at a dead end.</summary>
    private void ChooseCarWay(Figure car)
    {
        int[] straightFirst = car.Direction < 0 ? [0, 2, 4, 6] : [car.Direction, (car.Direction + 2) % 8, (car.Direction + 6) % 8];
        var options = straightFirst.Where(d => IsRoad(car.Row + Steps[d].Row, car.Col + Steps[d].Col)).ToList();
        if (options.Count == 0 && car.Direction >= 0)
        {
            var back = (car.Direction + 4) % 8;
            if (IsRoad(car.Row + Steps[back].Row, car.Col + Steps[back].Col))
            {
                options.Add(back);
            }
        }

        if (options.Count == 0)
        {
            car.Phase = 0;
            return;
        }

        car.Direction = options.Contains(car.Direction) && _figureRandom.Next(4) != 0 ? car.Direction : options[_figureRandom.Next(options.Count)];
        car.Phase = 1;
        car.Step = 0;
        car.Frame = CarFirstFrame + ((car.Kind - FigureKind.Car1) * 8) + car.Direction;
    }

    private void MoveCar(Figure car)
    {
        if (car.Phase == 0)
        {
            if (_figureRandom.Next(10) == 0)
            {
                ChooseCarWay(car);
            }

            return;
        }

        var (dr, dc) = Steps[car.Direction];
        var target = (Row: car.Row + dr, Col: car.Col + dc);
        if (car.Step == 0 && _figures.Any(f => f != car && f.Kind is >= FigureKind.Car1 and <= FigureKind.Car6 && f.Row == target.Row && f.Col == target.Col))
        {
            return;
        }

        if (++car.Step >= CarTicksPerCell)
        {
            car.Row = target.Row;
            car.Col = target.Col;
            car.X = car.Row;
            car.Y = car.Col;
            car.OffsetX = car.OffsetY = 0;
            ChooseCarWay(car);
            return;
        }

        var fraction = (double)car.Step / CarTicksPerCell;
        car.OffsetX = (int)Math.Round(32 * fraction * (dr - dc));
        car.OffsetY = (int)Math.Round(16 * fraction * (dr + dc));
    }
}
