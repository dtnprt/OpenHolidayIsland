using System.Runtime.InteropServices;
using System.Text.Json;

namespace OpenHolidayIsland.Core.Updates;

/// <summary>A file of a release.</summary>
public sealed record ReleaseAsset(string Name, string Url, long Size);

/// <summary>A newer version found on the release page.</summary>
public sealed record ReleaseInfo(UpdateVersion Version, string Tag, bool Prerelease, string Notes, ReleaseAsset Package, ReleaseAsset Checksums);

/// <summary>
/// Asks the GitHub releases of the project whether a newer version exists. Only the public release list is read;
/// nothing about the player or the computer is sent (the request carries a generic client name only).
/// </summary>
public sealed class UpdateChecker
{
    public const string Repository = "dtnprt/OpenHolidayIsland";
    public const string ChecksumFile = "SHA256SUMS";

    private readonly HttpClient _http;
    private readonly string _releasesUrl;

    public UpdateChecker(HttpClient http, string? releasesUrl = null)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _releasesUrl = releasesUrl ?? $"https://api.github.com/repos/{Repository}/releases?per_page=20";
    }

    /// <summary>The platform name used in package file names, such as <c>linux-x64</c>.</summary>
    public static string CurrentPlatform => RuntimeInformation.RuntimeIdentifier is { Length: > 0 } rid && rid.Contains('-', StringComparison.Ordinal)
        ? rid.Replace("linux-musl", "linux", StringComparison.Ordinal)
        : $"{(OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux")}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";

    /// <summary>The newest release that is newer than <paramref name="current"/> and has a package for <paramref name="platform"/>; null if there is none or the page cannot be read.</summary>
    public async Task<ReleaseInfo?> CheckAsync(UpdateVersion current, bool includePrereleases, string platform, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(current);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _releasesUrl);
            request.Headers.UserAgent.ParseAdd("OpenHolidayIsland-update-check");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await _http.SendAsync(request, cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
            return Newest(json, current, includePrereleases, platform);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return null; // no net: the game starts as always
        }
    }

    public static ReleaseInfo? Newest(string json, UpdateVersion current, bool includePrereleases, string platform)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(current);
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        ReleaseInfo? best = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            var tag = release.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            var version = UpdateVersion.TryParse(tag);
            var pre = release.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True;
            if (version is null || tag is null || ((pre || version.IsPrerelease) && !includePrereleases) || version <= current || (best is not null && version <= best.Version))
            {
                continue;
            }

            var assets = new List<ReleaseAsset>();
            if (release.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in list.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                    var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    if (name is not null && url is not null && url.StartsWith("https://", StringComparison.Ordinal))
                    {
                        assets.Add(new ReleaseAsset(name, url, asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var size) ? size : 0));
                    }
                }
            }

            var package = assets.FirstOrDefault(a => a.Name.Contains($"-{platform}.", StringComparison.OrdinalIgnoreCase) &&
                                                     (a.Name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)));
            var sums = assets.FirstOrDefault(a => a.Name.Equals(ChecksumFile, StringComparison.OrdinalIgnoreCase));
            if (package is null || sums is null)
            {
                continue; // a release without a package for this system (or without checksums) is not offered
            }

            best = new ReleaseInfo(version, tag, pre || version.IsPrerelease, release.TryGetProperty("body", out var body) ? body.GetString() ?? string.Empty : string.Empty, package, sums);
        }

        return best;
    }
}
