using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyMapVersionPrefix(string Version)
{
    public static LegacyMapVersionPrefix Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("The map stream must be readable.", nameof(source));
        }

        var versionLength = source.ReadByte();
        if (versionLength is <= 0 or > 32)
        {
            throw new InvalidDataException("Invalid map version string length.");
        }

        var versionBytes = new byte[versionLength];
        source.ReadExactly(versionBytes);
        if (versionBytes.Any(value => value is < 0x20 or > 0x7e))
        {
            throw new InvalidDataException("Map version string is not printable ASCII.");
        }

        if (source.ReadByte() != 0)
        {
            throw new InvalidDataException("Map version string is missing its terminating zero byte.");
        }

        return new LegacyMapVersionPrefix(Encoding.ASCII.GetString(versionBytes));
    }
}
