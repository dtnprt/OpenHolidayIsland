namespace OpenHolidayIsland.Core.Data;

public static class LegacyScenarioReader
{
    private const int NameTablesOffset = 0x46; // DS:0102, then DS:0902
    private const int OwnerNames = 8; // owners 1..8
    private const int NameChoices = 9; // "keiner" and the eight owners
    private const int NameSlotStride = 0x100;
    private const int NameTablesEnd = NameTablesOffset + ((OwnerNames + NameChoices) * NameSlotStride);
    public const int RuntimeGridBlockCount = 9;
    private const int RuntimeGridSideLength = 0xfb;
    private const int RuntimeGridBlockSize = RuntimeGridSideLength * RuntimeGridSideLength;
    public const int RuntimeGridOffset = 0x1147;

    /// <summary>The object pool (<c>DS:6FD6</c>, 1601 records of 40 bytes) in <see cref="LegacyFileLayout"/>.</summary>
    public const string ObjectPoolSection = "6FD6";

    public static LegacyScenarioDocument Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("Scenario stream must be readable.", nameof(source));
        }

        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        var file = buffer.ToArray();

        using var headerStream = new MemoryStream(file, writable: false);
        var version = LegacyMapVersionPrefix.Read(headerStream).Version;
        var payloadOffset = checked((int)headerStream.Position);
        if (file.Length < NameTablesEnd)
        {
            throw new InvalidDataException(
                $"Scenario is truncated before its fixed name tables; expected at least {NameTablesEnd} bytes.");
        }

        IReadOnlyList<string>[] nameTables =
        [
            ReadNameTable(file, NameTablesOffset, OwnerNames),
            ReadNameTable(file, NameTablesOffset + (OwnerNames * NameSlotStride), NameChoices),
        ];

        var gridOffset = RuntimeGridOffset;
        var gridDataEnd = checked(gridOffset + (RuntimeGridBlockCount * RuntimeGridBlockSize));
        if (file.Length < gridDataEnd)
        {
            throw new InvalidDataException(
                $"Scenario is truncated before its fixed runtime grid blocks; expected at least {gridDataEnd} bytes.");
        }

        var gridBlocks = new ReadOnlyMemory<byte>[RuntimeGridBlockCount];
        for (var gridIndex = 0; gridIndex < RuntimeGridBlockCount; gridIndex++)
        {
            gridBlocks[gridIndex] = file.AsMemory(
                gridOffset + (gridIndex * RuntimeGridBlockSize),
                RuntimeGridBlockSize);
        }

        // The object pool follows the lists, so its place varies; empty if the file does not have the layout.
        var layout = LegacyFileLayout.TryRead(file);
        var objectPoolBlock = layout is null
            ? new byte[LegacyObjectPool.StorageSize]
            : file.AsMemory(layout[ObjectPoolSection].Offset, LegacyObjectPool.StorageSize);

        return new LegacyScenarioDocument(
            version,
            Array.AsReadOnly(nameTables),
            Array.AsReadOnly(gridBlocks),
            objectPoolBlock,
            file.AsMemory(gridDataEnd),
            payloadOffset,
            file.AsMemory(payloadOffset))
        {
            State = LegacyScenarioState.TryRead(file),
        };
    }

    private static IReadOnlyList<string> ReadNameTable(byte[] file, int tableOffset, int count)
    {
        var names = new string[count];
        for (var index = 0; index < count; index++)
        {
            var slotOffset = checked(tableOffset + (index * NameSlotStride));
            if (slotOffset >= file.Length)
            {
                throw new InvalidDataException(
                    $"Scenario is truncated before name slot {index} at offset {slotOffset}.");
            }

            var nameLength = file[slotOffset];
            var nameEnd = checked(slotOffset + 1 + nameLength);
            if (nameEnd > file.Length)
            {
                throw new InvalidDataException(
                    $"Scenario is truncated inside name slot {index} at offset {slotOffset}.");
            }

            names[index] = LegacyTextEncodings.Windows1252.GetString(
                file,
                slotOffset + 1,
                nameLength);
        }

        return Array.AsReadOnly(names);
    }
}
