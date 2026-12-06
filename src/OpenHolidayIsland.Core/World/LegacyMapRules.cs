using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.World;

public static class LegacyMapRules
{
    private const int Grid5504Index = 1;
    private const int Grid5508Index = 2;
    private const int Grid550cIndex = 3;
    private const int Grid551cIndex = 7;

    public static bool IsObjectPositionValid(
        IReadOnlyList<LegacyMapGrid> runtimeGrids,
        int row,
        int column)
    {
        ArgumentNullException.ThrowIfNull(runtimeGrids);
        if (runtimeGrids.Count != LegacyScenarioReader.RuntimeGridBlockCount)
        {
            throw new ArgumentException(
                $"Exactly {LegacyScenarioReader.RuntimeGridBlockCount} runtime grids are required.",
                nameof(runtimeGrids));
        }

        if (row < LegacyMapGrid.FirstPlayableCoordinate ||
            row > LegacyMapGrid.LastPlayableCoordinate ||
            column < LegacyMapGrid.FirstPlayableCoordinate ||
            column > LegacyMapGrid.LastPlayableCoordinate)
        {
            return false;
        }

        return runtimeGrids[Grid5504Index].GetValue(row, column) == 2 &&
            runtimeGrids[Grid550cIndex].GetValue(row, column) == 0x10 &&
            runtimeGrids[Grid551cIndex].GetValue(row, column) == 0xff &&
            runtimeGrids[Grid5508Index].GetValue(row, column) == 0xff;
    }
}
