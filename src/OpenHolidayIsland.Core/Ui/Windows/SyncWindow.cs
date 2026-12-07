using OpenHolidayIsland.Core.Sync;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// Sync of the saves with a Campsite server (not original, only in the modern interface): pairing with a code shown here
/// and confirmed on the server's page, automatic runs, saves changed on two devices.
/// </summary>
public sealed class SyncWindow : UiWindow
{
    private const int ConflictRows = 4;

    private bool _editing;
    private string _server;

    public SyncWindow(GameUi ui)
        : base(ui)
    {
        _server = ui.Settings.SyncServer;
        _editing = ui.Sync.Account is null && _server.Length == 0;
    }

    public override int Width => 560;

    public override int Height => 380;

    public override bool Modal => true;

    public override bool WantsText => _editing;

    /// <summary>The address in the entry field.</summary>
    public string Server => _server;

    public override bool Character(char character)
    {
        if (!_editing || char.IsControl(character) || char.IsWhiteSpace(character) || _server.Length >= 120)
        {
            return _editing;
        }

        _server += character;
        Ui.Invalidate();
        return true;
    }

    public override bool Key(UiKey key)
    {
        switch (key)
        {
            case UiKey.Backspace when _editing:
                _server = _server.Length > 0 ? _server[..^1] : _server;
                break;
            case UiKey.Enter when _editing:
                Pair();
                break;
            case UiKey.Escape when _editing && _server.Length > 0:
                _editing = false;
                break;
            case UiKey.Escape or UiKey.Enter:
                Close();
                break;
            default:
                return _editing;
        }

        Ui.Invalidate();
        return true;
    }

    /// <summary>Starts pairing with the entered server.</summary>
    public void Pair()
    {
        _editing = false;
        Ui.Settings.SyncServer = _server.Trim();
        Ui.SaveSettings();
        Ui.Sync.Pair(_server, GameUi.DeviceName);
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        var sync = Ui.Sync;
        ModernFrame(canvas, "Spielstände abgleichen");
        Type.Draw(canvas, "Hält die Spielstände auf mehreren Geräten gleich (Campsite-Server, nicht Original).", 16, 44, Theme.Muted, FontFace.Small);
        if (sync.Account is { } account)
        {
            PaintPaired(canvas, sync, account);
        }
        else if (sync.Pairing is { } pairing)
        {
            Type.Draw(canvas, "Auf einem anderen Gerät öffnen und den Code eingeben:", 16, 80, Theme.Text);
            Type.Draw(canvas, Type.Fit(pairing.Url.Length > 0 ? pairing.Url : pairing.Server + "/pair", Width - 32), 16, 104, Theme.Accent, FontFace.Strong);
            Type.Draw(canvas, pairing.Code, Width / 2, 150, Theme.White, FontFace.Display, TextAlign.Center);
            Type.Draw(canvas, "Das Spiel wartet auf die Bestätigung …", Width / 2, 212, Theme.Muted, FontFace.Small, TextAlign.Center);
            ModernButton(canvas, new UiRect((Width / 2) - 65, 240, 130, 28), "Abbrechen", sync.CancelPairing);
        }
        else
        {
            PaintServer(canvas, sync.Busy || Ui.Sync.Status == "Kopple …");
        }

        var status = sync.Status;
        if (sync.LastSync is { } last && !sync.Failed && !sync.Busy)
        {
            status += $" um {last:HH:mm} Uhr";
        }

        Type.Draw(canvas, Type.Fit(status, Width - 190), 16, Height - 38, sync.Failed ? Theme.Bad : Theme.Muted);
        ModernButton(canvas, new UiRect(Width - 146, Height - 46, 130, 32), "Fertig", Close, tint: Theme.Accent);
    }

    private void PaintServer(UiCanvas canvas, bool waiting)
    {
        Type.Draw(canvas, "Adresse des Servers", 16, 80, Theme.Text);
        var field = new UiRect(16, 102, Width - 32, 32);
        canvas.Round(field, Theme.SmallRadius, Theme.White, _editing ? 40 : 20);
        AddRegion(field, () => _editing = true, sound: null);
        var shown = _server.Length > 0 || _editing ? _server + (_editing ? "|" : string.Empty) : "https://…";
        Type.Draw(canvas, Type.Fit(shown, field.Width - 20), field.X + 10, field.Y + 7, _server.Length > 0 ? Theme.White : Theme.Muted);
        Type.Draw(canvas, "Das Gerät bekommt einen Code, den man auf der Seite des Servers bestätigt; kein Passwort nötig.", 16, 144, Theme.Muted, FontFace.Small);
        ModernButton(canvas, new UiRect(16, 172, 160, 30), "Gerät koppeln", Pair, enabled: _server.Trim().Length > 0 && !waiting, tint: Theme.Accent);
    }

    private void PaintPaired(UiCanvas canvas, SaveSync sync, SyncAccount account)
    {
        Type.Draw(canvas, Type.Fit($"Verbunden mit {account.Server} als {account.User}", Width - 32), 16, 76, Theme.Text);
        Switch(canvas, 16, 104, "Von selbst abgleichen", Ui.Settings.SyncAutomatic, () =>
        {
            Ui.Settings.SyncAutomatic = !Ui.Settings.SyncAutomatic;
            Ui.SaveSettings();
        }, width: 240);
        ModernButton(canvas, new UiRect(Width - 296, 100, 150, 30), sync.Busy ? "Gleiche ab …" : "Jetzt abgleichen", () => Ui.SyncNow(), enabled: !sync.Busy);
        ModernButton(canvas, new UiRect(Width - 140, 100, 124, 30), "Trennen", sync.Disconnect, flat: true, help: "Dieses Gerät abmelden; die Spielstände bleiben");

        if (sync.Conflicts.Count == 0)
        {
            Type.Draw(canvas, "Spielstände liegen im Ordner", 16, 152, Theme.Muted, FontFace.Small);
            Type.Draw(canvas, Type.Fit(Ui.GamesDirectory, Width - 32, FontFace.Small), 16, 170, Theme.Text, FontFace.Small);
            return;
        }

        Type.Draw(canvas, "Auf zwei Geräten geändert – welcher Stand gilt?", 16, 146, Theme.Warn);
        var y = 172;
        foreach (var key in sync.Conflicts.Take(ConflictRows))
        {
            var row = new UiRect(16, y, Width - 32, 30);
            canvas.Round(row, Theme.SmallRadius, Theme.White, 12);
            Type.Draw(canvas, Type.Fit(Path.GetFileNameWithoutExtension(key), row.Width - 290), row.X + 10, row.Y + 6, Theme.White);
            ModernButton(canvas, new UiRect(row.Right - 272, row.Y + 3, 130, 24), "Dieser hier", () => Resolve(key, SyncChoice.KeepLocal), flat: true);
            ModernButton(canvas, new UiRect(row.Right - 138, row.Y + 3, 130, 24), "Vom Server", () => Resolve(key, SyncChoice.KeepServer), flat: true);
            y += 34;
        }

        if (sync.Conflicts.Count > ConflictRows)
        {
            Type.Draw(canvas, $"und {sync.Conflicts.Count - ConflictRows} weitere", 16, y + 2, Theme.Muted, FontFace.Small);
        }
    }

    private void Resolve(string key, SyncChoice choice)
    {
        Ui.Sync.Choose(key, choice);
        Ui.SyncNow();
    }
}
