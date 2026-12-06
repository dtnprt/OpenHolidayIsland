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
        Assert.Equal("keiner", scenario.NameTables[0][8]);
        Assert.Empty(scenario.NameTables[1][8]);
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
    public void Scenario_reader_rejects_files_truncated_before_the_object_pool()
    {
        var bytes = new byte[LegacyScenarioReader.ObjectPoolOffset];
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        using var stream = new MemoryStream(bytes);

        var exception = Assert.Throws<InvalidDataException>(
            () => LegacyScenarioReader.Read(stream));

        Assert.Contains("object pool", exception.Message);
    }

    private static MemoryStream CreateScenario()
    {
        const int gridOffset = 0x1147;
        const int objectPoolOffset = 0xa0941;
        var gridSize = 0xfb * 0xfb;
        var bytes = new byte[objectPoolOffset + LegacyObjectPool.StorageSize + 3];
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

        bytes[objectPoolOffset + (17 * LegacyObjectPool.SlotSize) + 9] = 0x5a;

        return new MemoryStream(bytes);
    }

    private static void WriteName(byte[] bytes, int offset, string name)
    {
        var encoded = LegacyTextEncodings.Windows1252.GetBytes(name);
        bytes[offset] = checked((byte)encoded.Length);
        encoded.CopyTo(bytes, offset + 1);
    }
}
