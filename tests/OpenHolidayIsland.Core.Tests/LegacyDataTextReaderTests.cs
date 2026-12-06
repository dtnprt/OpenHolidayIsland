using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyDataTextReaderTests
{
    [Fact]
    public void Reader_preserves_each_line_and_parses_variable_integer_prefixes()
    {
        const string input =
            "  1100000 3802 3900 0 0 100000 7 SurfWm\r\n" +
            "Name: an event\r\n" +
            "0:Zelte 1\r\n";

        var document = LegacyDataTextReader.Read(new StringReader(input));

        Assert.Equal(3, document.Lines.Count);
        Assert.Equal(new long[] { 1100000, 3802, 3900, 0, 0, 100000, 7 },
            document.Lines[0].NumericPrefix);
        Assert.Equal("SurfWm", document.Lines[0].Remainder);
        Assert.Equal("Name: an event", document.Lines[1].Remainder);
        Assert.Empty(document.Lines[1].NumericPrefix);
        Assert.Equal("0:Zelte 1", document.Lines[2].Remainder);
    }
}
