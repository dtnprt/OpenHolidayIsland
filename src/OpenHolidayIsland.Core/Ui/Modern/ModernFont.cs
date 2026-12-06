using System.IO.Compression;

namespace OpenHolidayIsland.Core.Ui.Modern;

/// <summary>The cuts of the modern font in <c>uifont.bin</c>, in the order of tools/fontatlas.</summary>
public enum FontFace
{
    Small,
    Body,
    Strong,
    Title,
    Display,
}

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>
/// Anti-aliased text of the modern interface: a pre-rendered glyph atlas of Source Sans 3 (SIL Open Font
/// License, see FONT-LICENSE.md) in the magnifications of the interface sizes, so that text is drawn in the
/// resolution of the display. Not part of the original.
/// </summary>
public sealed class ModernFont
{
    private static readonly Lazy<ModernFont> Instance = new(Load);

    // Indexed by magnification (see _magnifications) and face; the first magnification is 1.
    private readonly (int LineHeight, Dictionary<char, Glyph> Glyphs)[][] _faces;
    private readonly double[] _magnifications;

    private ModernFont(double[] magnifications, (int, Dictionary<char, Glyph>)[][] faces) =>
        (_magnifications, _faces) = (magnifications, faces);

    // Advances in 1/64 pixel.
    private sealed record Glyph(int Advance, int Left, int Top, int Width, int Height, byte[] Coverage);

    public static ModernFont Shared => Instance.Value;

    public int LineHeight(FontFace face) => _faces[0][(int)face].LineHeight;

    public int Measure(string text, FontFace face = FontFace.Body)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = UiText.Translate(text);
        var length = 0;
        foreach (var character in text)
        {
            length += Find(0, face, character).Advance;
        }

        return (length + 63) / 64;
    }

    /// <summary>Draws a line with (x, y) as its upper left, centre or right edge and returns its width.</summary>
    public int Draw(UiCanvas canvas, string text, int x, int y, UiColor color, FontFace face = FontFace.Body, TextAlign align = TextAlign.Left, int alpha = 255)
    {
        text = UiText.Translate(text);
        var width = Measure(text, face);
        x -= align switch
        {
            TextAlign.Center => width / 2,
            TextAlign.Right => width,
            _ => 0,
        };
        var (index, repeat) = Magnification(canvas.Scale);
        var magnification = _magnifications[index];
        var pen = (int)Math.Round(x * magnification * 64);
        var line = (int)Math.Floor((y * magnification) + 0.5);
        foreach (var character in text)
        {
            var glyph = Find(index, face, character);
            if (glyph.Width > 0)
            {
                canvas.Mask(
                    (((pen + 32) / 64) + glyph.Left) * repeat,
                    (line + glyph.Top) * repeat,
                    glyph.Width,
                    glyph.Height,
                    glyph.Coverage,
                    color,
                    alpha,
                    repeat);
            }

            pen += glyph.Advance;
        }

        return width;
    }

    /// <summary>The text cut off with an ellipsis so that it fits into <paramref name="width"/> pixels.</summary>
    public string Fit(string text, int width, FontFace face = FontFace.Body)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Measure(text, face) <= width)
        {
            return text;
        }

        var length = text.Length;
        while (length > 0 && Measure(text[..length] + "…", face) > width)
        {
            length--;
        }

        return text[..length].TrimEnd() + "…";
    }

    public IEnumerable<string> Wrap(string text, int width, FontFace face = FontFace.Body)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TextLayout.Wrap(t => Measure(t, face), text, width);
    }

    // The largest atlas that fills the scale with a whole number of pixels per atlas pixel.
    private (int Index, int Repeat) Magnification(double scale)
    {
        for (var i = _magnifications.Length - 1; i >= 0; i--)
        {
            var repeat = scale / _magnifications[i];
            if (repeat >= 0.999 && Math.Abs(repeat - Math.Round(repeat)) < 0.001)
            {
                return (i, (int)Math.Round(repeat));
            }
        }

        return (0, Math.Max(1, (int)Math.Round(scale)));
    }

    private Glyph Find(int magnification, FontFace face, char character)
    {
        var glyphs = _faces[magnification][(int)face].Glyphs;
        return glyphs.TryGetValue(character, out var glyph) ? glyph : glyphs['?'];
    }

    private static ModernFont Load()
    {
        using var resource = typeof(ModernFont).Assembly.GetManifestResourceStream("uifont.bin")
            ?? throw new InvalidOperationException("uifont.bin is missing in the assembly.");
        using var unpacked = new MemoryStream();
        using (var packed = new GZipStream(resource, CompressionMode.Decompress))
        {
            packed.CopyTo(unpacked);
        }

        unpacked.Position = 0;
        using var reader = new BinaryReader(unpacked);
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("OHF3"u8))
        {
            throw new InvalidDataException("uifont.bin: unknown format.");
        }

        var magnifications = new double[reader.ReadByte()];
        int cuts = reader.ReadByte();
        for (var m = 0; m < magnifications.Length; m++)
        {
            magnifications[m] = reader.ReadUInt16() / 100.0;
        }

        var faces = new (int, Dictionary<char, Glyph>)[magnifications.Length][];
        for (var m = 0; m < faces.Length; m++)
        {
            faces[m] = new (int, Dictionary<char, Glyph>)[cuts];
            for (var f = 0; f < cuts; f++)
            {
                int lineHeight = reader.ReadUInt16();
                int count = reader.ReadUInt16();
                var glyphs = new Dictionary<char, Glyph>(count);
                for (var i = 0; i < count; i++)
                {
                    var character = (char)reader.ReadUInt16();
                    int advance = reader.ReadUInt16();
                    int left = reader.ReadInt16();
                    int top = reader.ReadInt16();
                    int width = reader.ReadUInt16();
                    int height = reader.ReadUInt16();
                    glyphs[character] = new Glyph(advance, left, top, width, height, reader.ReadBytes(width * height));
                }

                faces[m][f] = (lineHeight, glyphs);
            }
        }

        return new ModernFont(magnifications, faces);
    }
}
