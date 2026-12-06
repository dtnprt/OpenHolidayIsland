using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class GameDataInstallationTests
{
    [Fact]
    public void Open_finds_cd_data_and_opens_files_case_insensitively()
    {
        using var directory = new TemporaryDirectory();
        var dataDirectory = Directory.CreateDirectory(
            Path.Combine(directory.Path, "cd", "data")).FullName;
        File.WriteAllText(Path.Combine(dataDirectory, "HausData.Dat"), "legacy table");

        var installation = GameDataInstallation.Open(directory.Path);

        Assert.Equal("CD/DATA", installation.DataDirectory);
        using var stream = installation.OpenDataFile("hausdata.dat");
        using var reader = new StreamReader(stream);
        Assert.Equal("legacy table", reader.ReadToEnd());
    }

    [Fact]
    public void Open_supports_installations_with_data_at_the_root()
    {
        using var directory = new TemporaryDirectory();
        Directory.CreateDirectory(Path.Combine(directory.Path, "DATA"));

        var installation = GameDataInstallation.Open(directory.Path);

        Assert.Equal("DATA", installation.DataDirectory);
    }

    [Fact]
    public void Open_fails_with_a_clear_error_when_data_directory_is_missing()
    {
        using var directory = new TemporaryDirectory();

        var exception = Assert.Throws<DirectoryNotFoundException>(
            () => GameDataInstallation.Open(directory.Path));

        Assert.Contains("CD/DATA", exception.Message);
        Assert.Contains("DATA", exception.Message);
    }

    [Fact]
    public void File_system_rejects_paths_that_escape_the_installation_root()
    {
        using var directory = new TemporaryDirectory();
        var files = new GameDataFileSystem(directory.Path);

        Assert.Throws<ArgumentException>(() => files.OpenRead("../outside.dat"));
        Assert.Throws<ArgumentException>(() => files.OpenRead("C:\\outside.dat"));
    }

    [Fact]
    public void Try_open_returns_false_for_a_missing_file()
    {
        using var directory = new TemporaryDirectory();
        var installation = GameDataInstallation.Open(CreateDataDirectory(directory.Path));

        var found = installation.TryOpenDataFile("missing.dat", out var stream);

        Assert.False(found);
        Assert.Null(stream);
    }

    [Fact]
    public void Enumerate_files_matches_extensions_without_case_sensitivity()
    {
        using var directory = new TemporaryDirectory();
        var dataDirectory = Directory.CreateDirectory(
            Path.Combine(directory.Path, "DATA")).FullName;
        Directory.CreateDirectory(Path.Combine(dataDirectory, "nested"));
        File.WriteAllText(Path.Combine(dataDirectory, "One.Dat"), string.Empty);
        File.WriteAllText(Path.Combine(dataDirectory, "nested", "Two.DAT"), string.Empty);

        var files = new GameDataFileSystem(directory.Path)
            .EnumerateFiles("data", ".dat", recursive: true);

        Assert.Equal(2, files.Count);
        Assert.Contains(files, path => path.EndsWith("One.Dat", StringComparison.Ordinal));
        Assert.Contains(files, path => path.EndsWith("Two.DAT", StringComparison.Ordinal));
    }

    private static string CreateDataDirectory(string rootPath)
    {
        Directory.CreateDirectory(Path.Combine(rootPath, "DATA"));
        return rootPath;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"openholidayisland-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
