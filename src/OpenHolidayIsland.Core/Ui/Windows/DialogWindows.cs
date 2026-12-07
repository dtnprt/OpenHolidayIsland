namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The PAUSE picture; a click continues the game.</summary>
public sealed partial class PauseWindow : UiWindow
{
    public PauseWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 345;

    public override int Height => Modern ? ModernHeight : 210;

    public override void Close() => Ui.SetPaused(false);

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("PAUSE1"), 0, 0, Width, Height, 0, 0);
        AddRegion(new UiRect(0, 0, Width, Height), Close);
    }
}

/// <summary>"Holiday Island verlassen?" (EXITFORM.BMP).</summary>
public sealed partial class ExitWindow : UiWindow
{
    public ExitWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 186;

    public override int Height => Modern ? ModernHeight : 85;

    public override bool Modal => true;

    public override bool Key(UiKey key)
    {
        if (key == UiKey.Enter)
        {
            Ui.Quit();
        }
        else if (key == UiKey.Escape)
        {
            Close();
        }

        return true;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("EXITFORM"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, "HOLIDAY ISLAND");
        var y = 22;
        foreach (var line in TextLayout.Wrap(Ui.Font, Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTExitlabel_", 1, "Spiel beenden?"), Width - 16).Take(2))
        {
            Ui.Font.DrawCentered(canvas, line, 0, Width - 1, y, FontColor.White);
            y += 15;
        }

        Button(canvas, new UiRect(10, 60, 80, 16), Ui.Quit, "EXITBUPR", label: Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTok_", 1, "OK"));
        Button(canvas, new UiRect(98, 60, 80, 16), Close, "EXITBUPR", label: Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTAbbruch_", 1, "Abbruch"));
    }
}

/// <summary>DATEIMENÜ: load, save, new game, quit.</summary>
public sealed partial class FileWindow : UiWindow
{
    private const int Rows = 7;

    private int _selected = -1;
    private int _first;
    private bool _saving;
    private string? _doomed; // the save game whose deletion waits for the second click

    public FileWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 202;

    public override int Height => Modern ? ModernHeight : 210;

    public override void Wheel(int x, int y, int delta) => _first = Math.Max(0, _first - delta);

    /// <summary>Chooses an entry of the list (in the loading list the first save is 0).</summary>
    public void Select(int index) => _selected = index;

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        // the expansion's menu (DATWIN1D) has one more button: deleting a save game
        var expansion = Ui.Installation.HasUpgrade;
        canvas.DrawPart(Ui.Assets.Image(expansion ? "DATWIN1D" : "DATWIN1C"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, S("_TXTDateimenueueberschrift_", "DATEIMENÜ"));
        Push(canvas, 49, S("_TXTLaden_", "Laden"), () => _saving = false);
        Push(canvas, 71, S("_TXTSichern_", "Speichern"), () => _saving = true);
        Push(canvas, 113, S("_TXTNeuesSpiel_", "Neues Spiel"), Ui.ShowStartScreen);
        Push(canvas, 135, S("_TXTQuit_", "Beenden"), () => Ui.Open(() => new ExitWindow(Ui)));
        if (expansion)
        {
            Push(canvas, 157, Doomed ? "Wirklich?" : German(S("_TXTLoeschen_", "Löschen")), Delete);
        }

        Push(canvas, 186, S("_TXTAbbruch_", "Abbruch"), Close);
        var ok = new UiRect(106, 186, 77, 17);
        Button(canvas, ok, Confirm, "DATB1PR", label: _saving ? "Speichern" : "Laden");

        var files = Ui.SaveFiles();
        var entries = files.Select(f => Path.GetFileNameWithoutExtension(f)).ToList();
        if (_saving)
        {
            entries.Insert(0, "<neu>");
        }

        _first = Math.Clamp(_first, 0, Math.Max(0, entries.Count - Rows));
        for (var i = 0; i < Rows && _first + i < entries.Count; i++)
        {
            var index = _first + i;
            var y = 47 + (i * 15);
            Ui.Font.Draw(canvas.Sub(96, y, 96, 15), entries[index], 3, 0, index == _selected ? FontColor.White : FontColor.Black);
            AddRegion(new UiRect(96, y, 96, 15), () => _selected = index);
        }

        // the background of the menu (DATWIN1C of the base game, 1040:12B1, and DATWIN1D) holds no arrows
        canvas.DrawPart(Ui.Assets.Image("DATUP"), 0, 0, 28, 16, 130, 25);
        canvas.DrawPart(Ui.Assets.Image("DATDOW"), 0, 0, 28, 16, 130, 159);

        Button(canvas, new UiRect(130, 25, 28, 16), () => _first--, "DATUPPR", repeat: true);
        Button(canvas, new UiRect(130, 159, 28, 16), () => _first++, "DATDOWPR", repeat: true);
    }

    private string S(string marker, string fallback) => Ui.Assets.TextAfter("SONSTIGE.TXT", marker, 1, fallback);

    private void Push(UiCanvas canvas, int y, string label, Action click) =>
        Button(canvas, new UiRect(8, y, 77, 17), click, "DATB1PR", label: label);

    // SONSTIGE.TXT spells the word without umlaut
    private static string German(string label) => label == "Loeschen" ? "Löschen" : label;

    private string? SelectedFile
    {
        get
        {
            var files = Ui.SaveFiles();
            var index = _selected - (_saving ? 1 : 0);
            return index >= 0 && index < files.Count ? files[index] : null;
        }
    }

    private bool Doomed => _doomed is not null && _doomed == SelectedFile;

    private void Delete()
    {
        if (SelectedFile is not { } file)
        {
            return;
        }

        if (GameUi.IsOriginalSave(file))
        {
            Ui.ShowMessage("Spielstände des Originals werden hier nicht gelöscht.");
            return;
        }

        if (!Doomed)
        {
            _doomed = file;
            return;
        }

        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.ShowMessage($"Fehler: {ex.Message}");
        }

        _doomed = null;
        _selected = -1;
    }

    private void Confirm()
    {
        var files = Ui.SaveFiles();
        try
        {
            if (_saving)
            {
                if (Ui.State is null)
                {
                    return;
                }

                var index = _selected - 1;
                var name = index >= 0 && index < files.Count
                    ? Path.GetFileNameWithoutExtension(files[index])
                    : $"Spiel {Ui.State.Date:yyyy-MM-dd} {DateTime.Now:HHmmss}";
                Ui.SaveGame(name);
                Close();
            }
            else if (_selected >= 0 && _selected < files.Count)
            {
                Ui.LoadGame(files[_selected]);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Ui.ShowMessage($"Fehler: {ex.Message}");
        }
    }
}
