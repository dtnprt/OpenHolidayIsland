using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The modern options (not in the original), with the switch back to the original look.</summary>
public sealed partial class OptionsWindow
{
    private const int ModernWidth = 560;
    private const int ModernHeight = 512;
    private static readonly string[] AutoSaveNames = ["aus", "monatlich", "quartalsweise", "jährlich"]; // order of AutoSaveInterval
    private static readonly string[] FilmNames = ["Zeilenfilm", "Weicher Film", "Pixelfilm"]; // order of FilmFilter

    private void PaintModern(UiCanvas canvas)
    {
        var s = Ui.Settings;
        ModernFrame(canvas, "Optionen");
        ModernButton(canvas, new UiRect(Width - 112, 6, 74, 22), "Debug …", Ui.ToggleDebug, help: "Alle Parameter (F12)");
        ModernButton(canvas, new UiRect(Width - 266, 6, 148, 22), s.Credits ? $"Währung: {GameUi.CreditsSign} Credits" : "Währung: DM", () => s.Credits = !s.Credits, help: "Holiday-Credits oder DM");
        var saving = (int)s.AutoSave;
        ModernButton(canvas, new UiRect(100, 6, 188, 22), $"Auto-Save: {AutoSaveNames[saving]}", () => s.AutoSave = (AutoSaveInterval)((saving + 1) % AutoSaveNames.Length), help: "Spielstand von selbst sichern");
        const int left = 16, right = 296, column = 248;

        Heading(canvas, left, 44, "Ton");
        Switch(canvas, left, 66, "Musik", s.Music, () => s.Music = !s.Music, width: 76);
        PaintSoundFont(canvas, new UiRect(left + 92, 64, column - 92, 24));
        var tracks = Ui.MusicTracks;
        var track = Math.Clamp(s.MusicTrack, 0, tracks.Count - 1);
        ModernStepper(canvas, new UiRect(left, 94, column - 100, 26), tracks[track].Title, d =>
        {
            s.MusicTrack = (track + d + tracks.Count) % tracks.Count;
            s.Music = true;
        });
        var sequence = s.TracksOff == 0;
        ModernButton(canvas, new UiRect(left + column - 94, 94, 94, 26), sequence ? "Nacheinander" : "Wiederholen",
            () => s.TracksOff = sequence ? (1 << tracks.Count) - 1 : 0, help: "Alle Stücke nacheinander oder nur das gewählte");
        ModernSlider(canvas, new UiRect(left, 124, column, 22), s.MusicVolume, v => s.MusicVolume = v);
        Switch(canvas, left, 154, "Geräusche", s.Sounds, () => s.Sounds = !s.Sounds);
        ModernSlider(canvas, new UiRect(left, 178, column, 22), s.SoundVolume, v => s.SoundVolume = v);
        Switch(canvas, left, 208, "Sprachausgabe", s.Speech, () => s.Speech = !s.Speech);
        ModernSlider(canvas, new UiRect(left, 232, column, 22), s.SpeechVolume, v => s.SpeechVolume = v);

        Heading(canvas, left, 264, "Spielgeschwindigkeit");
        ModernSlider(canvas, new UiRect(left, 286, column, 22), s.GameSpeed, v => s.GameSpeed = v);

        Heading(canvas, left, 318, "Gebäudeumrandung");
        (string Label, BorderMode Mode)[] borders = [("Besitzer", BorderMode.Owner), ("Auslastung", BorderMode.Utilisation), ("Keine", BorderMode.None)];
        for (var i = 0; i < borders.Length; i++)
        {
            var mode = borders[i].Mode;
            ModernButton(canvas, new UiRect(left + (i * 83), 340, 80, 26), borders[i].Label, () => s.Border = mode, s.Border == mode);
        }

        Heading(canvas, right, 44, "Nachrichten");
        Switch(canvas, right, 64, "Auktionen", s.NewsAuctions, () => s.NewsAuctions = !s.NewsAuctions);
        Switch(canvas, right, 86, "Neue Gebäude", s.NewsBuildings, () => s.NewsBuildings = !s.NewsBuildings);
        Switch(canvas, right, 108, "Sabotage", s.NewsSabotage, () => s.NewsSabotage = !s.NewsSabotage);
        Switch(canvas, right, 130, "Gratulationen", s.NewsCongratulations, () => s.NewsCongratulations = !s.NewsCongratulations);

        Heading(canvas, right, 158, "Sonstiges");
        Switch(canvas, right + 128, 157, "Minikarte", s.Minimap, () => s.Minimap = !s.Minimap, width: 120);
        Switch(canvas, right, 180, "Jahresbilanz zeigen", s.YearBalance, () => s.YearBalance = !s.YearBalance);
        Switch(canvas, right, 202, "Auktion wartet", s.AuctionWaits, () => s.AuctionWaits = !s.AuctionWaits);
        Switch(canvas, right, 224, "Hilfe an Knöpfen", s.ButtonHelp, () => s.ButtonHelp = !s.ButtonHelp);
        Switch(canvas, right, 246, "Animationen", s.Animations, () => s.Animations = !s.Animations);
        Switch(canvas, right, 268, "Katastrophen", s.Catastrophes, () => s.Catastrophes = !s.Catastrophes);
        Switch(canvas, right, 290, "Mausrad zoomt", s.WheelZooms, () => s.WheelZooms = !s.WheelZooms);

        Heading(canvas, right, 318, "Oberfläche");
        Switch(canvas, right + 128, 317, "Vollbild", s.Fullscreen, Ui.ToggleFullscreen, width: 120);
        ModernButton(canvas, new UiRect(right, 340, 120, 26), "Modern", () => s.Modern = true, active: true);
        ModernButton(canvas, new UiRect(right + 124, 340, 124, 26), "Original", () => s.Modern = false);

        var films = (int)s.Films;
        ModernStepper(canvas, new UiRect(414, 376, 130, 26), FilmNames[films], d => s.Films = (FilmFilter)((films + d + FilmNames.Length) % FilmNames.Length));

        Heading(canvas, left, 380, "Knopfleiste");
        (string Label, ToolbarSide Side)[] sides = [("Unten", ToolbarSide.Bottom), ("Oben", ToolbarSide.Top), ("Links", ToolbarSide.Left), ("Rechts", ToolbarSide.Right)];
        for (var i = 0; i < sides.Length; i++)
        {
            var side = sides[i].Side;
            ModernButton(canvas, new UiRect(112 + (i * 74), 376, 70, 26), sides[i].Label, () => s.Toolbar = side, s.Toolbar == side);
        }

        PaintUpdates(canvas, left, 414);

        canvas.Round(new UiRect(12, 452, Width - 24, 1), 0, Theme.White, 26);
        const double range = 1 - UiSettings.LeastWindowOpacity;
        Type.Draw(canvas, $"Deckkraft {Math.Round(s.WindowOpacity * 100)} %", left, 470, Theme.Muted);
        ModernSlider(canvas, new UiRect(left + 108, 469, 110, 22), (s.WindowOpacity - UiSettings.LeastWindowOpacity) / range, v => s.WindowOpacity = UiSettings.LeastWindowOpacity + (v * range));
        PaintSize(canvas, new UiRect(244, 467, 156, 26));
        ModernButton(canvas, new UiRect(Width - 146, 464, 130, 32), "Fertig", Close, tint: Theme.Accent);
    }

    private void PaintUpdates(UiCanvas canvas, int left, int y)
    {
        var s = Ui.Settings;
        Switch(canvas, left, y, "Nach Updates suchen", s.CheckUpdates, () => s.CheckUpdates = !s.CheckUpdates, width: 200);
        Switch(canvas, left + 210, y, "Vorabversionen", s.UpdatePrereleases, () => s.UpdatePrereleases = !s.UpdatePrereleases, width: 150);
        ModernButton(canvas, new UiRect(Width - 146, y - 4, 130, 30), "High-Score", Ui.ShowHighscores);
        ModernButton(canvas, new UiRect(Width - 146, y + 28, 130, 26), "Mitwirkende", () => Ui.Open(() => new CreditsWindow(Ui)), flat: true);
        var version = Updates.UpdateVersion.TryParse(GameUi.CurrentVersion);
        if (Ui.UpdateStatus.Length > 0)
        {
            Type.Draw(canvas, Type.Fit(Ui.UpdateStatus, 180), Width - 160, y + 30, Theme.Muted, align: TextAlign.Right);
        }

        if (Ui.AvailableUpdate is { } release)
        {
            ModernButton(canvas, new UiRect(left, y + 26, 300, 26), $"Auf {release.Version} aktualisieren", Ui.InstallUpdate, tint: Theme.Accent, help: "Lädt die neue Fassung, prüft sie und startet das Spiel neu");
        }
        else
        {
            Type.Draw(canvas, $"Version {version?.ToString() ?? GameUi.CurrentVersion}", left, y + 30, Theme.Muted);
        }
    }

    // The sound of the music: the own synthesizer or one of the SoundFont banks found.
    private void PaintSoundFont(UiCanvas canvas, UiRect rect)
    {
        var files = Ui.SoundFontFiles;
        string[] choices = [Media.SoundFonts.BuiltIn, .. files];
        var at = Ui.SoundFontFile is { } current ? Math.Max(0, Array.IndexOf(choices, current)) : 0;
        var name = at == 0 ? "Klang intern" : Type.Fit(Path.GetFileNameWithoutExtension(choices[at]), rect.Width - 56);
        ModernStepper(canvas, rect, name, d => Ui.Settings.SoundFont = choices[(at + d + choices.Length) % choices.Length], enabled: files.Count > 0);
    }

    // The size of windows and buttons: automatic or one of the sizes that fit the window.
    private void PaintSize(UiCanvas canvas, UiRect rect)
    {
        var s = Ui.Settings;
        double[] sizes = [0, .. Ui.ScaleChoices];
        var at = 0;
        for (var i = 1; i < sizes.Length && s.UiScale > 0; i++)
        {
            at = sizes[i] <= s.UiScale + 0.001 ? i : at;
        }

        var label = at == 0 ? "Größe auto" : $"Größe {Math.Round(sizes[at] * 100)} %";
        ModernStepper(canvas, rect, label, d => s.UiScale = sizes[Math.Clamp(at + d, 0, sizes.Length - 1)], enabled: sizes.Length > 1);
    }

    private static void Heading(UiCanvas canvas, int x, int y, string text) =>
        Type.Draw(canvas, text, x, y, Theme.Accent, FontFace.Strong);
}
