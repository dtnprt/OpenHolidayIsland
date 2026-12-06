namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Palms come and go by themselves (1010:129E, twice a day): thirty random cells, a young palm grows up, a grown
/// one dies with 60 %, an empty cell of sand, grass or their border gets a young palm with 30 %. The variant of a
/// palm cell is the ground variant times ten plus the stage (8 and 9 young, 0..7 the grown kinds).
/// </summary>
public sealed partial class GameState
{
    private const int PalmStages = 10; // HAUSNR word 6 of the palm
    private const int YoungPalm = 8;
    private const int OlderYoungPalm = 9;
    private const int GrownKinds = 8;
    private const int PalmCellsPerStep = 30;
    private const int PalmSide = 250;

    // The original counts an island's green on (1010:1129: a palm planted) but leaves it when a palm dies, so its
    // green runs ahead of the map. These are the dead palms still counted, by cell, and what a file brought along.
    private readonly Dictionary<(int Row, int Col), int> _greenDrift = [];
    private readonly Dictionary<(int Row, int Col), int> _builtDrift = [];
    private Random? _palmRandom;

    private Random PalmRandom => _palmRandom ??= new Random(_seed ^ 0x129e);

    /// <summary>One step of the palms; true if a cell changed.</summary>
    private bool GrowPalms()
    {
        var grids = _session.RuntimeGrids;
        var changed = false;
        for (var n = 0; n < PalmCellsPerStep; n++)
        {
            var row = PalmRandom.Next(PalmSide);
            var col = PalmRandom.Next(PalmSide);
            if (row < FirstCell || col < FirstCell)
            {
                continue; // the edge of the map is sea
            }

            int type = grids[BuildingLayer].GetValue(row, col);
            int variant = grids[VariantLayer].GetValue(row, col);
            if (type == GameRules.PalmType)
            {
                var stage = variant % PalmStages;
                if (stage == YoungPalm)
                {
                    SetCell(row, col, type, variant + 1);
                }
                else if (stage == OlderYoungPalm)
                {
                    SetCell(row, col, type, variant - OlderYoungPalm + PalmRandom.Next(GrownKinds));
                }
                else if (PalmRandom.Next(100) < 60)
                {
                    SetCell(row, col, NoBuilding, variant / PalmStages);
                    _greenDrift[(row, col)] = _greenDrift.GetValueOrDefault((row, col)) + 1;
                }

                changed = true;
            }
            else if (type == NoBuilding && grids[GroundLayer].GetValue(row, col) is 0 or 1 or 4 && PalmRandom.Next(100) < 30)
            {
                SetCell(row, col, GameRules.PalmType, (variant * PalmStages) + YoungPalm);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>The green and built counters of a file, as far as they drift from the map.</summary>
    private void TakeOverGreen()
    {
        if (_session.Scenario.State is not { IslandGreens.Count: > 0 } state)
        {
            return;
        }

        var islands = SurveyIslands();
        var map = Islands;
        foreach (var (area, green, built) in state.IslandGreens)
        {
            var matching = Enumerable.Range(0, islands.Count).Where(i => islands[i].Area == area).ToList();
            if (matching.Count != 1 || FirstCellOf(map, matching[0]) is not { } cell)
            {
                continue;
            }

            var island = islands[matching[0]];
            if (green > island.Green)
            {
                _greenDrift[cell] = green - island.Green;
            }

            if (built != island.Built)
            {
                _builtDrift[cell] = built - island.Built;
            }
        }
    }

    private static (int Row, int Col)? FirstCellOf(World.IslandMap map, int id)
    {
        for (var r = FirstCell; r <= LastCell; r++)
        {
            for (var c = FirstCell; c <= LastCell; c++)
            {
                if (map.At(r, c) == id)
                {
                    return (r, c);
                }
            }
        }

        return null;
    }
}
