using System.Collections.ObjectModel;

namespace OpenHolidayIsland.Core.Data;

public sealed class GameDataCatalog
{
    private readonly IReadOnlyDictionary<string, LegacyDataTextDocument> _tables;

    private GameDataCatalog(Dictionary<string, LegacyDataTextDocument> tables)
    {
        _tables = new ReadOnlyDictionary<string, LegacyDataTextDocument>(tables);
    }

    public int Count => _tables.Count;

    public IEnumerable<string> Paths => _tables.Keys;

    public LegacyDataTextDocument GetTable(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var normalizedPath = relativePath.Replace('\\', '/');
        return _tables.TryGetValue(normalizedPath, out var table)
            ? table
            : throw new KeyNotFoundException($"Game data table not found: {relativePath}");
    }

    public static GameDataCatalog Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);

        var dataDirectory = installation.DataDirectory
            .Replace('\\', '/')
            .TrimEnd('/');
        var dataDirectoryPrefix = $"{dataDirectory}/";
        var paths = installation.Files.EnumerateFiles(
            installation.DataDirectory,
            ".DAT",
            recursive: true);
        if (paths.Count == 0)
        {
            throw new FileNotFoundException(
                $"No .DAT game tables were found under '{installation.DataDirectory}'.");
        }

        var tables = new Dictionary<string, LegacyDataTextDocument>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (!path.StartsWith(dataDirectoryPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Enumerated data table is outside '{installation.DataDirectory}': {path}");
            }

            var relativePath = path[dataDirectoryPrefix.Length..];
            using var stream = installation.Files.OpenRead(path);
            tables.Add(
                relativePath,
                LegacyDataTextReader.Read(stream, LegacyTextEncodings.Windows1252));
        }

        return new GameDataCatalog(tables);
    }
}
