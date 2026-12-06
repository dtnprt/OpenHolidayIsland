using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class IslandGeneratorTests
{
    [Theory]
    [InlineData(IslandShape.Atoll)]
    [InlineData(IslandShape.Archipelago)]
    [InlineData(IslandShape.SingleIsland)]
    public void Generated_islands_follow_the_map_rules_and_offer_building_land(IslandShape shape)
    {
        var grids = Enumerable.Range(0, 9).Select(_ => new LegacyMapGrid()).ToList();

        IslandGenerator.Generate(grids, new IslandOptions(shape, 1, 1, 7));

        int flatLand = 0, sea = 0;
        for (var r = 2; r <= 249; r++)
        {
            for (var c = 2; c <= 249; c++)
            {
                var h = grids[0];
                Assert.InRange(Math.Abs(h.GetValue(r, c) - h.GetValue(r - 1, c)), 0, 1);
                Assert.InRange(Math.Abs(h.GetValue(r, c) - h.GetValue(r, c - 1)), 0, 1);
                Assert.Equal(
                    Terrain.ShapeFor(h.GetValue(r - 1, c - 1), h.GetValue(r - 1, c), h.GetValue(r, c - 1), h.GetValue(r, c)),
                    grids[3].GetValue(r, c));
                var ground = grids[1].GetValue(r, c);
                sea += ground == 2 ? 1 : 0;
                flatLand += ground < 2 && grids[3].GetValue(r, c) == Terrain.FlatShape ? 1 : 0;
            }
        }

        Assert.True(flatLand > 1500, $"only {flatLand} flat land cells");
        Assert.True(sea > 20000, $"only {sea} sea cells");
    }

    [Fact]
    public void Rivers_are_cut_into_the_highlands_and_only_use_river_tiles()
    {
        var found = 0;
        for (var seed = 1; seed <= 6; seed++)
        {
            var grids = Enumerable.Range(0, 9).Select(_ => new LegacyMapGrid()).ToList();
            IslandGenerator.Generate(grids, new IslandOptions(IslandShape.SingleIsland, 2, 2, seed, 3));
            for (var r = 2; r <= 249; r++)
            {
                for (var c = 2; c <= 249; c++)
                {
                    var ground = grids[1].GetValue(r, c);
                    if (ground >= 0x3b)
                    {
                        found++;
                        Assert.InRange(ground, 0x3b, 0x5e);
                        Assert.Equal(0xff, grids[2].GetValue(r, c)); // no palm in the bed
                    }
                }
            }
        }

        Assert.True(found > 40, $"only {found} river cells in six islands");
    }

    [Fact]
    public void No_rivers_are_made_when_none_are_asked_for()
    {
        var grids = Enumerable.Range(0, 9).Select(_ => new LegacyMapGrid()).ToList();
        IslandGenerator.Generate(grids, new IslandOptions(IslandShape.SingleIsland, 2, 2, 3, 0));

        Assert.DoesNotContain(Enumerable.Range(2, 248).SelectMany(r => Enumerable.Range(2, 248).Select(c => (int)grids[1].GetValue(r, c))), g => g >= 0x3b);
    }

    [Theory]
    [InlineData(IslandShape.Atoll, 1, 1)]
    [InlineData(IslandShape.Atoll, 2, 2)]
    [InlineData(IslandShape.Archipelago, 0, 0)]
    [InlineData(IslandShape.Archipelago, 2, 2)]
    [InlineData(IslandShape.SingleIsland, 1, 1)]
    [InlineData(IslandShape.SingleIsland, 2, 0)]
    public void Islands_from_the_original_height_tables_follow_the_map_rules(IslandShape shape, int relief, int land)
    {
        var root = Environment.GetEnvironmentVariable("OPENHOLIDAYISLAND_DATA");
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); string.IsNullOrEmpty(root) && dir is not null; dir = dir.Parent)
        {
            var candidate = TestData.Disc(dir.FullName, "cd");
            root = Directory.Exists(candidate) ? candidate : null;
        }

        if (string.IsNullOrEmpty(root) || IslandHeightTables.Load(GameDataInstallation.Open(root)) is not { } tables)
        {
            return;
        }

        var grids = Enumerable.Range(0, 9).Select(_ => new LegacyMapGrid()).ToList();
        IslandGenerator.Generate(grids, new IslandOptions(shape, relief, land, 11, 1, tables));

        int flat = 0, sea = 0, high = 0;
        for (var r = 2; r <= 249; r++)
        {
            for (var c = 2; c <= 249; c++)
            {
                var h = grids[0];
                Assert.InRange(Math.Abs(h.GetValue(r, c) - h.GetValue(r - 1, c)), 0, 1);
                Assert.InRange(Math.Abs(h.GetValue(r, c) - h.GetValue(r, c - 1)), 0, 1);
                var ground = grids[1].GetValue(r, c);
                sea += ground == 2 ? 1 : 0;
                flat += ground < 2 && grids[3].GetValue(r, c) == Terrain.FlatShape ? 1 : 0;
                high = Math.Max(high, h.GetValue(r, c));
            }
        }

        Assert.True(flat > 300, $"{shape} {relief}/{land}: only {flat} flat land cells");
        Assert.True(sea > 10000, $"{shape} {relief}/{land}: only {sea} sea cells");
        Assert.True(high >= 3, $"{shape} {relief}/{land}: highest {high}");
    }
}
