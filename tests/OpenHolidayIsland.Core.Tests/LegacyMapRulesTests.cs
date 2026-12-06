using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyMapRulesTests
{
    [Fact]
    public void Object_position_is_valid_when_all_original_grid_conditions_match()
    {
        var grids = CreateRuntimeGrids();
        SetValidObjectPosition(grids, 10, 20);

        Assert.True(IsObjectPositionValid(grids, 10, 20));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 0x10)]
    [InlineData(7, 0xff)]
    [InlineData(2, 0xff)]
    public void Object_position_is_invalid_when_any_original_grid_condition_fails(
        int gridIndex,
        int validValue)
    {
        var grids = CreateRuntimeGrids();
        SetValidObjectPosition(grids, 10, 20);
        grids[gridIndex].SetValue(10, 20, (byte)(validValue ^ 1));

        Assert.False(IsObjectPositionValid(grids, 10, 20));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(10, 250)]
    public void Object_position_outside_playable_area_is_invalid(int row, int column)
    {
        var grids = CreateRuntimeGrids();

        Assert.False(IsObjectPositionValid(grids, row, column));
    }

    [Fact]
    public void Object_position_rule_requires_the_complete_runtime_grid_set()
    {
        Assert.Throws<ArgumentNullException>(() =>
            LegacyMapRules.IsObjectPositionValid(null!, 10, 20));
        Assert.Throws<ArgumentException>(() =>
            LegacyMapRules.IsObjectPositionValid(new LegacyMapGrid[8], 10, 20));
    }

    private static LegacyMapGrid[] CreateRuntimeGrids() =>
        Enumerable.Range(0, 9).Select(_ => new LegacyMapGrid()).ToArray();

    private static void SetValidObjectPosition(
        IReadOnlyList<LegacyMapGrid> grids,
        int row,
        int column)
    {
        grids[1].SetValue(row, column, 2);
        grids[2].SetValue(row, column, 0xff);
        grids[3].SetValue(row, column, 0x10);
        grids[7].SetValue(row, column, 0xff);
    }

    private static bool IsObjectPositionValid(IReadOnlyList<LegacyMapGrid> grids, int row, int column) =>
        LegacyMapRules.IsObjectPositionValid(grids, row, column);
}
