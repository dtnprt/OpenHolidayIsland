namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The little scenes at the buildings (seg18:0324, seg20:109f): a busy building sends a short animation (smoke
/// of the power plant, bathers, tennis players, golf, the zoo animals ...). A business with a utilisation of
/// 40 percent sends one with a chance of 40 in 100 whenever its turn in the cycle of 30 comes up (seg16:0002).
/// The numbers are those of the original: building object, kind of the scene, cell next to the building's
/// origin, offset in pixels, first picture, length in steps, and the picture of every step.
/// </summary>
public sealed partial class GameState
{
    private const int ActivityCycle = 30;
    private const int ActivityReach = 40;

    // seg19:1a25: object of the building -> kind, cell offset (-1: the cell itself, 0..2: DS:34B0 row), only the origin cell
    private static readonly (int Object, int Kind, int Offset, bool OriginOnly)[] ActivityRules =
    [
        (0x07, 0x04, -1, false), (0x3a, 0x42, -1, false), (0x06, 0x43, -1, false), (0x57, 0x30, -1, false),
        (0x4e, 0x31, 0, true), (0x50, 0x32, 1, true), (0x46, 0x34, 1, true), (0x4a, 0x3b, 0, true),
        (0x37, 0x3c, 1, true), (0x26, 0x3d, 1, true), (0x38, 0x3e, 2, true), (0x27, 0x40, 1, true),
        (0x40, 0x3f, 0, true), (0x20, 0x1a, 0, true), (0x21, 0x1b, 0, true), (0x14, 0x27, -1, false),
        (0x48, 0x28, 0, true), (0x39, 0x29, -1, false),
    ];

    // DS:34B0 for the view the maps start in: three cell offsets from the building's origin
    private static readonly (int Row, int Col)[] ActivityCells = [(1, 1), (2, 2), (3, 3)];

    private sealed record Activity(int Offset, int OffsetX, int OffsetY, int Count, Func<int, int> Frame);

    private static readonly Dictionary<int, Activity> Activities = new()
    {
        [0x04] = new(-1, 0, 0, 0xff, s => (s % 10) + 0x18),
        [0x19] = new(-1, 0x1f, 0x10, 8, s => s + 0xdb),
        [0x25] = new(-1, 0x1f, 0x10, 8, s => s + 0x14b),
        [0x26] = new(-1, 6, -4, 0x14, s => s + 0x153),
        [0x33] = new(-1, 0x1a, -7, 7, s => s + 0x1c6),
        [0x41] = new(-1, 0x12, 0xc, 0xff, s => (s % 10) + 0x229),
        [0x4d] = new(-1, 0, -55, 0x3c, s => (s % 10) + 0x297),
        [0x4e] = new(-1, 0x40, -23, 0x3c, s => (s % 10) + 0x2a1),
        [0x4f] = new(-1, 0, 9, 0x3c, s => (s % 10) + 0x297),
        [0x50] = new(-1, 0, -23, 0x3c, s => (s % 10) + 0x297),
        [0x1a] = new(0, 34, -13, 12, s => s + 0xe3),
        [0x1b] = new(0, 6, -11, 40, s => (s / 2) + 0xef),
        [0x1c] = new(1, 50, -7, 8, s => s + 0x103),
        [0x1d] = new(1, 55, -39, 8, s => s + 0x10b),
        [0x1e] = new(1, -36, -33, 8, s => s + 0x113),
        [0x1f] = new(1, 9, -8, 8, s => s + 0x11b),
        [0x27] = new(-1, 14, 3, 10, s => (s / 2) + 0x167),
        [0x28] = new(0, 33, 5, 32, s => (s % 8) + 0x16c),
        [0x29] = new(-1, 32, 3, 8, s => s + 0x174),
        [0x30] = new(-1, 25, 15, 6, s => s + 0x1b0),
        [0x31] = new(0, 19, -2, 9, s => s + 0x1b6),
        [0x32] = new(1, 24, -22, 7, s => s + 0x1bf),
        [0x34] = new(1, -29, -34, 17, s => s + 0x1cd),
        [0x3b] = new(0, -16, -29, 20, s => (s % 2) + 0x1f6),
        [0x3c] = new(1, 8, -89, 20, s => (s / 2) + 0x1f8),
        [0x3d] = new(1, 7, -15, 20, s => (s / 2) + 0x202),
        [0x3e] = new(2, 54, -33, 18, s => (s / 2) + 0x20c),
        [0x3f] = new(0, 0, 2, 40, s => (s % 10) + 0x215),
        [0x40] = new(1, 10, 2, 20, s => (s / 2) + 0x21f),
        [0x42] = new(-1, 19, 12, 0xff, s => (s % 10) + 0x233),
        [0x43] = new(-1, 25, 14, 100, s => (s % 10) + 0x23d),
        [0x44] = new(0, 2, -35, 100, s => (s % 10) + 0x247),
        [0x45] = new(0, 16, -7, 10, s => s + 0x251),
        [0x47] = new(0, 59, 2, 10, s => s + 0x25b),
        [0x48] = new(0, -8, -4, 10, s => s + 0x265),
        [0x49] = new(0, 49, -9, 10, s => s + 0x26f),
        [0x4a] = new(0, 22, 0, 10, s => s + 0x279),
        [0x4b] = new(0, 27, 11, 10, s => s + 0x283),
        [0x4c] = new(0, 10, -12, 10, s => s + 0x28d),
    };

    private const int HearingReach = 14;

    // sound at the start of a scene (seg18:0a81 ff., 1930, 1d0e ff.)
    private static readonly Dictionary<int, string> StartSounds = new()
    {
        [0x1a] = "ELEKTRIZ",
        [0x1b] = "KLAERKU",
        [0x1c] = "ELEFANT",
        [0x1d] = "LOEWE8B",
        [0x3b] = "DISCO",
        [0x47] = "PUTT",
        [0x48] = "PUTT",
        [0x49] = "PUTT",
        [0x4a] = "PUTT",
        [0x4b] = "PUTT",
        [0x4c] = "PUTT",
    };

    private int _activityPhase;

    private void Hear(string sound, int row, int col)
    {
        if (Math.Abs(row - FigureFocus.Row) + Math.Abs(col - FigureFocus.Col) <= HearingReach)
        {
            FigureSound?.Invoke(sound);
        }
    }

    private void RunActivities()
    {
        _activityPhase = (_activityPhase + 1) % ActivityCycle;
        foreach (var b in _buildings.Values)
        {
            if (Math.Abs(b.Row - FigureFocus.Row) + Math.Abs(b.Col - FigureFocus.Col) > ActivityReach &&
                b.Type is not (HelicopterBuilding or (>= FirstAirport and <= LastAirport) or (>= FirstHarbour and <= LastHarbour)))
            {
                continue;
            }

            int chance;
            if (b.Info.IsLodging)
            {
                if ((b.Row + b.Col) % ActivityCycle != _activityPhase)
                {
                    continue;
                }

                chance = b.Info.Capacity > 0 ? b.Visitors * 100 / b.Info.Capacity : 0;
            }
            else
            {
                if (b.Row * b.Col % ActivityCycle != _activityPhase)
                {
                    continue;
                }

                chance = b.Utilisation;
            }

            if (_figureRandom.Next(100) < chance)
            {
                StartActivity(b.Row, b.Col);
            }
        }
    }

    private void StartActivity(int row, int col)
    {
        var grids = _session.RuntimeGrids;
        var obj = grids[BuildingLayer].GetValue(row, col);
        var variant = grids[VariantLayer].GetValue(row, col);
        foreach (var rule in ActivityRules)
        {
            if (rule.Object == obj)
            {
                if (!rule.OriginOnly || variant == 0)
                {
                    Send(rule.Kind, row, col);
                }

                return;
            }
        }

        if (obj == HelicopterBuilding)
        {
            if (!_figures.Any(f => f.Kind == FigureKind.Helicopter && f.HomeRow == row && f.HomeCol == col))
            {
                AddHelicopter(row, col);
            }

            return;
        }

        if (variant != 0)
        {
            return;
        }

        switch (obj)
        {
            case >= FirstAirport and <= LastAirport:
                if (_figureRandom.Next(35) == 12)
                {
                    var kind = FigureKind.PlaneA + _figureRandom.Next(3);
                    if (!HasFigure(kind, row, col))
                    {
                        AddAirportPlane(kind, row, col);
                    }
                }

                break;
            case >= FirstHarbour and <= LastHarbour:
                if (_figureRandom.Next(30) < 1 && !AnyFigure(row, col))
                {
                    AddShip(FigureKind.Ship1 + _figureRandom.Next(3), row, col);
                }

                break;
            case 0x49:
                Send(_figureRandom.Next(2) == 1 ? 0x44 : 0x45, row, col);
                break;
            case 0x41:
                Send(0x47 + _figureRandom.Next(6), row, col);
                break;
            case 0x45:
                Send(0x1c + _figureRandom.Next(4), row, col);
                break;
        }
    }

    private void Send(int kind, int row, int col)
    {
        var activity = Activities[kind];
        int r = row, c = col;
        if (activity.Offset >= 0)
        {
            r += ActivityCells[activity.Offset].Row;
            c += ActivityCells[activity.Offset].Col;
        }

        if (!Inside(r, c) || _figures.Any(f => f.Kind == kind && f.Row == r && f.Col == c))
        {
            return;
        }

        if (StartSounds.TryGetValue(kind, out var sound))
        {
            Hear(sound, r, c);
        }

        _figures.Add(new Figure
        {
            Kind = kind,
            Row = r,
            Col = c,
            OffsetX = activity.OffsetX,
            OffsetY = activity.OffsetY,
            Life = activity.Count,
            Frame = activity.Frame(0),
        });
    }

    private void AnimateActivity(Figure figure)
    {
        if (!Activities.TryGetValue(figure.Kind, out var activity))
        {
            return;
        }

        var step = figure.Age;
        if (step == 9 && figure.Kind is >= 0x47 and <= 0x4c)
        {
            Hear("HOLE-IN", figure.Row, figure.Col); // the ball drops into the hole
        }

        if (step == 1 && figure.Kind == 0x1d)
        {
            Hear("LOEWE8B", figure.Row, figure.Col);
        }

        figure.Frame = activity.Frame(figure.Kind == 0x04 ? step + figure.Row + figure.Col : step);
        if (figure.Kind == 0x1a && step == 7)
        {
            figure.OffsetX = -11;
            figure.OffsetY = -13;
        }
        else if (figure.Kind == 0x34 && step == 6)
        {
            figure.OffsetX = 8;
            figure.OffsetY = 3;
        }
    }
}
