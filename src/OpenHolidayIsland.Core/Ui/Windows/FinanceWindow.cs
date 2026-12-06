using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

public enum FinancePage
{
    Desk,
    Balance,
    CashGraph,
    WorthGraph,
    GuestGraph,
    ReputationGraph,
}

/// <summary>The FINANZEN window: desk, yearly balance and the four graphs. Layout from GELDMENU.DAT and BILANZ.DAT.</summary>
public sealed partial class FinanceWindow : UiWindow
{
    private static readonly string[] GraphTitles = ["Guthaben", "Gesamtvermögen", "Urlauber", "Ruf"];

    public FinanceWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 440;

    public override int Height => Modern ? ModernHeight : 387;

    public FinancePage Page { get; set; }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Ui.State is not { } state)
        {
            return;
        }

        if (Modern)
        {
            PaintModern(canvas, state);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("GELDUEB"), 0, 0, 440, 16, 0, 0);
        TitleBar(canvas, Common("_TXTGeldmenueueberschrift_", "FINANZEN"));
        var page = Page switch
        {
            FinancePage.Desk => "GELDFIN",
            FinancePage.Balance => "GELDBIL",
            _ => "GELDSTAT",
        };
        canvas.DrawPart(Ui.Assets.Image(page), 0, 0, 440, 329, 0, 16);
        switch (Page)
        {
            case FinancePage.Desk:
                PaintDesk(canvas, state);
                break;
            case FinancePage.Balance:
                PaintBalance(canvas, state);
                break;
            default:
                PaintGraph(canvas, state);
                break;
        }

        PaintMenu(canvas);
    }

    private string Common(string marker, string fallback) => Ui.Assets.TextAfter("SONSTIGE.TXT", marker, 1, fallback);

    private string T(int line, string fallback) => Ui.Assets.Text("GELDMENU.TXT", line, fallback);

    private void PaintMenu(UiCanvas canvas)
    {
        const int top = 345;
        canvas.DrawPart(Ui.Assets.Image("GELDMENU"), 0, 0, 440, 42, 0, top);

        var overview = new UiRect(8, top + 5, 112, 32);
        canvas.DrawPart(Ui.Assets.Image("GELDB5"), 0, 0, overview.Width, overview.Height, overview.X, overview.Y);
        Button(canvas, overview, () => Ui.Toggle(() => new BuildingsWindow(Ui)), "GELDB5PR");
        Ui.Font.DrawCentered(canvas, Common("_TXTGebaeudeuebersicht_", "Gebäudeübersicht"), overview.X, overview.Right - 1, top + 14);

        var pages = Enum.GetValues<FinancePage>();
        string[] help = ["Schreibtisch", "Bilanz", .. GraphTitles];
        for (var i = 0; i < pages.Length; i++)
        {
            var target = pages[i];
            var rect = new UiRect(124 + (i * 36), top + 5, 32, 32);
            AddRegion(rect, () => Page = target, help[i]);
            if (Page == target || IsDown(rect))
            {
                canvas.DrawPart(Ui.Assets.Image("GELDMEPR"), i * 36, 0, 32, 32, rect.X, rect.Y);
            }
        }

        var close = new UiRect(340, top + 5, 95, 32);
        Button(canvas, close, Close, "GELDB3PR");
        Ui.Font.DrawCentered(canvas, Common("_TXTSchliessen_", "Schließen"), close.X, close.Right - 1, top + 13);
    }

    private void PaintDesk(UiCanvas canvas, GameState state)
    {
        Ui.Font.Draw(canvas, T(1, "Werbung:"), 10, 57);
        Ui.Font.Draw(canvas, T(2, "Werbekosten im Monat:"), 25, 79);
        Stepper(canvas, 54, Ui.Assets.TextAfter("MODATYP.TXT", "WerbungToText:array[0..7] of string[20]=", state.AdvertisingLevel + 1, "keine"), d => state.SetAdvertising(state.AdvertisingLevel + d));
        Ui.Font.DrawRight(canvas, Ui.Money(state.AdvertisingCost), 372, 79);

        Ui.Font.Draw(canvas, T(3, "Automatische Renovierung:"), 10, 111);
        Stepper(canvas, 108, Ui.Assets.TextAfter("MODATYP.TXT", "RenovierungToText:array[0..5] of string[20]=", state.RenovationLevel + 1, "keine"), d => state.SetRenovation(state.RenovationLevel + d));

        Ui.Font.Draw(canvas, Common("_TXTKatastrophenschutz_", "Schutz vor Katastrophen:"), 10, 143);
        Ui.Font.Draw(canvas, Common("_TXTKatastrophenschutzkosten_", "Kosten im Monat:"), 25, 164);
        var check = new UiRect(240, 140, 18, 18);
        AddRegion(check, () => state.Insured = !state.Insured);
        if (state.Insured)
        {
            canvas.DrawPart(Ui.Assets.Image("GELDCHPR"), 0, 0, 18, 18, check.X, check.Y);
        }

        Ui.Font.DrawCentered(canvas, T(4, "Versicherung"), 265, 372, 142);
        Ui.Font.DrawRight(canvas, Ui.Money(state.InsuranceCost), 372, 163);

        var borrow = new UiRect(240, 206, 85, 20);
        Button(canvas, borrow, () => LoanChanged(state.Borrow(state.Economy.LoanStep), "Mehr Kredit gibt es nicht."), "GELDB1PR", repeat: true);
        Ui.Font.DrawCentered(canvas, T(5, "Geld leihen"), borrow.X, borrow.Right - 1, 209);
        var repay = new UiRect(240, 230, 85, 20);
        Button(canvas, repay, () => LoanChanged(state.Repay(state.Economy.LoanStep), "Nichts zu tilgen."), "GELDB1PR", repeat: true);
        Ui.Font.DrawCentered(canvas, T(6, "Kredit tilgen"), repay.X, repay.Right - 1, 233);
        PaintTotals(canvas, state);
    }

    private void LoanChanged(long amount, string refused)
    {
        if (amount == 0)
        {
            Ui.ShowMessage(refused);
        }
    }

    private void Stepper(UiCanvas canvas, int y, string value, Action<int> change)
    {
        Button(canvas, new UiRect(240, y, 21, 21), () => change(-1), "GELDB2PR");
        Button(canvas, new UiRect(378, y, 21, 21), () => change(1), "GELDB7PR");
        Ui.Font.DrawCentered(canvas, value, 265, 372, y + 3);
    }

    private void PaintTotals(UiCanvas canvas, GameState state)
    {
        Ui.Font.Draw(canvas, T(24, "Guthaben:"), 10, 288);
        Ui.Font.Draw(canvas, T(25, "Schulden:"), 10, 304);
        Amount(canvas, state.Money, 191, 195, 288);
        Amount(canvas, -state.Loan, 191, 195, 304);
        Amount(canvas, state.NetWorth, 191, 195, 324);
    }

    private void Amount(UiCanvas canvas, long value, int right, int unitLeft, int y)
    {
        Ui.Font.DrawRight(canvas, GameUi.Number(value), right, y, value < 0 ? FontColor.Red : FontColor.Black);
        Ui.Font.Draw(canvas, Ui.Currency, unitLeft, y);
    }

    private void PaintBalance(UiCanvas canvas, GameState state)
    {
        Ui.Font.DrawCentered(canvas, T(7, "vergangenes Jahr"), 140, 295, 34);
        Ui.Font.DrawCentered(canvas, T(8, "laufendes Jahr"), 296, 440, 34);
        Ui.Font.Draw(canvas, T(9, "Einnahmen"), 10, 38);
        for (var i = 0; i < 4; i++)
        {
            Row(canvas, state, T(10 + i, string.Empty), 25, 54 + (i * 16), (LedgerItem)i);
        }

        Ui.Font.Draw(canvas, T(14, "Ausgaben"), 10, 118);
        for (var i = 0; i < 4; i++)
        {
            Row(canvas, state, T(15 + i, string.Empty), 25, 134 + (i * 16), (LedgerItem)(4 + i));
        }

        for (var i = 0; i < 4; i++)
        {
            Row(canvas, state, T(19 + i, string.Empty), 10, 198 + (i * 16), (LedgerItem)(8 + i));
        }

        Ui.Font.Draw(canvas, T(23, "Gesamtbilanz:"), 10, 266);
        Amount(canvas, state.LastYear.Total, 262, 266, 266);
        Amount(canvas, state.CurrentYear.Total, 407, 411, 266);
        PaintTotals(canvas, state);
    }

    private void Row(UiCanvas canvas, GameState state, string label, int x, int y, LedgerItem item)
    {
        Ui.Font.Draw(canvas, label, x, y);
        Amount(canvas, state.LastYear[item], 262, 266, y);
        Amount(canvas, state.CurrentYear[item], 407, 411, y);
    }

    private List<long> GraphValues(IReadOnlyList<HistoryPoint> history) => history.Select(h => Page switch
    {
        FinancePage.CashGraph => h.NetWorth + (GameState.StartingLoan - GameState.StartingMoney),
        FinancePage.WorthGraph => h.TotalWorth + (GameState.StartingLoan - GameState.StartingMoney),
        FinancePage.GuestGraph => h.Guests,
        _ => (long)h.Reputation,
    }).ToList();

    private (long Min, long Max) GraphRange(List<long> values)
    {
        switch (Page)
        {
            case FinancePage.ReputationGraph:
                return (1, 100);
            case FinancePage.GuestGraph:
                var peak = Math.Max(2, values.Max());
                return (0, peak + (peak % 2));
            default:
                var extent = Math.Max(1, values.Max(Math.Abs));
                return (-extent, extent);
        }
    }

    private string Format(long value) =>
        Page is FinancePage.CashGraph or FinancePage.WorthGraph ? Ui.Money(value) : GameUi.Number(value);

    private void PaintGraph(UiCanvas canvas, GameState state)
    {
        const int left = 51, right = 428, top = 35, bottom = 304;
        var index = (int)Page - (int)FinancePage.CashGraph;
        Ui.Font.DrawCentered(canvas, GraphTitles[index], 121, 307, 18);
        var history = state.History;
        var values = GraphValues(history);
        var (min, max) = GraphRange(values);
        Ui.Font.Draw(canvas, Format(max), 2, 18);
        var middle = Page == FinancePage.ReputationGraph ? 50 : (min + max) / 2;
        Ui.Font.DrawRight(canvas, Format(middle), 46, ((top + bottom) / 2) - 7);
        Ui.Font.Draw(canvas, Format(min), 2, bottom + 3);
        var first = history[0].Date.AddDays(1);
        var last = history[^1].Date;
        Ui.Font.Draw(canvas, $"{Ui.MonthName(first.Month)} {first.Year}", left, 320);
        Ui.Font.DrawRight(canvas, $"{Ui.MonthName(last.Month)} {last.Year}", right, 320);

        var color = GameUi.PlayerRgb(Ui.PlayerColor);
        var count = values.Count;
        (int X, int Y) Point(int i) => (
            count < 2 ? left : left + (int)((long)(right - left - 1) * i / (count - 1)),
            bottom - (int)((bottom - top) * (double)(Math.Clamp(values[i], min, max) - min) / Math.Max(1, max - min)));
        for (var i = 1; i < count; i++)
        {
            var (x0, y0) = Point(i - 1);
            var (x1, y1) = Point(i);
            canvas.Line(x0, y0, x1, y1, color);
            canvas.Line(x0, y0 + 1, x1, y1 + 1, color);
        }
    }
}
