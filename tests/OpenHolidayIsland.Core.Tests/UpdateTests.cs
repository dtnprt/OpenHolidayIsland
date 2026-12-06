using System.Net;
using System.Security.Cryptography;
using System.Text;
using OpenHolidayIsland.Core.Updates;

namespace OpenHolidayIsland.Core.Tests;

public sealed class UpdateTests
{
    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(answer(request));
    }

    private static string Temp() => Path.Combine(Path.GetTempPath(), "openholidayisland-tests", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("1.2.0", "1.1.9", 1)]
    [InlineData("1.0.0", "1.0.0-beta.2", 1)]
    [InlineData("1.0.0-beta.10", "1.0.0-beta.2", 1)]
    [InlineData("v0.2.0", "0.10.0", -1)]
    [InlineData("1.0.0+abc", "1.0.0", 0)]
    public void Versions_are_ordered_like_semantic_versions(string a, string b, int expected) =>
        Assert.Equal(expected, Math.Sign(UpdateVersion.TryParse(a)!.CompareTo(UpdateVersion.TryParse(b))));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("1.x.0")]
    [InlineData("1.0.0-")]
    public void Invalid_versions_are_refused(string text) => Assert.Null(UpdateVersion.TryParse(text));

    private const string Releases = """
        [
          {"tag_name":"v0.3.0-beta.1","prerelease":true,"draft":false,"body":"b","assets":[
            {"name":"OpenHolidayIsland-0.3.0-beta.1-linux-x64.tar.gz","browser_download_url":"https://example.org/p3","size":5},
            {"name":"SHA256SUMS","browser_download_url":"https://example.org/s3","size":5}]},
          {"tag_name":"v0.2.0","prerelease":false,"draft":false,"body":"n","assets":[
            {"name":"OpenHolidayIsland-0.2.0-linux-x64.tar.gz","browser_download_url":"https://example.org/p2","size":5},
            {"name":"OpenHolidayIsland-0.2.0-win-x64.zip","browser_download_url":"https://example.org/w2","size":5},
            {"name":"SHA256SUMS","browser_download_url":"https://example.org/s2","size":5}]},
          {"tag_name":"v0.9.0","draft":true,"assets":[]},
          {"tag_name":"v0.1.5","prerelease":false,"assets":[]}
        ]
        """;

    [Fact]
    public void The_stable_channel_skips_prereleases_and_drafts_and_picks_the_platform_package()
    {
        var found = UpdateChecker.Newest(Releases, UpdateVersion.TryParse("0.1.0")!, false, "win-x64");
        Assert.Equal("0.2.0", found?.Version.ToString());
        Assert.EndsWith("win-x64.zip", found?.Package.Name, StringComparison.Ordinal);
        Assert.Equal("0.3.0-beta.1", UpdateChecker.Newest(Releases, UpdateVersion.TryParse("0.1.0")!, true, "linux-x64")?.Version.ToString());
        Assert.Null(UpdateChecker.Newest(Releases, UpdateVersion.TryParse("0.2.0")!, false, "linux-x64"));
        Assert.Null(UpdateChecker.Newest(Releases, UpdateVersion.TryParse("0.1.0")!, false, "osx-arm64"));
    }

    [Fact]
    public async Task Offline_means_no_update_and_no_exception()
    {
        using var http = new HttpClient(new Stub(_ => throw new HttpRequestException("offline")));
        Assert.Null(await new UpdateChecker(http, "https://example.org/r").CheckAsync(UpdateVersion.TryParse("0.1.0")!, false, "linux-x64"));
        using var broken = new HttpClient(new Stub(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not json") }));
        Assert.Null(await new UpdateChecker(broken, "https://example.org/r").CheckAsync(UpdateVersion.TryParse("0.1.0")!, false, "linux-x64"));
    }

    [Fact]
    public async Task A_wrong_checksum_is_rejected_and_the_file_removed()
    {
        var data = Encoding.UTF8.GetBytes("package");
        var good = Convert.ToHexStringLower(SHA256.HashData(data));
        var release = new ReleaseInfo(UpdateVersion.TryParse("1.0.0")!, "v1.0.0", false, string.Empty,
            new ReleaseAsset("OpenHolidayIsland-1.0.0-linux-x64.tar.gz", "https://example.org/p", data.Length), new ReleaseAsset("SHA256SUMS", "https://example.org/s", 10));
        HttpResponseMessage Answer(string sum, HttpRequestMessage r) => r.RequestUri!.AbsolutePath == "/s"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{sum}  OpenHolidayIsland-1.0.0-linux-x64.tar.gz\n") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) };
        var folder = Temp();
        using var bad = new HttpClient(new Stub(r => Answer(new string('0', 64), r)));
        await Assert.ThrowsAsync<InvalidDataException>(() => UpdatePackage.DownloadAsync(bad, release, folder));
        Assert.Empty(Directory.GetFiles(folder));
        using var ok = new HttpClient(new Stub(r => Answer(good, r)));
        var file = await UpdatePackage.DownloadAsync(ok, release, folder);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Apply_replaces_files_and_keeps_a_backup_and_a_failure_restores_the_old_game()
    {
        var root = Temp();
        var install = Path.Combine(root, "install");
        var staged = Path.Combine(root, "staged");
        Directory.CreateDirectory(install);
        Directory.CreateDirectory(Path.Combine(staged, "lib"));
        File.WriteAllText(Path.Combine(install, "game"), "old");
        File.WriteAllText(Path.Combine(install, "keep.txt"), "mine");
        File.WriteAllText(Path.Combine(staged, "game"), "new");
        File.WriteAllText(Path.Combine(staged, "lib", "a.dll"), "lib");
        UpdateApplier.Apply(staged, install);
        Assert.Equal("new", File.ReadAllText(Path.Combine(install, "game")));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(install, "keep.txt")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(install, UpdateApplier.BackupFolder, "game")));

        // a directory where a file should go makes the copy fail half way
        File.WriteAllText(Path.Combine(staged, "game"), "newer");
        File.WriteAllText(Path.Combine(staged, "zz"), "x");
        Directory.CreateDirectory(Path.Combine(install, "zz"));
        Assert.ThrowsAny<Exception>(() => UpdateApplier.Apply(staged, install));
        Assert.Equal("new", File.ReadAllText(Path.Combine(install, "game")));
    }

    [Fact]
    public void Checksum_lists_are_read()
    {
        var hash = new string('a', 64);
        Assert.Equal(hash, UpdatePackage.ChecksumFor($"{hash}  x.zip\n{new string('b', 64)} *y.zip\n", "x.zip"));
        Assert.Equal(new string('b', 64), UpdatePackage.ChecksumFor($"{hash}  x.zip\n{new string('b', 64)} *y.zip\n", "y.zip"));
        Assert.Null(UpdatePackage.ChecksumFor(hash + "  x.zip", "z.zip"));
    }
}
