namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// What the original starts on every tick in and around the visible part of the map (seg19:2373): whales and
/// shark fins anywhere on the open sea (at most ten of each), builders on construction sites, the crane at the
/// big harbour, the Miss Holiday Island show, the players of the tennis championship and the lights running along
/// the runways; gulls and surf at harbours. Rubble covers a demolished building (seg18:6975).
/// </summary>
public sealed partial class GameState
{
    private const int SceneReach = 16;
    private const int MaxSeaAnimals = 10;
    private const int ConstructionSite = 0x1f;
    private const int BigHarbourFirst = 0x68;
    private const int ShowFirst = 0x7b;
    private const int ShowLast = 0x7c;
    private const int TennisChampionship = 0x70;
    private const int RubbleFrame = 0x14b;

    private static readonly string[] BuilderSounds = ["HAMMER", "KREISSE", "PRESSL", "SAEGE", "KRANKU"];

    // DS:31E0 (view 0) for the big harbours 0x68..0x6B and DS:3A58 for the show 0x7B/0x7C: cell of the scene from the origin
    private static readonly (int Row, int Col)[] CraneCells = [(0, 2), (2, 1), (1, 2), (2, 0)];
    private static readonly (int Row, int Col)[] ShowCells = [(0, 1), (1, 0)];

    // seg18:0286 for 0x4D..0x50: offset and first picture of the four tennis scenes
    private static readonly (int X, int Y, int Frame)[] TennisScenes = [(0, -55, 0x297), (0x40, -23, 0x2a1), (0, 9, 0x297), (0, -23, 0x297)];

    // seg18:0286 for the runway lights 0x35..0x3A: steps per cell, offset; DS:3356 (view 0): first picture
    private static readonly (int Steps, int X, int Y, int Frame)[] RunwayLights =
        [(4, -1, 0xc, 478), (4, 0x1b, 0xc, 482), (2, 7, 0xb, 486), (2, 0x19, 0xb, 490), (0, 0x10, 7, 494), (0, 0x10, 7, 498)];

    // seg20:0745 ff. (view 0): offset of a runway light per remaining step
    private static readonly (int X, int Y)[][] RunwayLightSteps =
    [
        [(0, 14), (24, 1), (16, 5), (8, 9)], [(28, 14), (4, 1), (12, 4), (20, 9)], [(7, 11), (22, 2)], [(26, 12), (11, 3)],
    ];

    private bool HasFigure(int kind, int row, int col) => _figures.Any(f => f.Kind == kind && f.Row == row && f.Col == col);

    private bool AnyFigure(int row, int col) => _figures.Any(f => f.Row == row && f.Col == col);

    private void AddScene(int kind, int row, int col, int x, int y, int frame, int life) =>
        _figures.Add(new Figure { Kind = kind, Row = row, Col = col, OffsetX = x, OffsetY = y, Frame = frame, Life = life });

    /// <summary>seg19:2373, once per tick.</summary>
    private void SpawnSceneFigures()
    {
        int sr = _figureRandom.Next(250), sc = _figureRandom.Next(250);
        if (OpenWater(sr, sc) && _figures.Count(f => f.Kind == FigureKind.Shark && f.Tag == 0) < MaxSeaAnimals)
        {
            _figures.Add(new Figure
            {
                Kind = FigureKind.Shark,
                Row = sr,
                Col = sc,
                Life = SharkLife,
                Frame = FrameSequence[((sr + sc) % 12) + 10] + WhaleFrameBase,
            });
        }

        int wr = _figureRandom.Next(250), wc = _figureRandom.Next(250);
        if (OpenWater(wr, wc) && _figures.Count(f => f.Kind == FigureKind.Whale) < MaxSeaAnimals)
        {
            AddWhale(wr, wc);
        }

        var grids = _session.RuntimeGrids;
        for (var row = FigureFocus.Row - SceneReach; row <= FigureFocus.Row + SceneReach; row++)
        {
            for (var col = FigureFocus.Col - SceneReach; col <= FigureFocus.Col + SceneReach; col++)
            {
                if (!Inner(row, col))
                {
                    continue;
                }

                int obj = grids[BuildingLayer].GetValue(row, col), variant = grids[VariantLayer].GetValue(row, col);
                switch (obj)
                {
                    case TennisChampionship when variant == 0:
                        for (var k = 0; k < TennisScenes.Length; k++)
                        {
                            var (x, y, frame) = TennisScenes[k];
                            if (!HasFigure(0x4d + k, row + ActivityCells[1].Row, col + ActivityCells[1].Col))
                            {
                                AddScene(0x4d + k, row + ActivityCells[1].Row, col + ActivityCells[1].Col, x, y, frame, 0x3c);
                            }
                        }

                        break;
                    case >= ShowFirst and <= ShowLast when variant == 0:
                        var show = ShowCells[obj - ShowFirst];
                        if (!HasFigure(0x41, row + show.Row, col + show.Col))
                        {
                            AddScene(0x41, row + show.Row, col + show.Col, 0x12, 0xc, 0x229, 0xff);
                        }

                        break;
                    case ConstructionSite when variant == 0:
                        if (_figureRandom.Next(0x32) == 1 && !HasFigure(FigureKind.Worker, row, col))
                        {
                            AddScene(FigureKind.Worker, row, col, 6, -4, 0x153, 0x14);
                            Hear(BuilderSounds[_figureRandom.Next(BuilderSounds.Length)], row, col);
                        }

                        break;
                    case > 0x57 and < 0x6c:
                        if (_figureRandom.Next(500) == 1)
                        {
                            Hear(_figureRandom.Next(2) == 0 ? "MOEW2" : "BRANDUNG", row, col);
                        }

                        if (obj >= BigHarbourFirst && variant == 0)
                        {
                            var crane = CraneCells[obj - BigHarbourFirst];
                            if (_figureRandom.Next(10) == 1 && !HasFigure(0x33, row + crane.Row, col + crane.Col))
                            {
                                AddScene(0x33, row + crane.Row, col + crane.Col, 0x1a, -7, 0x1c6, 7);
                            }
                        }

                        break;
                    case >= FirstAirport and <= LastAirport:
                        if (_figureRandom.Next(100) == 1)
                        {
                            StartRunwayLight(obj, variant, row, col);
                        }

                        break;
                }
            }
        }
    }

    private void StartRunwayLight(int obj, int variant, int row, int col)
    {
        var either = obj is 0x2a or 0x2b or 0x2e or 0x2f or 0x32 or 0x33 && _figureRandom.Next(2) == 1;
        (bool Here, int Length, int Kind) light = obj switch
        {
            0x28 => (variant == 5, 3, 0x3a),
            0x29 => (variant == 5, 3, 0x39),
            0x2a => (variant == (either ? 3 : 0xb), 4, 0x3a),
            0x2b => (variant == (either ? 9 : 0xb), 4, 0x39),
            0x2c => (variant == 7, 4, 0x38),
            0x2d => (variant == 7, 4, 0x37),
            0x2e => (variant == (either ? 5 : 0x11), 6, 0x38),
            0x2f => (variant == (either ? 0xf : 0x11), 6, 0x37),
            0x30 => (variant == 0xe, 5, 0x36),
            0x31 => (variant == 0xe, 5, 0x35),
            0x32 => (variant == (either ? 6 : 0x22), 7, 0x36),
            _ => (variant == (either ? 0x1e : 0x22), 7, 0x35),
        };
        if (!light.Here || HasFigure(light.Kind, row, col))
        {
            return;
        }

        var (steps, x, y, frame) = RunwayLights[light.Kind - 0x35];
        var figure = new Figure { Kind = light.Kind, Row = row, Col = col, OffsetX = x, OffsetY = y, Frame = frame, Legs = light.Length, LegCells = steps };
        RunwayLightOffset(figure);
        _figures.Add(figure);
    }

    private static void RunwayLightOffset(Figure light)
    {
        if (light.Kind <= 0x38 && light.LegCells >= 0 && light.LegCells < RunwayLightSteps[light.Kind - 0x35].Length)
        {
            (light.OffsetX, light.OffsetY) = RunwayLightSteps[light.Kind - 0x35][light.LegCells];
        }
    }

    /// <summary>seg20:109f for 0x35..0x3A: the light runs along the runway, a few steps per cell; false at its end.</summary>
    private bool MoveRunwayLight(Figure light)
    {
        if (++light.Step >= 4)
        {
            if (light.Kind <= 0x38)
            {
                light.LegCells--;
                RunwayLightOffset(light);
                if (light.LegCells == 0)
                {
                    if (light.Kind is 0x35 or 0x37)
                    {
                        light.Col--;
                    }
                    else
                    {
                        light.Row--;
                    }

                    light.Legs--;
                    light.LegCells = light.Kind <= 0x36 ? 4 : 2;
                }
            }
            else
            {
                if (light.Kind == 0x39)
                {
                    light.Col--;
                }
                else
                {
                    light.Row--;
                }

                light.Legs--;
            }

            if (light.Legs == 0)
            {
                return false;
            }

            light.Step = 1;
        }

        light.Frame = RunwayLights[light.Kind - 0x35].Frame + light.Step;
        return true;
    }

    /// <summary>seg18:6975: rubble over a demolished building; figures on it go (planes in the air fly on).</summary>
    private void AddRubble(BuildingInfo info, int row, int col)
    {
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                int r = row + dr, c = col + dc;
                foreach (var f in _figures.Where(f => f.Row == r && f.Col == c && f.Kind is not FigureKind.Explosion and not FigureKind.Rubble).ToList())
                {
                    var airborne = f.Kind is >= FigureKind.PlaneA and <= FigureKind.PlaneC && f.Level > GroundLevel(r, c) + 3;
                    if (!airborne && f.Kind is not (>= FigureKind.ShadowA and <= FigureKind.ShadowA + 2))
                    {
                        RemoveAir(f);
                    }
                }

                _figures.Add(new Figure
                {
                    Kind = FigureKind.Rubble,
                    Row = r,
                    Col = c,
                    OffsetX = 0x1f,
                    OffsetY = 0x10,
                    Centered = true,
                    Life = 8,
                    Frame = RubbleFrame,
                });
            }
        }

        Hear(_figureRandom.Next(2) == 0 ? "CRASHKU1" : "ABRIS18B", row, col);
    }
}
