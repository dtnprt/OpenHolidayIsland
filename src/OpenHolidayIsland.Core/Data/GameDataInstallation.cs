using System.Text;

namespace OpenHolidayIsland.Core.Data;

/// <summary>
/// A game disc / installation folder. Supports the base game plus the "UPGRADE" expansion folder of
/// the extended editions: files in <c>UPGRADE</c> replace same-named data files, and its scenarios
/// are added. Language specific texts live in <c>TEXTE/*.TXT</c>; all numeric tables are language neutral.
/// </summary>
public sealed class GameDataInstallation
{
    public const string UpgradeDirectory = "UPGRADE";

    private GameDataInstallation(GameDataFileSystem files, string dataDirectory)
    {
        Files = files;
        DataDirectory = dataDirectory;
        var slash = dataDirectory.LastIndexOf('/');
        RootPrefix = slash < 0 ? string.Empty : dataDirectory[..(slash + 1)];
    }

    public GameDataFileSystem Files { get; }

    public string DataDirectory { get; }

    /// <summary>Path prefix of the disc root inside <see cref="Files"/> ("" or "CD/").</summary>
    public string RootPrefix { get; }

    public bool HasUpgrade => Files.DirectoryExists(RootPrefix + UpgradeDirectory);

    public static GameDataInstallation Open(string installationPath)
    {
        var files = new GameDataFileSystem(installationPath);

        foreach (var candidate in new[] { "CD/DATA", "DATA" })
        {
            if (files.DirectoryExists(candidate))
            {
                return new GameDataInstallation(files, candidate);
            }
        }

        throw new DirectoryNotFoundException(
            $"No game DATA directory was found under '{files.RootPath}'. " +
            "Expected either 'CD/DATA' or 'DATA'.");
    }

    /// <summary>Opens a table from DATA; an expansion version in UPGRADE takes precedence.</summary>
    public Stream OpenDataFile(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        if (Files.TryOpenRead($"{RootPrefix}{UpgradeDirectory}/{relativePath}", out var upgraded) && upgraded is not null)
        {
            return upgraded;
        }

        return Files.OpenRead($"{DataDirectory}/{relativePath}");
    }

    public bool TryOpenDataFile(string relativePath, out Stream? stream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        if (Files.TryOpenRead($"{RootPrefix}{UpgradeDirectory}/{relativePath}", out stream))
        {
            return true;
        }

        return Files.TryOpenRead($"{DataDirectory}/{relativePath}", out stream);
    }

    /// <summary>Scenario files (.HIS) of the base game and the expansion, as paths relative to the files root.</summary>
    public IReadOnlyList<string> EnumerateScenarios()
    {
        var result = new List<string>(Files.EnumerateFiles(RootPrefix + "SZENARIO", ".HIS"));
        if (HasUpgrade)
        {
            result.AddRange(Files.EnumerateFiles(RootPrefix + UpgradeDirectory, ".HIS"));
        }

        return result;
    }

    /// <summary>Lines of a localised text file in TEXTE (for example HAUSNAME.TXT), or null if it does not exist.</summary>
    public IReadOnlyList<string>? ReadTextLines(string fileName, bool baseGame = false)
    {
        // the expansion's setup copies its texts over the base game's
        Stream? stream = null;
        if ((baseGame || !Files.TryOpenRead($"{RootPrefix}{UpgradeDirectory}/{fileName}", out stream) || stream is null)
            && (!Files.TryOpenRead($"{RootPrefix}TEXTE/{fileName}", out stream) || stream is null))
        {
            return null;
        }

        using (stream)
        using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
        {
            var lines = new List<string>();
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                lines.Add(line.TrimEnd());
            }

            return lines;
        }
    }
}
