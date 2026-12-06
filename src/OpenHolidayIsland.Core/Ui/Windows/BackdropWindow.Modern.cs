using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The modern start screen drifts slowly over an island of the original (not in the original).</summary>
public sealed partial class BackdropWindow
{
    private const int DriftX = 160;
    private const int DriftY = 90;
    private const double FrameTime = 0.1;

    private RgbaImage? _panorama;
    private double _time;
    private double _sinceFrame;

    public override void Update(double seconds)
    {
        if (!Modern || !Ui.Settings.Animations)
        {
            return;
        }

        _time += seconds;
        _sinceFrame += seconds;
        if (_sinceFrame >= FrameTime)
        {
            _sinceFrame = 0;
            Ui.Invalidate();
        }
    }

    private void PaintPanorama(UiCanvas canvas)
    {
        if (_panorama is null || _panorama.Width != Width + (2 * DriftX) || _panorama.Height != Height + (2 * DriftY))
        {
            _panorama = Compose(Width + (2 * DriftX), Height + (2 * DriftY));
        }

        var x = DriftX + (int)Math.Round(DriftX * Math.Sin(_time * 0.045));
        var y = DriftY + (int)Math.Round(DriftY * Math.Sin(_time * 0.031));
        canvas.CopyOpaque(_panorama, x, y, 0, 0);
    }

    private RgbaImage Compose(int width, int height)
    {
        var image = new RgbaImage(width, height);
        var canvas = new UiCanvas(image);
        canvas.Fill(0, 0, width, height, new UiColor(59, 143, 215));
        var path = Ui.Installation.EnumerateScenarios().FirstOrDefault(s => s.Contains("GELD", StringComparison.OrdinalIgnoreCase))
            ?? Ui.Installation.EnumerateScenarios().FirstOrDefault();
        if (path is null)
        {
            return image;
        }

        var (session, tables, _) = Ui.LoadSession(path);
        var renderer = new IsoMapRenderer(session, tables, new AtlasLibrary(session.Installation));
        var (row, col) = MapOverview.FindDensestCell(session);
        var (wx, wy) = IsoMapRenderer.CellToWorld(row, col);
        var viewX = wx + 32 - (width / 2);
        var viewY = wy - (height / 2);
        foreach (var item in renderer.Collect(viewX, viewY, width, height))
        {
            canvas.DrawZoomed(item.Image, item.X, item.Y, viewX, viewY, 1);
        }

        // Dimmed once here, so that the menu in front stands out.
        canvas.Round(new UiRect(0, 0, width, height), 0, Theme.Panel, 70);
        return image;
    }
}
