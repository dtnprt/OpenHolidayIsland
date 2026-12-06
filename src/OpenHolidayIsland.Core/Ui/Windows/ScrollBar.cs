using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>Stretches the bamboo scroll bar bitmaps (arrow, track, arrow) to any length.</summary>
internal static class ScrollBar
{
    private const int Arrow = 16;

    public static void Vertical(UiCanvas canvas, RgbaImage image, int x, int y, int length)
    {
        canvas.Tile(image, new UiRect(0, Arrow, 16, image.Height - (2 * Arrow)), new UiRect(x, y + Arrow, 16, length - (2 * Arrow)));
        canvas.DrawPart(image, 0, 0, 16, Arrow, x, y);
        canvas.DrawPart(image, 0, image.Height - Arrow, 16, Arrow, x, y + length - Arrow);
    }

    public static void Horizontal(UiCanvas canvas, RgbaImage image, int x, int y, int length)
    {
        // SCROWEOS.BMP is padded on the right; the right arrow ends at pixel 405.
        const int end = 405;
        canvas.Tile(image, new UiRect(Arrow, 0, end - (2 * Arrow), 16), new UiRect(x + Arrow, y, length - (2 * Arrow), 16));
        canvas.DrawPart(image, 0, 0, Arrow, 16, x, y);
        canvas.DrawPart(image, end - Arrow, 0, Arrow, 16, x + length - Arrow, y);
    }
}
