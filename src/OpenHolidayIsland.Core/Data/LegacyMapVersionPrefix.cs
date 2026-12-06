using System.Text;

namespace OpenHolidayIsland.Core.Data;

public sealed record LegacyMapVersionPrefix(string Version)
{
    private const int FieldLength = 6;

    public static LegacyMapVersionPrefix Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("The map stream must be readable.", nameof(source));
        }

        // A Pascal string[6]: the length, then six bytes whatever the length; for "1.100" the sixth is whatever was in
        // the buffer (zero in most files, 01 in a save of Hurry Up).
        var versionLength = source.ReadByte();
        if (versionLength is <= 0 or > FieldLength)
        {
            throw new InvalidDataException("Invalid map version string length.");
        }

        var field = new byte[FieldLength];
        source.ReadExactly(field);
        var versionBytes = field.AsSpan(0, versionLength);
        foreach (var value in versionBytes)
        {
            if (value is < 0x20 or > 0x7e)
            {
                throw new InvalidDataException("Map version string is not printable ASCII.");
            }
        }

        return new LegacyMapVersionPrefix(Encoding.ASCII.GetString(versionBytes));
    }
}
