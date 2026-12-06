using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class HighscoreTableTests
{
    [Fact]
    public void ShippedRubbishInThePaddingReadsAsEmptyPlaces()
    {
        // length byte 0 followed by filler text, as in the shipped HIGHSCOR.WAV
        var data = new byte[HighscoreTable.FileSize];
        "Spieler1neu"u8.CopyTo(data.AsSpan(1));
        var table = HighscoreTable.Parse(data);

        Assert.True(table[0, 0].IsEmpty);
    }

    [Fact]
    public void RoundTripKeepsTheRecordLayout()
    {
        var table = new HighscoreTable();
        table.Add(3, new HighscoreEntry("Jörg", "4.9.96", 71, "24.616.000"));
        var bytes = table.ToBytes();

        Assert.Equal(HighscoreTable.FileSize, bytes.Length);
        // place 0, goal 3: record at 3 * 67, name as Pascal string, points at +0x2A
        Assert.Equal(4, bytes[3 * HighscoreTable.RecordSize]);
        Assert.Equal(71, bytes[(3 * HighscoreTable.RecordSize) + 0x2A]);
        Assert.Equal(new HighscoreEntry("Jörg", "4.9.96", 71, "24.616.000"), HighscoreTable.Parse(bytes)[3, 0]);
    }

    [Fact]
    public void EntriesAreSortedByPointsAndTheLastPlaceDrops()
    {
        var table = new HighscoreTable();
        for (var i = 1; i <= HighscoreTable.Places; i++)
        {
            table.Add(0, new HighscoreEntry($"S{i}", "1.1.97", i * 10, string.Empty));
        }

        Assert.Equal(100, table[0, 0].Points);
        Assert.Equal(10, table[0, 9].Points);

        Assert.Equal(-1, table.Add(0, new HighscoreEntry("zu wenig", "1.1.97", 5, string.Empty)));
        Assert.Equal(10, table[0, 9].Points);

        Assert.Equal(4, table.Add(0, new HighscoreEntry("Mitte", "1.1.97", 65, string.Empty)));
        Assert.Equal("Mitte", table[0, 4].Name);
        Assert.Equal(20, table[0, 9].Points);
    }

    [Fact]
    public void ClearOnlyEmptiesOneGoal()
    {
        var table = new HighscoreTable();
        table.Add(1, new HighscoreEntry("A", "d", 50, "m"));
        table.Add(2, new HighscoreEntry("B", "d", 60, "m"));
        table.Clear(1);

        Assert.True(table[1, 0].IsEmpty);
        Assert.Equal("B", table[2, 0].Name);
    }

    [Fact]
    public void LongTextIsCutToTwentyCharacters()
    {
        var table = new HighscoreTable();
        table.Add(0, new HighscoreEntry(new string('x', 40), "d", 1, "m"));

        Assert.Equal(20, HighscoreTable.Parse(table.ToBytes())[0, 0].Name.Length);
    }
}
