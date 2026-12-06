using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The modern overview map (not in the original): click or drag to look somewhere else.</summary>
public sealed partial class OverviewWindow
{
    private const int ModernWidth = MapWidth + 16;
    private const int ModernHeight = MapHeight + 116;

    private static readonly string[] ModeNames = ["Besitzer", "Art", "Lage", "Natur", "Auslastung"];

    private void PaintModern(UiCanvas canvas, GameState state, MainWindow main)
    {
        ModernFrame(canvas, "Übersichtskarte");
        var each = (Width - 16) / ModeNames.Length;
        for (var i = 0; i < ModeNames.Length; i++)
        {
            var mode = (MinimapMode)i;
            ModernButton(canvas, new UiRect(8 + (i * each), 41, each - 3, 26), ModeNames[i], () => SetMode(mode), Mode == mode, flat: true);
        }

        const int top = 74;
        var (viewX, viewY, viewWidth, viewHeight) = ScrollTo(state, main);
        var area = canvas.Sub(8, top, MapWidth, MapHeight);
        area.DrawPart(_map!, _scrollX, _scrollY, MapWidth, MapHeight, 0, 0);
        area.Outline(new UiRect(viewX - _scrollX, viewY - _scrollY, viewWidth, viewHeight), 3, Theme.White);
        area.Outline(new UiRect(viewX - _scrollX - 1, viewY - _scrollY - 1, viewWidth + 2, viewHeight + 2), 4, Theme.Panel, 150);
        AddRegion(
            new UiRect(8, top, MapWidth, MapHeight),
            drag: (x, y) =>
            {
                // Keep the map still while dragging, otherwise it would run away under the mouse.
                _follow = false;
                main.SetCenter((x - 8 + _scrollX - (MapOverview.MinimapWidth / 2)) * WorldScale, (y - top + _scrollY) * WorldScale);
            });
        var centre = new UiRect(Width - 114, Height - 30, 106, 24);
        ModernButton(canvas, centre, "Zum Ausschnitt", () => _follow = true);
        Type.Draw(canvas, "Mausrad verschiebt die Karte", 10, Height - 27, Theme.Muted, FontFace.Small);
    }
}
