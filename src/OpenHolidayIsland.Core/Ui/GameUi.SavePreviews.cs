using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>Saves carry a small picture of the island, their date and money for the list of saves (not original).</summary>
public sealed partial class GameUi
{
    /// <summary>The overview map is reduced by this factor for the picture of a save.</summary>
    private const int PreviewReduction = 5;

    private readonly Dictionary<string, (DateTime Written, SaveSummary? Summary, RgbaImage? Picture)> _summaries = [];

    private RgbaImage? SavePreview()
    {
        if (State is null)
        {
            return null;
        }

        var map = MapOverview.RenderMinimap(State.Session, MinimapMode.Owner, null, State.View);
        return MainWindow.Reduce(map, map.Width / PreviewReduction, map.Height / PreviewReduction);
    }

    /// <summary>Date, money and picture of one of our saves (null for the original's and for unreadable files).</summary>
    public (SaveSummary Summary, RgbaImage? Picture)? SaveSummaryOf(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (IsOriginalSave(file) || !File.Exists(file))
        {
            return null;
        }

        var written = File.GetLastWriteTimeUtc(file);
        if (!_summaries.TryGetValue(file, out var known) || known.Written != written)
        {
            SaveSummary? summary = null;
            RgbaImage? picture = null;
            try
            {
                using var stream = File.OpenRead(file);
                summary = SaveData.ReadSummary(stream);
                picture = Picture(summary);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
            }

            known = (written, summary, picture);
            _summaries[file] = known;
        }

        return known.Summary is { } found ? (found, known.Picture) : null;
    }

    private static RgbaImage? Picture(SaveSummary summary)
    {
        if (summary.Preview is not { Length: > 0 } rgb || summary.PreviewWidth <= 0 || rgb.Length % (3 * summary.PreviewWidth) != 0)
        {
            return null;
        }

        var image = new RgbaImage(summary.PreviewWidth, rgb.Length / 3 / summary.PreviewWidth);
        for (int i = 0, o = 0; i < rgb.Length; i += 3, o += 4)
        {
            (image.Pixels[o], image.Pixels[o + 1], image.Pixels[o + 2], image.Pixels[o + 3]) = (rgb[i], rgb[i + 1], rgb[i + 2], 255);
        }

        return image;
    }
}
