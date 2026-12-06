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

    private static readonly int[] FrameSequence =
    [
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34,
        35, 29, 29, 29, 29, 29, 28, 27, 26, 25, 24, 23, 23, 23, 23, 23, 23,
    ];

    // Step of a whale per view (DS:3CD4); the map is always seen in view 0 so far.

    // Steps (row, column) per direction 0..7 (DS:3660) and the first count of a path in that direction (DS:3C64).
    private static readonly (int Row, int Col)[] Steps = [(-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1)];
    private static readonly int[] PathStart = [8, 8, 8, 8, 7, 7, 7, 7];

    // Direction towards the goal from "goal is above / below / left / right" (DS:3792), -1 = already there.
    private static readonly int[] GoalDirection = [-1, 0, 4, -1, 2, 1, 3, -1, 6, 7, 5, -1, -1, -1, -1, -1];

    private const int BoatFirstFrame = 0x123;
    private const int MaxBoats = 5;
    private const int HarborReach = 24;

    private const int ShipFirstFrame = 0x133;
    private const int PlaneFirstFrame = 0x6b;
    private const int ShadowFirstFrame = 0x83;

    private int[][]? _boatPaths;

    private readonly List<Figure> _figures = [];
    private readonly Random _figureRandom = new(1996);

    public IReadOnlyList<Figure> Figures => _figures;

    /// <summary>The cell in the middle of what the player sees: whales and the like show up around it.</summary>
    public (int Row, int Col) FigureFocus { get; set; } = (125, 125);

    /// <summary>Lets every figure take one step (the original does this about ten times a second).</summary>
    /// <summary>Counts the figure ticks; the picture of the map is out of date when it changes.</summary>
    public int FigureTick { get; private set; }

    public void AnimateFigures()
    {
        FigureTick++;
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
                        RemoveAir(figure);
                        i = Math.Min(i, _figures.Count);
                    }

                    break;
                case FigureKind.Helicopter:
                    if (!MoveHelicopter(figure))
                    {
                        RemoveAir(figure);
                        i = Math.Min(i, _figures.Count);
                    }

                    break;
                case FigureKind.HelicopterShadow:
                    break;
                case >= 0x35 and <= 0x3a:
                    if (!MoveRunwayLight(figure))
                    {
                        _figures.RemoveAt(i);
                    }

                    break;
                case FigureKind.Shark:
                    figure.Frame = FrameSequence[((figure.Age + figure.Row + figure.Col) % 12) + 10] + WhaleFrameBase;
                    break;
                case >= FigureKind.Car1 and <= FigureKind.Car6:
                    MoveCar(figure);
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
                default:
                    AnimateActivity(figure);
                    break;
            }
        }

        RunActivities();

        if (_figureRandom.Next(40) == 0)
        {
            AdjustCars();
        }

        if (_figures.Count(f => f.Kind is FigureKind.BoatBlue or FigureKind.BoatRed) < MaxBoats && _figureRandom.Next(80) == 0)
        {
            AddBoat();
        }

        SpawnSceneFigures();
    }

    private bool OpenWater(int row, int col) =>
        Inside(row, col) && IsOpenSea(row, col) && _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape &&
        !_figures.Any(f => f.Row == row && f.Col == col);

    private void AddWhale(int row, int col)
    {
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
        Hear("WAAL", row, col);
    }

    private void MoveWhale(Figure whale, int index)
    {
        whale.Frame = FrameSequence[(whale.Age % WhaleTicksPerCell) + 0x16] + WhaleFrameBase;
        if (whale.Age % WhaleTicksPerCell != 0)
        {
            return;
        }

        var (dr, dc) = WhaleSteps[View];
        int row = whale.Row + dr, col = whale.Col + dc;
        if (Inner(row, col) && OpenWater(row, col))
        {
            whale.Row = row;
            whale.Col = col;
            Hear("WAAL", row, col);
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
            boat.Frame = (boat.Kind == FigureKind.BoatBlue ? BoatFirstFrame : BoatFirstFrame + 8) + Look(boat.Direction);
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

        PlaceBoat(boat);
        return true;
    }

    /// <summary>seg18:6EE7: picture and points of a boat in the current view.</summary>
    private void PlaceBoat(Figure boat)
    {
        var paths = BoatPaths();
        var step = Math.Clamp(boat.Age, 0, 15);
        if ((boat.Direction * 16) + step >= paths.Length)
        {
            return;
        }

        var point = paths[(Look(boat.Direction) * 16) + step];
        boat.OffsetX = point[0];
        boat.OffsetY = point[1];
        boat.Frame = Look(paths[(boat.Direction * 16) + step][2]) + (boat.Kind == FigureKind.BoatBlue ? BoatFirstFrame : BoatFirstFrame + 8);
    }
}
