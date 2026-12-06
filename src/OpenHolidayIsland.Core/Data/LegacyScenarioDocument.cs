namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyScenarioDocument(
    string Version,
    IReadOnlyList<IReadOnlyList<string>> NameTables,
    IReadOnlyList<ReadOnlyMemory<byte>> RuntimeGridBlocks,
    ReadOnlyMemory<byte> ObjectPoolBlock,
    ReadOnlyMemory<byte> TrailingData,
    int PayloadOffset,
    ReadOnlyMemory<byte> RawPayload)
{
    /// <summary>The 126x126 location quality map following the grids.</summary>
    public ReadOnlyMemory<byte> LocationBlock => TrailingData.Length >= World.LocationMap.Size ? TrailingData[..World.LocationMap.Size] : default;

    public long FileLength => PayloadOffset + RawPayload.Length;

    /// <summary>Building records and accounts; null if the file does not carry them in the original layout.</summary>
    public LegacyScenarioState? State { get; init; }
}
