using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The lasting minimap of the modern interface (not in the original): the overview map at a fifth of its size next to
/// the zoom buttons, with the view as a frame; a click or drag looks there. N shows or hides it.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>Overview pixels per unit of the minimap.</summary>
    internal const int MinimapReduction = 5;

    private const int OverviewScale = 16;

    private RgbaImage? _minimapSource;
    private RgbaImage? _minimap;
    private DateOnly _minimapDate;
    private int _minimapRotation = -1;
    private bool _minimapWatching;

    internal static int MinimapWidth => MapOverview.MinimapWidth / MinimapReduction;

    internal static int MinimapHeight => MapOverview.MinimapHeight / MinimapReduction;

    private void PaintMinimap(UiCanvas canvas)
    {
        var free = FreeArea(Ui);
        var zoomLeft = Ui.TouchMode ? free.Right + 6 : Ui.Settings.Toolbar == ToolbarSide.Right ? free.Right - 38 : Width - 44;
        var panel = new UiRect(zoomLeft - MinimapWidth - 16 - 6, free.Bottom - MinimapHeight - 16 - 6, MinimapWidth + 16, MinimapHeight + 16);
        var pin = new UiRect(panel.Right - PinSize - 2, panel.Bottom - PinSize - 2, PinSize, PinSize);
        var folded = !Ui.Settings.Minimap;
        if (folded)
        {
            // Folded only the pin is left, at the lower right corner; the pointer on it opens the map until it leaves.
            var tab = new UiRect(pin.X - 2, pin.Y - 2, PinSize + 4, PinSize + 4);
            _minimapPeek = Peek(tab, panel, _minimapPeek);
            if (!_minimapPeek)
            {
                Hud(canvas, tab);
                Pin(canvas, pin, pinned: false, ToggleMinimap, "Minikarte anheften (N)");
                return;
            }
        }

        if (panel.X < free.X + 8 || panel.Y < free.Y + 8)
        {
            return; // no room on a small screen
        }

        Hud(canvas, panel);
        var area = new UiRect(panel.X + 8, panel.Y + 8, MinimapWidth, MinimapHeight);
        var picture = MinimapPicture(canvas.ToPixels(MinimapWidth), canvas.ToPixels(MinimapHeight));
        canvas.DrawSharp(picture, area.X, area.Y);

        var origin = ViewOrigin;
        var view = new UiRect(
            area.X + (int)Math.Round(((origin.X / (double)OverviewScale) + (MapOverview.MinimapWidth / 2)) / MinimapReduction),
            area.Y + (int)Math.Round(origin.Y / (double)OverviewScale / MinimapReduction),
            Math.Max(4, (int)(MapArea.Width / (Zoom * OverviewScale * MinimapReduction))),
            Math.Max(3, (int)(MapArea.Height / (Zoom * OverviewScale * MinimapReduction))));
        var frame = canvas.Sub(area.X, area.Y, area.Width, area.Height);
        frame.Outline(new UiRect(view.X - area.X, view.Y - area.Y, view.Width, view.Height), 2, Theme.White);

        AddRegion(
            area,
            drag: (x, y) => SetCenter(
                ((Math.Clamp(x - area.X, 0, area.Width) * MinimapReduction) - (MapOverview.MinimapWidth / 2)) * OverviewScale,
                Math.Clamp(y - area.Y, 0, area.Height) * MinimapReduction * OverviewScale),
            help: "Minikarte: klicken oder ziehen (N blendet sie aus)",
            sound: null);
        Pin(canvas, pin, pinned: !folded, ToggleMinimap, folded ? "Minikarte anheften (N)" : "Minikarte ausblenden (N)");
    }

    private bool _minimapPeek;

    private void ToggleMinimap()
    {
        _minimapPeek = false;
        Ui.Settings.Minimap = !Ui.Settings.Minimap;
        Ui.SaveSettings();
    }

    // The overview in owner colours, made again each month, after a change of the map and on turning it.
    private RgbaImage MinimapPicture(int width, int height)
    {
        if (!_minimapWatching)
        {
            _minimapWatching = true;
            _state.MapChanged += () => _minimapSource = null;
        }

        if (_minimapSource is null || _minimapDate.Month != _state.Date.Month || _minimapRotation != Rotation)
        {
            _minimapDate = _state.Date;
            _minimapRotation = Rotation;
            _minimapSource = MapOverview.RenderMinimap(_state.Session, MinimapMode.Owner, null, Rotation);
            _minimap = null;
        }

        if (_minimap is null || _minimap.Width != width || _minimap.Height != height)
        {
            _minimap = Reduce(_minimapSource, width, height);
        }

        return _minimap;
    }

    /// <summary>Box filter: every target pixel is the mean of the source pixels it covers.</summary>
    internal static RgbaImage Reduce(RgbaImage source, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(source);
        var target = new RgbaImage(Math.Max(1, width), Math.Max(1, height));
        for (var ty = 0; ty < target.Height; ty++)
        {
            var y0 = ty * source.Height / target.Height;
            var y1 = Math.Max(y0 + 1, (ty + 1) * source.Height / target.Height);
            for (var tx = 0; tx < target.Width; tx++)
            {
                var x0 = tx * source.Width / target.Width;
                var x1 = Math.Max(x0 + 1, (tx + 1) * source.Width / target.Width);
                long r = 0, g = 0, b = 0, count = 0;
                for (var sy = y0; sy < y1; sy++)
                {
                    for (var sx = x0; sx < x1; sx++)
                    {
                        var o = ((sy * source.Width) + sx) * 4;
                        r += source.Pixels[o];
                        g += source.Pixels[o + 1];
                        b += source.Pixels[o + 2];
                        count++;
                    }
                }

                target.SetPixel(tx, ty, (byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
            }
        }

        return target;
    }
}
