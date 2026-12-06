using System.Diagnostics;
using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Updates;

namespace OpenHolidayIsland.App;

/// <summary>
/// The restart of an update: the running game starts the executable of the new version with
/// <c>--apply-update</c> and ends; that copy waits for the old process, puts its files over the installation
/// (Windows locks the files of a running program, so the swap cannot happen inside it) and starts the game again.
/// </summary>
internal static class Updater
{
    private const string Apply = "--apply-update=";
    private const string Target = "--update-target=";
    private const string Wait = "--update-wait=";

    private static string ExecutableName => OperatingSystem.IsWindows() ? "OpenHolidayIsland.exe" : "OpenHolidayIsland";

    public static bool IsUpdateRun(string[] args) => args.Any(a => a.StartsWith(Apply, StringComparison.Ordinal));

    /// <summary>Starts the new version's copy that swaps the files; false if it cannot be started (the old game stays).</summary>
    public static bool Handoff(string staged)
    {
        try
        {
            var install = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var tool = Path.Combine(staged, ExecutableName);
            if (!File.Exists(tool))
            {
                return false;
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(tool, File.GetUnixFileMode(tool) | UnixFileMode.UserExecute);
            }

            var start = new ProcessStartInfo(tool) { UseShellExecute = false, WorkingDirectory = staged };
            start.ArgumentList.Add($"{Apply}{staged}");
            start.ArgumentList.Add($"{Target}{install}");
            start.ArgumentList.Add($"{Wait}{Environment.ProcessId}");
            return Process.Start(start) is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine($"Update konnte nicht gestartet werden: {ex.Message}");
            return false;
        }
    }

    /// <summary>The swap, run by the copy of the new version.</summary>
    public static int Run(string[] args)
    {
        string? Value(string prefix) => args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
        var staged = Value(Apply);
        var install = Value(Target);
        if (staged is null || install is null || !Directory.Exists(staged) || !Directory.Exists(install))
        {
            return 2;
        }

        if (int.TryParse(Value(Wait), out var pid))
        {
            try
            {
                Process.GetProcessById(pid).WaitForExit(30000);
            }
            catch (ArgumentException)
            {
                // already gone
            }
        }

        var ok = true;
        try
        {
            UpdateApplier.Apply(staged, install);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"Update fehlgeschlagen, die alte Fassung bleibt: {ex.Message}");
            ok = false;
        }

        var game = Path.Combine(install, ExecutableName);
        if (File.Exists(game))
        {
            Process.Start(new ProcessStartInfo(game) { UseShellExecute = false, WorkingDirectory = install });
        }

        return ok ? 0 : 1;
    }
}
