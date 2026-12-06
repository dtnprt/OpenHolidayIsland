using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.World;

public sealed class GameSession
{
    private GameSession(
        GameDataInstallation installation,
        string scenarioPath,
        LegacyScenarioDocument scenario)
    {
        Installation = installation;
        ScenarioPath = scenarioPath;
        Scenario = scenario;
        Data = GameDataCatalog.Load(installation);
        BuildingCatalog = LegacyBuildingCatalog.Read(Data.GetTable("HAUSDATA.DAT"));
        RuntimeGrids = Array.AsReadOnly(
            scenario.RuntimeGridBlocks
                .Select(block => new LegacyMapGrid(block.Span))
                .ToArray());
        ObjectPool = new LegacyObjectPool(scenario.ObjectPoolBlock.Span);
        Location = scenario.LocationBlock.Length == LocationMap.Size ? new LocationMap(scenario.LocationBlock.Span) : new LocationMap();
    }

    public GameDataInstallation Installation { get; }

    public string ScenarioPath { get; }

    public LegacyScenarioDocument Scenario { get; }

    public GameDataCatalog Data { get; }

    public LegacyBuildingCatalog BuildingCatalog { get; }

    public IReadOnlyList<LegacyMapGrid> RuntimeGrids { get; }

    public LegacyObjectPool ObjectPool { get; }

    /// <summary>Location quality; changes as buildings come and go.</summary>
    public LocationMap Location { get; }

    public bool IsObjectPositionValid(int row, int column) =>
        LegacyMapRules.IsObjectPositionValid(RuntimeGrids, row, column);

    public LegacySimulationState CreateSimulationState() =>
        new(RuntimeGrids, ObjectPool);

    public static GameSession Start(string installationPath, string scenarioPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenarioPath);

        var installation = GameDataInstallation.Open(installationPath);
        using var stream = installation.Files.OpenRead(scenarioPath);
        var scenario = LegacyScenarioReader.Read(stream);
        return new GameSession(installation, scenarioPath, scenario);
    }
}
