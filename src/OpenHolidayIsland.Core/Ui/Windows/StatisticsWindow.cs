using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>What a statistic chart shows.</summary>
public enum StatisticsPage
{
    Worth,
    Guests,
    Reputation,
}

/// <summary>
/// Statistics of the game (not original, modern interface): the course of the total worth of the player and the computer
/// players, of guests and reputation, and a ranking of everybody. Opened from the end of the game.
/// </summary>
public sealed class StatisticsWindow : UiWindow
{
    private static readonly (string Label, StatisticsPage Page)[] Pages =
        [("Gesamtvermögen", StatisticsPage.Worth), ("Urlauber", StatisticsPage.Guests), ("Ruf", StatisticsPage.Reputation)];

    public StatisticsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 640;

    public override int Height => 520;

    public override bool Modal => true;

    public StatisticsPage Page { get; set; }

    public override bool Key(UiKey key)
    {
        switch (key)
        {
            case UiKey.Left:
                Page = (StatisticsPage)(((int)Page + Pages.Length - 1) % Pages.Length);
                break;
            case UiKey.Right:
                Page = (StatisticsPage)(((int)Page + 1) % Pages.Length);
                break;
            case UiKey.Escape or UiKey.Enter or UiKey.Space:
                Close();
                break;
        }

        Ui.Invalidate();
        return true;
    }

    /// <summary>Everybody by total worth, the player marked: name, worth, buildings, beds.</summary>
    public IReadOnlyList<(string Name, long Worth, int Buildings, int Beds, bool Player, bool Bankrupt)> Ranking()
    {
        if (Ui.State is not { } state)
        {
            return [];
        }

        var own = state.EnumerateBuildings().Where(b => b.Owner == GameState.PlayerOwner).ToList();
        var rows = new List<(string, long, int, int, bool, bool)>
        {
            (Ui.PlayerName, state.TotalWorth, own.Count, own.Where(b => b.Info.IsLodging).Sum(b => b.Info.Capacity), true, false),
        };
        rows.AddRange(state.Opponents.Select(o => (Ui.OwnerName(o.Owner), o.TotalWorth, o.Buildings, o.Beds, false, o.Bankrupt)));
        return rows.OrderByDescending(r => r.Item2).ToList();
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        ModernFrame(canvas, "Statistik");
        if (Ui.State is not { } state)
        {
            return;
        }

        for (var i = 0; i < Pages.Length; i++)
        {
            var page = Pages[i].Page;
            ModernButton(canvas, new UiRect(12 + (i * 150), 42, 146, 26), Pages[i].Label, () => Page = page, Page == page);
        }

        PaintChart(canvas, state, new UiRect(16, 104, Width - 32, 172));
        PaintRanking(canvas, new UiRect(12, 336, Width - 24, 128));
        ModernButton(canvas, new UiRect(Width - 146, Height - 46, 130, 32), "Schließen", Close, tint: Theme.Accent);
    }

    // Lines over the months; the computer players only for the total worth.
    private void PaintChart(UiCanvas canvas, GameState state, UiRect plot)
    {
        canvas.Round(new UiRect(plot.X - 4, plot.Y - 28, plot.Width + 8, plot.Height + 52), Theme.SmallRadius, Theme.White, 10);
        var history = state.History;
        if (history.Count < 2)
        {
            Type.Draw(canvas, "Noch kein Verlauf – er beginnt mit der ersten Monatsabrechnung.", plot.X + (plot.Width / 2), plot.Y + (plot.Height / 2) - 8, Theme.Muted, align: TextAlign.Center);
            return;
        }

        var series = new List<(string Name, UiColor Color, long[] Values, bool Player)>
        {
            (Ui.PlayerName, GameUi.PlayerRgb(Ui.PlayerColor), history.Select(Value).ToArray(), true),
        };
        if (Page == StatisticsPage.Worth)
        {
            var opponents = state.Opponents;
            for (var i = 0; i < opponents.Count; i++)
            {
                var index = i;
                var values = history.Select(h => index < h.Opponents.Length ? h.Opponents[index] : long.MinValue).ToArray();
                if (values.Any(v => v != long.MinValue))
                {
                    var color = GameUi.PlayerRgb(opponents[i].Owner - 1);
                    series.Add((Ui.OwnerName(opponents[i].Owner), color == series[0].Color ? Theme.Face : color, values, false));
                }
            }
        }

        var known = series.SelectMany(s => s.Values).Where(v => v != long.MinValue).ToList();
        var min = Math.Min(0, known.Min());
        var max = Math.Max(min + 1, known.Max());
        int PlotY(long v) => plot.Bottom - 1 - (int)((plot.Height - 1) * (double)(v - min) / (max - min));
        int PlotX(int i) => plot.X + (int)((long)i * (plot.Width - 1) / (history.Count - 1));
        for (var i = 0; i <= 4; i++)
        {
            var value = min + ((max - min) * i / 4);
            var y = PlotY(value);
            canvas.Round(new UiRect(plot.X, y, plot.Width, 1), 0, Theme.White, 24);
            Type.Draw(canvas, Format(value), plot.Right - 3, i == 4 ? y + 1 : y - 17, Theme.Muted, FontFace.Small, TextAlign.Right, 170);
        }

        if (min < 0)
        {
            canvas.Round(new UiRect(plot.X, PlotY(0), plot.Width, 1), 0, Theme.White, 80);
        }

        // the player last, on top
        foreach (var (_, color, values, player) in series.AsEnumerable().Reverse())
        {
            for (var i = 1; i < values.Length; i++)
            {
                if (values[i - 1] == long.MinValue || values[i] == long.MinValue)
                {
                    continue;
                }

                var (x0, y0, x1, y1) = (PlotX(i - 1), PlotY(values[i - 1]), PlotX(i), PlotY(values[i]));
                for (var thick = 0; thick < (player ? 3 : 2); thick++)
                {
                    canvas.Line(x0, y0 + thick, x1, y1 + thick, color);
                }
            }
        }

        // legend above the chart
        var legend = plot.X + 4;
        foreach (var (name, color, _, _) in series.Take(5))
        {
            canvas.Round(new UiRect(legend, plot.Y - 19, 10, 10), 5, color);
            var shown = Type.Fit(name, 98, FontFace.Small);
            Type.Draw(canvas, shown, legend + 14, plot.Y - 24, Theme.Text, FontFace.Small);
            legend += 22 + Math.Min(98, Type.Measure(shown, FontFace.Small));
        }

        var first = history[0].Date;
        var last = history[^1].Date;
        Type.Draw(canvas, $"{Ui.MonthName(first.Month)} {Ui.DisplayYear(first.Year)}", plot.X, plot.Bottom + 6, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, $"{Ui.MonthName(last.Month)} {Ui.DisplayYear(last.Year)}", plot.Right, plot.Bottom + 6, Theme.Muted, FontFace.Small, TextAlign.Right);
    }

    private long Value(HistoryPoint point) => Page switch
    {
        StatisticsPage.Guests => point.Guests,
        StatisticsPage.Reputation => point.Reputation,
        _ => point.TotalWorth,
    };

    private string Format(long value) => Page == StatisticsPage.Worth ? Ui.Money(value) : GameUi.Number(value);

    private void PaintRanking(UiCanvas canvas, UiRect area)
    {
        Type.Draw(canvas, "Rangliste", area.X + 4, area.Y - 22, Theme.Text, FontFace.Strong);
        var columns = new[] { (area.Right - 250, "Gesamtvermögen"), (area.Right - 110, "Gebäude"), (area.Right - 10, "Betten") };
        foreach (var (x, title) in columns)
        {
            Type.Draw(canvas, title, x, area.Y - 20, Theme.Muted, FontFace.Small, TextAlign.Right);
        }

        var y = area.Y;
        var rank = 0;
        foreach (var (name, worth, buildings, beds, player, bankrupt) in Ranking().Take(area.Height / 22))
        {
            rank++;
            if (player)
            {
                canvas.Round(new UiRect(area.X, y - 2, area.Width, 22), Theme.SmallRadius, Theme.Accent, 70);
            }

            var color = bankrupt ? Theme.Muted : Theme.Text;
            Type.Draw(canvas, $"{rank}.", area.X + 24, y, Theme.Muted, align: TextAlign.Right);
            Type.Draw(canvas, Type.Fit(name + (bankrupt ? " (pleite)" : string.Empty), area.Width - 330), area.X + 34, y, color);
            Type.Draw(canvas, Ui.Money(worth), columns[0].Item1, y, worth < 0 ? Theme.Bad : color, align: TextAlign.Right);
            Type.Draw(canvas, GameUi.Number(buildings), columns[1].Item1, y, color, align: TextAlign.Right);
            Type.Draw(canvas, GameUi.Number(beds), columns[2].Item1, y, color, align: TextAlign.Right);
            y += 22;
        }
    }
}
