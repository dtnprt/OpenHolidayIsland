using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyMapGridTests
{
    [Fact]
    public void Grid_uses_the_original_251_cell_stride_and_zero_initialization()
    {
        var grid = new LegacyMapGrid();

        Assert.Equal(251 * 251, grid.Storage.Length);
        Assert.Equal(0, grid.GetValue(1, 1));

        grid.SetValue(1, 1, 7);
        grid.SetValue(2, 1, 9);

        Assert.Equal(7, grid.Storage.Span[(1 * 251) + 1]);
        Assert.Equal(9, grid.GetValue(2, 1));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(250, 1)]
    [InlineData(1, 250)]
    public void Grid_rejects_coordinates_outside_the_playable_area(int row, int column)
    {
        var grid = new LegacyMapGrid();

        Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetValue(row, column));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SetValue(row, column, 1));
    }

    [Fact]
    public void Grid_can_be_initialized_from_a_serialized_runtime_block()
    {
        var storage = new byte[LegacyMapGrid.StorageCellCount];
        storage[(2 * LegacyMapGrid.StorageSideLength) + 3] = 17;

        var grid = new LegacyMapGrid(storage);

        Assert.Equal((byte)17, grid.GetValue(2, 3));
    }

    [Fact]
    public void Grid_rejects_storage_with_the_wrong_size()
    {
        Assert.Throws<ArgumentException>(() => new LegacyMapGrid(new byte[4]));
    }
}
