using System.Globalization;
using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The modern build menu (not in the original): category tabs, cards with pictures and prices; choosing a card
/// takes up the building tool at once. It opens next to the tool buttons (<see cref="UiSettings.Toolbar"/>):
/// lying at the bottom or top edge, standing upright at the sides.
/// </summary>
public sealed partial class BuildWindow
{
    private const int ModernWidth = 624;
    private const int ModernHeight = 232;
    private const int Cards = 4;
    private const int CardWidth = 92;
    private const int PictureWidth = 84;
    private const int PictureHeight = 74;

    private const int UprightWidth = 250;
    private const int RowsTop = 114;
    private const int RowStep = 52;
    private const int RowPictureWidth = 60;
    private const int RowPictureHeight = 44;

    // Everything of the upright menu but its list.
    private const int UprightFrame = 222;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private readonly Dictionary<int, RgbaImage> _pictures = [];
    private object? _pictureState;
    private ButtonIcons? _icons;

    private bool Upright => Ui.Settings.Toolbar is ToolbarSide.Left or ToolbarSide.Right;

    /// <summary>Entries of the upright list that fit between the panels of the screen.</summary>
    private int Rows => Math.Clamp((MainWindow.FreeArea(Ui).Height - UprightFrame) / RowStep, 2, 6);

    private int UprightHeight => UprightFrame + (Rows * RowStep);

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        ModernFrame(canvas, Type.Fit("Bauen · " + CategoryName(state, Category), Width - 48, FontFace.Strong));
        if (!ReferenceEquals(_pictureState, state))
        {
            _pictureState = state;
            _pictures.Clear();
        }

        if (Upright)
        {
            PaintUpright(canvas, state);
        }
        else
        {
            PaintAcross(canvas, state);
        }
    }

    private void PaintAcross(UiCanvas canvas, GameState state)
    {
        PaintTabs(canvas, state, 10, 11);
        var types = Types;
        _first = Math.Clamp(_first, 0, Math.Max(0, types.Count - Cards));
        var top = 78;
        ModernButton(canvas, new UiRect(8, top, 20, 118), "‹", () => Scroll(-1), enabled: _first > 0, repeat: true);
        ModernButton(canvas, new UiRect(32 + (Cards * (CardWidth + 4)), top, 20, 118), "›", () => Scroll(1), enabled: _first + Cards < types.Count, repeat: true);
        for (var i = 0; i < Cards && _first + i < types.Count; i++)
        {
            var index = _first + i;
            var shown = index == _selected ? SelectedType : types[index];
            if (state.Rules.Get(shown) is not { } info)
            {
                continue;
            }

            var card = new UiRect(32 + (i * (CardWidth + 4)), top, CardWidth, 118);
            Card(canvas, card, index);
            canvas.DrawSharp(Picture(state, shown, canvas.Scale, PictureWidth, PictureHeight), card.X + 4, card.Y + 3);
            var affordable = state.Money >= info.Price;
            Type.Draw(canvas, Type.Fit(info.Name, CardWidth - 8, FontFace.Small), card.X + (CardWidth / 2), card.Y + 79, Theme.White, FontFace.Small, TextAlign.Center);
            Type.Draw(canvas, GameUi.Number(info.Price), card.X + (CardWidth / 2), card.Y + 97, affordable ? Theme.Muted : Theme.Bad, FontFace.Small, TextAlign.Center);
        }

        var hint = types.Count > Cards
            ? $"{_first + 1}–{Math.Min(types.Count, _first + Cards)} von {types.Count}  ·  {(Ui.TouchMode ? "‹ › blättert" : "Mausrad blättert")}"
            : Ui.TouchMode ? "Karte wählen, dann auf die Insel tippen" : "Karte wählen, dann auf die Insel klicken";
        Type.Draw(canvas, hint, 32, 205, Theme.Muted, FontFace.Small);
        var x = 32 + (Cards * (CardWidth + 4)) + 28;
        if (state.Rules.Get(SelectedType) is { } selected)
        {
            Type.Draw(canvas, Type.Fit(selected.Name, Width - 14 - x, FontFace.Strong), x, top - 2, Theme.White, FontFace.Strong);
            PaintFacts(canvas, state, selected, x, top + 22, 18, true);
            PaintRotate(canvas, state, selected, new UiRect(x, top + 120, Width - 14 - x, 24));
        }
    }

    private void PaintUpright(UiCanvas canvas, GameState state)
    {
        PaintTabs(canvas, state, 15, 6);
        var types = Types;
        var rows = Rows;
        _first = Math.Clamp(_first, 0, Math.Max(0, types.Count - rows));
        var list = (rows * RowStep) - 4;
        var half = (list - 4) / 2;
        var up = new UiRect(Width - 28, RowsTop, 20, half);
        var down = new UiRect(Width - 28, RowsTop + half + 4, 20, half);
        ModernButton(canvas, up, string.Empty, () => Scroll(-1), enabled: _first > 0, repeat: true);
        ModernButton(canvas, down, string.Empty, () => Scroll(1), enabled: _first + rows < types.Count, repeat: true);
        Chevron(canvas, up, -1, _first > 0);
        Chevron(canvas, down, 1, _first + rows < types.Count);
        for (var i = 0; i < rows && _first + i < types.Count; i++)
        {
            var index = _first + i;
            var shown = index == _selected ? SelectedType : types[index];
            if (state.Rules.Get(shown) is not { } info)
            {
                continue;
            }

            var row = new UiRect(8, RowsTop + (i * RowStep), Width - 40, RowStep - 4);
            Card(canvas, row, index);
            canvas.DrawSharp(Picture(state, shown, canvas.Scale, RowPictureWidth, RowPictureHeight), row.X + 3, row.Y + 2);
            var text = row.X + RowPictureWidth + 8;
            var affordable = state.Money >= info.Price;
            Type.Draw(canvas, Type.Fit(info.Name, row.Right - text - 4, FontFace.Small), text, row.Y + 6, Theme.White, FontFace.Small);
            Type.Draw(canvas, Ui.Money(info.Price), text, row.Y + 25, affordable ? Theme.Muted : Theme.Bad, FontFace.Small);
        }

        var y = RowsTop + (rows * RowStep) + 4;
        if (state.Rules.Get(SelectedType) is { } selected)
        {
            PaintFacts(canvas, state, selected, 14, y, 17, false);
            PaintRotate(canvas, state, selected, new UiRect(8, y + 72, Width - 16, 24));
        }
    }

    /// <summary>The button behind a building: choosing it takes up the building tool.</summary>
    private void Card(UiCanvas canvas, UiRect rect, int index)
    {
        var building = index == _selected && Ui.Main?.Tool == ToolKind.Build;
        ModernButton(canvas, rect, string.Empty, () =>
        {
            Select(index);
            StartBuilding();
        }, building);
        if (index == _selected && !building)
        {
            canvas.Outline(rect, Theme.SmallRadius, Theme.Accent);
        }
    }

    private static void Chevron(UiCanvas canvas, UiRect rect, int direction, bool enabled)
    {
        var x = rect.X + (rect.Width / 2);
        var y = rect.Y + (rect.Height / 2) + (2 * direction);
        for (var i = -4; i <= 4; i++)
        {
            canvas.Round(new UiRect(x + i - 1, y - (direction * Math.Abs(i)) - 1, 2, 2), 1, enabled ? Theme.White : Theme.Muted, enabled ? 255 : 120);
        }
    }

    private void PaintTabs(UiCanvas canvas, GameState state, int left, int perRow)
    {
        _icons ??= new ButtonIcons(Ui.Assets);
        var count = 0;
        for (var category = 0; category < state.Rules.Menu.Count && category < 12; category++)
        {
            if (category == (int)BuildingCategory.Hotel && state.Goal.Scenario?.NoHotels == true)
            {
                continue;
            }

            if (category == 7)
            {
                continue; // roads have their own tool
            }

            var index = category;
            var tab = new UiRect(left + (count % perRow * 37), 40 + (count / perRow * 36), 33, 30);
            count++;
            var name = CategoryName(state, category);
            AddRegion(tab, () => ShowCategory(index), name);
            canvas.Round(tab, Theme.SmallRadius, Category == category || IsHover(tab) ? Theme.White : Theme.Face, Category == category ? 250 : 210);
            if (Category == category)
            {
                canvas.Round(new UiRect(tab.X + 7, tab.Bottom + 1, tab.Width - 14, 3), 1, Theme.Accent);
            }

            // Tool bar buttons 9..20 open the categories 0..11.
            canvas.Draw(_icons.Get(MainWindow.ButtonOffset(9 + category)), tab.X + 5, tab.Y + 3);
        }
    }

    private void PaintFacts(UiCanvas canvas, GameState state, BuildingInfo info, int x, int y, int step, bool price)
    {
        void Line(string label, string value, UiColor? color = null)
        {
            Fact(canvas, x, Width - 14, y, label, value, color);
            y += step;
        }

        if (price)
        {
            Line("Preis", Ui.Money(info.Price), state.Money >= info.Price ? null : Theme.Bad);
        }

        Line("Bauzeit", $"{info.BuildAmount} {TimeUnit(info.BuildUnit)}");
        Line("Unterhalt", Ui.Money(info.MonthlyCost));
        Line("Kapazität", GameUi.Number(info.Capacity));
        if (info.IsLodging)
        {
            Line("Miete/Wo.", Ui.Money(info.MonthlyIncome / 4));
        }
        else
        {
            Line("Umsatz", Ui.Money(info.MonthlyIncome));
        }
    }

    private void PaintRotate(UiCanvas canvas, GameState state, BuildingInfo info, UiRect rect)
    {
        var directions = state.BuildMenuRows(Category);
        if (directions.Count > _selected && directions[_selected].Count(t => t >= 0) > 1 && info.HarborDirection < 0)
        {
            ModernButton(canvas, rect, "Drehen", Rotate);
        }
    }

    private void Rotate()
    {
        _direction++;
        if (Ui.Main?.Tool == ToolKind.Build)
        {
            Ui.Main.SelectTool(ToolKind.Build, SelectedType);
        }
    }

    private string CategoryName(GameState state, int category) => category < state.Rules.Menu.Count
        ? German.TextInfo.ToTitleCase(Ui.Assets.TextAfter("BAUMENU.TXT", "Baumenuueberschriften:", category + 1, state.Rules.Menu[category].Name).ToLower(German))
        : string.Empty;

    private RgbaImage Picture(GameState state, int type, double scale, int width, int height)
    {
        if (_pictures.TryGetValue(type + (1000 * (Ui.Renderer?.Rotation ?? 0)), out var cached) && cached.Width == UiCanvas.ToPixels(width, scale))
        {
            return cached;
        }

        var picture = new RgbaImage(UiCanvas.ToPixels(width, scale), UiCanvas.ToPixels(height, scale));
        if (Ui.Renderer is { } renderer && renderer.ComposeBuilding(type) is { Count: > 0 } items)
        {
            var (left, top, right, bottom) = OpaqueBounds(items);
            var whole = new RgbaImage(Math.Max(1, right - left), Math.Max(1, bottom - top));
            foreach (var item in items)
            {
                whole.Blit(item.Image, item.X - left, item.Y - top);
            }

            Fit(whole, picture, scale);
        }

        _pictures[type + (1000 * (Ui.Renderer?.Rotation ?? 0))] = picture;
        return picture;
    }

    /// <summary>
    /// Centres <paramref name="source"/> in the target, which holds <paramref name="magnification"/> pixels per
    /// unit: shown at its original size, or shrunk (averaging) if it is larger.
    /// </summary>
    private static void Fit(RgbaImage source, RgbaImage target, double magnification)
    {
        var scale = Math.Max(1.0 / magnification, Math.Max((double)source.Width / target.Width, (double)source.Height / target.Height));
        var width = Math.Max(1, (int)(source.Width / scale));
        var height = Math.Max(1, (int)(source.Height / scale));
        var offsetX = (target.Width - width) / 2;
        var offsetY = (target.Height - height) / 2;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                int r = 0, g = 0, b = 0, a = 0, n = 0;
                for (var sy = (int)(y * scale); sy < Math.Min(source.Height, Math.Max((int)(y * scale) + 1, (int)((y + 1) * scale))); sy++)
                {
                    for (var sx = (int)(x * scale); sx < Math.Min(source.Width, Math.Max((int)(x * scale) + 1, (int)((x + 1) * scale))); sx++)
                    {
                        var i = ((sy * source.Width) + sx) * 4;
                        int alpha = source.Pixels[i + 3];
                        r += source.Pixels[i] * alpha;
                        g += source.Pixels[i + 1] * alpha;
                        b += source.Pixels[i + 2] * alpha;
                        a += alpha;
                        n++;
                    }
                }

                if (a > 0)
                {
                    target.SetPixel(offsetX + x, offsetY + y, (byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(a / n));
                }
            }
        }
    }
}
