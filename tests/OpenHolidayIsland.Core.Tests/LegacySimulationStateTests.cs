using System.Buffers.Binary;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacySimulationStateTests
{
    [Fact]
    public void Timer_step_updates_only_enabled_legacy_behaviors_and_wraps()
    {
        var storage = new byte[LegacyObjectPool.StorageSize];
        WriteRecord(storage, 0, 7, 99);
        WriteRecord(storage, 1, 7, uint.MaxValue);
        WriteRecord(storage, 2, 8, 7);
        WriteRecord(storage, 3, 9, 10);
        WriteRecord(storage, 4, 6, 3);
        WriteRecord(storage, LegacyObjectPool.LastInitializedSlotIndex, 7, 1);
        var sourcePool = new LegacyObjectPool(storage);
        var state = new LegacySimulationState(CreateGrids(), sourcePool);

        Assert.Equal(0, state.AdvanceObjectTimers(simulationEnabled: false));
        Assert.Equal(4, state.AdvanceObjectTimers(simulationEnabled: true));

        var updatedPool = state.CreateObjectPoolSnapshot();
        Assert.Equal(99u, updatedPool.GetRecord(0).Timer);
        Assert.Equal(0u, updatedPool.GetRecord(1).Timer);
        Assert.Equal(8u, updatedPool.GetRecord(2).Timer);
        Assert.Equal(11u, updatedPool.GetRecord(3).Timer);
        Assert.Equal(3u, updatedPool.GetRecord(4).Timer);
        Assert.Equal(2u, updatedPool.GetRecord(LegacyObjectPool.LastInitializedSlotIndex).Timer);
        Assert.Equal(uint.MaxValue, sourcePool.GetRecord(1).Timer);
    }

    [Fact]
    public void Simulation_state_owns_a_copy_of_runtime_grids()
    {
        var grids = CreateGrids();
        grids[1].SetValue(10, 20, 2);
        grids[2].SetValue(10, 20, 0xff);
        grids[3].SetValue(10, 20, 0x10);
        grids[7].SetValue(10, 20, 0xff);
        var state = new LegacySimulationState(
            grids,
            new LegacyObjectPool(new byte[LegacyObjectPool.StorageSize]));

        grids[1].SetValue(10, 20, 0);

        Assert.True(state.IsObjectPositionValid(10, 20));
        Assert.Equal((byte)0, grids[1].GetValue(10, 20));
    }

    private static LegacyMapGrid[] CreateGrids() =>
        Enumerable.Range(0, LegacyScenarioReader.RuntimeGridBlockCount)
            .Select(_ => new LegacyMapGrid())
            .ToArray();

    private static void WriteRecord(byte[] storage, int slotIndex, byte behaviorCode, uint timer)
    {
        var recordOffset = slotIndex * LegacyObjectPool.SlotSize;
        storage[recordOffset + 0x17] = behaviorCode;
        BinaryPrimitives.WriteUInt32LittleEndian(storage.AsSpan(recordOffset + 0x1a), timer);
    }
}
