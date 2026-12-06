using System.Text;

namespace OpenHolidayIsland.Core.Media;

public sealed record RiffFileHeader(
    uint DeclaredSize,
    string FormType,
    long EndOffset,
    bool SizeIncludesOuterHeader);

public static class RiffFileHeaderReader
{
    public static RiffFileHeader Read(Stream source, string expectedFormType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedFormType);
        if (expectedFormType.Length != 4)
        {
            throw new ArgumentException("RIFF form types must contain four characters.", nameof(expectedFormType));
        }

        if (!source.CanRead || !source.CanSeek)
        {
            throw new ArgumentException("RIFF stream must be readable and seekable.", nameof(source));
        }

        var start = source.Position;
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        if (ReadFourCc(reader) != "RIFF")
        {
            throw new InvalidDataException("File is missing the RIFF signature.");
        }

        var declaredSize = reader.ReadUInt32();
        var formType = ReadFourCc(reader);
        var riffEnd = checked((ulong)start + 8UL + declaredSize);
        var availableLength = (ulong)(source.Length - start);
        var sizeIncludesOuterHeader = riffEnd > (ulong)source.Length &&
                                      declaredSize == availableLength;

        if (declaredSize < 4 ||
            formType != expectedFormType ||
            (riffEnd > (ulong)source.Length && !sizeIncludesOuterHeader))
        {
            throw new InvalidDataException(
                $"Invalid RIFF {expectedFormType} header or declared size.");
        }

        return new RiffFileHeader(
            declaredSize,
            formType,
            sizeIncludesOuterHeader ? source.Length : (long)riffEnd,
            sizeIncludesOuterHeader);
    }

    internal static string ReadFourCc(BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[4];
        reader.BaseStream.ReadExactly(bytes);
        return Encoding.ASCII.GetString(bytes);
    }
}
