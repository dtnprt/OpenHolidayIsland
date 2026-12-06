using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>GEBÄUDEÜBERSICHT (MENU.BMP): the player's buildings of one category with utilisation, condition and profit.</summary>
public sealed partial class BuildingsWindow : UiWindow
{
    private const int Rows = 13;
    private const int RowHeight = 16;

    // Filter strip: offset in BUTTOFF.BMP, category, price label (INFOBOX.TXT line).
    private static readonly (int Offset, BuildingCategory Category, string PriceLabel)[] Filters =
    [
        (264, BuildingCategory.House, "Miete DM/W"),
        (289, BuildingCategory.Hotel, "Miete DM/W"),
        (314, BuildingCategory.Gastronomy, "Menüpreis: DM"),
        (339, BuildingCategory.Shop, "Preis: DM"),
        (364, BuildingCategory.Sport, "Gebühren: DM"),
        (389, BuildingCategory.Attraction, "Eintritt: DM"),
        (414, BuildingCategory.Nature, "Eintritt: DM"),
        (464, BuildingCategory.Rental, "Gebühren: DM"),
        (489, BuildingCategory.Airport, "Gebühren: DM"),
        (514, BuildingCategory.Harbor, "Gebühren: DM"),
        (539, BuildingCategory.Utility, "Preis: DM"),
    ];

    private int _filter;
    private int _first;
    private (int Row, int Col) _selected = (-1, -1);

    public BuildingsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 320;

    public override int Height => Modern ? ModernHeight : 320;

    public void ShowCategory(BuildingCategory category)
    {
        _filter = Math.Max(0, Array.FindIndex(Filters, f => f.Category == category));
        _first = 0;
    }

    public override void Wheel(int x, int y, int delta) => _first = Math.Max(0, _first - delta);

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

        canvas.DrawPart(Ui.Assets.Image("MENU"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, T(0, "GEBÄUDEÜBERSICHT"));
        Ui.Font.Draw(canvas, T(1, "Name"), 7, 33);
        Ui.Font.Draw(canvas, T(2, "Auslastung") + " %", 80, 33);
        Ui.Font.Draw(canvas, T(3, "Zustand") + " %", 170, 33);
        Ui.Font.Draw(canvas, T(4, "Gewinn") + " " + Ui.Currency, 238, 33);

        var filter = Filters[_filter];
        var list = state.EnumerateBuildings()
            .Where(b => b.Owner == GameState.PlayerOwner && Matches(state, b, filter.Category))
            .ToList();
        _first = Math.Clamp(_first, 0, Math.Max(0, list.Count - Rows));
        var swatches = Ui.Assets.Image("MENUAUS");
        for (var i = 0; i < Rows && _first + i < list.Count; i++)
        {
            var building = list[_first + i];
            var y = 49 + (i * RowHeight);
            var selected = _selected == (building.Row, building.Col);
            var color = selected ? FontColor.Blue : FontColor.Black;
            Ui.Font.Draw(canvas.Sub(0, y, 104, RowHeight), building.Name, 7, 0, color);
            Swatch(canvas, swatches, 108, y, building.Utilisation, color);
            Swatch(canvas, swatches, 180, y, building.Condition, color);
            Ui.Font.DrawRight(canvas, GameUi.Number(building.MonthlyProfit), 290, y, color);
            AddRegion(new UiRect(5, y, 290, RowHeight), () => _selected = (building.Row, building.Col));
        }

        Button(canvas, new UiRect(299, 51, 16, 16), () => _first--, "MENUSCUP", repeat: true);
        Button(canvas, new UiRect(299, 241, 16, 16), () => _first++, "MENUSCDP", repeat: true);
        if (list.Count > Rows)
        {
            canvas.Draw(Ui.Assets.Image("MENUSCLI"), 299, 67 + (158 * _first / (list.Count - Rows)));
        }

        var current = list.FirstOrDefault(b => (b.Row, b.Col) == _selected);
        PaintActions(canvas, state, current, filter.PriceLabel);

        var normal = Ui.Assets.Image("BUTTOFF");
        var down = Ui.Assets.Image("BUTTON");
        for (var i = 0; i < Filters.Length; i++)
        {
            var index = i;
            var rect = new UiRect(8 + (i * 25), 286, 25, 26);
            AddRegion(rect, () =>
            {
                _filter = index;
                _first = 0;
            });
            canvas.DrawPart(_filter == i || IsDown(rect) ? down : normal, Filters[i].Offset, 0, 25, 25, rect.X, rect.Y);
        }
    }

    private static bool Matches(GameState state, PlacedBuilding building, BuildingCategory category) =>
        state.Rules.Get(building.Type)?.Category == category;

    private string T(int line, string fallback) => Ui.Assets.Text("UMENU.TXT", line, fallback);

    private void PaintActions(UiCanvas canvas, GameState state, PlacedBuilding? current, string priceLabel)
    {
        Ui.Font.DrawCentered(canvas, priceLabel, 183, 280, 249);
        var renovate = new UiRect(9, 263, 80, 20);
        PushButton(canvas, renovate, T(9, "Renovieren"), () =>
        {
            if (current is not null)
            {
                var cost = state.RenovationCost(current);
                var result = state.Renovate(current);
                if (result == BuildResult.Ok)
                {
                    Ui.ShowMessage($"Renoviert: {Ui.Money(cost)}");
                }
                else
                {
                    Ui.ShowError(result);
                }
            }
        });
        PushButton(canvas, new UiRect(96, 263, 80, 20), T(10, "Springe hin"), () =>
        {
            if (current is not null)
            {
                Ui.Main?.CenterOn(current.Row, current.Col);
            }
        });
        Button(canvas, new UiRect(183, 266, 16, 16), () => Adjust(state, current, -1), "BMLINKPR", repeat: true);
        canvas.Draw(Ui.Assets.Image(IsDown(new UiRect(183, 266, 16, 16)) ? "BMLINKPR" : "BMLINK"), 183, 266);
        Button(canvas, new UiRect(264, 266, 16, 16), () => Adjust(state, current, 1), "BMRECHPR", repeat: true);
        canvas.Draw(Ui.Assets.Image(IsDown(new UiRect(264, 266, 16, 16)) ? "BMRECHPR" : "BMRECH"), 264, 266);
        canvas.Fill(202, 266, 60, 15, new UiColor(199, 199, 199));
        if (current is not null)
        {
            Ui.Font.DrawCentered(canvas, GameUi.Decimal(current.Price), 202, 261, 267);
        }
    }

    private static void Adjust(GameState state, PlacedBuilding? building, int steps)
    {
        if (building is not null)
        {
            state.AdjustPrice(building, steps);
        }
    }

    private void PushButton(UiCanvas canvas, UiRect rect, string label, Action click)
    {
        AddRegion(rect, click);
        canvas.DrawPart(Ui.Assets.Image(IsDown(rect) ? "MENUBUPR" : "MENUBU"), 0, 0, rect.Width, rect.Height, rect.X, rect.Y);
        Ui.Font.DrawCentered(canvas, label, rect.X, rect.Right - 1, rect.Y + 3);
    }

    private void Swatch(UiCanvas canvas, Graphics.RgbaImage swatches, int x, int y, int value, FontColor color)
    {
        var step = Math.Clamp(9 - (value / 10), 0, 9);
        canvas.DrawPart(swatches, step * 32, 0, 32, 15, x, y);
        Ui.Font.DrawCentered(canvas, GameUi.Number(value), x, x + 31, y, color);
    }
}
