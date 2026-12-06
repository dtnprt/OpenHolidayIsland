using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class EconomyWeightsTests
{
    private static readonly EconomyWeights Weights = EconomyWeights.Default;

    [Fact]
    public void Neutral_influences_leave_a_value_unchanged()
    {
        for (var index = 0; index <= WeightIndex.OtherSurroundings; index++)
        {
            Assert.Equal(40, Weights.Scale(index, 40, 50));
        }

        // "keine Werbung" (raw 0 in -7..7) is exactly neutral.
        Assert.Equal(50, Weights.Normalise(WeightIndex.HouseAdvertising, 0));
    }

    [Fact]
    public void Satisfaction_is_fifty_at_the_reference_price()
    {
        Assert.Equal(50, EconomyWeights.Satisfaction(200, 200));
        Assert.Equal(100, EconomyWeights.Satisfaction(200, 100));
        Assert.Equal(16, EconomyWeights.Satisfaction(200, 300)); // x = 33 -> (33 - 25) * 2
        Assert.Equal(0, EconomyWeights.Satisfaction(200, 400));
        Assert.Equal(100, EconomyWeights.Satisfaction(0, 0));
    }

    [Fact]
    public void References_and_pressure_follow_the_ranges()
    {
        Assert.Equal(400, Weights.RentReference(50));
        Assert.Equal(80, Weights.PriceReference(1, 8));
        Assert.Equal(50, EconomyWeights.Pressure(150, 150));
        Assert.Equal(0, EconomyWeights.Pressure(0, 150));
    }

    [Fact]
    public void Table_reader_skips_labels_and_comments()
    {
        var text = string.Concat(Enumerable.Range(0, WeightIndex.Count).Select(i => $"Name {i}\r\n{i}   2   0   255\r\n"))
            + "Weitere Konstanten:   MinMiete {Pro Kopf}\r\n0\r\n MaxMiete\r\n800\r\n MinPreis\r\n 0 0 0 0 0 0 0 0 0 0 0\r\n MaxPreis {x}\r\n 1 2 3 4 5 6 7 8 9 10 0\r\n";

        var weights = EconomyWeights.Read(new StringReader(text));

        Assert.Equal(new Weight(37, 2, 0, 255), weights[37]);
        Assert.Equal(800, weights.MaxRent);
        Assert.Equal(10, weights.MaxPrice[9]);
    }

    [Fact]
    public void A_building_raises_the_location_around_it_and_removal_takes_it_back()
    {
        var map = new LocationMap();

        map.Influence(100, 100, 148); // radius 8 half cells

        Assert.Equal(188, map.At(100, 100)); // 127 * 148 %
        Assert.True(map.At(100, 108) > 127);
        Assert.Equal(127, map.At(100, 130));

        map.Influence(100, 100, 148, remove: true);
        Assert.InRange(map.At(100, 100), 125, 129); // integer rounding
    }
}
