using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The modern finance window (not in the original): accounts as tiles, the yearly balance as a table and the
/// four graphs as filled charts with the value under the mouse.
/// </summary>
public sealed partial class FinanceWindow
{
    private const int ModernWidth = 528;
    private const int ModernHeight = 404;

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        ModernFrame(canvas, "Finanzen");
        var graphs = Page >= FinancePage.CashGraph;
        (string Label, bool Active, FinancePage Target)[] tabs =
            [("Übersicht", Page == FinancePage.Desk, FinancePage.Desk), ("Bilanz", Page == FinancePage.Balance, FinancePage.Balance), ("Verlauf", graphs, graphs ? Page : FinancePage.CashGraph)];
        for (var i = 0; i < tabs.Length; i++)
        {
            var target = tabs[i].Target;
            ModernButton(canvas, new UiRect(12 + (i * 100), 42, 96, 28), tabs[i].Label, () => Page = target, tabs[i].Active, flat: true);
        }

        ModernButton(canvas, new UiRect(Width - 112, 42, 100, 28), "Gebäude …", () => Ui.Toggle(() => new BuildingsWindow(Ui)));
        ModernButton(canvas, new UiRect(Width - 216, 42, 100, 28), "Statistik …", () => Ui.Open(() => new StatisticsWindow(Ui)), help: "Verlauf und Vergleich mit den Gegnern");
        switch (Page)
        {
            case FinancePage.Desk:
                PaintAccounts(canvas, state);
                break;
            case FinancePage.Balance:
                PaintLedger(canvas, state);
                break;
            default:
                PaintChart(canvas, state);
                break;
        }
    }

    private void Stat(UiCanvas canvas, UiRect rect, string label, long value)
    {
        canvas.Round(rect, Theme.SmallRadius, Theme.White, 18);
        Type.Draw(canvas, label, rect.X + 10, rect.Y + 6, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, Ui.Money(value), rect.X + 10, rect.Y + 23, value < 0 ? Theme.Bad : Theme.Text, FontFace.Strong);
    }

    private void PaintAccounts(UiCanvas canvas, GameState state)
    {
        var width = (Width - 24 - 16) / 3;
        Stat(canvas, new UiRect(12, 82, width, 50), "Guthaben", state.Money);
        Stat(canvas, new UiRect(20 + width, 82, width, 50), "Schulden", -state.Loan);
        Stat(canvas, new UiRect(28 + (2 * width), 82, width, 50), "Guthaben − Schulden", state.NetWorth);

        var right = Width - 14;
        Type.Draw(canvas, "Werbung", 14, 152, Theme.Text);
        Type.Draw(canvas, $"{Ui.Money(state.AdvertisingCost)} im Monat", 14, 171, Theme.Muted, FontFace.Small);
        ModernStepper(canvas, new UiRect(right - 220, 155, 220, 30), Level("WerbungToText:array[0..7] of string[20]=", state.AdvertisingLevel), d => state.SetAdvertising(state.AdvertisingLevel + d));

        Type.Draw(canvas, "Automatische Renovierung", 14, 206, Theme.Text);
        Type.Draw(canvas, "jedes Jahr, je nach Zustand", 14, 225, Theme.Muted, FontFace.Small);
        ModernStepper(canvas, new UiRect(right - 220, 209, 220, 30), Level("RenovierungToText:array[0..5] of string[20]=", state.RenovationLevel), d => state.SetRenovation(state.RenovationLevel + d));

        Type.Draw(canvas, "Versicherung gegen Katastrophen", 14, 260, Theme.Text);
        Type.Draw(canvas, $"{Ui.Money(state.InsuranceCost)} im Monat", 14, 279, Theme.Muted, FontFace.Small);
        Switch(canvas, right - 120, 265, state.Insured ? "versichert" : "ohne", state.Insured, () => state.Insured = !state.Insured, 120);

        canvas.Round(new UiRect(12, 308, Width - 24, 1), 0, Theme.White, 26);
        Type.Draw(canvas, "Kredit", 14, 322, Theme.Text);
        Type.Draw(canvas, $"Zinsen {Ui.Money(state.MonthlyInterest())} im Monat  ·  höchstens {Ui.Money(state.MaxDebt)}", 14, 372, Theme.Muted, FontFace.Small);
        ModernButton(canvas, new UiRect(right - 220, 318, 106, 30), "Leihen", () => LoanChanged(state.Borrow(state.Economy.LoanStep), "Mehr Kredit gibt es nicht."), repeat: true);
        ModernButton(canvas, new UiRect(right - 106, 318, 106, 30), "Tilgen", () => LoanChanged(state.Repay(state.Economy.LoanStep), "Nichts zu tilgen."), repeat: true);
        Type.Draw(canvas, $"in Schritten von {Ui.Money(state.Economy.LoanStep)}", right, 353, Theme.Muted, FontFace.Small, TextAlign.Right);
    }

    private string Level(string marker, int level) => Ui.Assets.TextAfter("MODATYP.TXT", marker, level + 1, "keine");

    private void PaintLedger(UiCanvas canvas, GameState state)
    {
        const int past = 392;
        var now = Width - 16;
        var y = 80;
        Type.Draw(canvas, T(7, "vergangenes Jahr"), past, y, Theme.Muted, FontFace.Small, TextAlign.Right);
        Type.Draw(canvas, T(8, "laufendes Jahr"), now, y, Theme.Muted, FontFace.Small, TextAlign.Right);

        void Line(string label, long last, long current, int indent, FontFace face = FontFace.Body)
        {
            Type.Draw(canvas, label, 14 + indent, y, Theme.Text, face);
            Type.Draw(canvas, GameUi.Number(last), past, y, last < 0 ? Theme.Bad : Theme.Text, face, TextAlign.Right);
            Type.Draw(canvas, GameUi.Number(current), now, y, current < 0 ? Theme.Bad : Theme.Text, face, TextAlign.Right);
        }

        void Section(string label)
        {
            y += 19;
            Type.Draw(canvas, label.TrimEnd(':'), 14, y, Theme.Accent, FontFace.Strong);
        }

        void Items(int first, int count, int text, int indent)
        {
            for (var i = 0; i < count; i++)
            {
                y += 18;
                var item = (LedgerItem)(first + i);
                if ((first + i) % 2 == 0)
                {
                    canvas.Round(new UiRect(10, y, Width - 20, 18), 3, Theme.White, 10);
                }

                Line(T(text + i, string.Empty).TrimEnd(':'), state.LastYear[item], state.CurrentYear[item], indent);
            }
        }

        Section(T(9, "Einnahmen"));
        Items(0, 4, 10, 12);
        Section(T(14, "Ausgaben"));
        Items(4, 4, 15, 12);
        y += 5;
        Items(8, 4, 19, 0);
        y += 24;
        canvas.Round(new UiRect(12, y - 3, Width - 24, 1), 0, Theme.White, 50);
        Line(T(23, "Gesamtbilanz").TrimEnd(':'), state.LastYear.Total, state.CurrentYear.Total, 0, FontFace.Strong);
    }

    private void PaintChart(UiCanvas canvas, GameState state)
    {
        for (var i = 0; i < GraphTitles.Length; i++)
        {
            var target = FinancePage.CashGraph + i;
            ModernButton(canvas, new UiRect(12 + (i * 126), 80, 122, 26), GraphTitles[i], () => Page = target, Page == target);
        }

        var plot = new UiRect(14, 140, Width - 28, 224);
        canvas.Round(new UiRect(plot.X - 2, plot.Y - 26, plot.Width + 4, plot.Height + 30), Theme.SmallRadius, Theme.White, 10);
        var history = state.History;
        if (history.Count == 0)
        {
            return;
        }

        var values = GraphValues(history);
        var (min, max) = GraphRange(values);
        int PlotY(long v) => plot.Bottom - 1 - (int)((plot.Height - 1) * (double)(Math.Clamp(v, min, max) - min) / Math.Max(1, max - min));
        for (var i = 0; i <= 4; i++)
        {
            var value = min + ((max - min) * i / 4);
            var y = PlotY(value);
            canvas.Round(new UiRect(plot.X, y, plot.Width, 1), 0, Theme.White, value == 0 ? 80 : 24);
            Type.Draw(canvas, Format(value), plot.Right - 3, i == 4 ? y + 1 : y - 17, Theme.Muted, FontFace.Small, TextAlign.Right, 170);
        }

        var color = GameUi.PlayerRgb(Ui.PlayerColor);
        var baseline = PlotY(Math.Clamp(0, min, max));
        double At(int x) => values.Count < 2 ? 0 : (double)(x - plot.X) * (values.Count - 1) / (plot.Width - 1);
        var previous = PlotY(values[0]);
        for (var x = plot.X; x < plot.Right; x++)
        {
            var position = At(x);
            var index = (int)position;
            var next = Math.Min(values.Count - 1, index + 1);
            var value = values[index] + (long)((values[next] - values[index]) * (position - index));
            var y = PlotY(value);
            canvas.Round(new UiRect(x, Math.Min(y, baseline), 1, Math.Abs(baseline - y)), 0, color, 46);
            canvas.Round(new UiRect(x, Math.Min(y, previous), 1, Math.Abs(previous - y) + 2), 0, color);
            previous = y;
        }

        // The value under the mouse, otherwise the latest one.
        var shown = values.Count - 1;
        var hovered = IsHover(plot);
        if (hovered)
        {
            shown = Math.Clamp((int)Math.Round(At(Ui.MouseX - X)), 0, values.Count - 1);
            var x = plot.X + (values.Count < 2 ? 0 : shown * (plot.Width - 1) / (values.Count - 1));
            canvas.Round(new UiRect(x, plot.Y, 1, plot.Height), 0, Theme.White, 90);
            canvas.Round(new UiRect(x - 4, PlotY(values[shown]) - 4, 9, 9), 4, Theme.White);
        }

        var date = history[shown].Date;
        Type.Draw(canvas, $"{(hovered ? string.Empty : "Zuletzt: ")}{Ui.MonthName(date.Month)} {Ui.DisplayYear(date.Year)}", plot.X + 6, plot.Y - 22, Theme.Muted);
        Type.Draw(canvas, Format(values[shown]), plot.Right - 6, plot.Y - 22, Theme.Text, FontFace.Strong, TextAlign.Right);
        var first = history[0].Date.AddDays(1);
        var last = history[^1].Date;
        Type.Draw(canvas, $"{Ui.MonthName(first.Month)} {Ui.DisplayYear(first.Year)}", plot.X, plot.Bottom + 8, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, $"{Ui.MonthName(last.Month)} {Ui.DisplayYear(last.Year)}", plot.Right, plot.Bottom + 8, Theme.Muted, FontFace.Small, TextAlign.Right);
    }
}
