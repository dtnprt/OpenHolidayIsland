namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>OPTIONEN: music, sound, speed, news, building borders and misc switches.</summary>
public sealed partial class OptionsWindow : UiWindow
{
    public static readonly IReadOnlyList<(string Title, string File)> Tracks =
    [
        ("Anotrian", "ANOTRIAN.MID"),
        ("Dub'o'What?", "DUB.MID"),
        ("Floatin'", "FLOATIN'.MID"),
        ("Samba do...", "SAMBA.MID"),
        ("Ukanchi", "UKANCHI.MID"),
        ("Cuban Memories", "CUBAN.MID"),
        ("Holiday Island", "HOLIDAY.MID"),
    ];

    public OptionsWindow(GameUi ui)
        : base(ui)
    {
        ui.SearchSoundFonts(); // a bank may have been added meanwhile
    }

    public override int Width => Modern ? ModernWidth : 344;

    // 24 extra rows below the original window for the switch to the modern interface.
    public override int Height => Modern ? ModernHeight : 401;

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        var s = Ui.Settings;
        canvas.DrawPart(Ui.Assets.Image("OPTIONEN"), 0, 0, Width, 377, 0, 0);
        canvas.DrawScaled(Ui.Assets.Image("INFOLEI"), new UiRect(1, 1, 230, 15), new UiRect(0, 377, Width, 24));
        canvas.Frame(0, 377, Width, 24, new UiColor(63, 63, 63));
        Check(canvas, 12, 381, s.Modern, () => s.Modern = true);
        Ui.Font.Draw(canvas, "Moderne Oberfläche (nicht im Original)", 46, 382);
        TitleBar(canvas, T(0, "OPTIONEN"));

        Check(canvas, 12, 24, s.Music, () => s.Music = !s.Music);
        Ui.Font.Draw(canvas, T(1, "Musik"), 46, 25);
        for (var i = 0; i < Tracks.Count; i++)
        {
            var index = i;
            var y = 43 + (i * 18);
            Ui.Font.Draw(canvas, Tracks[i].Title, 46, y + 2);

            // the box takes the track into the sequence, the round field plays it (only a track that is on)
            canvas.Draw(Ui.Assets.Image(s.TrackOn(i) ? "OPTCHPR" : "OPTCH"), 12, y + 1);
            AddRegion(new UiRect(12, y + 1, 122, 16), () => s.ToggleTrack(index));
            canvas.Draw(Ui.Assets.Image(s.MusicTrack == i ? "OPTRAPR" : "OPTRA"), 150, y);
            AddRegion(new UiRect(146, y, 20, 17), () =>
            {
                if (s.TrackOn(index))
                {
                    s.MusicTrack = index;
                    s.Music = true;
                }
            });
        }

        Ui.Font.Draw(canvas, T(2, "Lautstärke:"), 27, 174);
        Slider(canvas, 189, s.MusicVolume, v => s.MusicVolume = v);
        Check(canvas, 12, 215, s.Sounds, () => s.Sounds = !s.Sounds);
        Ui.Font.Draw(canvas, T(3, "Geräusche"), 46, 216);
        Ui.Font.Draw(canvas, T(4, "Lautstärke:"), 27, 234);
        Slider(canvas, 251, s.SoundVolume, v => s.SoundVolume = v);
        Check(canvas, 12, 275, s.Speech, () => s.Speech = !s.Speech);
        Ui.Font.Draw(canvas, T(5, "Sprachausgabe"), 46, 276);
        Ui.Font.Draw(canvas, T(6, "Lautstärke:"), 27, 293);
        Slider(canvas, 310, s.SpeechVolume, v => s.SpeechVolume = v);
        Ui.Font.Draw(canvas, T(7, "Spielgeschwindigkeit:"), 24, 336);
        Slider(canvas, 353, s.GameSpeed, v => s.GameSpeed = v);

        Ui.Font.Draw(canvas, T(8, "Nachrichten:"), 182, 24);
        Option(canvas, 43, T(9, "Auktionen"), s.NewsAuctions, () => s.NewsAuctions = !s.NewsAuctions);
        Option(canvas, 61, T(10, "Neue Gebäude"), s.NewsBuildings, () => s.NewsBuildings = !s.NewsBuildings);
        Option(canvas, 79, T(11, "Sabotage"), s.NewsSabotage, () => s.NewsSabotage = !s.NewsSabotage);
        Option(canvas, 97, T(12, "Gratulationen"), s.NewsCongratulations, () => s.NewsCongratulations = !s.NewsCongratulations);
        Ui.Font.Draw(canvas, T(13, "Gebäudeumrandung:"), 182, 121);
        Option(canvas, 140, T(14, "Besitzer"), s.Border == BorderMode.Owner, () => s.Border = BorderMode.Owner);
        Option(canvas, 158, T(15, "Auslastung"), s.Border == BorderMode.Utilisation, () => s.Border = BorderMode.Utilisation);
        Option(canvas, 176, T(16, "Keine"), s.Border == BorderMode.None, () => s.Border = BorderMode.None);
        Ui.Font.Draw(canvas, T(17, "Sonstiges:"), 182, 199);
        Option(canvas, 219, T(18, "Jahresbilanz"), s.YearBalance, () => s.YearBalance = !s.YearBalance);
        Option(canvas, 237, T(19, "Auktion wartet"), s.AuctionWaits, () => s.AuctionWaits = !s.AuctionWaits);
        Option(canvas, 255, T(20, "Buttonhilfe"), s.ButtonHelp, () => s.ButtonHelp = !s.ButtonHelp);
        Option(canvas, 273, T(21, "Animationen"), s.Animations, () => s.Animations = !s.Animations);
        Option(canvas, 296, T(22, "Katastrophen"), s.Catastrophes, () => s.Catastrophes = !s.Catastrophes);

        canvas.DrawPart(Ui.Assets.Image("OPTTOP"), 0, 0, 70, 20, 183, 319);
        canvas.DrawPart(Ui.Assets.Image("OPTTOP"), 0, 0, 70, 20, 262, 319);
        canvas.DrawPart(Ui.Assets.Image("OPTKN"), 0, 0, 149, 22, 183, 344);
        Button(canvas, new UiRect(183, 319, 70, 20), Ui.ShowHighscores, "OPTTOPPR");
        Ui.Font.DrawCentered(canvas, T(24, "TOP"), 183, 252, 322);
        Button(canvas, new UiRect(262, 319, 70, 20), () => Ui.Open(() => new MessageWindow(Ui)).Show("OpenHolidayIsland", "Neue Engine für die Daten von Holiday Island (1996)."), "OPTTOPPR");
        Ui.Font.DrawCentered(canvas, T(25, "INFO"), 262, 331, 322);
        Button(canvas, new UiRect(183, 344, 149, 22), Close, "OPTKNPR");
        Ui.Font.DrawCentered(canvas, T(23, "OK"), 183, 331, 348);
    }

    private string T(int line, string fallback) => Ui.Assets.Text("OPTIONEN.TXT", line, fallback);

    private void Option(UiCanvas canvas, int y, string label, bool on, Action click)
    {
        Check(canvas, 182, y, on, click);
        Ui.Font.Draw(canvas, label, 213, y + 1);
    }

    private void Check(UiCanvas canvas, int x, int y, bool on, Action click)
    {
        canvas.Draw(Ui.Assets.Image(on ? "OPTCHPR" : "OPTCH"), x, y);
        AddRegion(new UiRect(x, y, 16, 16), click);
    }

    private void Slider(UiCanvas canvas, int y, double value, Action<double> set)
    {
        canvas.Draw(Ui.Assets.Image("OPTLI"), 8, y);
        canvas.Draw(Ui.Assets.Image("OPTRE"), 150, y);
        canvas.DrawPart(Ui.Assets.Image("OPTPANEL"), 0, 0, 126, 16, 24, y);
        canvas.Draw(Ui.Assets.Image("OPTSCROL"), 24 + (int)(110 * Math.Clamp(value, 0, 1)), y);
        AddRegion(new UiRect(8, y, 16, 16), () => set(Math.Max(0, value - 0.05)), repeat: true);
        AddRegion(new UiRect(150, y, 16, 16), () => set(Math.Min(1, value + 0.05)), repeat: true);
        AddRegion(new UiRect(24, y, 126, 16), drag: (x, _) => set(Math.Clamp((x - 32) / 110.0, 0, 1)));
    }
}
