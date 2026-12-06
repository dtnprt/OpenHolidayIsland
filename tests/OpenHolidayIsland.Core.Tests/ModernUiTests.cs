using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Ui;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Tests;

public sealed class ModernUiTests
{
    [Fact]
    public void The_embedded_font_measures_wraps_and_draws_german_text()
    {
        var font = ModernFont.Shared;
        Assert.True(font.Measure("Gebäude") > font.Measure("Geb"));
        Assert.True(font.Measure("Geld", FontFace.Display) > font.Measure("Geld", FontFace.Small));
        Assert.All(font.Wrap("Ein sehr langer Satz über Urlauber auf der Insel", 80), line => Assert.True(font.Measure(line) <= 80));
        Assert.EndsWith("…", font.Fit("Gebäudeübersicht", 50), StringComparison.Ordinal);

        var image = new RgbaImage(80, 30);
        font.Draw(new UiCanvas(image), "Üß", 2, 2, new UiColor(255, 255, 255));
        Assert.Contains(image.Pixels.Where((_, i) => i % 4 == 0), v => v == 255);
    }

    [Fact]
    public void Rounded_shapes_leave_the_corners_and_respect_the_clip()
    {
        var image = new RgbaImage(40, 40);
        var canvas = new UiCanvas(image);
        canvas.Sub(0, 0, 40, 20).Round(new UiRect(0, 0, 40, 40), 12, new UiColor(200, 100, 50));

        Assert.Equal(0, Red(image, 0, 0));
        Assert.Equal(200, Red(image, 20, 10));
        Assert.Equal(0, Red(image, 20, 30));
    }

    [Fact]
    public void Polygons_fill_a_diamond_and_shared_edges_meet_without_overlap()
    {
        var image = new RgbaImage(64, 40);
        var canvas = new UiCanvas(image).Sub(0, 4, 64, 36);
        (int X, int Y)[] left = [(16, 0), (32, 8), (16, 16), (0, 8)];
        (int X, int Y)[] right = [(32, 8), (48, 16), (32, 24), (16, 16)];
        canvas.Polygon(left, new UiColor(100, 0, 0), 128);
        canvas.Polygon(right, new UiColor(100, 0, 0), 128);

        Assert.Equal(50, Red(image, 16, 12)); // centre of the first diamond, half covered
        Assert.Equal(0, Red(image, 2, 6)); // outside its corner
        Assert.Equal(50, Red(image, 24, 16)); // on the shared edge: drawn once, not twice
        Assert.Equal(50, Red(image, 32, 20));
    }

    [Fact]
    public void Blur_evens_out_what_lies_below()
    {
        var image = new RgbaImage(64, 64);
        var canvas = new UiCanvas(image);
        for (var x = 0; x < 64; x += 2)
        {
            canvas.Fill(x, 0, 1, 64, new UiColor(240, 240, 240));
        }

        canvas.Frost(new UiRect(0, 0, 64, 64), 0, new UiColor(0, 0, 0), 0);

        Assert.InRange(Red(image, 30, 30), 110, 130);
        Assert.InRange(Red(image, 31, 30), 110, 130);
    }

    [Fact]
    public void A_scaled_canvas_draws_in_target_pixels()
    {
        var image = new RgbaImage(80, 60);
        var canvas = new UiCanvas(image, 2);
        canvas.Fill(1, 1, 1, 1, new UiColor(90, 0, 0));
        Assert.Equal([0, 90, 90, 0], Enumerable.Range(1, 4).Select(x => Red(image, x, 2)));

        var picture = new RgbaImage(2, 1);
        picture.SetPixel(0, 0, 10, 0, 0, 255);
        picture.SetPixel(1, 0, 20, 0, 0, 255);
        canvas.CopyOpaque(picture, 0, 0, 10, 10);
        Assert.Equal([10, 10, 20, 20], Enumerable.Range(20, 4).Select(x => Red(image, x, 21)));

        // Text uses the finer cut instead of enlarged pixels: some neighbours within a unit differ.
        ModernFont.Shared.Draw(canvas, "g", 20, 2, new UiColor(255, 255, 255));
        Assert.Contains(
            from y in Enumerable.Range(0, 20) from x in Enumerable.Range(20, 10) select Red(image, 2 * x, 2 * y) != Red(image, (2 * x) + 1, 2 * y),
            differs => differs);
    }

    private static int Red(RgbaImage image, int x, int y) => image.Pixels[((y * image.Width) + x) * 4];
}
