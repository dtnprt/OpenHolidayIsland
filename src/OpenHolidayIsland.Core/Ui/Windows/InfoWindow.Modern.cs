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

    /// <summary>Reasons for missing guests shown on the card.</summary>
    private const int ShownReasons = 3;

    private bool _confirmDemolish;
    private (PlacedBuilding? Building, DateOnly Date, long Charge, GuestOutlook? Outlook) _reasons;

    private int ModernHeight => Ui.State is { } state && state.BuildingAt(_row, _col) is { } b
        ? b.Owner == GameState.PlayerOwner ? 408 + ReasonsHeight(Outlook(state, b)) : 232
        : 118;

    private static int ReasonsHeight(GuestOutlook? outlook) =>
        outlook is null ? 0 : 30 + (Math.Min(ShownReasons, outlook.Reasons.Count) * 20);

    // What the building can expect and why not more, worked out once a day or after a new price (it surveys the island).
    private GuestOutlook? Outlook(GameState state, PlacedBuilding building)
    {
        if (_reasons.Building != building || _reasons.Date != state.Date || _reasons.Charge != building.Charge)
        {
            var outlook = building.Info.Capacity <= 0 ? null : state.Outlook(building);
            _reasons = (building, state.Date, building.Charge, outlook);
        }

        return _reasons.Outlook;
    }

    /// <summary>A reason for missing guests in words.</summary>
    public static string Describe(GuestFactor factor, bool lodging) => factor switch
    {
        GuestFactor.Price => lodging ? "Miete zu hoch für die Qualität" : "Preis zu hoch für die Qualität",
        GuestFactor.IslandQuality => "Insel zu wenig attraktiv",
        GuestFactor.ClassOffer => "Zu wenig Gastronomie, Läden, Verleih",
        GuestFactor.Competition => "Zu viel Angebot für die Gäste",
        GuestFactor.Reputation => "Ruf zu schlecht",
        GuestFactor.Advertising => "Zu wenig Werbung",
        GuestFactor.Economy => "Schwache Konjunktur",
        _ => "Flug- und Schiffsplätze fehlen",
    };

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
        PaintReasons(canvas, state, building, 408);
    }

    private void PaintReasons(UiCanvas canvas, GameState state, PlacedBuilding building, int y)
    {
        if (Outlook(state, building) is not { } outlook)
        {
            return;
        }

        canvas.Round(new UiRect(12, y, Width - 24, 1), 0, Theme.White, 26);
        var lodging = building.Info.IsLodging;
        Type.Draw(canvas, lodging ? "Gäste nächsten Monat" : "Kunden nächsten Monat", 14, y + 6, Theme.Muted, FontFace.Small);
        var full = outlook.Expected * 100 / Math.Max(1, outlook.Capacity);
        Type.Draw(canvas, $"{GameUi.Number(outlook.Expected)} / {GameUi.Number(outlook.Capacity)}", Width - 14, y + 6, Theme.Level(full), FontFace.Small, TextAlign.Right);
        y += 28;
        foreach (var reason in outlook.Reasons.Take(ShownReasons))
        {
            var text = reason.Factor != GuestFactor.Price ? Describe(reason.Factor, lodging)
                : state.Connection(building) < 50 ? "Zu teuer, weil die Straße fehlt"
                : building.Condition < 50 ? "Zu teuer für den Zustand"
                : Describe(reason.Factor, lodging);
            Type.Draw(canvas, Type.Fit(text, Width - 100), 14, y, Theme.Text);
            Type.Draw(canvas, $"−{reason.Lost} %", Width - 14, y, Theme.Warn, align: TextAlign.Right);
            y += 20;
        }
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
