using System.Text;

namespace OpenHolidayIsland.Core.Media;

public readonly record struct IndexedBitmapColor(byte Red, byte Green, byte Blue);

public sealed class IndexedBitmapImage
{
    private readonly byte[] _pixelIndices;

    internal IndexedBitmapImage(
        BitmapHeader header,
        IReadOnlyList<IndexedBitmapColor> palette,
        byte[] pixelIndices)
    {
        Header = header;
        Palette = palette;
        _pixelIndices = pixelIndices;
    }

    public BitmapHeader Header { get; }

    public IReadOnlyList<IndexedBitmapColor> Palette { get; }

    public ReadOnlyMemory<byte> PixelIndices => _pixelIndices;

    public byte GetPixelIndex(int row, int column)
    {
        if (row < 0 || row >= Header.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        if (column < 0 || column >= Header.Width)
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        return _pixelIndices[(row * Header.Width) + column];
    }
}

public static class IndexedBitmapReader
{
    private const uint WindowsBitmapInfoHeaderSize = 40;
    private const int BitmapFileHeaderSize = 14;
    private const int PaletteEntrySize = 4;
    private const int MaximumPaletteEntries = 256;

    public static IndexedBitmapImage Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead || !source.CanSeek)
        {
            throw new ArgumentException("Bitmap stream must be readable and seekable.", nameof(source));
        }

        var start = source.Position;
        var header = BitmapHeaderReader.Read(source);
        if (header.BitsPerPixel != 8 || header.Compression != 0)
        {
            throw new InvalidDataException("Only uncompressed 8-bit indexed bitmaps are supported.");
        }

        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        source.Position = checked(start + BitmapFileHeaderSize);
        var dibHeaderSize = reader.ReadUInt32();
        if (dibHeaderSize < WindowsBitmapInfoHeaderSize)
        {
            throw new InvalidDataException(
                $"Unsupported bitmap DIB header size: {dibHeaderSize}.");
        }

        source.Position = checked(start + BitmapFileHeaderSize + 32);
        var declaredPaletteCount = reader.ReadUInt32();
        var paletteCountValue = declaredPaletteCount == 0
            ? (uint)MaximumPaletteEntries
            : declaredPaletteCount;
        if (paletteCountValue > MaximumPaletteEntries)
        {
            throw new InvalidDataException("Bitmap palette contains more than 256 entries.");
        }

        var paletteCount = (int)paletteCountValue;
        var paletteStart = checked(start + BitmapFileHeaderSize + dibHeaderSize);
        var paletteEnd = checked(paletteStart + ((long)paletteCount * PaletteEntrySize));
        var pixelDataStart = checked(start + header.PixelDataOffset);
        if (paletteEnd > pixelDataStart || paletteEnd > source.Length)
        {
            throw new InvalidDataException("Bitmap palette extends beyond the pixel data.");
        }

        source.Position = paletteStart;
        var palette = new IndexedBitmapColor[paletteCount];
        for (var index = 0; index < palette.Length; index++)
        {
            var blue = reader.ReadByte();
            var green = reader.ReadByte();
            var red = reader.ReadByte();
            _ = reader.ReadByte();
            palette[index] = new IndexedBitmapColor(red, green, blue);
        }

        var rowStride = checked(((header.Width + 3) / 4) * 4);
        var pixelCount = (long)header.Width * header.Height;
        var pixelDataSize = (long)rowStride * header.Height;
        if (pixelCount > int.MaxValue ||
            pixelDataStart + pixelDataSize > source.Length)
        {
            throw new InvalidDataException("Bitmap pixel data is truncated or too large.");
        }

        source.Position = pixelDataStart;
        var rowBuffer = new byte[rowStride];
        var pixelIndices = new byte[(int)pixelCount];
        for (var fileRow = 0; fileRow < header.Height; fileRow++)
        {
            source.ReadExactly(rowBuffer);
            var imageRow = header.IsTopDown
                ? fileRow
                : header.Height - fileRow - 1;
            rowBuffer.AsSpan(0, header.Width)
                .CopyTo(pixelIndices.AsSpan(imageRow * header.Width, header.Width));
        }

        if (palette.Length < MaximumPaletteEntries &&
            pixelIndices.Any(index => index >= palette.Length))
        {
            throw new InvalidDataException("Bitmap pixel references a missing palette entry.");
        }

        return new IndexedBitmapImage(
            header,
            Array.AsReadOnly(palette),
            pixelIndices);
    }
}
