using System.Globalization;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The modern building card (not in the original): figures with bars, the price to change right there,
/// renovate, demolish and the way to the list.
/// </summary>
public sealed partial class InfoWindow
{
    private const int ModernWidth = 300;

    private bool _confirmDemolish;

    private int ModernHeight => Ui.State?.BuildingAt(_row, _col) is { } b
        ? b.Owner == GameState.PlayerOwner ? 408 : 232
        : 118;

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        if (state.BuildingAt(_row, _col) is { } building)
        {
            PaintCard(canvas, state, building);
            return;
        }

        var grids = state.Session.RuntimeGrids;
        int type = grids[2].GetValue(_row, _col);
        var right = Width - 14;
        if (type == GameRules.ConstructionSiteType)
        {
            ModernFrame(canvas, I(5, "Baustelle"));
            var site = state.Constructions.FirstOrDefault(c =>
                state.Rules.Get(c.Type) is { } i && _row >= c.Row && _row < c.Row + i.Rows && _col >= c.Col && _col < c.Col + i.Cols);
            if (site is not null)
            {
                Fact(canvas, 14, right, 46, "Gebäude", state.Rules.Get(site.Type)!.Name);
                Fact(canvas, 14, right, 68, "Fertig in", $"{site.DaysLeft} {Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTIBTagen_", 1, "Tagen")}");
            }
        }
        else
        {
            int ground = grids[1].GetValue(_row, _col);
            int height = grids[0].GetValue(_row, _col);
            ModernFrame(canvas, state.Rules.Get(type)?.Name ?? GroundName(ground, height));
            Fact(canvas, 14, right, 46, "Höhe", height.ToString(CultureInfo.InvariantCulture));
            Fact(canvas, 14, right, 68, "Lage", state.Location.At(_row, _col).ToString(CultureInfo.InvariantCulture));
            Fact(canvas, 14, right, 90, "Feld", $"{_row}, {_col}");
        }
    }

    private void PaintCard(UiCanvas canvas, GameState state, PlacedBuilding building)
    {
        var info = state.Rules.Get(building.Type)!;
        ModernFrame(canvas, Type.Fit(building.Name, Width - 56, FontFace.Strong));
        var right = Width - 14;
        Fact(canvas, 14, right, 42, "Besitzer", Ui.OwnerName(building.Owner));
        Gauge(canvas, 66, "Auslastung", building.Utilisation);
        Gauge(canvas, 96, "Zustand", building.Condition);
        Fact(canvas, 14, right, 128, "Einnahmen / Monat", Ui.Money(building.LastIncome));
        Fact(canvas, 14, right, 148, "Kosten / Monat", Ui.Money(info.MonthlyCost));
        var profit = building.MonthlyProfit;
        Fact(canvas, 14, right, 168, "Gewinn", Ui.Money(profit), profit < 0 ? Theme.Bad : Theme.Good);
        Fact(canvas, 14, right, 192, "Qualität  ·  Lage", $"{state.Stars(building)}  ·  {state.Location.At(building.Row, building.Col)}");
        Fact(canvas, 14, right, 212, "Straßenanschluss", $"{state.Connection(building)} %", Theme.Level(state.Connection(building)));
        if (building.Owner != GameState.PlayerOwner)
        {
            return;
        }

        canvas.Round(new UiRect(12, 237, Width - 24, 1), 0, Theme.White, 26);
        if (building.DefaultCharge > 0)
        {
            Type.Draw(canvas, info.IsLodging ? "Miete / Woche" : "Preis", 14, 248, Theme.Muted);
            ModernStepper(canvas, new UiRect(Width - 164, 244, 150, 28), $"{GameUi.Decimal(building.Price)} {Ui.Currency}", d => state.AdjustPrice(building, d));
            Type.Draw(canvas, $"üblich {GameUi.Decimal(building.DefaultPrice)} {Ui.Currency}", right, 276, Theme.Muted, FontFace.Small, TextAlign.Right);
        }

        var cost = state.RenovationCost(building);
        ModernButton(
            canvas,
            new UiRect(14, 298, Width - 28, 30),
            cost > 0 ? $"Renovieren  ·  {Ui.Money(cost)}" : "Neuwertig",
            () => Ui.ShowError(state.Renovate(building)),
            enabled: cost > 0 && cost <= state.Money,
            tint: cost > 0 && cost <= state.Money ? Theme.Accent : null);
        var half = (Width - 34) / 2;
        ModernButton(canvas, new UiRect(14, 334, half, 28), "Zur Übersicht", () => Ui.Open(() => new BuildingsWindow(Ui)).ShowCategory(info.Category));
        ModernButton(
            canvas,
            new UiRect(Width - 14 - half, 334, half, 28),
            _confirmDemolish ? "Wirklich?" : "Abreißen",
            () =>
            {
                if (!_confirmDemolish)
                {
                    _confirmDemolish = true;
                }
                else if (state.Demolish(building.Row, building.Col))
                {
                    Ui.PlaySound("ABRIS18B");
                    Close();
                }
                else
                {
                    Ui.ShowError(state.CanDemolish(building.Row, building.Col));
                }
            },
            tint: _confirmDemolish ? Theme.Bad : null);
        SaleButton(canvas, state, building);
    }

    private void SaleButton(UiCanvas canvas, GameState state, PlacedBuilding building)
    {
        var offered = state.IsOnSale(building);
        var label = offered ? "Steht zum Verkauf" : $"Verkaufen  ·  ab {Ui.Money(state.SalePrice(building.Info))}";
        ModernButton(canvas, new UiRect(14, 370, Width - 28, 28), label, () => Sell(state, building), enabled: !offered);
    }

    private void Gauge(UiCanvas canvas, int y, string label, int percent)
    {
        Fact(canvas, 14, Width - 14, y, label, $"{percent} %");
        Meter(canvas, new UiRect(14, y + 20, Width - 28, 6), percent, Theme.Level(percent));
    }
}
