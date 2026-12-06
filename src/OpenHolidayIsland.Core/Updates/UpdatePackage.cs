using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace OpenHolidayIsland.Core.Updates;

/// <summary>Download, check and unpack of a release package.</summary>
public static class UpdatePackage
{
    public const long MaxPackageBytes = 600L * 1024 * 1024;

    /// <summary>The SHA-256 value (lower case hex) a checksum list (<c>hash  name</c> per line) names for a file; null if absent.</summary>
    public static string? ChecksumFor(string list, string fileName)
    {
        ArgumentNullException.ThrowIfNull(list);
        foreach (var line in list.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Trim().Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*').Trim().Equals(fileName, StringComparison.Ordinal) && parts[0].Length == 64)
            {
                return parts[0].ToLowerInvariant();
            }
        }

        return null;
    }

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Downloads the release package to <paramref name="folder"/> and verifies its checksum; the file is deleted if it does not match.</summary>
    public static async Task<string> DownloadAsync(HttpClient http, ReleaseInfo release, string folder, IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(release);
        Directory.CreateDirectory(folder);
        if (release.Package.Size > MaxPackageBytes)
        {
            throw new InvalidDataException("Das Paket ist unerwartet groß.");
        }

        var list = await http.GetStringAsync(release.Checksums.Url, cancel).ConfigureAwait(false);
        var expected = ChecksumFor(list, release.Package.Name) ?? throw new InvalidDataException($"Keine Prüfsumme für {release.Package.Name}.");
        var target = Path.Combine(folder, Path.GetFileName(release.Package.Name));
        using (var response = await http.GetAsync(release.Package.Url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? release.Package.Size;
            if (total > MaxPackageBytes)
            {
                throw new InvalidDataException("Das Paket ist unerwartet groß.");
            }

            await using var source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            await using var file = File.Create(target);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
            {
                done += read;
                if (done > MaxPackageBytes)
                {
                    throw new InvalidDataException("Das Paket ist unerwartet groß.");
                }

                await file.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                progress?.Report(total > 0 ? Math.Min(1, (double)done / total) : 0);
            }
        }

        if (!Sha256(target).Equals(expected, StringComparison.Ordinal))
        {
            File.Delete(target);
            throw new InvalidDataException("Die Prüfsumme des Pakets stimmt nicht; es wird nicht installiert.");
        }

        return target;
    }

    /// <summary>Unpacks a .zip or .tar.gz into an empty folder; returns the folder with the game's files (a single top folder is stepped into).</summary>
    public static string Extract(string archive, string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }

        Directory.CreateDirectory(folder);
        if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ZipFile.ExtractToDirectory(archive, folder); // refuses paths that leave the folder
        }
        else
        {
            using var file = File.OpenRead(archive);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            TarFile.ExtractToDirectory(gzip, folder, overwriteFiles: true);
        }

        var entries = Directory.GetFileSystemEntries(folder);
        return entries.Length == 1 && Directory.Exists(entries[0]) ? entries[0] : folder;
    }
}
