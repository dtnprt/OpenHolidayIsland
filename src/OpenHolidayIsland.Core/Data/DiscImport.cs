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

/// <summary>A track of a .cue sheet: its file and where it starts and ends there, in bytes (end null = end of the file).</summary>
public sealed record CueTrack(int Number, bool Audio, string File, long Start, long? End);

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

    /// <summary>Folder of the audio tracks of a disc in the game's data (not original, see <see cref="ReadCue"/>).</summary>
    public const string AudioFolder = "CDAUDIO";

    // Raw CD sectors: 2352 bytes, 75 per second; audio is 44100 Hz, 16 bit, stereo.
    private const int RawSector = 2352;

    /// <summary>The file name of an audio track in <see cref="AudioFolder"/>.</summary>
    public static string AudioTrackName(int number) => $"TRACK{number:00}.WAV";

    /// <summary>
    /// The tracks of a .cue sheet. A track starts at its INDEX 01 and ends where the next track of the same file begins
    /// (its INDEX 00, the pause before it, if there is one).
    /// </summary>
    public static IReadOnlyList<CueTrack> ReadCue(string cuePath)
    {
        ArgumentNullException.ThrowIfNull(cuePath);
        var folder = Path.GetDirectoryName(Path.GetFullPath(cuePath)) ?? string.Empty;
        var tracks = new List<(int Number, bool Audio, string File, long? Pregap, long? Start)>();
        string? file = null;
        foreach (var line in File.ReadLines(cuePath))
        {
            var text = line.Trim();
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2)
            {
                continue;
            }

            switch (words[0].ToUpperInvariant())
            {
                case "FILE":
                    var first = text.IndexOf('"', StringComparison.Ordinal);
                    var last = text.LastIndexOf('"');
                    file = Path.Combine(folder, first >= 0 && last > first ? text[(first + 1)..last] : words[1]);
                    break;
                case "TRACK" when file is not null && words.Length >= 3 && int.TryParse(words[1], out var number):
                    tracks.Add((number, words[2].Equals("AUDIO", StringComparison.OrdinalIgnoreCase), file, null, null));
                    break;
                case "INDEX" when tracks.Count > 0 && words.Length >= 3 && Msf(words[2]) is { } at:
                    var t = tracks[^1];
                    tracks[^1] = words[1] == "00" ? t with { Pregap = at } : words[1] == "01" ? t with { Start = at } : t;
                    break;
            }
        }

        var result = new List<CueTrack>();
        for (var i = 0; i < tracks.Count; i++)
        {
            var (number, audio, path, _, start) = tracks[i];
            long? end = null;
            if (i + 1 < tracks.Count && tracks[i + 1].File == path)
            {
                end = (tracks[i + 1].Pregap ?? tracks[i + 1].Start) * RawSector;
            }

            result.Add(new CueTrack(number, audio, path, (start ?? 0) * RawSector, end));
        }

        return result;
    }

    // mm:ss:ff in sectors
    private static long? Msf(string value)
    {
        var parts = value.Split(':');
        return parts.Length == 3 && int.TryParse(parts[0], out var m) && int.TryParse(parts[1], out var s) && int.TryParse(parts[2], out var f)
            ? (((m * 60L) + s) * 75) + f
            : null;
    }

    /// <summary>Writes an audio track of a disc image as a WAV file (44100 Hz, 16 bit, stereo; CD audio is little-endian).</summary>
    public static void ExtractAudio(CueTrack track, string destination, Action<long>? copied = null)
    {
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(destination);
        using var source = File.OpenRead(track.File);
        var end = Math.Min(track.End ?? source.Length, source.Length);
        var length = Math.Max(0, end - track.Start) / 4 * 4;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var target = File.Create(destination);
        using (var header = new BinaryWriter(target, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            header.Write("RIFF"u8);
            header.Write((uint)(36 + length));
            header.Write("WAVEfmt "u8);
            header.Write(16u);
            header.Write((ushort)1);
            header.Write((ushort)2);
            header.Write(44100u);
            header.Write(44100u * 4);
            header.Write((ushort)4);
            header.Write((ushort)16);
            header.Write("data"u8);
            header.Write((uint)length);
        }

        source.Position = track.Start;
        var buffer = new byte[RawSector * 64];
        var left = length;
        while (left > 0)
        {
            var read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read <= 0)
            {
                throw new IOException($"{track.File}: track {track.Number} ends early.");
            }

            target.Write(buffer, 0, read);
            left -= read;
            copied?.Invoke(read);
        }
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

        // the audio tracks of a .cue (the extended German disc has two; the original plays them with AUDIOCD.EXE)
        var audio = imagePath.EndsWith(".cue", StringComparison.OrdinalIgnoreCase)
            ? ReadCue(imagePath).Where(t => t.Audio && File.Exists(t.File)).ToList()
            : [];
        long AudioLength(CueTrack t) => Math.Max(0, (t.End ?? new FileInfo(t.File).Length) - t.Start);
        var total = Math.Max(1, files.Sum(f => f.Length) + audio.Sum(AudioLength));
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

        foreach (var track in audio)
        {
            ExtractAudio(track, Path.Combine(staging, AudioFolder, AudioTrackName(track.Number)), read =>
            {
                done += read;
                progress?.Report((double)done / total);
            });
        }

        if (Directory.Exists(target))
        {
            Directory.Delete(target, true);
        }

        Directory.Move(staging, target);
        return target;
    }
}
