using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The modern pause card (not in the original); a click continues the game.</summary>
public sealed partial class PauseWindow
{
    private const int ModernWidth = 260;
    private const int ModernHeight = 96;

    private void PaintModern(UiCanvas canvas)
    {
        Glass(canvas, new UiRect(0, 0, Width, Height));
        Type.Draw(canvas, "Pause", Width / 2, 14, Theme.White, FontFace.Title, TextAlign.Center);
        Type.Draw(canvas, "Klicken, um weiterzuspielen", Width / 2, 56, Theme.Muted, align: TextAlign.Center);
        AddRegion(new UiRect(0, 0, Width, Height), Close);
    }
}

public sealed partial class ExitWindow
{
    private const int ModernWidth = 340;
    private const int ModernHeight = 134;

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, "Beenden");
        var y = 44;
        foreach (var line in Type.Wrap(Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTExitlabel_", 1, "Spiel beenden?"), Width - 28).Take(2))
        {
            Type.Draw(canvas, line, Width / 2, y, Theme.Text, align: TextAlign.Center);
            y += 18;
        }

        ModernButton(canvas, new UiRect(14, 90, 150, 30), "Weiterspielen", Close);
        ModernButton(canvas, new UiRect(176, 90, 150, 30), "Beenden", Ui.Quit, tint: Theme.Accent);
    }
}

public sealed partial class FileWindow
{
    private const int ModernWidth = 400;
    private const int ModernHeight = 368;
    private const int ModernRows = 7;

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, "Spielstände");
        ModernButton(canvas, new UiRect(12, 42, 100, 28), "Laden", () => _saving = false, !_saving, flat: true);
        ModernButton(canvas, new UiRect(116, 42, 100, 28), "Speichern", () => _saving = true, _saving, flat: true);

        var files = Ui.SaveFiles();
        var entries = files.Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        if (_saving)
        {
            entries.Insert(0, "Neuer Spielstand");
        }

        _first = Math.Clamp(_first, 0, Math.Max(0, entries.Count - ModernRows));
        for (var i = 0; i < ModernRows && _first + i < entries.Count; i++)
        {
            var index = _first + i;
            var row = new UiRect(12, 78 + (i * 29), Width - 24, 27);
            ModernButton(canvas, row, string.Empty, () => _selected = index, index == _selected, flat: true);
            Type.Draw(canvas, Type.Fit(entries[index], row.Width - 20), row.X + 10, row.Y + 4, Theme.White);
        }

        if (entries.Count == 0)
        {
            Type.Draw(canvas, "Es gibt noch keinen Spielstand.", Width / 2, 150, Theme.Muted, align: TextAlign.Center);
        }

        ModernButton(canvas, new UiRect(12, 286, 170, 32), Doomed ? "Wirklich löschen?" : "Löschen", Delete, enabled: SelectedFile is not null, tint: Doomed ? Theme.Bad : null);
        ModernButton(canvas, new UiRect(Width - 142, 286, 130, 32), _saving ? "Speichern" : "Laden", Confirm, enabled: _selected >= 0 && _selected < entries.Count, tint: Theme.Accent);
        canvas.Round(new UiRect(12, 326, Width - 24, 1), 0, Theme.White, 26);
        ModernButton(canvas, new UiRect(12, 332, 120, 28), "Neues Spiel", Ui.ShowStartScreen);
        ModernButton(canvas, new UiRect(138, 332, 120, 28), "Beenden", () => Ui.Open(() => new ExitWindow(Ui)));
    }
}
