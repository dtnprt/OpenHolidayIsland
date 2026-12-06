using System.Text;

namespace OpenHolidayIsland.Core.Media;

public sealed record BitmapHeader(
    uint DeclaredFileSize,
    long ActualFileSize,
    uint PixelDataOffset,
    int Width,
    int SignedHeight,
    ushort BitsPerPixel,
    uint Compression)
{
    public int Height => Math.Abs(SignedHeight);

    public bool IsTopDown => SignedHeight < 0;

    public bool HasTruncatedPayload => DeclaredFileSize > ActualFileSize;
}

public static class BitmapHeaderReader
{
    public static BitmapHeader Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead || !source.CanSeek)
        {
            throw new ArgumentException("Bitmap stream must be readable and seekable.", nameof(source));
        }

        var start = source.Position;
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        if (ReadFourCc(reader) != "BM")
        {
            throw new InvalidDataException("Bitmap file is missing the BM signature.");
        }

        var fileSize = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        var pixelDataOffset = reader.ReadUInt32();
        var dibHeaderSize = reader.ReadUInt32();

        int width;
        int signedHeight;
        ushort planes;
        ushort bitsPerPixel;
        uint compression;

        if (dibHeaderSize == 12)
        {
            width = reader.ReadUInt16();
            signedHeight = reader.ReadUInt16();
            planes = reader.ReadUInt16();
            bitsPerPixel = reader.ReadUInt16();
            compression = 0;
        }
        else if (dibHeaderSize >= 40)
        {
            width = reader.ReadInt32();
            signedHeight = reader.ReadInt32();
            planes = reader.ReadUInt16();
            bitsPerPixel = reader.ReadUInt16();
            compression = reader.ReadUInt32();
            _ = reader.ReadUInt32();
            _ = reader.ReadInt32();
            _ = reader.ReadInt32();
            _ = reader.ReadUInt32();
            _ = reader.ReadUInt32();
            SkipExactly(source, dibHeaderSize - 40);
        }
        else
        {
            throw new InvalidDataException($"Unsupported bitmap DIB header size: {dibHeaderSize}.");
        }

        var headerEnd = checked((ulong)(source.Position - start));
        var availableLength = (ulong)(source.Length - start);
        if (planes != 1 ||
            width <= 0 ||
            signedHeight == 0 ||
            signedHeight == int.MinValue ||
            headerEnd > availableLength ||
            pixelDataOffset < headerEnd ||
            pixelDataOffset > fileSize ||
            pixelDataOffset > availableLength)
        {
            throw new InvalidDataException("Bitmap header contains inconsistent dimensions or offsets.");
        }

        return new BitmapHeader(
            fileSize,
            source.Length - start,
            pixelDataOffset,
            width,
            signedHeight,
            bitsPerPixel,
            compression);
    }

    private static string ReadFourCc(BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[2];
        reader.BaseStream.ReadExactly(bytes);
        return Encoding.ASCII.GetString(bytes);
    }

    private static void SkipExactly(Stream stream, uint byteCount)
    {
        var target = checked(stream.Position + byteCount);
        if (target > stream.Length)
        {
            throw new EndOfStreamException("Bitmap DIB header extends past the end of the stream.");
        }

        stream.Position = target;
    }
}
