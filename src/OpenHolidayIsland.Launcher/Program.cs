using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.World;

if (args.Length is < 1 or > 2 || args.Contains("--help", StringComparer.Ordinal))
{
    Console.WriteLine("Usage: OpenHolidayIsland.Launcher <installation-directory> [scenario-path]");
    Console.WriteLine("Example: OpenHolidayIsland.Launcher data\\HOLIDAY CD\\SZENARIO\\GELD.HIS");
    return args.Contains("--help", StringComparer.Ordinal) ? 0 : 2;
}

var installationPath = args[0];
var scenarioPath = args.Length == 2 ? args[1] : "CD/SZENARIO/GELD.HIS";
var session = GameSession.Start(installationPath, scenarioPath);

Console.WriteLine($"Scenario loaded: {session.ScenarioPath}");
Console.WriteLine($"Version: {session.Scenario.Version}");
Console.WriteLine($"File size: {session.Scenario.FileLength:N0} bytes");
Console.WriteLine($"Parsed name slots: {session.Scenario.NameTables.Sum(table => table.Count)}");
Console.WriteLine($"Loaded runtime grids: {session.RuntimeGrids.Count} ({LegacyMapGrid.StorageSideLength} x {LegacyMapGrid.StorageSideLength})");
Console.WriteLine($"Loaded object slots: {LegacyObjectPool.SlotCount} ({LegacyObjectPool.SlotSize} bytes each)");
Console.WriteLine($"Allocated object records: {session.ObjectPool.EnumerateAllocatedRecords().Count()}");
Console.WriteLine($"Loaded building definitions: {session.BuildingCatalog.Entries.Count}");
Console.WriteLine($"Loaded data tables: {session.Data.Count}");
Console.WriteLine($"Raw payload retained: {session.Scenario.RawPayload.Length:N0} bytes");
Console.WriteLine("Only object timers are simulated; the full simulation and rendering are not implemented yet.");
return 0;
