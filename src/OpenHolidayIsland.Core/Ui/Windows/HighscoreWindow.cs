using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The high score table (HIGHSCOR.BMP, 1040): ten places for each goal, chosen at the bottom, with "Schließen" and
/// "Löschen". The expansion has a table of its own (HIGHSCO2).
/// </summary>
public sealed partial class HighscoreWindow : UiWindow
{
    // The seven goals as the picture lays them out: three columns of check boxes (1040:2BF0 sets the box of the goal).
    private static readonly int[] Order = [1, 2, 3, 4, 5, 6, 0];
    private static readonly (int X, int Y)[] Boxes = [(8, 237), (8, 257), (8, 277), (192, 237), (192, 257), (192, 277), (392, 237)];

    private bool _expansion;
    private int _goal;

    public HighscoreWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 640;

    public override int Height => Modern ? ModernHeight : 300;

    public void Show(bool expansion, int goal)
    {
        _expansion = expansion && Ui.HasExpansionHighscores;
        _goal = goal;
        Ui.Invalidate();
    }

    private HighscoreTable Table => Ui.Highscores(_expansion);

    private string T(int line, string fallback) => Ui.Assets.Text("HIGHSCOR.TXT", line, fallback);

    /// <summary>Goals offered by the table: the expansion's six scenarios, or the base game's six and the standard game.</summary>
    private IEnumerable<int> Goals => _expansion ? Order.Take(6) : Order;

    private string GoalName(int goal) => _expansion && goal > 0
        ? Ui.Assets.Text("HIGHSCO2.TXT", goal - 1, $"Szenario {goal}")
        : goal == 0 ? T(10, "Standardspiel") : T(3 + goal, $"Szenario {goal}");

    private void Select(int goal)
    {
        _goal = goal;
        Ui.Invalidate();
    }

    private void Clear()
    {
        Table.Clear(_goal);
        try
        {
            Table.Save(Path.Combine(Ui.SaveDirectory, _expansion ? "highsco2.dat" : "highscor.dat"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.ShowMessage($"High-Score nicht gespeichert: {ex.Message}");
        }

        Ui.Invalidate();
    }

    public override bool Key(UiKey key)
    {
        if (key == UiKey.Escape)
        {
            Close();
        }

        return true;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (!Goals.Contains(_goal))
        {
            _goal = Goals.First();
        }

        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image(_expansion ? "HIGHSCO2" : "HIGHSCOR"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, T(0, "HIGH-SCORES"));
        const int Column = 128;
        var heads = new[] { T(11, "Plazierung"), T(12, "Name"), T(13, "Datum"), T(14, "Punkte"), T(15, "Geld") };
        for (var i = 0; i < heads.Length; i++)
        {
            Ui.Font.DrawCentered(canvas, heads[i], i * Column, ((i + 1) * Column) - 1, 24, FontColor.Yellow);
        }

        var table = Table;
        for (var place = 0; place < HighscoreTable.Places; place++)
        {
            var y = 48 + (place * 16);
            var entry = table[_goal, place];
            Ui.Font.DrawCentered(canvas, (place + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 0, Column - 1, y, FontColor.White);
            if (entry.IsEmpty)
            {
                continue;
            }

            Ui.Font.Draw(canvas, entry.Name, Column + 4, y, FontColor.White);
            Ui.Font.Draw(canvas, entry.Date, (2 * Column) + 4, y, FontColor.White);
            Ui.Font.DrawRight(canvas, entry.Points.ToString(System.Globalization.CultureInfo.InvariantCulture), (4 * Column) - 12, y, FontColor.Yellow);
            Ui.Font.DrawRight(canvas, entry.Money, Width - 12, y, FontColor.White);
        }

        Ui.Font.Draw(canvas, T(3, "Spielziele/Szenarien"), 8, 219, FontColor.Yellow);
        foreach (var goal in Goals)
        {
            var (x, y) = Boxes[Array.IndexOf(Order, goal)];
            AddRegion(new UiRect(x, y - 2, 170, 20), () => Select(goal));
            if (goal == _goal)
            {
                canvas.Fill(x + 4, y + 4, 10, 10, new UiColor(0, 0, 170));
            }

            Ui.Font.Draw(canvas, GoalName(goal), x + 26, y + 3, FontColor.White);
        }

        Button(canvas, new UiRect(420, 264, 100, 22), Close, label: T(1, "Schließen"));
        Button(canvas, new UiRect(527, 264, 100, 22), Clear, label: T(2, "Löschen"));
    }
}
