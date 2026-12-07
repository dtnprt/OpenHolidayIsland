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
    private const int ModernWidth = 640;
    private const int PreviewPanel = 220;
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

        var offset = _saving ? 1 : 0; // the new save comes first
        var listWidth = Width - 24 - PreviewPanel - 12;
        _first = Math.Clamp(_first, 0, Math.Max(0, entries.Count - ModernRows));
        for (var i = 0; i < ModernRows && _first + i < entries.Count; i++)
        {
            var index = _first + i;
            var row = new UiRect(12, 78 + (i * 29), listWidth, 27);
            ModernButton(canvas, row, string.Empty, () => _selected = index, index == _selected, flat: true);
            var known = index >= offset ? Ui.SaveSummaryOf(files[index - offset]) : null;
            var date = known is { } k ? Ui.FormatDate(k.Summary.Date) : string.Empty;
            var dateWidth = date.Length > 0 ? Type.Measure(date, FontFace.Small) + 12 : 0;
            Type.Draw(canvas, Type.Fit(entries[index], row.Width - 20 - dateWidth), row.X + 10, row.Y + 4, Theme.White);
            if (date.Length > 0)
            {
                Type.Draw(canvas, date, row.Right - 10, row.Y + 6, Theme.Muted, FontFace.Small, TextAlign.Right);
            }
        }

        PaintPreview(canvas, new UiRect(Width - 12 - PreviewPanel, 78, PreviewPanel, (ModernRows * 29) - 2), files, offset);

        if (entries.Count == 0)
        {
            Type.Draw(canvas, "Es gibt noch keinen Spielstand.", Width / 2, 150, Theme.Muted, align: TextAlign.Center);
        }

        ModernButton(canvas, new UiRect(12, 286, 170, 32), Doomed ? "Wirklich löschen?" : "Löschen", Delete, enabled: SelectedFile is not null, tint: Doomed ? Theme.Bad : null);
        ModernButton(canvas, new UiRect(Width - 142, 286, 130, 32), _saving ? "Speichern" : "Laden", Confirm, enabled: _selected >= 0 && _selected < entries.Count, tint: Theme.Accent);
        canvas.Round(new UiRect(12, 326, Width - 24, 1), 0, Theme.White, 26);
        ModernButton(canvas, new UiRect(12, 332, 120, 28), "Neues Spiel", Ui.ShowStartScreen);
        ModernButton(canvas, new UiRect(138, 332, 120, 28), "Beenden", () => Ui.Open(() => new ExitWindow(Ui)));

        // sync with a server (not original); its state beside the button
        var sync = Ui.Sync;
        var label = sync.Account is null ? "Abgleich …" : sync.Busy ? "Gleiche ab …" : "Abgleich";
        ModernButton(canvas, new UiRect(Width - 142, 332, 130, 28), label, () => Ui.Open(() => new SyncWindow(Ui)), help: "Spielstände mit einem Server abgleichen");
        if (sync.Status.Length > 0)
        {
            Type.Draw(canvas, Type.Fit(sync.Status, Width - 420, FontFace.Small), Width - 152, 338, sync.Failed ? Theme.Bad : Theme.Muted, FontFace.Small, TextAlign.Right);
        }
    }

    // The chosen save: its island, date, money and guests.
    private void PaintPreview(UiCanvas canvas, UiRect area, IReadOnlyList<string> files, int offset)
    {
        canvas.Round(area, Theme.SmallRadius, Theme.White, 12);
        var index = _selected - offset;
        if (index < 0 || index >= files.Count)
        {
            var hint = _saving && _selected == 0 ? "Neuer Spielstand" : "Spielstand wählen";
            Type.Draw(canvas, hint, area.X + (area.Width / 2), area.Y + (area.Height / 2) - 8, Theme.Muted, align: TextAlign.Center);
            return;
        }

        if (Ui.SaveSummaryOf(files[index]) is not { } known)
        {
            var text = GameUi.IsOriginalSave(files[index]) ? "Spielstand des Originals" : "Keine Angaben";
            Type.Draw(canvas, text, area.X + (area.Width / 2), area.Y + (area.Height / 2) - 8, Theme.Muted, align: TextAlign.Center);
            return;
        }

        var y = area.Y + 8;
        if (known.Picture is { } picture)
        {
            var scale = Math.Min(1.0, (area.Width - 16.0) / picture.Width);
            var size = new UiRect(area.X + ((area.Width - (int)(picture.Width * scale)) / 2), y, (int)(picture.Width * scale), (int)(picture.Height * scale));
            canvas.DrawScaled(picture, new UiRect(0, 0, picture.Width, picture.Height), size);
            y = size.Bottom + 8;
        }

        var summary = known.Summary;
        var scenario = Path.GetFileNameWithoutExtension(summary.Scenario);
        void Line(string label, string value)
        {
            Type.Draw(canvas, label, area.X + 10, y, Theme.Muted, FontFace.Small);
            Type.Draw(canvas, Type.Fit(value, area.Width - 100, FontFace.Small), area.Right - 10, y, Theme.White, FontFace.Small, TextAlign.Right);
            y += 18;
        }

        Line("Karte", scenario);
        Line("Datum", Ui.FormatDate(summary.Date));
        Line("Guthaben", Ui.Money(summary.Money));
        Line("Urlauber", GameUi.Number(summary.Guests));
    }
}
