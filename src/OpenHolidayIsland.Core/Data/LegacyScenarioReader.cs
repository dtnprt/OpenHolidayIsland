namespace OpenHolidayIsland.Core.Data;

public static class LegacyScenarioReader
{
    private const int NameTableOffsetAfterVersion = 0x3f;
    private const int NameTableCount = 9;
    private const int NameSlotStride = 0x100;
    private const int NameTableStride = NameTableCount * NameSlotStride;
    private const int NameTableCountInFile = 2;
    public const int RuntimeGridBlockCount = 9;
    private const int RuntimeGridSideLength = 0xfb;
    private const int RuntimeGridBlockSize = RuntimeGridSideLength * RuntimeGridSideLength;
    public const int RuntimeGridOffset = 0x1147;
    public const int ObjectPoolOffset = 0xa0941;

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
        var firstTableOffset = checked(payloadOffset + NameTableOffsetAfterVersion);
        var lastNameSlotOffset = checked(
            firstTableOffset + (NameTableCountInFile * NameTableStride) - NameSlotStride);
        var requiredLength = checked(lastNameSlotOffset + 1);
        if (file.Length < requiredLength)
        {
            throw new InvalidDataException(
                $"Scenario is truncated before its fixed name tables; expected at least {requiredLength} bytes.");
        }

        var nameTables = new IReadOnlyList<string>[NameTableCountInFile];
        for (var tableIndex = 0; tableIndex < NameTableCountInFile; tableIndex++)
        {
            var tableOffset = firstTableOffset + (tableIndex * NameTableStride);
            nameTables[tableIndex] = ReadNameTable(file, tableOffset);
        }

        var gridOffset = RuntimeGridOffset;
        var gridDataEnd = checked(gridOffset + (RuntimeGridBlockCount * RuntimeGridBlockSize));
        if (file.Length < gridDataEnd)
        {
            throw new InvalidDataException(
                $"Scenario is truncated before its fixed runtime grid blocks; expected at least {gridDataEnd} bytes.");
        }

        var objectPoolEnd = checked(ObjectPoolOffset + LegacyObjectPool.StorageSize);
        if (file.Length < objectPoolEnd)
        {
            throw new InvalidDataException(
                $"Scenario is truncated before its fixed object pool; expected at least {objectPoolEnd} bytes.");
        }

        var gridBlocks = new ReadOnlyMemory<byte>[RuntimeGridBlockCount];
        for (var gridIndex = 0; gridIndex < RuntimeGridBlockCount; gridIndex++)
        {
            gridBlocks[gridIndex] = file.AsMemory(
                gridOffset + (gridIndex * RuntimeGridBlockSize),
                RuntimeGridBlockSize);
        }

        var objectPoolBlock = file.AsMemory(ObjectPoolOffset, LegacyObjectPool.StorageSize);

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

    private static IReadOnlyList<string> ReadNameTable(byte[] file, int tableOffset)
    {
        var names = new string[NameTableCount];
        for (var index = 0; index < NameTableCount; index++)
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
