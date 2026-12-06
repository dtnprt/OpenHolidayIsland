using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class SettlementRuleTests
{
    [Theory]
    [InlineData(100, 50, 54)]
    [InlineData(0, 50, 47)] // the division truncates towards zero
    [InlineData(100, 100, 100)]
    public void Reputation_moves_a_twelfth_of_the_way(int target, int current, int expected) =>
        Assert.Equal(expected, EconomyWeights.Default.Mix(WeightIndex.ReputationPrice, target, current));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(79, 0)]
    [InlineData(80, 1)]
    [InlineData(400, 5)]
    [InlineData(5_000, 9)]
    public void Rents_fall_into_ten_classes(long rent, int expected) =>
        Assert.Equal(expected, EconomyWeights.Default.RentClass(rent));

    [Fact]
    public void Every_rent_class_spreads_all_of_its_guests_over_the_price_classes()
    {
        var economy = new EconomyParameters();

        for (var source = 0; source < 10; source++)
        {
            Assert.Equal(economy.GuestMixDivisor, Enumerable.Range(0, 10).Sum(target => economy.GuestMix[(target * 10) + source]));
        }
    }

    [Fact]
    public void Islands_are_connected_areas_above_height_zero()
    {
        var heights = new LegacyMapGrid();
        foreach (var (row, col) in new[] { (10, 10), (10, 11), (11, 11), (30, 30), (31, 31) })
        {
            heights.SetValue(row, col, 1);
        }

        var islands = IslandMap.Compute(heights);

        Assert.Equal([3, 1, 1], islands.Areas); // diagonal neighbours are separate islands
        Assert.Equal(islands.At(10, 10), islands.At(11, 11));
        Assert.Equal(-1, islands.At(20, 20));
    }
}
