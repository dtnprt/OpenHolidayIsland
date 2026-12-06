using System.Buffers.Binary;
using System.Collections.Generic;

namespace OpenHolidayIsland.Core.Data;

public sealed class LegacyObjectPool
{
    public const int SlotSize = 0x28;
    public const int SlotCount = 0x641;
    public const int StorageSize = SlotSize * SlotCount;
    public const int FirstInitializedSlotIndex = 1;
    public const int LastInitializedSlotIndex = 0x640;

    private readonly byte[] _storage;

    public LegacyObjectPool(ReadOnlySpan<byte> storage)
    {
        if (storage.Length != StorageSize)
        {
            throw new ArgumentException(
                $"Object pool storage must contain exactly {StorageSize} bytes.",
                nameof(storage));
        }

        _storage = storage.ToArray();
    }

    public ReadOnlyMemory<byte> Storage => _storage;

    public ReadOnlyMemory<byte> GetSlotBytes(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(slotIndex),
                slotIndex,
                $"Slot indices range from 0 to {SlotCount - 1}.");
        }

        return _storage.AsMemory(slotIndex * SlotSize, SlotSize);
    }

    public LegacyObjectRecord GetRecord(int slotIndex) => new(slotIndex, GetSlotBytes(slotIndex));

    public IEnumerable<LegacyObjectRecord> EnumerateAllocatedRecords()
    {
        for (var slotIndex = FirstInitializedSlotIndex;
             slotIndex <= LastInitializedSlotIndex;
             slotIndex++)
        {
            var record = GetRecord(slotIndex);
            if (record.IsAllocated)
            {
                yield return record;
            }
        }
    }
}

public sealed class LegacyObjectRecord
{
    private readonly ReadOnlyMemory<byte> _storage;

    internal LegacyObjectRecord(int slotIndex, ReadOnlyMemory<byte> storage)
    {
        if (storage.Length != LegacyObjectPool.SlotSize)
        {
            throw new ArgumentException(
                $"Object record storage must contain exactly {LegacyObjectPool.SlotSize} bytes.",
                nameof(storage));
        }

        SlotIndex = slotIndex;
        _storage = storage;
    }

    public int SlotIndex { get; }

    public short TypeCode => BinaryPrimitives.ReadInt16LittleEndian(_storage.Span[0x08..]);

    public short MapRow => BinaryPrimitives.ReadInt16LittleEndian(_storage.Span);

    public short MapColumn => BinaryPrimitives.ReadInt16LittleEndian(_storage.Span[2..]);

    public byte BehaviorCode => _storage.Span[0x17];

    public bool IsAllocated =>
        SlotIndex >= LegacyObjectPool.FirstInitializedSlotIndex &&
        SlotIndex <= LegacyObjectPool.LastInitializedSlotIndex &&
        BehaviorCode != 0;

    public uint Timer => BinaryPrimitives.ReadUInt32LittleEndian(_storage.Span[0x1a..]);

    public short GridRow => BinaryPrimitives.ReadInt16LittleEndian(_storage.Span[0x22..]);

    public short GridColumn => BinaryPrimitives.ReadInt16LittleEndian(_storage.Span[0x24..]);

    public ReadOnlyMemory<byte> RawData => _storage;
}
