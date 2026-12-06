namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The "Schluss" form (SCHLUSS.BMP, 1068:0160): the end of a game with the worth, the guests of the last year and
/// the points of the final account, then "Weiterspielen" or the high score table.
/// </summary>
public sealed partial class FinalWindow : UiWindow
{
    private const string Marker = "Ihr Vermögen beträgt";

    private string _title = string.Empty;
    private string _message = string.Empty;
    private GameEnd? _end;

    public FinalWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 432;

    public override int Height => Modern ? ModernHeight : 320;

    public override bool Modal => true;

    public void Show(string title, string message, GameEnd end)
    {
        _title = title;
        _message = Ui.Localize(message);
        _end = end;
        Ui.Invalidate();
    }

    public override bool Key(UiKey key)
    {
        if (key is UiKey.Enter or UiKey.Escape or UiKey.Space)
        {
            Close();
        }

        return true;
    }

    // The lines after the marker: "beträgt", "DM.", "Im letzten Jahr kamen", "Urlauber.", "In der Endabrechnung haben Sie",
    // "Punkte erreicht.", the note about the table, "Weiterspielen", "High-Score".
    private string S(int offset, string fallback) => Ui.Assets.TextAfter("SCHLUSS.TXT", Marker, offset, fallback);

    private string Headline => Ui.Assets.Text("SCHLUSS.TXT", 1, "Der Tag der Abrechnung");

    private string WorthLine(GameEnd end) =>
        Ui.Localize($"{S(0, Marker)} {GameUi.Number(end.Worth)} {S(1, "DM.")}");

    private string GuestsLine(GameEnd end) =>
        $"{S(2, "Im letzten Jahr kamen")} {GameUi.Number(end.Guests)} {S(3, "Urlauber.")}";

    private string PointsLine(GameEnd end) =>
        $"{S(4, "In der Endabrechnung haben Sie")} {end.Points.ToString(System.Globalization.CultureInfo.InvariantCulture)} {S(5, "Punkte erreicht.")}";

    private string EnteredLine => S(6, "Ihr Spiel wird in der High-Score Tabelle eingetragen!");

    private string ContinueLabel => S(7, "Weiterspielen");

    private string TableLabel => S(8, "High-Score");

    private void OpenTable()
    {
        Close();
        Ui.ShowHighscores();
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (_end is not { } end)
        {
            return;
        }

        if (Modern)
        {
            PaintModern(canvas, end);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("SCHLUSS"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, Ui.Assets.Text("SCHLUSS.TXT", 0, _title));
        Ui.Font.DrawCentered(canvas, Headline, 0, Width - 1, 28, FontColor.Yellow);
        var y = 56;
        foreach (var line in TextLayout.Wrap(Ui.Font, _message, Width - 48).Take(5))
        {
            Ui.Font.DrawCentered(canvas, line, 0, Width - 1, y, FontColor.White);
            y += 16;
        }

        y = 166;
        foreach (var line in new[] { WorthLine(end), GuestsLine(end) })
        {
            Ui.Font.DrawCentered(canvas, line, 0, Width - 1, y, FontColor.White);
            y += 20;
        }

        if (end.Won)
        {
            Ui.Font.DrawCentered(canvas, PointsLine(end), 0, Width - 1, y, FontColor.Yellow);
            y += 20;
            if (end.Entered)
            {
                Ui.Font.DrawCentered(canvas, EnteredLine, 0, Width - 1, y, FontColor.White);
            }
        }

        canvas.Draw(Ui.Assets.Image("SCHLKN"), 60, 276);
        canvas.Draw(Ui.Assets.Image("SCHLKN"), 276, 276);
        Button(canvas, new UiRect(60, 276, 96, 22), Close, "SCHLKNPR", label: ContinueLabel);
        Button(canvas, new UiRect(276, 276, 96, 22), OpenTable, "SCHLKNPR", label: TableLabel);
    }
}
