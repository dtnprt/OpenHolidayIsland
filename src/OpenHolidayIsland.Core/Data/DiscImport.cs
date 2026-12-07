namespace OpenHolidayIsland.Core.Data;

/// <summary>Which disc an image holds, and the folder the game keeps it in.</summary>
public enum DiscKind
{
    /// <summary>The German base game (folder <c>cd</c>).</summary>
    German,

    /// <summary>The German extended version with the folder UPGRADE (folder <c>cd-ext</c>).</summary>
    GermanExtended,

    /// <summary>The English version (folder <c>cd-en</c>).</summary>
    English,
}

/// <summary>
/// Sets up the game's data from a disc image (.iso, .bin, .mdf or the .cue sheet of a .bin): the files the game
/// reads are copied into a folder of their own per disc, the setup's own files are left out. A folder is complete
/// only when the copy has finished; it is written beside the target first and moved into place at the end. Not
/// original: the original installs from the disc with its own setup.
/// </summary>
public static class DiscImport
{
    // Folders the game reads; the rest of the disc (setup, Video for Windows, autorun, the packed installation)
    // is not needed.
    private static readonly string[] GameFolders =
    [
        "DATA", "GRAFIK", "MAPS", "MUSIK", "SOUND", "SOUNDLO", "SZENARIO", "TEXTE", "FILMHI", "FILMLO", "UPGRADE",
        "SPRADEU1", "SPRADEU2", "SPRADEU3", "SPRACHE1", "SPRACHE2", "SPRACHE3",
    ];

    // Without these the game cannot start.
    private static readonly string[] RequiredFolders = ["DATA", "GRAFIK", "TEXTE", "SZENARIO"];

    /// <summary>The folder name for a kind of disc, as the game looks for it (see <c>AppPaths.FindInstallation</c>).</summary>
    public static string FolderName(DiscKind kind) => kind switch
    {
        DiscKind.GermanExtended => "cd-ext",
        DiscKind.English => "cd-en",
        _ => "cd",
    };

    /// <summary>The kind of disc, from its top folders.</summary>
    public static DiscKind Recognise(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var top = paths.Select(p => p.Split('/')[0].ToUpperInvariant()).ToHashSet();
        if (top.Contains("SPRACHE1"))
        {
            return DiscKind.English;
        }

        return top.Contains("UPGRADE") ? DiscKind.GermanExtended : DiscKind.German;
    }

    /// <summary>Whether a path of the disc belongs to the game's data.</summary>
    public static bool Wanted(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var parts = path.Split('/');
        return parts.Length > 1 && GameFolders.Contains(parts[0], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The data image of a .cue sheet: the file of its first track, else the path itself.</summary>
    public static string DataImage(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!path.EndsWith(".cue", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        foreach (var line in File.ReadLines(path))
        {
            var text = line.Trim();
            if (!text.StartsWith("FILE ", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var first = text.IndexOf('"', StringComparison.Ordinal);
            var last = text.LastIndexOf('"');
            var name = first >= 0 && last > first ? text[(first + 1)..last] : text.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty, name);
        }

        throw new InvalidDataException($"'{path}' names no file.");
    }

    /// <summary>
    /// Copies the game's files of a disc image into <paramref name="dataRoot"/>/<c>cd</c>, <c>cd-ext</c> or
    /// <c>cd-en</c> and returns that folder. An existing folder of the same disc is replaced only when the copy
    /// is complete. <paramref name="progress"/> receives the share done, 0 to 1.
    /// </summary>
    public static string Import(string imagePath, string dataRoot, IProgress<double>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(imagePath);
        ArgumentNullException.ThrowIfNull(dataRoot);
        using var disc = Iso9660Image.Open(DataImage(imagePath));
        var all = disc.EnumerateFiles();
        var files = all.Where(f => Wanted(f.Path)).ToList();
        var missing = RequiredFolders.Where(r => !files.Any(f => f.Path.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase))).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidDataException($"'{imagePath}' is not a Holiday Island disc (missing: {string.Join(", ", missing)}).");
        }

        var target = Path.GetFullPath(Path.Combine(dataRoot, FolderName(Recognise(all.Select(f => f.Path)))));
        var staging = target + ".import";
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, true);
        }

        var total = Math.Max(1, files.Sum(f => f.Length));
        var done = 0L;
        foreach (var file in files)
        {
            var destination = Path.GetFullPath(Path.Combine(staging, file.Path));
            if (!destination.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                continue; // never outside the folder
            }

            disc.Extract(file, destination);
            if (new FileInfo(destination).Length != file.Length)
            {
                throw new IOException($"{file.Path}: copy incomplete.");
            }

            done += file.Length;
            progress?.Report((double)done / total);
        }

        if (Directory.Exists(target))
        {
            Directory.Delete(target, true);
        }

        Directory.Move(staging, target);
        return target;
    }
}
