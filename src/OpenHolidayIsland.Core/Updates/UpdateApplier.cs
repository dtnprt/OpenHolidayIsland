namespace OpenHolidayIsland.Core.Updates;

/// <summary>
/// Puts a staged version in place of the installed one. The old files are copied to a backup folder first and
/// come back if anything goes wrong, so a failed update leaves the old game as it was.
/// </summary>
public static class UpdateApplier
{
    public const string BackupFolder = ".update-backup";

    /// <summary>Copies every file of <paramref name="staged"/> over the installation; user data folders of the installation are left alone.</summary>
    public static void Apply(string staged, string install)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(staged);
        ArgumentException.ThrowIfNullOrWhiteSpace(install);
        var backup = Path.Combine(install, BackupFolder);
        if (Directory.Exists(backup))
        {
            Directory.Delete(backup, true);
        }

        var done = new List<(string Target, bool Existed)>();
        try
        {
            foreach (var source in Directory.EnumerateFiles(staged, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(staged, source);
                if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
                {
                    throw new InvalidDataException($"Ungültiger Pfad im Paket: {relative}");
                }

                var target = Path.Combine(install, relative);
                var existed = File.Exists(target);
                if (existed)
                {
                    var saved = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                    File.Copy(target, saved, true);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                done.Add((target, existed));
                File.Copy(source, target, true);
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(target, File.GetUnixFileMode(source));
                }
            }
        }
        catch
        {
            Restore(install, backup, done);
            throw;
        }
    }

    private static void Restore(string install, string backup, List<(string Target, bool Existed)> done)
    {
        foreach (var (target, existed) in done)
        {
            try
            {
                var saved = Path.Combine(backup, Path.GetRelativePath(install, target));
                if (existed && File.Exists(saved))
                {
                    File.Copy(saved, target, true);
                }
                else if (!existed && File.Exists(target))
                {
                    File.Delete(target);
                }
            }
            catch (IOException)
            {
                // keep restoring the rest
            }
        }
    }
}
