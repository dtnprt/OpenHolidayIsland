using System.Globalization;
using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>Colour rows of FONT.BMP, top to bottom.</summary>
public enum FontColor
{
    Black,
    Yellow,
    Orange,
    Pink,
    Purple,
    Rose,
    Cyan,
    Blue,
    Green,
    Shadow,
    White,
    Red,
}

/// <summary>
/// The proportional bitmap font of the original: FONT.BMP holds 12 colour rows of 14 px with glyph cells of
/// 12 px; FONTDAT1.DAT maps a Windows-1252 code to the cell index, FONTDAT2.DAT to the advance width.
/// The first row is black on white, all others are coloured on black.
/// </summary>
public sealed class LegacyFont
{
    public const int LineHeight = 14;
    private const int CellWidth = 12;

    private readonly RgbaImage _bitmap;
    private readonly int[] _glyphs;
    private readonly int[] _widths;

    public LegacyFont(RgbaImage bitmap, int[] glyphs, int[] widths)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(widths);
        if (glyphs.Length != 256 || widths.Length != 256)
        {
            throw new InvalidDataException("Font tables need 256 entries.");
        }

        _bitmap = bitmap;
        _glyphs = glyphs;
        _widths = widths;
    }

    public static LegacyFont Load(UiAssets assets)
    {
        ArgumentNullException.ThrowIfNull(assets);
        return new LegacyFont(
            assets.Image("FONT"),
            ReadTable(assets.Installation, "FONTDAT1.DAT"),
            ReadTable(assets.Installation, "FONTDAT2.DAT"));
    }

    public int Measure(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Encode(UiText.Translate(text)).Sum(code => _widths[code]);
    }

    /// <summary>Draws text with the top of its 14 px line at <paramref name="y"/>; returns the advance.</summary>
    public int Draw(UiCanvas canvas, string text, int x, int y, FontColor color = FontColor.Black)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = UiText.Translate(text);
        var start = x;
        var top = (int)color * LineHeight;
        var background = color == FontColor.Black ? 255 : 0;
        foreach (var code in Encode(text))
        {
            var cell = _glyphs[code] * CellWidth;
            var width = Math.Min(CellWidth, _widths[code]);
            for (var py = 0; py < LineHeight && top + py < _bitmap.Height; py++)
            {
                for (var px = 0; px < width && cell + px < _bitmap.Width; px++)
                {
                    var o = (((top + py) * _bitmap.Width) + cell + px) * 4;
                    byte r = _bitmap.Pixels[o], g = _bitmap.Pixels[o + 1], b = _bitmap.Pixels[o + 2];
                    if (r != background || g != background || b != background)
                    {
                        canvas.Pixel(x + px, y + py, new UiColor(r, g, b));
                    }
                }
            }

            x += _widths[code];
        }

        return x - start;
    }

    public void DrawRight(UiCanvas canvas, string text, int right, int y, FontColor color = FontColor.Black) =>
        Draw(canvas, text, right - Measure(text), y, color);

    public void DrawCentered(UiCanvas canvas, string text, int left, int right, int y, FontColor color = FontColor.Black) =>
        Draw(canvas, text, left + ((right - left - Measure(text) + 1) / 2), y, color);

    private static byte[] Encode(string text) => LegacyTextEncodings.Windows1252.GetBytes(text);

    private static int[] ReadTable(GameDataInstallation installation, string name)
    {
        using var stream = installation.OpenDataFile(name);
        using var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252);
        return reader.ReadToEnd()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(token => int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : -1)
            .TakeWhile(v => v >= 0)
            .Take(256)
            .ToArray();
    }
}
