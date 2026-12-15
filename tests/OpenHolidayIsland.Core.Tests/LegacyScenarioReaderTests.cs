using System.Text;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyScenarioReaderTests
{
    [Fact]
    public void Scenario_reader_parses_version_and_both_name_tables()
    {
        using var stream = CreateScenario();

        var scenario = LegacyScenarioReader.Read(stream);

        Assert.Equal("1.000", scenario.Version);
        Assert.Equal(2, scenario.NameTables.Count);
        Assert.Equal("Spieler1", scenario.NameTables[0][0]);
        Assert.Equal("Jürgen", scenario.NameTables[0][1]);
        Assert.Equal(8, scenario.NameTables[0].Count);
        Assert.Equal("keiner", scenario.NameTables[1][0]);
        Assert.Equal("Spieler1", scenario.NameTables[1][1]);
        Assert.Equal(9, scenario.RuntimeGridBlocks.Count);
        Assert.Equal(0xfb * 0xfb, scenario.RuntimeGridBlocks[0].Length);
        Assert.Equal((byte)0, scenario.RuntimeGridBlocks[0].Span[0]);
        Assert.Equal((byte)1, scenario.RuntimeGridBlocks[1].Span[0]);
        Assert.Equal((byte)8, scenario.RuntimeGridBlocks[8].Span[0]);
        Assert.Equal(LegacyObjectPool.StorageSize, scenario.ObjectPoolBlock.Length);
        Assert.Equal((byte)0x5a, scenario.ObjectPoolBlock.Span[(17 * LegacyObjectPool.SlotSize) + 9]);
        Assert.Equal(
            stream.Length - (LegacyScenarioReader.RuntimeGridOffset + (9 * 0xfb * 0xfb)),
            scenario.TrailingData.Length);
        Assert.Equal(7, scenario.PayloadOffset);
        Assert.Equal(stream.Length - scenario.PayloadOffset, scenario.RawPayload.Length);
    }

    [Fact]
    public void Scenario_reader_rejects_files_truncated_before_fixed_name_tables()
    {
        using var stream = new MemoryStream([5, (byte)'1', (byte)'.', (byte)'0', (byte)'0', (byte)'0', 0]);

        Assert.Throws<InvalidDataException>(() => LegacyScenarioReader.Read(stream));
    }

    [Fact]
    public void Scenario_reader_rejects_files_truncated_before_runtime_grids()
    {
        var bytes = new byte[LegacyScenarioReader.RuntimeGridOffset];
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        using var stream = new MemoryStream(bytes);

        var exception = Assert.Throws<InvalidDataException>(
            () => LegacyScenarioReader.Read(stream));

        Assert.Contains("runtime grid blocks", exception.Message);
    }

    [Fact]
    public void Scenario_without_the_original_layout_gets_an_empty_object_pool()
    {
        var bytes = new byte[LegacyScenarioReader.RuntimeGridOffset + (9 * 0xfb * 0xfb) + 1];
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        using var stream = new MemoryStream(bytes);

        var scenario = LegacyScenarioReader.Read(stream);

        Assert.Equal(LegacyObjectPool.StorageSize, scenario.ObjectPoolBlock.Length);
        Assert.All(scenario.ObjectPoolBlock.ToArray(), value => Assert.Equal(0, value));
    }

    [Fact]
    public void Layout_covers_a_file_without_gaps_and_follows_its_lists()
    {
        var bytes = LegacyFileFixture.Create(owners: 3, lodging: 2);

        var layout = LegacyFileLayout.TryRead(bytes);

        Assert.NotNull(layout);
        Assert.Equal(bytes.Length, layout.Length);
        var position = 0;
        foreach (var section in layout.Sections)
        {
            Assert.Equal(position, section.Offset);
            position += section.Length;
        }

        Assert.Equal(0x1147, layout["5500"].Offset);
        Assert.Equal(LegacyScenarioState.ListOffset, layout["islands.count"].Offset);
        Assert.Equal(2 * LegacyFileLayout.LodgingSize, layout[LegacyFileLayout.Lodging].Length);
        Assert.Equal(bytes.Length - LegacyScenarioState.DayCounterFromEnd, layout["653A"].Offset);
        Assert.Equal(bytes.Length - LegacyScenarioState.AccountsFromEnd, layout["6F20"].Offset);
        Assert.Equal(LegacyFileLayout.RoadListsSize, layout["roads3"].Length);
    }

    [Fact]
    public void Layout_rejects_a_file_of_the_wrong_length()
    {
        var bytes = LegacyFileFixture.Create(owners: 3);

        Assert.Null(LegacyFileLayout.TryRead(bytes.AsSpan(0, bytes.Length - 1)));
        Assert.Null(LegacyFileLayout.TryRead([.. bytes, 0]));
    }

    private static MemoryStream CreateScenario()
    {
        const int gridOffset = 0x1147;
        var gridSize = 0xfb * 0xfb;
        var bytes = LegacyFileFixture.Create(owners: 1);
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        bytes[6] = 0;
        WriteName(bytes, 0x46, "Spieler1");
        WriteName(bytes, 0x146, "Jürgen");
        WriteName(bytes, 0x846, "keiner");
        WriteName(bytes, 0x946, "Spieler1");
        for (var index = 0; index < 9; index++)
        {
            bytes[gridOffset + (index * gridSize)] = checked((byte)index);
        }

        var pool = LegacyFileLayout.TryRead(bytes)![LegacyScenarioReader.ObjectPoolSection].Offset;
        bytes[pool + (17 * LegacyObjectPool.SlotSize) + 9] = 0x5a;

        return new MemoryStream(bytes);
    }

    private static void WriteName(byte[] bytes, int offset, string name)
    {
        var encoded = LegacyTextEncodings.Windows1252.GetBytes(name);
        bytes[offset] = checked((byte)encoded.Length);
        encoded.CopyTo(bytes, offset + 1);
    }
}
