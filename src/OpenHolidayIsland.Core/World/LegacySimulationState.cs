using System.Buffers.Binary;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.World;

public sealed class LegacySimulationState
{
    private readonly byte[] _objectPoolStorage;

    public LegacySimulationState(
        IReadOnlyList<LegacyMapGrid> runtimeGrids,
        LegacyObjectPool objectPool)
    {
        ArgumentNullException.ThrowIfNull(runtimeGrids);
        ArgumentNullException.ThrowIfNull(objectPool);
        if (runtimeGrids.Count != LegacyScenarioReader.RuntimeGridBlockCount)
        {
            throw new ArgumentException(
                $"Exactly {LegacyScenarioReader.RuntimeGridBlockCount} runtime grids are required.",
                nameof(runtimeGrids));
        }

        RuntimeGrids = Array.AsReadOnly(
            runtimeGrids.Select(grid => new LegacyMapGrid(grid.Storage.Span)).ToArray());
        _objectPoolStorage = objectPool.Storage.ToArray();
    }

    public IReadOnlyList<LegacyMapGrid> RuntimeGrids { get; }

    public bool IsObjectPositionValid(int row, int column) =>
        LegacyMapRules.IsObjectPositionValid(RuntimeGrids, row, column);

    public int AdvanceObjectTimers(bool simulationEnabled)
    {
        if (!simulationEnabled)
        {
            return 0;
        }

        var updatedCount = 0;
        for (var slotIndex = LegacyObjectPool.FirstInitializedSlotIndex;
             slotIndex <= LegacyObjectPool.LastInitializedSlotIndex;
             slotIndex++)
        {
            var recordOffset = slotIndex * LegacyObjectPool.SlotSize;
            var record = _objectPoolStorage.AsSpan(recordOffset, LegacyObjectPool.SlotSize);
            if (record[0x17] is not (7 or 8 or 9))
            {
                continue;
            }

            var timer = BinaryPrimitives.ReadUInt32LittleEndian(record[0x1a..]);
            BinaryPrimitives.WriteUInt32LittleEndian(record[0x1a..], unchecked(timer + 1));
            updatedCount++;
        }

        return updatedCount;
    }

    public LegacyObjectPool CreateObjectPoolSnapshot() => new(_objectPoolStorage);
}
