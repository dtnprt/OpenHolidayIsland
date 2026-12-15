using System.Buffers.Binary;
using System.Text;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Tests;

public sealed class GameSessionTests
{
    [Fact]
    public void Start_loads_scenario_from_installation_root()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var dataDirectory = Path.Combine(root, "CD", "DATA");
        Directory.CreateDirectory(dataDirectory);
        File.WriteAllBytes(
            Path.Combine(dataDirectory, "HAUSDATA.DAT"),
            LegacyTextEncodings.Windows1252.GetBytes("1 2 3 4 5 6 7 8 9 10 Hütte\r\n"));
        File.WriteAllText(Path.Combine(dataDirectory, "GROUNDNR.DAT"), "2 0 {Sand}\r\n");
        var scenarioDirectory = Path.Combine(root, "CD", "SZENARIO");
        Directory.CreateDirectory(scenarioDirectory);
        File.WriteAllBytes(Path.Combine(scenarioDirectory, "TEST.HIS"), CreateScenarioBytes());

        try
        {
            var session = GameSession.Start(root, "CD/SZENARIO/TEST.HIS");

            Assert.Equal("TEST.HIS", Path.GetFileName(session.ScenarioPath));
            Assert.Equal("Spieler1", session.Scenario.NameTables[0][0]);
            Assert.Equal(9, session.RuntimeGrids.Count);
            Assert.Equal(251 * 251, session.RuntimeGrids[0].Storage.Length);
            Assert.Equal(LegacyObjectPool.StorageSize, session.ObjectPool.Storage.Length);
            Assert.Equal((byte)0x5a, session.ObjectPool.GetSlotBytes(17).Span[9]);
            Assert.True(session.IsObjectPositionValid(10, 20));
            Assert.False(session.IsObjectPositionValid(0, 20));
            var simulation = session.CreateSimulationState();
            Assert.Equal(1, simulation.AdvanceObjectTimers(simulationEnabled: true));
            Assert.Equal(101u, simulation.CreateObjectPoolSnapshot().GetRecord(17).Timer);
            Assert.Equal(100u, session.ObjectPool.GetRecord(17).Timer);
            Assert.Equal(2, session.Data.Count);
            var building = Assert.Single(session.BuildingCatalog.Entries);
            Assert.Equal("Hütte", building.Name);
            Assert.Equal(2, building.ConstructionDurationWeeks);
            Assert.Equal(4, building.MonthlyCapacity);
            var houseDataLine = Assert.Single(session.Data.GetTable("hausdata.dat").Lines);
            Assert.Equal(1L, houseDataLine.NumericPrefix[0]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static byte[] CreateScenarioBytes()
    {
        var gridOffset = LegacyScenarioReader.RuntimeGridOffset;
        var gridSize = LegacyMapGrid.StorageCellCount;
        var bytes = LegacyFileFixture.Create(owners: 1);
        var objectPoolOffset = LegacyFileLayout.TryRead(bytes)![LegacyScenarioReader.ObjectPoolSection].Offset;
        bytes[0] = 5;
        Encoding.ASCII.GetBytes("1.000").CopyTo(bytes, 1);
        bytes[7 + 0x3f] = 8;
        Encoding.ASCII.GetBytes("Spieler1").CopyTo(bytes, 7 + 0x3f + 1);
        var cellOffset = (10 * LegacyMapGrid.StorageSideLength) + 20;
        bytes[gridOffset + (1 * gridSize) + cellOffset] = 2;
        bytes[gridOffset + (2 * gridSize) + cellOffset] = 0xff;
        bytes[gridOffset + (3 * gridSize) + cellOffset] = 0x10;
        bytes[gridOffset + (7 * gridSize) + cellOffset] = 0xff;
        bytes[objectPoolOffset + (17 * LegacyObjectPool.SlotSize) + 9] = 0x5a;
        bytes[objectPoolOffset + (17 * LegacyObjectPool.SlotSize) + 0x17] = 7;
        BinaryPrimitives.WriteUInt32LittleEndian(
            bytes.AsSpan(objectPoolOffset + (17 * LegacyObjectPool.SlotSize) + 0x1a),
            100);

        return bytes;
    }
}
