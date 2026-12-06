using System.Buffers.Binary;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyObjectPoolTests
{
    [Fact]
    public void Pool_preserves_all_slots_at_the_original_40_byte_stride()
    {
        var storage = new byte[LegacyObjectPool.StorageSize];
        storage[(17 * LegacyObjectPool.SlotSize) + 9] = 0x5a;

        var pool = new LegacyObjectPool(storage);
        storage[(17 * LegacyObjectPool.SlotSize) + 9] = 0;

        Assert.Equal(0xfa28, pool.Storage.Length);
        Assert.Equal(0x28, pool.GetSlotBytes(17).Length);
        Assert.Equal((byte)0x5a, pool.GetSlotBytes(17).Span[9]);
        Assert.Equal((byte)0, pool.GetSlotBytes(0).Span[9]);
    }

    [Fact]
    public void Pool_rejects_storage_with_the_wrong_size()
    {
        Assert.Throws<ArgumentException>(() => new LegacyObjectPool(new byte[4]));
    }

    [Fact]
    public void Record_exposes_fields_confirmed_by_object_update_accesses()
    {
        var storage = new byte[LegacyObjectPool.StorageSize];
        var slotOffset = 17 * LegacyObjectPool.SlotSize;
        BinaryPrimitives.WriteInt16LittleEndian(storage.AsSpan(slotOffset), 31);
        BinaryPrimitives.WriteInt16LittleEndian(storage.AsSpan(slotOffset + 2), 47);
        BinaryPrimitives.WriteInt16LittleEndian(storage.AsSpan(slotOffset + 0x08), 0x1234);
        storage[slotOffset + 0x17] = 0x2e;
        BinaryPrimitives.WriteUInt32LittleEndian(storage.AsSpan(slotOffset + 0x1a), 0x89abcdef);
        BinaryPrimitives.WriteInt16LittleEndian(storage.AsSpan(slotOffset + 0x22), 23);
        BinaryPrimitives.WriteInt16LittleEndian(storage.AsSpan(slotOffset + 0x24), 42);

        var record = new LegacyObjectPool(storage).GetRecord(17);

        Assert.Equal((short)31, record.MapRow);
        Assert.Equal((short)47, record.MapColumn);
        Assert.Equal((short)0x1234, record.TypeCode);
        Assert.Equal((byte)0x2e, record.BehaviorCode);
        Assert.Equal(0x89abcdefu, record.Timer);
        Assert.Equal((short)23, record.GridRow);
        Assert.Equal((short)42, record.GridColumn);
        Assert.Equal(17, record.SlotIndex);
        Assert.True(record.IsAllocated);
        Assert.Equal(LegacyObjectPool.SlotSize, record.RawData.Length);
    }

    [Fact]
    public void Pool_enumerates_only_allocated_initialized_slots()
    {
        var storage = new byte[LegacyObjectPool.StorageSize];
        storage[(0 * LegacyObjectPool.SlotSize) + 0x17] = 0x2e;
        storage[(2 * LegacyObjectPool.SlotSize) + 0x17] = 0x19;
        storage[(LegacyObjectPool.LastInitializedSlotIndex * LegacyObjectPool.SlotSize) + 0x17] = 7;

        var pool = new LegacyObjectPool(storage);
        var records = pool.EnumerateAllocatedRecords().ToArray();

        Assert.False(pool.GetRecord(0).IsAllocated);
        Assert.Equal(
            [2, LegacyObjectPool.LastInitializedSlotIndex],
            records.Select(record => record.SlotIndex));
        Assert.All(records, record => Assert.True(record.IsAllocated));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0x641)]
    public void Pool_rejects_slot_indices_outside_its_storage(int slotIndex)
    {
        var pool = new LegacyObjectPool(new byte[LegacyObjectPool.StorageSize]);

        Assert.Throws<ArgumentOutOfRangeException>(() => pool.GetSlotBytes(slotIndex));
        Assert.Throws<ArgumentOutOfRangeException>(() => pool.GetRecord(slotIndex));
    }
}
