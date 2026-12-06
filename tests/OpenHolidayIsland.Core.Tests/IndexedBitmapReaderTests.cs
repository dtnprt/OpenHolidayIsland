using System.Text;
using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Tests;

public sealed class IndexedBitmapReaderTests
{
    [Fact]
    public void Reader_decodes_palette_and_normalizes_bottom_up_rows()
    {
        using var stream = CreateBitmap(
            height: 2,
            pixelRows: [[3, 0, 1, 0], [2, 1, 0, 0]]);

        var image = IndexedBitmapReader.Read(stream);

        Assert.Equal(3, image.Header.Width);
        Assert.Equal(2, image.Header.Height);
        Assert.Equal(new IndexedBitmapColor(255, 0, 0), image.Palette[1]);
        Assert.Equal(new IndexedBitmapColor(0, 255, 0), image.Palette[2]);
        Assert.Equal(new byte[] { 2, 1, 0, 3, 0, 1 }, image.PixelIndices.ToArray());
        Assert.Equal((byte)2, image.GetPixelIndex(0, 0));
        Assert.Equal((byte)1, image.GetPixelIndex(1, 2));
    }

    [Fact]
    public void Reader_preserves_top_down_rows()
    {
        using var stream = CreateBitmap(
            height: -2,
            pixelRows: [[2, 1, 0, 0], [3, 0, 1, 0]]);

        var image = IndexedBitmapReader.Read(stream);

        Assert.True(image.Header.IsTopDown);
        Assert.Equal(new byte[] { 2, 1, 0, 3, 0, 1 }, image.PixelIndices.ToArray());
    }

    [Theory]
    [InlineData(24, 0u)]
    [InlineData(8, 1u)]
    public void Reader_rejects_non_indexed_or_compressed_bitmaps(
        ushort bitsPerPixel,
        uint compression)
    {
        using var stream = CreateBitmap(
            height: 1,
            pixelRows: [[0, 1, 2, 0]],
            bitsPerPixel: bitsPerPixel,
            compression: compression);

        Assert.Throws<InvalidDataException>(() => IndexedBitmapReader.Read(stream));
    }

    [Fact]
    public void Reader_rejects_truncated_pixel_data()
    {
        using var complete = CreateBitmap(
            height: 2,
            pixelRows: [[3, 0, 1, 0], [2, 1, 0, 0]]);
        var truncated = new MemoryStream(complete.ToArray()[..^1]);

        Assert.Throws<InvalidDataException>(() => IndexedBitmapReader.Read(truncated));
    }

    private static MemoryStream CreateBitmap(
        int height,
        byte[][] pixelRows,
        ushort bitsPerPixel = 8,
        uint compression = 0)
    {
        const int width = 3;
        const int paletteSize = 4;
        var pixelDataOffset = 14 + 40 + (paletteSize * 4);
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("BM"));
            writer.Write((uint)(pixelDataOffset + (pixelRows.Length * 4)));
            writer.Write(0u);
            writer.Write((uint)pixelDataOffset);
            writer.Write(40u);
            writer.Write(width);
            writer.Write(height);
            writer.Write((ushort)1);
            writer.Write(bitsPerPixel);
            writer.Write(compression);
            writer.Write((uint)(pixelRows.Length * 4));
            writer.Write(0);
            writer.Write(0);
            writer.Write((uint)paletteSize);
            writer.Write(0u);

            WritePaletteEntry(writer, 0, 0, 0);
            WritePaletteEntry(writer, 0, 0, 255);
            WritePaletteEntry(writer, 0, 255, 0);
            WritePaletteEntry(writer, 255, 0, 0);
            foreach (var row in pixelRows)
            {
                writer.Write(row);
            }
        }

        stream.Position = 0;
        return stream;
    }

    private static void WritePaletteEntry(BinaryWriter writer, byte blue, byte green, byte red)
    {
        writer.Write(blue);
        writer.Write(green);
        writer.Write(red);
        writer.Write((byte)0);
    }
}
