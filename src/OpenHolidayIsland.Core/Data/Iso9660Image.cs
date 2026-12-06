using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record DiscFile(string Path, long FirstSector, long Length);

/// <summary>
/// Read-only ISO 9660 reader for disc images: plain .iso (2048 byte sectors) and raw CD images
/// (.bin / .mdf with 2352 or 2448 byte sectors). The sector layout is detected by looking for the
/// "CD001" volume descriptor in sector 16. Rock Ridge / Joliet are not needed for the 8.3 names used by
/// the game discs and are ignored.
/// </summary>
public sealed class Iso9660Image : IDisposable
{
    private static readonly (int SectorSize, int DataOffset)[] Layouts =
    [
        (2048, 0), (2352, 16), (2352, 24), (2448, 16), (2448, 24), (2336, 8),
    ];

    private const int UserDataSize = 2048;

    private readonly Stream _stream;
    private readonly int _sectorSize;
    private readonly int _dataOffset;

    private Iso9660Image(Stream stream, int sectorSize, int dataOffset)
    {
        _stream = stream;
        _sectorSize = sectorSize;
        _dataOffset = dataOffset;
    }

    public static Iso9660Image Open(string path)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        foreach (var (sectorSize, dataOffset) in Layouts)
        {
            var probe = new Iso9660Image(stream, sectorSize, dataOffset);
            if (probe.TryReadSector(16, out var sector) &&
                sector[0] == 1 && Encoding.ASCII.GetString(sector, 1, 5) == "CD001")
            {
                return probe;
            }
        }

        stream.Dispose();
        throw new InvalidDataException($"'{path}' does not look like a data disc image (no ISO 9660 descriptor found).");
    }

    public void Dispose() => _stream.Dispose();

    /// <summary>All files of the volume with their path relative to the root ('/' separated).</summary>
    public IReadOnlyList<DiscFile> EnumerateFiles()
    {
        var pvd = ReadSector(16);
        var root = ParseRecord(pvd, 156, out _);
        var files = new List<DiscFile>();
        Walk(root.FirstSector, root.Length, string.Empty, files);
        return files;
    }

    public void Extract(DiscFile file, string destinationPath)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destinationPath)!);
        using var output = File.Create(destinationPath);
        var remaining = file.Length;
        for (var sector = file.FirstSector; remaining > 0; sector++)
        {
            var data = ReadSector(sector);
            var count = (int)Math.Min(UserDataSize, remaining);
            output.Write(data, 0, count);
            remaining -= count;
        }
    }

    private void Walk(long firstSector, long length, string prefix, List<DiscFile> files)
    {
        var sectors = (length + UserDataSize - 1) / UserDataSize;
        for (var s = 0; s < sectors; s++)
        {
            var data = ReadSector(firstSector + s);
            var offset = 0;
            while (offset < UserDataSize && data[offset] != 0)
            {
                var record = ParseRecord(data, offset, out var name);
                var size = data[offset];
                offset += size;
                if (name is "\0" or "\u0001")
                {
                    continue; // "." and ".."
                }

                var path = prefix + name;
                if (record.IsDirectory)
                {
                    Walk(record.FirstSector, record.Length, path + "/", files);
                }
                else
                {
                    files.Add(new DiscFile(path, record.FirstSector, record.Length));
                }
            }
        }
    }

    private static (long FirstSector, long Length, bool IsDirectory) ParseRecord(byte[] data, int offset, out string name)
    {
        var first = BitConverter.ToUInt32(data, offset + 2);
        var length = BitConverter.ToUInt32(data, offset + 10);
        var isDirectory = (data[offset + 25] & 2) != 0;
        var nameLength = data[offset + 32];
        var raw = Encoding.Latin1.GetString(data, offset + 33, nameLength);
        var semicolon = raw.IndexOf(';');
        name = semicolon >= 0 ? raw[..semicolon] : raw;
        if (name.EndsWith('.'))
        {
            name = name[..^1];
        }

        return (first, length, isDirectory);
    }

    private byte[] ReadSector(long sector) =>
        TryReadSector(sector, out var data) ? data : throw new EndOfStreamException($"Sector {sector} is outside the image.");

    private bool TryReadSector(long sector, out byte[] data)
    {
        data = new byte[UserDataSize];
        var position = (sector * _sectorSize) + _dataOffset;
        if (position + UserDataSize > _stream.Length)
        {
            return false;
        }

        _stream.Position = position;
        _stream.ReadExactly(data);
        return true;
    }
}
