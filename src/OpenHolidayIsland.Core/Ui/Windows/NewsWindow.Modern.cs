using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The television in the modern look (not in the original).</summary>
public sealed partial class NewsWindow
{
    private const int ModernWidth = 376;
    private const int ModernHeight = 468;
    private const int ScreenArea = 268;

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, "Nachrichten");
        var screen = canvas.Sub(12, 40, StudioWidth, ScreenArea);
        if (_player is not null)
        {
            screen.DrawFilm(_player.Frame, new UiRect(FilmX, FilmY, _player.Frame.Width, _player.Frame.Height), Ui.Settings.Films, Ui.Settings);
        }
        else
        {
            // without the outermost pixels, a light edge of the picture
            PaintStudio(screen.Sub(1, 1, StudioWidth - 2, ScreenArea - 1).Sub(-1, -1, StudioWidth, ScreenArea + 1), ScreenArea + 1);
        }

        var y = 316;
        if (_item is not null)
        {
            Type.Draw(canvas, Ui.FormatDate(_item.Date), 16, y, Theme.Muted, FontFace.Small);
        }

        y += 18;
        foreach (var line in Type.Wrap(_item is null ? "Keine Nachrichten." : Ui.NewsText(_item), Width - 32).Take(3))
        {
            Type.Draw(canvas, line, 16, y, Theme.Text);
            y += 19;
        }

        if (_item is not null)
        {
            var name = Ui.State?.Rules.Get(_item.BuildingType)?.Name;
            if (_item.Kind == EventKind.Bankruptcy)
            {
                name = $"Konkursmasse von {Ui.OwnerName(_item.Subject)}";
            }

            var price = Invites(_item) ? $"ab {Ui.Money(_item.Cost)}" : null;
            var caption = string.Join("  ·  ", new[] { name, name is null ? null : price }.Where(t => t is not null));
            if (caption.Length > 0)
            {
                Type.Draw(canvas, Type.Fit(caption, Width - 32, FontFace.Strong), 16, y + 2, Theme.Warn, FontFace.Strong);
            }
        }

        var buttons = Height - 42;
        if (_item is { } offer && Invites(offer))
        {
            ModernButton(canvas, new UiRect(16, buttons, 164, 30), "Verzichten", Close);
            ModernButton(canvas, new UiRect(196, buttons, 164, 30), "Zur Auktion", Attend, tint: Theme.Accent);
        }
        else
        {
            if (Ui.News.Count > 1)
            {
                ModernButton(canvas, new UiRect(16, buttons, 90, 30), "‹ Älter", () => Browse(1), enabled: _index < Ui.News.Count - 1);
                ModernButton(canvas, new UiRect(Width - 106, buttons, 90, 30), "Neuer ›", () => Browse(-1), enabled: _index > 0);
            }

            ModernButton(canvas, new UiRect((Width - 110) / 2, buttons, 110, 30), "OK", Close, tint: Theme.Accent);
        }
    }
}
