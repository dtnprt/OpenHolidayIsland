using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The modern building list (not in the original): sortable columns with bars, and renovating a single
/// building or the whole category.
/// </summary>
public sealed partial class BuildingsWindow
{
    private const int ModernWidth = 576;
    private const int ModernHeight = 404;
    private const int ModernRows = 9;

    private static readonly (string Title, int Right)[] Columns =
        [("Gebäude", 200), ("Auslastung", 312), ("Zustand", 420), ("Preis", 478), ("Gewinn", 562)];

    private int _sort = 4;
    private bool _descending;
    private ButtonIcons? _icons;

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        ModernFrame(canvas, "Meine Gebäude");
        _icons ??= new ButtonIcons(Ui.Assets);
        for (var i = 0; i < Filters.Length; i++)
        {
            var index = i;
            var tab = new UiRect(12 + (i * 37), 42, 33, 30);
            AddRegion(
                tab,
                () =>
                {
                    _filter = index;
                    _first = 0;
                },
                CategoryName(Filters[i].Category));
            canvas.Round(tab, Theme.SmallRadius, _filter == i || IsHover(tab) ? Theme.White : Theme.Face, _filter == i ? 250 : 210);
            if (_filter == i)
            {
                canvas.Round(new UiRect(tab.X + 7, tab.Bottom + 1, tab.Width - 14, 3), 1, Theme.Accent);
            }

            canvas.Draw(_icons.Get(Filters[i].Offset), tab.X + 5, tab.Y + 3);
        }

        var filter = Filters[_filter];
        var list = Sorted(state.EnumerateBuildings().Where(b => b.Owner == GameState.PlayerOwner && Matches(state, b, filter.Category))).ToList();
        _first = Math.Clamp(_first, 0, Math.Max(0, list.Count - ModernRows));
        for (var i = 0; i < Columns.Length; i++)
        {
            var column = i;
            var left = i == 0 ? 12 : Columns[i - 1].Right + 4;
            var head = new UiRect(left, 82, Columns[i].Right - left, 20);
            AddRegion(head, () =>
            {
                _descending = _sort == column && !_descending;
                _sort = column;
            }, "Sortieren");
            var title = Columns[i].Title + (_sort == i ? (_descending ? " (ab)" : " (auf)") : string.Empty);
            Type.Draw(canvas, title, i == 0 ? left + 6 : head.Right, 84, _sort == i ? Theme.Accent : Theme.Muted, FontFace.Small, i == 0 ? TextAlign.Left : TextAlign.Right);
        }

        for (var i = 0; i < ModernRows && _first + i < list.Count; i++)
        {
            var building = list[_first + i];
            var row = new UiRect(10, 106 + (i * 25), Width - 20, 24);
            var selected = _selected == (building.Row, building.Col);
            ModernButton(canvas, row, string.Empty, () => _selected = (building.Row, building.Col), selected, flat: true);
            Type.Draw(canvas, Type.Fit(building.Name, 180), 18, row.Y + 3, Theme.White);
            Percent(canvas, Columns[1].Right, row.Y, building.Utilisation);
            Percent(canvas, Columns[2].Right, row.Y, building.Condition);
            Type.Draw(canvas, building.DefaultPrice > 0 ? GameUi.Decimal(building.Price) : "–", Columns[3].Right, row.Y + 3, Theme.Text, align: TextAlign.Right);
            var profit = building.MonthlyProfit;
            Type.Draw(canvas, GameUi.Number(profit), Columns[4].Right, row.Y + 3, profit < 0 ? Theme.Bad : Theme.Good, align: TextAlign.Right);
        }

        if (list.Count == 0)
        {
            Type.Draw(canvas, "Von dieser Art besitzen Sie noch nichts.", Width / 2, 190, Theme.Muted, align: TextAlign.Center);
        }

        Type.Draw(canvas, $"{list.Count} Gebäude  ·  Gewinn {Ui.Money(list.Sum(b => b.MonthlyProfit))} im Monat", 16, 334, Theme.Muted, FontFace.Small);
        PaintFooter(canvas, state, list);
    }

    private static string CategoryName(BuildingCategory category) => category switch
    {
        BuildingCategory.House => "Häuser",
        BuildingCategory.Hotel => "Hotels",
        BuildingCategory.Gastronomy => "Gastronomie",
        BuildingCategory.Shop => "Geschäfte",
        BuildingCategory.Sport => "Sport",
        BuildingCategory.Attraction => "Attraktionen",
        BuildingCategory.Nature => "Natur",
        BuildingCategory.Rental => "Verleih",
        BuildingCategory.Airport => "Flughäfen",
        BuildingCategory.Harbor => "Häfen",
        _ => "Versorgung",
    };

    private void PaintFooter(UiCanvas canvas, GameState state, List<PlacedBuilding> list)
    {
        canvas.Round(new UiRect(12, 356, Width - 24, 1), 0, Theme.White, 26);
        var current = list.FirstOrDefault(b => (b.Row, b.Col) == _selected);
        var y = 364;
        ModernStepper(
            canvas,
            new UiRect(12, y, 140, 28),
            current is { DefaultCharge: > 0 } ? $"{GameUi.Decimal(current.Price)} {Ui.Currency}" : "Preis",
            d => Adjust(state, current, d),
            current is { DefaultCharge: > 0 });
        ModernButton(canvas, new UiRect(160, y, 90, 28), "Hinspringen", () => Ui.Main?.CenterOn(current!.Row, current.Col), enabled: current is not null);
        var cost = current is null ? 0 : state.RenovationCost(current);
        ModernButton(canvas, new UiRect(256, y, 100, 28), "Renovieren", () => Ui.ShowError(state.Renovate(current!)), enabled: cost > 0, help: cost > 0 ? Ui.Money(cost) : null);
        var all = list.Sum(state.RenovationCost);
        ModernButton(
            canvas,
            new UiRect(362, y, Width - 374, 28),
            all > 0 ? $"Alle: {Ui.Money(all)}" : "Alle neuwertig",
            () => RenovateAll(state, list),
            enabled: all > 0 && all <= state.Money,
            help: "Alle Gebäude dieser Liste renovieren");
    }

    private void RenovateAll(GameState state, List<PlacedBuilding> list)
    {
        var total = list.Sum(state.RenovationCost);
        foreach (var building in list.Where(b => state.RenovationCost(b) > 0))
        {
            state.Renovate(building);
        }

        Ui.ShowMessage($"Renoviert: {Ui.Money(total)}");
    }

    private IEnumerable<PlacedBuilding> Sorted(IEnumerable<PlacedBuilding> buildings)
    {
        if (_sort == 0)
        {
            return _descending ? buildings.OrderByDescending(b => b.Name, StringComparer.CurrentCulture) : buildings.OrderBy(b => b.Name, StringComparer.CurrentCulture);
        }

        Func<PlacedBuilding, double> key = _sort switch
        {
            1 => b => b.Utilisation,
            2 => b => b.Condition,
            3 => b => b.Price,
            _ => b => b.MonthlyProfit,
        };
        return _descending ? buildings.OrderByDescending(key) : buildings.OrderBy(key);
    }

    private static void Percent(UiCanvas canvas, int right, int y, int value)
    {
        Meter(canvas, new UiRect(right - 100, y + 9, 54, 6), value, Theme.Level(value));
        Type.Draw(canvas, $"{value} %", right, y + 3, Theme.Text, align: TextAlign.Right);
    }
}
