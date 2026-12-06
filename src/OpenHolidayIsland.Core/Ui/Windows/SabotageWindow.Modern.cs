using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The sabotage catalogue in the modern look (not in the original).</summary>
public sealed partial class SabotageWindow
{
    private const int ModernWidth = 520;
    private const int ModernHeight = 340;

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, "Sabotage");
        var entries = Entries;
        for (var i = 0; i < entries.Count && i < 9; i++)
        {
            var index = i;
            var row = new UiRect(10, 42 + (i * 29), 160, 27);
            ModernButton(canvas, row, string.Empty, () => _selected = index, i == _selected, flat: true);
            Type.Draw(canvas, Type.Fit(entries[i].Name, 144), row.X + 9, row.Y + 4, Theme.White);
        }

        if (_selected >= entries.Count)
        {
            return;
        }

        var entry = entries[_selected];
        canvas.DrawPart(Ui.Assets.Image(entry.Picture), 0, 0, 126, 127, 182, 44);
        Type.Draw(canvas, entry.Name, 322, 44, Theme.White, FontFace.Strong);
        Type.Draw(canvas, Ui.Assets.Text("SABOTAGE.TXT", 1, "Kosten:"), 322, 72, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, Ui.Money(entry.Cost), 322, 89, Theme.Warn);
        Type.Draw(canvas, Ui.Assets.Text("SABOTAGE.TXT", 0, "Anwendbar auf:"), 322, 117, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, Type.Fit(entry.Target, Width - 334), 322, 134, Theme.Text);
        var y = 184;
        foreach (var line in Type.Wrap(Ui.Localize(entry.Description), Width - 196).Take(5))
        {
            Type.Draw(canvas, line, 182, y, Theme.Text);
            y += 19;
        }

        var affordable = Ui.State is { } state && entry.Cost <= state.Money;
        ModernButton(canvas, new UiRect(Width - 152, Height - 44, 140, 32), "Ziel wählen", Choose, enabled: affordable, tint: affordable ? Theme.Accent : null);
    }
}
