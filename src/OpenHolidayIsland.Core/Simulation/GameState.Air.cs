using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Planes and the sightseeing helicopter as the original moves them (seg19:2ce5, seg20:109f, seg18:2496). A busy
/// airport sends a plane now and then (seg19:1a25); it comes in from the nearest corner of the map, flies to a
/// point before the end of the runway, lands if the runway is free (else it circles), rolls out, waits, takes off
/// and leaves for a corner again. Its points within a cell come from ANIMDAT3.DAT. The fields of a plane are
/// those of the original record: <see cref="Figure.Direction"/> is the phase, <see cref="Figure.Phase"/> the rail
/// of ANIMDAT3, <see cref="Figure.Step"/> the point on it and <see cref="Figure.Altitude"/> what is drawn.
/// </summary>
public sealed partial class GameState
{
    private const int RailEndX = 0x1f;
    private const int RailEndY = 0xf;
    private const int CruiseLevel = 0xdc;
    private const int FirstAirport = 0x28;
    private const int LastAirport = 0x33;
    private const int HelicopterBuilding = 0x17;
    private const int HelicopterFrame = 0x198;
    private const int HelicopterShadowFrame = 0x1a8;
    private const int ExplosionFrame = 0xdb;
    private const int WaitOnGround = 100;
    private const int MapCorner = 250;

    // Phases of a plane (field +8 of the record).
    private const int CircleA = 0x00;
    private const int CircleAEnd = 0x18;
    private const int ApproachA = 0x19;
    private const int LandA = 0x1a;
    private const int WaitA = 0x1b;
    private const int RollA = 0x1c;
    private const int ClimbA = 0x1d;
    private const int Leave = 0x1e;
    private const int ApproachB = 0x1f;
    private const int LandB = 0x20;
    private const int RollB = 0x21;
    private const int ClimbB = 0x22;
    private const int WaitB = 0x23;
    private const int CircleB = 0x24;
    private const int CircleBEnd = 0x3c;
    private const int SlideA = 0x3d;
    private const int SlideB = 0x3e;

    // DS:3620/3622: the last point of every rail of ANIMDAT3 and the point a turn onto it starts with.
    private static readonly int[] RailLast = [7, 15, 7, 15, 7, 15, 7, 15, 7, 14, 7, 7, 14, 7, 14, 14];
    private static readonly int[] RailTurn = [4, 8, 4, 8, 3, 7, 3, 7, 4, 0, 3, 3, 0, 4, 0, 0];

    // DS:3660 read for all sixteen rails: rails 8..15 are the turns, the roll-outs and the take-offs.
    private static readonly (int Row, int Col)[] RailSteps =
    [
        (-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1),
        (-1, 0), (0, 0), (1, 0), (0, -1), (0, 0), (0, 1), (0, 0), (0, 0),
    ];

    // DS:3778: the rails of the holding circle, one per phase.
    private static readonly int[] HoldingCircle = [2, 2, 2, 1, 1, 1, 0, 0, 0, 7, 7, 7, 6, 6, 6, 5, 5, 5, 4, 4, 4, 3, 3, 3, 3];

    // DS:36A0 for the airports 0x28..0x33: the two runway ends (0/1 and 5/6 from the origin), the approach
    // phase (4) and the pieces of the building where the touch-down (2, 7) and the lift-off (3, 8) happen.
    private static readonly int[][] AirportRunways =
    [
        [2, 1, 3, 5, 25, 2, 1, 3, 5], [1, 2, 1, 5, 31, 1, 2, 1, 5], [3, 2, 8, 11, 25, 3, 0, 0, 3],
        [2, 3, 2, 11, 31, 0, 3, 0, 9], [3, 1, 4, 7, 25, 3, 1, 4, 7], [1, 3, 1, 7, 31, 1, 3, 1, 7],
        [5, 2, 12, 17, 25, 5, 0, 0, 5], [2, 5, 2, 17, 31, 0, 5, 0, 15], [4, 2, 10, 14, 25, 4, 2, 10, 14],
        [2, 4, 2, 14, 31, 2, 4, 2, 14], [6, 4, 28, 34, 25, 6, 0, 0, 6], [4, 6, 4, 34, 31, 0, 6, 0, 30],
    ];

    // DS:00AC: how far the ground of a cell rises by its shape.
    private static readonly int[] ShapeRise = [9, -9, -9, 9, 9, 0, -9, 0, 18, 0, -18, 0, 9, 0, -9, 0, 0, 0, 0, 0];

    // DS:3CE4: the corners of the map.
    private static readonly (int Row, int Col)[] MapCorners = [(0, 0), (0, MapCorner), (MapCorner, 0), (MapCorner, MapCorner)];

    private int[][]? _airRails;
    private readonly HashSet<(int Row, int Col)> _runwaysTaken = [];

    /// <summary>The rails of ANIMDAT3.DAT: per rail its points (x, y in the cell and the picture direction).</summary>
    private int[][] AirRails()
    {
        if (_airRails is not null)
        {
            return _airRails;
        }

        try
        {
            using var stream = _session.Installation.OpenDataFile("ANIMDAT3.DAT");
            _airRails = [.. Data.LegacyFixedColumnTableReader.Read(stream, 3, RailLast.Sum() + RailLast.Length).Select(r => r.Values.ToArray())];
        }
        catch (FileNotFoundException)
        {
            _airRails = [];
        }

        return _airRails;
    }

    /// <summary>Field <paramref name="field"/> of point <paramref name="point"/> of an ANIMDAT3 rail; 0 past its end, as the zeroed table of the original.</summary>
    private int AirRail(int rail, int point, int field)
    {
        var rails = AirRails();
        if (rail is < 0 or > 15 || point < 0 || point > RailLast[rail])
        {
            return 0;
        }

        var index = point;
        for (var r = 0; r < rail; r++)
        {
            index += RailLast[r] + 1;
        }

        return index < rails.Length && rails[index].Length > field ? rails[index][field] : 0;
    }

    private bool AtRailEnd(int rail, int point) => AirRail(rail, point, 0) == RailEndX && AirRail(rail, point, 1) == RailEndY;

    private static (int Row, int Col) NearestCorner(int row, int col)
    {
        var best = 0;
        for (var i = 1; i < MapCorners.Length; i++)
        {
            if (Math.Abs(row - MapCorners[i].Row) + Math.Abs(col - MapCorners[i].Col) <
                Math.Abs(row - MapCorners[best].Row) + Math.Abs(col - MapCorners[best].Col))
            {
                best = i;
            }
        }

        return MapCorners[best];
    }

    private static int GoalIndex(Figure f) =>
        (f.GoalRow < f.Row ? 1 : 0) + (f.Row < f.GoalRow ? 2 : 0) + (f.GoalCol < f.Col ? 4 : 0) + (f.Col < f.GoalCol ? 8 : 0);

    private static bool Inner(int row, int col) => row > 0 && row < 250 && col > 0 && col < 250;

    private int BuildingObject(int row, int col) => Inner(row, col) ? _session.RuntimeGrids[BuildingLayer].GetValue(row, col) : NoBuilding;

    private int CellVariant(int row, int col) => Inner(row, col) ? _session.RuntimeGrids[VariantLayer].GetValue(row, col) : 0;

    /// <summary>seg1:3e51: the highest of the four corners of a cell.</summary>
    private int HighestCorner(int row, int col)
    {
        if (!Inner(row, col))
        {
            return 0;
        }

        int H(int r, int c) => Inside(r, c) ? _session.RuntimeGrids[HeightLayer].GetValue(r, c) : 0;
        return Math.Max(Math.Max(H(row - 1, col - 1), H(row, col - 1)), Math.Max(H(row - 1, col), H(row, col)));
    }

    private int GroundLevel(int row, int col)
    {
        var shape = Inner(row, col) ? _session.RuntimeGrids[ShapeLayer].GetValue(row, col) : FlatShape;
        return ((HighestCorner(row, col) - 1) * 9) + (shape < ShapeRise.Length ? ShapeRise[shape] : 0);
    }

    private int CellHeight(int row, int col) => Inside(row, col) ? _session.RuntimeGrids[HeightLayer].GetValue(row, col) : 0;

    /// <summary>The cell where the building covering (row, col) starts (seg7:154c).</summary>
    private (int Row, int Col) Anchor(int row, int col)
    {
        var obj = BuildingObject(row, col);
        return Rules.Get(obj) is { } info && info.Cells > 1 ? FindOrigin(info, row, col) : (row, col);
    }

    private void Explode(int row, int col, bool sound = true)
    {
        _figures.Add(new Figure
        {
            Kind = FigureKind.Explosion,
            Row = row,
            Col = col,
            OffsetX = 0x1f,
            OffsetY = 0x10,
            Centered = true,
            Life = 8,
            Frame = ExplosionFrame,
        });
        if (sound)
        {
            Hear(_figureRandom.Next(2) == 0 ? "EXPLOKU1" : "EXPLOKU2", row, col);
        }
    }

    /// <summary>seg18:2496: a plane of kind 7..9 for the airport whose origin is (row, col).</summary>
    private void AddAirportPlane(int kind, int row, int col)
    {
        var obj = BuildingObject(row, col);
        if (obj is < FirstAirport or > LastAirport || AirRails().Length == 0)
        {
            return;
        }

        var a = AirportRunways[obj - FirstAirport];
        var side = _figureRandom.Next(2) == 1 ? 0 : 5;
        var lift = (CruiseLevel - ((HighestCorner(row, col) - 1) * 9)) / 24;
        var plane = new Figure { Kind = kind, Direction = a[4], Level = CruiseLevel, Centered = true };
        (plane.GoalRow, plane.GoalCol) = a[4] == ApproachA ? (lift + row + a[side], a[side + 1] + col) : (a[side] + row, lift + col + a[side + 1]);
        (plane.HomeRow, plane.HomeCol) = (a[side] + row, a[side + 1] + col);
        (plane.Row, plane.Col) = NearestCorner(plane.GoalRow, plane.GoalCol);
        plane.Frame = ((kind - FigureKind.PlaneA) * 8) + PlaneFirstFrame;
        var shadow = new Figure
        {
            Kind = kind + 3,
            Row = plane.Row,
            Col = plane.Col,
            Centered = true,
            Frame = ((kind - FigureKind.PlaneA) * 8) + ShadowFirstFrame,
        };
        plane.Partner = shadow;
        _figures.Add(shadow);
        _figures.Add(plane);
    }

    private void SetPlaneRail(Figure plane, int phase, int rail, bool fromRail, bool restart)
    {
        plane.Direction = phase;
        plane.Phase = rail;
        plane.Step = restart ? 0 : RailTurn[rail];
        plane.Frame = ((plane.Kind - FigureKind.PlaneA) * 8) + PlaneFirstFrame + Look(fromRail ? AirRail(rail, plane.Step, 2) : rail);
    }

    private void PlaneToCorner(Figure plane)
    {
        (plane.GoalRow, plane.GoalCol) = NearestCorner(plane.Row, plane.Col);
        SetPlaneRail(plane, Leave, 3, true, true);
    }

    /// <summary>seg19:2c1f: is the home cell an end of the runway of an airport?</summary>
    private bool AtRunwayEnd(Figure plane)
    {
        var obj = BuildingObject(plane.HomeRow, plane.HomeCol);
        if (obj is < FirstAirport or > LastAirport)
        {
            return false;
        }

        var (ar, ac) = Anchor(plane.HomeRow, plane.HomeCol);
        var a = AirportRunways[obj - FirstAirport];
        return (a[0] + ar == plane.HomeRow && a[1] + ac == plane.HomeCol) || a[5] + ar == plane.HomeRow || a[6] + ac == plane.HomeCol;
    }

    private bool OnRunway(Figure plane, int first, int second)
    {
        var obj = BuildingObject(plane.Row, plane.Col);
        if (obj is < FirstAirport or > LastAirport)
        {
            return false;
        }

        var a = AirportRunways[obj - FirstAirport];
        var piece = CellVariant(plane.Row, plane.Col);
        return piece == a[first] || piece == a[second];
    }

    private void PlaneArrive(Figure plane, int landPhase, int landRail, int busyPhase, int busyRail)
    {
        if (!AtRunwayEnd(plane))
        {
            PlaneToCorner(plane);
        }
        else if (_runwaysTaken.Add((plane.HomeRow, plane.HomeCol)))
        {
            SetPlaneRail(plane, landPhase, landRail, true, false);
        }
        else
        {
            SetPlaneRail(plane, busyPhase, busyRail, false, false);
        }
    }

    private void CircleOn(Figure plane, int first, int phase)
    {
        plane.Direction = phase;
        if (phase == first + CircleAEnd)
        {
            if (!AtRunwayEnd(plane))
            {
                PlaneToCorner(plane);
            }
            else if (_runwaysTaken.Add((plane.HomeRow, plane.HomeCol)))
            {
                SetPlaneRail(plane, first == CircleA ? LandA : LandB, first == CircleA ? 0 : 2, false, false);
            }
            else
            {
                SetPlaneRail(plane, first, HoldingCircle[0], false, false);
            }
        }
        else
        {
            SetPlaneRail(plane, phase, HoldingCircle[phase - first], false, false);
        }
    }

    /// <returns>False if the plane crashed (it is gone then).</returns>
    private bool PlaneDescend(Figure plane, bool railEnd)
    {
        var level = GroundLevel(plane.Row, plane.Col);
        if (level < plane.Level - 3)
        {
            plane.Level -= 3;
            return true;
        }

        var touchDown = plane.Level != level;
        if (railEnd)
        {
            plane.Level = level;
            if (touchDown)
            {
                Hear("BREMS8B", plane.Row, plane.Col);
            }

            return true;
        }

        if (BuildingObject(plane.Row, plane.Col) is < FirstAirport or > LastAirport)
        {
            Explode(plane.Row, plane.Col);
            return false;
        }

        plane.Level = level;
        if (touchDown)
        {
            Hear("BREMS8B", plane.Row, plane.Col);
        }

        if (OnRunway(plane, 2, 7))
        {
            // on soft soap the plane slides along rail 0 or 2 instead of rolling out, and crashes at its end
            var soap = Soaped(plane.Row, plane.Col);
            SetPlaneRail(
                plane,
                plane.Direction == LandA ? (soap ? SlideA : RollA) : (soap ? SlideB : RollB),
                plane.Direction == LandA ? (soap ? 0 : 9) : (soap ? 2 : 0xc),
                true,
                true);
        }

        return true;
    }

    private bool PlaneClimb(Figure plane, bool mayCrash)
    {
        var level = GroundLevel(plane.Row, plane.Col);
        if (level < plane.Level - 3)
        {
            plane.Level += 3;
            if (plane.Level > CruiseLevel - 1)
            {
                plane.Level = CruiseLevel;
                SetPlaneRail(plane, Leave, 3, true, true);
            }

            return true;
        }

        if (mayCrash && BuildingObject(plane.Row, plane.Col) is < FirstAirport or > LastAirport)
        {
            Explode(plane.Row, plane.Col);
            return false;
        }

        if (!OnRunway(plane, 3, 8))
        {
            return true;
        }

        _runwaysTaken.Remove((plane.HomeRow, plane.HomeCol));
        plane.Level += 3;
        Hear("FLIEGST2", plane.Row, plane.Col);
        return true;
    }

    private static bool Moves(int phase) =>
        phase is >= CircleA and <= ApproachA or LandA or (>= ClimbA and <= LandB) or ClimbB or (> WaitB and < 0x3d);

    /// <summary>One tick of a plane; false once it is gone (landed and left, or crashed).</summary>
    private bool MovePlane(Figure plane)
    {
        plane.Step++;
        var phase = plane.Direction;
        if (phase is WaitA or WaitB)
        {
            if (plane.Step > WaitOnGround)
            {
                plane.Direction = phase == WaitA ? ClimbA : ClimbB;
                plane.Phase = phase == WaitA ? 10 : 0xd;
                plane.Step = RailTurn[plane.Phase];
                (plane.GoalRow, plane.GoalCol) = NearestCorner(plane.Row, plane.Col);
                plane.Frame = ((plane.Kind - FigureKind.PlaneA) * 8) + PlaneFirstFrame + Look(AirRail(plane.Phase, plane.Step, 2));
            }
            else
            {
                return true;
            }
        }
        else
        {
            if (Moves(phase))
            {
                if (RailLast[plane.Phase] < plane.Step)
                {
                    plane.Step = 0;
                    plane.Row += RailSteps[plane.Phase].Row;
                    plane.Col += RailSteps[plane.Phase].Col;
                }
            }
            else if (phase == RollA && RailLast[9] < plane.Step)
            {
                plane.Direction = WaitA;
                plane.Step = 0;
            }
            else if (phase == RollB && RailLast[0xc] < plane.Step)
            {
                plane.Direction = WaitB;
                plane.Step = 0;
            }
            else if (phase is SlideA or SlideB && RailLast[phase == SlideA ? 0 : 2] < plane.Step)
            {
                SlideOff(plane);
                return false;
            }

            var railEnd = AtRailEnd(plane.Phase, plane.Step);
            phase = plane.Direction;
            var alive = true;
            if (railEnd)
            {
                switch (phase)
                {
                    case >= CircleA and <= CircleAEnd:
                        CircleOn(plane, CircleA, phase + 1);
                        break;
                    case >= CircleB and <= CircleBEnd:
                        CircleOn(plane, CircleB, phase + 1);
                        break;
                    case ApproachA or Leave or ApproachB:
                        var direction = GoalDirection[GoalIndex(plane)];
                        if (direction >= 0)
                        {
                            SetPlaneRail(plane, phase, direction, false, false);
                        }
                        else if (phase == ApproachA)
                        {
                            PlaneArrive(plane, LandA, 0, CircleA, 2);
                        }
                        else if (phase == Leave)
                        {
                            alive = false;
                        }
                        else
                        {
                            PlaneArrive(plane, LandB, 2, CircleB, 2);
                        }

                        break;
                    case LandA or LandB:
                        alive = PlaneDescend(plane, true);
                        break;
                    case ClimbA or ClimbB:
                        alive = PlaneClimb(plane, true);
                        break;
                    case RollA:
                        plane.Direction = WaitA;
                        plane.Step = 0;
                        break;
                    case RollB:
                        plane.Direction = WaitB;
                        plane.Step = 0;
                        break;
                }
            }
            else
            {
                switch (phase)
                {
                    case LandA or LandB:
                        alive = PlaneDescend(plane, false);
                        break;
                    case RollA:
                        plane.Phase = 9;
                        break;
                    case RollB:
                        plane.Phase = 0xc;
                        break;
                    case ClimbA or ClimbB:
                        alive = PlaneClimb(plane, false);
                        break;
                }
            }

            if (!alive)
            {
                return false;
            }
        }

        if (plane.Direction is WaitA or WaitB)
        {
            return true;
        }

        PlacePlane(plane);
        return Math.Abs(plane.Row - 125) < 200 && Math.Abs(plane.Col - 125) < 200;
    }

    private void PlacePlane(Figure plane)
    {
        var drawn = plane.Phase is >= 0 and < 16 ? ViewRails[View][plane.Phase] : plane.Phase; // DS:3430
        int x = AirRail(drawn, plane.Step, 0), y = AirRail(drawn, plane.Step, 1), look = Look(AirRail(plane.Phase, plane.Step, 2));
        plane.Frame = ((plane.Kind - FigureKind.PlaneA) * 8) + PlaneFirstFrame + look;
        plane.OffsetX = x;
        plane.OffsetY = y;
        plane.Altitude = plane.Level + 5 - ((CellHeight(plane.Row, plane.Col) - 1) * 9) -
                         ShapeRise[Math.Min(ShapeRise.Length - 1, Inside(plane.Row, plane.Col) ? _session.RuntimeGrids[ShapeLayer].GetValue(plane.Row, plane.Col) : FlatShape)];
        if (plane.Partner is { } shadow)
        {
            (shadow.Row, shadow.Col) = (plane.Row, plane.Col);
            shadow.Frame = ((plane.Kind - FigureKind.PlaneA) * 8) + ShadowFirstFrame + look;
            shadow.OffsetX = x;
            shadow.OffsetY = y;
        }
    }

    /// <summary>
    /// seg19:50CF: the plane has slid off the end of the soaped runway. One cell further on it explodes and pulls
    /// down whatever stands there (for nobody, seg16:280B).
    /// </summary>
    private void SlideOff(Figure plane)
    {
        SoapCrashed(plane.Row, plane.Col);
        _runwaysTaken.Remove((plane.HomeRow, plane.HomeCol));
        if (plane.Direction == SlideA)
        {
            plane.Row--;
        }
        else
        {
            plane.Col--;
        }

        Explode(plane.Row, plane.Col);
        if (BuildingAt(plane.Row, plane.Col) is { } building)
        {
            RemoveBuilding(building.Info, building.Row, building.Col);
            _opponentSurvey = null;
            MapChanged?.Invoke();
        }
    }

    private void RemoveAir(Figure figure)
    {
        if (figure.Kind is >= FigureKind.PlaneA and <= FigureKind.PlaneC && figure.Direction is LandA or LandB or RollA or RollB or WaitA or WaitB or ClimbA or ClimbB or SlideA or SlideB)
        {
            _runwaysTaken.Remove((figure.HomeRow, figure.HomeCol));
        }

        _figures.Remove(figure);
        if (figure.Partner is { } partner)
        {
            _figures.Remove(partner);
        }
    }

    /// <summary>seg18:2496 for kind 0x2E: the sightseeing helicopter takes off at its pad (building 0x17).</summary>
    private void AddHelicopter(int row, int col)
    {
        if (AirRails().Length == 0 || BoatPaths().Length < 128)
        {
            return;
        }

        var direction = _figureRandom.Next(8);
        var heli = new Figure
        {
            Kind = FigureKind.Helicopter,
            Row = row,
            Col = col,
            HomeRow = row,
            HomeCol = col,
            Direction = direction,
            Phase = 3, // waits on the pad
            Wait = 0x14,
            Step = RailTurn[direction],
            Centered = true,
            Frame = HelicopterFrame,
        };
        heli.Partner = new Figure { Kind = FigureKind.HelicopterShadow, Row = row, Col = col, Centered = true, Frame = HelicopterShadowFrame };
        _figures.Add(heli.Partner);
        _figures.Add(heli);
        PlaceHelicopter(heli);
    }

    /// <summary>seg20:2321 ff.: up, eight legs of a polygon (one eighth turn after every leg), down, wait, gone.</summary>
    private bool MoveHelicopter(Figure heli)
    {
        switch (heli.Phase)
        {
            case 0: // climbing
                Hear("HUBLOP8B", heli.Row, heli.Col);
                if (heli.Level < CruiseLevel)
                {
                    heli.Level += 3;
                }
                else
                {
                    heli.Phase = 2;
                    heli.Legs = 8;
                    heli.LegCells = 0;
                    heli.Wait = _figureRandom.Next(5) + 3;
                    heli.LegLength = heli.Wait;
                }

                break;
            case 1: // coming down
                if (heli.Level > 0)
                {
                    heli.Level -= 3;
                    if (heli.Level < 1)
                    {
                        heli.Level = 0;
                        heli.Phase = 4;
                        heli.Wait = 0x14;
                    }
                }

                break;
            case 2:
                heli.Step++;
                if (RailLast[heli.Direction] < heli.Step)
                {
                    heli.Step = 0;
                    heli.Row += RailSteps[heli.Direction].Row;
                    heli.Col += RailSteps[heli.Direction].Col;
                }

                if (AtRailEnd(heli.Direction, heli.Step))
                {
                    if (++heli.LegCells == heli.LegLength)
                    {
                        heli.LegCells = 0;
                        heli.Direction = (heli.Direction + 1) % 8;
                        if (--heli.Legs == 0)
                        {
                            heli.Phase = 1;
                        }
                    }

                    heli.Step = RailTurn[heli.Direction];
                }

                break;
            case 3: // on the pad before the start
                if (--heli.Wait == 0)
                {
                    heli.Phase = 0;
                }

                break;
            case 4: // landed
                if (--heli.Wait == 0)
                {
                    return false;
                }

                break;
        }

        PlaceHelicopter(heli);
        return true;
    }

    /// <summary>seg18:75de: picture and place of the helicopter and its shadow.</summary>
    private void PlaceHelicopter(Figure heli)
    {
        var paths = BoatPaths();
        var rail = (heli.Direction * 16) + heli.Step;
        var look = Look(rail < paths.Length && paths[rail].Length > 2 ? paths[rail][2] : heli.Direction);
        var drawn = heli.Direction is >= 0 and < 16 ? ViewRails[View][heli.Direction] : heli.Direction; // DS:3430
        heli.Frame = look + HelicopterFrame + (((heli.Level + heli.Step) & 1) * 8);
        heli.OffsetX = AirRail(drawn, heli.Step, 0);
        heli.OffsetY = AirRail(drawn, heli.Step, 1);
        heli.Altitude = heli.Level + 5 - HighestCorner(heli.Row, heli.Col);
        if (heli.Partner is { } shadow)
        {
            (shadow.Row, shadow.Col) = (heli.Row, heli.Col);
            shadow.Frame = look + HelicopterShadowFrame;
            shadow.OffsetX = heli.OffsetX;
            shadow.OffsetY = heli.OffsetY + 5;
        }
    }
}
