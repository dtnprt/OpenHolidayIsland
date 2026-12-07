namespace OpenHolidayIsland.Core.Platform;

/// <summary>Where the game data and the save games are.</summary>
public static class AppPaths
{
    public const string ApplicationName = "OpenHolidayIsland";

    /// <summary>The name before the rename; the data folder of that time is imported once.</summary>
    /// <summary>The version of the program (from <c>Directory.Build.props</c>), without the build suffix.</summary>
    public static string Version { get; } =
        (typeof(AppPaths).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "0")
        .Split('+')[0];

    public const string FormerApplicationName = "OpenHoliday";
    public const string DataVariable = "OPENHOLIDAYISLAND_DATA";

    /// <summary>
    /// The data folder: the explicit path, else the environment variable, else <c>data/cd-ext</c> (with the
    /// expansion) or <c>data/cd</c> next to the program, in one of its parent folders (source tree) or in the
    /// working directory.
    /// </summary>
    public static string FindInstallation(
        string? explicitPath, string? environmentPath, string programDirectory, string workingDirectory)
    {
        if (!string.IsNullOrEmpty(explicitPath))
        {
            return explicitPath;
        }

        if (!string.IsNullOrEmpty(environmentPath))
        {
            return environmentPath;
        }

        var candidates = InstallationCandidates(programDirectory, workingDirectory).ToList();
        return candidates.FirstOrDefault(Directory.Exists) ?? candidates[1];
    }

    private static IEnumerable<string> InstallationCandidates(string programDirectory, string workingDirectory)
    {
        var program = Path.TrimEndingDirectorySeparator(Path.GetFullPath(programDirectory));
        foreach (var candidate in Discs(program))
        {
            yield return candidate;
        }

        yield return Path.Combine(program, "data");
        for (var parent = Path.GetDirectoryName(program); parent is not null; parent = Path.GetDirectoryName(parent))
        {
            foreach (var candidate in Discs(parent))
            {
                yield return candidate;
            }
        }

        foreach (var candidate in Discs(Path.GetFullPath(workingDirectory)))
        {
            yield return candidate;
        }

        // set up from a disc image (DiscImport); the English disc only when no German one is there
        foreach (var name in new[] { "cd-ext", "cd", "cd-en" })
        {
            yield return Path.Combine(InstalledDataDirectory(), name);
        }

        static IEnumerable<string> Discs(string directory) =>
            [
                Path.Combine(directory, "data", "cd-ext"),
                Path.Combine(directory, "data", "cd"),
                // the developer's layout: the public repository sits next to a private folder with the original data
                Path.Combine(directory, "private", "data", "cd-ext"),
                Path.Combine(directory, "private", "data", "cd"),
            ];
    }

    /// <summary>Save games and settings: ~/.local/share/OpenHolidayIsland/saves, %APPDATA%\OpenHolidayIsland\saves.</summary>
    public static string SaveDirectory() => Path.Combine(UserDataRoot(), ApplicationName, "saves");

    /// <summary>The save folder of the former Godot frontend.</summary>
    public static string GodotSaveDirectory() => Path.Combine(
        UserDataRoot(), OperatingSystem.IsLinux() ? "godot" : "Godot", "app_userdata", FormerApplicationName, "saves");

    /// <summary>The data folder of the project's former name (OpenHoliday): saves, settings and sound fonts.</summary>
    public static string FormerDataDirectory() => Path.Combine(UserDataRoot(), FormerApplicationName);

    /// <summary>The game data set up from disc images: one folder per disc (cd, cd-ext, cd-en).</summary>
    public static string InstalledDataDirectory() => Path.Combine(DataDirectory(), "data");

    /// <summary>The folder with saves, settings and sound fonts of the current name.</summary>
    public static string DataDirectory() => Path.Combine(UserDataRoot(), ApplicationName);

    /// <summary>
    /// Takes over the whole data folder of the former name once, as long as the new one does not exist. The old files
    /// stay. Returns true if something was taken over.
    /// </summary>
    public static bool ImportFormerDataDirectory() => ImportDirectory(FormerDataDirectory(), DataDirectory());

    public static bool ImportDirectory(string source, string target)
    {
        if (Directory.Exists(target) || !Directory.Exists(source))
        {
            return false;
        }

        // Copy into a side folder first, so that an interrupted import is repeated next time.
        var staging = Path.TrimEndingDirectorySeparator(target) + ".import";
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories).Append(source))
        {
            Directory.CreateDirectory(Path.Combine(staging, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(staging, Path.GetRelativePath(source, file)));
        }

        Directory.Move(staging, target);
        return true;
    }

    /// <summary>
    /// Folder that holds the game's own folder instead of the user's data folder; Android sets the app's external
    /// folder, which the player can reach over USB.
    /// </summary>
    public static string? UserDataRootOverride { get; set; }

    private static string UserDataRoot() => UserDataRootOverride ?? Environment.GetFolderPath(
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? Environment.SpecialFolder.ApplicationData
            : Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolderOption.DoNotVerify);

    /// <summary>
    /// Copies save games and settings of an older frontend once, as long as <paramref name="target"/> does
    /// not exist. The old files stay. Returns true if something was taken over.
    /// </summary>
    public static bool ImportSaves(string source, string target)
    {
        if (Directory.Exists(target) || !Directory.Exists(source))
        {
            return false;
        }

        var files = Directory.GetFiles(source, "*.ohsave").ToList();
        var settings = Path.Combine(source, "settings.json");
        if (File.Exists(settings))
        {
            files.Add(settings);
        }

        if (files.Count == 0)
        {
            return false;
        }

        // Copy into a side folder first, so that an interrupted import is repeated next time.
        var staging = Path.TrimEndingDirectorySeparator(target) + ".import";
        Directory.CreateDirectory(staging);
        foreach (var file in files)
        {
            File.Copy(file, Path.Combine(staging, Path.GetFileName(file)), overwrite: true);
        }

        Directory.Move(staging, target);
        return true;
    }
}
