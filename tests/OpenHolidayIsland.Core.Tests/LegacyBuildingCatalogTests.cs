using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyBuildingCatalogTests
{
    [Fact]
    public void Catalog_parses_numeric_building_fields_and_preserves_non_data_lines()
    {
        using var reader = new StringReader(
            "14 2 3 50 5 10 0 4 4 100 Hafen 1\r\n" +
            "Beschreibung bleibt erhalten\r\n");
        var text = LegacyDataTextReader.Read(reader);

        var catalog = LegacyBuildingCatalog.Read(text);

        var building = Assert.Single(catalog.Entries);
        Assert.Equal(0, building.CatalogIndex);
        Assert.Equal(1, building.SourceLineNumber);
        Assert.Equal("Hafen 1", building.Name);
        Assert.Equal(10, building.Values.Count);
        Assert.Equal(14, building.Values[0]);
        Assert.Equal(2, building.ConstructionDurationWeeks);
        Assert.Equal(50, building.MonthlyCapacity);
        Assert.Equal("Beschreibung bleibt erhalten", Assert.Single(catalog.NonDataLines).Text);
    }

    [Fact]
    public void Catalog_rejects_numeric_records_with_the_wrong_field_count()
    {
        using var reader = new StringReader("1 2 3 4 5 6 7 8 9 Building\r\n");
        var text = LegacyDataTextReader.Read(reader);

        Assert.Throws<InvalidDataException>(() => LegacyBuildingCatalog.Read(text));
    }

    [Fact]
    public void Catalog_rejects_building_records_without_a_name()
    {
        using var reader = new StringReader("1 2 3 4 5 6 7 8 9 10\r\n");
        var text = LegacyDataTextReader.Read(reader);

        Assert.Throws<InvalidDataException>(() => LegacyBuildingCatalog.Read(text));
    }
}
