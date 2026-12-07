using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>Skin bitmaps (GRAFIK) and localised texts (TEXTE) of the local installation, cached.</summary>
public sealed class UiAssets
{
    private readonly Dictionary<string, RgbaImage> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<string>> _texts = new(StringComparer.OrdinalIgnoreCase);

    public UiAssets(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        Installation = installation;
    }

    public GameDataInstallation Installation { get; }

    /// <summary>The opaque bitmap GRAFIK/{name}.BMP; an expansion file in UPGRADE takes precedence.</summary>
    public RgbaImage Image(string name)
    {
        if (_images.TryGetValue(name, out var cached))
        {
            return cached;
        }

        var root = Installation.RootPrefix;
        if (!Installation.Files.TryOpenRead($"{root}{GameDataInstallation.UpgradeDirectory}/{name}.BMP", out var stream) || stream is null)
        {
            stream = Installation.Files.OpenRead($"{root}GRAFIK/{name}.BMP");
        }

        IndexedBitmapImage bitmap;
        using (stream)
        {
            bitmap = IndexedBitmapReader.Read(stream);
        }

        var image = new RgbaImage(bitmap.Header.Width, bitmap.Header.Height);
        var indices = bitmap.PixelIndices.Span;
        for (var i = 0; i < indices.Length; i++)
        {
            var c = bitmap.Palette[indices[i]];
            image.Pixels[i * 4] = c.Red;
            image.Pixels[(i * 4) + 1] = c.Green;
            image.Pixels[(i * 4) + 2] = c.Blue;
            image.Pixels[(i * 4) + 3] = 255;
        }

        _images[name] = image;
        return image;
    }

    /// <summary>Line <paramref name="index"/> (0-based) of a TEXTE file, or <paramref name="fallback"/>.</summary>
    public string Text(string file, int index, string fallback = "")
    {
        var lines = Lines(file);
        return index >= 0 && index < lines.Count && lines[index].Trim().Length > 0 ? lines[index].Trim() : fallback;
    }

    /// <summary>
    /// The line <paramref name="offset"/> lines after the first line equal to <paramref name="marker"/>. The English
    /// expansion spells some markers otherwise (<c>_TXTGeldmenuueberschrift_</c>, <c>_TXTSabotagenmenu…</c>): "ue"
    /// counts as "u", and a marker the expansion's file lacks is looked up in the base game's.
    /// </summary>
    public string TextAfter(string file, string marker, int offset, string fallback = "")
    {
        ArgumentNullException.ThrowIfNull(marker);
        foreach (var baseGame in new[] { false, true })
        {
            var lines = Lines(file, baseGame);
            var at = Find(lines, l => l.Equals(marker, StringComparison.OrdinalIgnoreCase));
            if (at < 0)
            {
                var plain = Plain(marker);
                at = Find(lines, l => Plain(l) == plain);
            }

            if (at >= 0)
            {
                var i = at + offset;
                return i >= 0 && i < lines.Count && lines[i].Trim().Length > 0 ? lines[i].Trim() : fallback;
            }
        }

        return fallback;
    }

    private static int Find(IReadOnlyList<string> lines, Func<string, bool> match)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (match(lines[i].Trim()))
            {
                return i;
            }
        }

        return -1;
    }

    private static string Plain(string marker) =>
        marker.Trim().ToUpperInvariant().Replace("UE", "U", StringComparison.Ordinal);

    /// <summary>Line <paramref name="index"/> (0-based) of a DATA file, or an empty string.</summary>
    public string DataLine(string file, int index)
    {
        if (!_texts.TryGetValue("DATA/" + file, out var lines))
        {
            var list = new List<string>();
            if (Installation.TryOpenDataFile(file, out var stream) && stream is not null)
            {
                using (stream)
                using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
                {
                    string? line;
                    while ((line = reader.ReadLine()) is not null)
                    {
                        list.Add(line);
                    }
                }
            }

            _texts["DATA/" + file] = lines = list;
        }

        return index >= 0 && index < lines.Count ? lines[index].Trim() : string.Empty;
    }

    private IReadOnlyList<string> Lines(string file, bool baseGame = false)
    {
        var key = baseGame ? "TEXTE/" + file : file;
        if (!_texts.TryGetValue(key, out var lines))
        {
            lines = Installation.ReadTextLines(file, baseGame) ?? [];
            _texts[key] = lines;
        }

        return lines;
    }
}
