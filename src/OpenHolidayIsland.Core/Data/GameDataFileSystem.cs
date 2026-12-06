namespace OpenHolidayIsland.Core.Data;

public sealed class GameDataFileSystem
{
    public GameDataFileSystem(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        RootPath = Path.GetFullPath(rootPath);
        if (!Directory.Exists(RootPath))
        {
            throw new DirectoryNotFoundException($"Game data directory not found: {RootPath}");
        }
    }

    public string RootPath { get; }

    public bool FileExists(string relativePath) =>
        ResolvePath(relativePath, PathEntryType.File) is not null;

    public bool DirectoryExists(string relativePath) =>
        ResolvePath(relativePath, PathEntryType.Directory) is not null;

    public IReadOnlyList<string> EnumerateFiles(
        string relativeDirectory,
        string extension,
        bool recursive = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        if (!extension.StartsWith('.') ||
            extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            extension.Contains('/') ||
            extension.Contains('\\'))
        {
            throw new ArgumentException("Expected a file extension such as '.DAT'.", nameof(extension));
        }

        var directory = ResolvePath(relativeDirectory, PathEntryType.Directory);
        if (directory is null)
        {
            throw new DirectoryNotFoundException(
                $"Game data directory not found: {relativeDirectory}");
        }

        var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var paths = Directory
            .EnumerateFiles(directory, "*", searchOption)
            .Where(path => string.Equals(
                Path.GetExtension(path),
                extension,
                StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(RootPath, path)
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/'))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Array.AsReadOnly(paths);
    }

    public Stream OpenRead(string relativePath)
    {
        var path = ResolvePath(relativePath, PathEntryType.File);
        if (path is null)
        {
            throw new FileNotFoundException(
                $"Game data file not found: {relativePath}",
                relativePath);
        }

        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public bool TryOpenRead(string relativePath, out Stream? stream)
    {
        var path = ResolvePath(relativePath, PathEntryType.File);
        if (path is null)
        {
            stream = null;
            return false;
        }

        stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return true;
    }

    private string? ResolvePath(string relativePath, PathEntryType requestedType)
    {
        var segments = SplitAndValidatePath(relativePath);
        var currentPath = RootPath;

        for (var index = 0; index < segments.Length; index++)
        {
            var isFinalSegment = index == segments.Length - 1;
            var expectedType = isFinalSegment ? requestedType : PathEntryType.Directory;
            var segment = segments[index];
            var exactPath = Path.Combine(currentPath, segment);

            if (ExistsAs(exactPath, expectedType))
            {
                currentPath = exactPath;
                continue;
            }

            if (File.Exists(exactPath) || Directory.Exists(exactPath))
            {
                return null;
            }

            if (!Directory.Exists(currentPath))
            {
                return null;
            }

            var matches = Directory
                .EnumerateFileSystemEntries(currentPath)
                .Where(entry => string.Equals(
                    Path.GetFileName(entry),
                    segment,
                    StringComparison.OrdinalIgnoreCase))
                .Where(entry => ExistsAs(entry, expectedType))
                .Take(2)
                .ToArray();

            if (matches.Length > 1)
            {
                throw new IOException(
                    $"Ambiguous case-insensitive game data path segment '{segment}' in '{currentPath}'.");
            }

            if (matches.Length == 0)
            {
                return null;
            }

            currentPath = matches[0];
        }

        return currentPath;
    }

    private static string[] SplitAndValidatePath(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        if (Path.IsPathRooted(relativePath) ||
            relativePath[0] is '/' or '\\' ||
            (relativePath.Length >= 2 &&
             char.IsAsciiLetter(relativePath[0]) &&
             relativePath[1] == ':'))
        {
            throw new ArgumentException("Game data paths must be relative.", nameof(relativePath));
        }

        var segments = relativePath
            .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length == 0 ||
            segments.Any(segment =>
                segment is "." or ".." ||
                segment.Contains(':') ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
        {
            throw new ArgumentException(
                "Game data path contains an invalid segment.",
                nameof(relativePath));
        }

        return segments;
    }

    private static bool ExistsAs(string path, PathEntryType type) =>
        type == PathEntryType.File ? File.Exists(path) : Directory.Exists(path);

    private enum PathEntryType
    {
        File,
        Directory
    }
}
