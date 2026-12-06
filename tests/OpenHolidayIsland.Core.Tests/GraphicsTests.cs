using System.Text;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Tests;

public sealed class GraphicsTests
{
    [Fact]
    public void Fixed_column_reader_reads_five_character_columns_and_tolerates_short_rows()
    {
        const string text =
            "   32   62   62  104    0  104    0    0    1    1    0    0  Eisstand\r\n" +
            "   46   62   32  127   32   81   15    0    0    0    0  Tower oll\r\n" +
            "\r\n" +
            "ignored after rowCount\r\n";
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));

        var rows = LegacyFixedColumnTableReader.Read(stream, columnCount: 12, rowCount: 2);

        Assert.Equal(2, rows.Count);
        Assert.Equal([32, 62, 62, 104, 0, 104, 0, 0, 1, 1, 0, 0], rows[0].Values);
        Assert.Equal("Eisstand", rows[0].Annotation);
        Assert.Equal(46, rows[1].Values[0]);
        Assert.Equal(15, rows[1].Values[6]);
        Assert.Equal(0, rows[1].Values[11]);
    }

    [Fact]
    public void Sprite_is_cut_from_atlas_and_masked_with_black_as_opaque()
    {
        // 4x2 atlas. Mask (x=0..1): black/white. Sprite (x=2..3): palette index 1 (red) everywhere.
        var root = CreateInstallation(
            width: 4,
            height: 2,
            rowsTopDown: [[0, 2, 1, 1], [2, 0, 1, 1]]);
        try
        {
            var library = new AtlasLibrary(GameDataInstallation.Open(root));

            var sprite = library.GetSprite(atlasId: 1, x: 2, y: 0, width: 2, height: 2, maskX: 0, maskY: 0);

            Assert.Equal(255, sprite.Pixels[3]); // (0,0) mask black -> opaque
            Assert.Equal(255, sprite.Pixels[0]); // red channel of the sprite pixel
            Assert.Equal(0, sprite.Pixels[7]);   // (1,0) mask white -> transparent
            Assert.Equal(0, sprite.Pixels[(1 * 2 * 4) + 3]); // (0,1) mask white
            Assert.Equal(255, sprite.Pixels[(1 * 2 * 4) + 4 + 3]); // (1,1) mask black
            Assert.Same(sprite, library.GetSprite(1, 2, 0, 2, 2, 0, 0));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Shape_lift_matches_sprite_height_minus_flat_height()
    {
        Assert.Equal(9, GraphicsTables.ShapeLift(0));
        Assert.Equal(-9, GraphicsTables.ShapeLift(1));
        Assert.Equal(18, GraphicsTables.ShapeLift(8));
        Assert.Equal(-18, GraphicsTables.ShapeLift(10));
        Assert.Equal(0, GraphicsTables.ShapeLift(GraphicsTables.FlatShape));
    }

    [Fact]
    public void Png_encoder_writes_signature_and_chunks()
    {
        var image = new RgbaImage(2, 2);
        image.SetPixel(0, 0, 255, 0, 0, 255);
        using var stream = new MemoryStream();

        PngEncoder.Write(stream, image);

        var bytes = stream.ToArray();
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Contains("IHDR", Encoding.ASCII.GetString(bytes));
        Assert.Contains("IEND", Encoding.ASCII.GetString(bytes));
    }

    /// <summary>Palette: 0 black, 1 red, 2 white.</summary>
    private static string CreateInstallation(int width, int height, byte[][] rowsTopDown)
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "DATA"));
        Directory.CreateDirectory(Path.Combine(root, "GRAFIK"));
        File.WriteAllText(Path.Combine(root, "DATA", "X.DAT"), "1\r\n");

        var stride = (width + 3) / 4 * 4;
        var pixelOffset = 14 + 40 + (3 * 4);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)'B');
        w.Write((byte)'M');
        w.Write(pixelOffset + (stride * height));
        w.Write(0);
        w.Write(pixelOffset);
        w.Write(40);
        w.Write(width);
        w.Write(height);
        w.Write((ushort)1);
        w.Write((ushort)8);
        w.Write(0);
        w.Write(stride * height);
        w.Write(0);
        w.Write(0);
        w.Write(3);
        w.Write(0);
        w.Write([0, 0, 0, 0]);
        w.Write([0, 0, 255, 0]);
        w.Write([255, 255, 255, 0]);
        for (var row = height - 1; row >= 0; row--)
        {
            var line = new byte[stride];
            rowsTopDown[row].CopyTo(line, 0);
            w.Write(line);
        }

        File.WriteAllBytes(Path.Combine(root, "GRAFIK", "GFXHAUS1.BMP"), ms.ToArray());
        return root;
    }
}
