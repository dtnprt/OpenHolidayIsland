using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The build menu (BAUWIN1 / BAUWIN2): list, preview, price figures and "Bauen". Layout from the
/// "Lage der Dinge" table at the end of BAUMENU.DAT.
/// </summary>
public sealed partial class BuildWindow : UiWindow
{
    private const int RowHeight = 15;

    private int _selected;
    private int _first;
    private int _direction;

    public BuildWindow(GameUi ui)
        : base(ui)
    {
    }

    public int Category { get; private set; }

    public override int Width => Modern ? (Upright ? UprightWidth : ModernWidth) : Big ? 486 : 422;

    public override int Height => Modern ? (Upright ? UprightHeight : ModernHeight) : Big ? 252 : 186;

    private IReadOnlyList<int> Types => Ui.State?.BuildMenuTypes(Category) ?? [];

    private int SelectedType
    {
        get
        {
            var types = Types;
            if (types.Count == 0)
            {
                return -1;
            }

            var directions = Ui.State!.BuildMenuRows(Category);
            var index = Math.Clamp(_selected, 0, types.Count - 1);
            if (index < directions.Count)
            {
                var valid = directions[index].Where(t => t >= 0).ToList();

                // Harbours of one size are listed as four orientations; larger rows may hold two sizes.
                if (valid.Count > 0)
                {
                    return valid[_direction % Math.Min(4, valid.Count)];
                }
            }

            return types[index];
        }
    }

    /// <summary>Large buildings (airports, harbours) use the bigger window.</summary>
    private bool Big
    {
        get
        {
            if (Ui.State is not { } state)
            {
                return false;
            }

            return Types.Any(t => state.Rules.Get(t) is { } info && info.Rows + info.Cols > 4);
        }
    }

    private int Visible => Modern ? (Upright ? Rows : Cards) : Big ? 11 : 7;

    public void ShowCategory(int category)
    {
        Category = category;
        _selected = 0;
        _first = 0;
        _direction = 0;
        X = Math.Clamp(X, 0, Math.Max(0, Ui.Width - Width));
        Y = Math.Clamp(Y, 0, Math.Max(0, Ui.Height - Height));
        Select(0);
    }

    public override void Wheel(int x, int y, int delta) => Scroll(-delta);

    public override void Close()
    {
        Ui.Main?.ResetTool();
        base.Close();
    }

    private void Select(int index)
    {
        _selected = Math.Clamp(index, 0, Math.Max(0, Types.Count - 1));
        _direction = 0;
        if (Ui.Main?.Tool == ToolKind.Build)
        {
            Ui.Main.SelectTool(ToolKind.Build, SelectedType);
        }

        Ui.Invalidate();
    }

    private void Scroll(int delta) => _first = Math.Clamp(_first + delta, 0, Math.Max(0, Types.Count - Visible));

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

        var big = Big;
        var background = Ui.Assets.Image(big ? "BAUWIN2" : "BAUWIN1");
        canvas.DrawPart(background, 0, 0, Width, Height, 0, 0);
        var title = Ui.Assets.TextAfter("BAUMENU.TXT", "Baumenuueberschriften:", Category + 1, state.Rules.Menu[Category].Name.ToUpperInvariant());
        TitleBar(canvas, title);

        // list with scroll buttons
        var buttonBottom = big ? 226 : 160;
        Button(canvas, new UiRect(46, 26, 32, 19), () => Scroll(-1), "BMUPPRES", repeat: true);
        Button(canvas, new UiRect(46, buttonBottom, 32, 19), () => Scroll(1), "BMDOWNPR", repeat: true);
        var types = Types;
        for (var i = 0; i < Visible && _first + i < types.Count; i++)
        {
            var index = _first + i;
            var y = 49 + (i * RowHeight);
            var name = state.Rules.Get(types[index])?.Name ?? "?";
            Ui.Font.Draw(canvas.Sub(13, y, 96, RowHeight), name, 3, 0, index == _selected ? FontColor.White : FontColor.Black);
            AddRegion(new UiRect(13, y, 96, RowHeight), () => Select(index));
        }

        var type = SelectedType;
        if (state.Rules.Get(type) is not { } info)
        {
            return;
        }

        // preview
        var preview = big ? UiRect.Corners(115, 47, 314, 206) : UiRect.Corners(115, 47, 250, 140);
        PaintPreview(canvas.Sub(preview.X, preview.Y, preview.Width, preview.Height), preview.Width, preview.Height, type);
        Ui.Font.DrawCentered(canvas, info.Name, preview.X, preview.Right - 1, preview.Bottom + 3, FontColor.White);
        if (state.BuildMenuRows(Category) is var rows && rows.Count > _selected &&
            rows[_selected].Count(t => t >= 0) > 1 && info.HarborDirection < 0)
        {
            var rotate = new UiRect(preview.Right - 17, preview.Bottom - 18, 16, 16);
            canvas.Draw(Ui.Assets.Image(IsDown(rotate) ? "BMDRBUPR" : "BMDREHBU"), rotate.X, rotate.Y);
            AddRegion(rotate, () =>
            {
                _direction++;
                if (Ui.Main?.Tool == ToolKind.Build)
                {
                    Ui.Main.SelectTool(ToolKind.Build, SelectedType);
                }
            });
        }

        // figures
        var x = big ? 64 : 0;
        string Label(int line, string fallback) => Ui.Assets.TextAfter("BAUMENU.TXT", "Andere Baumenuetexte:", line, fallback);
        Ui.Font.Draw(canvas, Label(1, "Preis:"), 262 + x, 50);
        Figure(canvas, x, 50, GameUi.Number(info.Price), Ui.Currency);
        Ui.Font.Draw(canvas, Label(2, "Bauzeit:"), 262 + x, 65);
        Figure(canvas, x, 65, info.BuildAmount.ToString(System.Globalization.CultureInfo.InvariantCulture), TimeUnit(info.BuildUnit));
        Ui.Font.Draw(canvas, Label(3, "Unterhalt:"), 262 + x, 80);
        Figure(canvas, x, 94, GameUi.Number(info.MonthlyCost), Label(4, "DM/M"));
        Ui.Font.Draw(canvas, Label(5, "Kapazität:"), 262 + x, 109);
        Figure(canvas, x, 123, info.Capacity.ToString(System.Globalization.CultureInfo.InvariantCulture), Label(6, "Url./M"));
        if (info.IsLodging)
        {
            Ui.Font.Draw(canvas, Label(7, "Miete:"), 262 + x, 138);
            Figure(canvas, x, 138, GameUi.Number(info.MonthlyIncome / 4), "DM/W");
        }
        else
        {
            Ui.Font.Draw(canvas, Label(8, "Umsatz:"), 262 + x, 138);
            Figure(canvas, x, 138, GameUi.Number(info.MonthlyIncome), Label(4, "DM/M"));
        }

        var bottom = big ? 226 : 160;
        Button(canvas, new UiRect(255 + x, bottom, 80, 19), Close, "BMBUTPRE", label: Label(9, "Schließen"));
        Button(canvas, new UiRect(335 + x, bottom, 80, 19), StartBuilding, "BMBUTPRE", label: Label(10, "Bauen"));
    }

    private void StartBuilding()
    {
        var type = SelectedType;
        if (type >= 0 && Ui.State?.Rules.Get(type) is { } info)
        {
            if (Ui.State.Money < info.Price)
            {
                Ui.ShowError(BuildResult.NotEnoughMoney);
                return;
            }

            Ui.Main?.SelectTool(ToolKind.Build, type);
        }
    }

    private void Figure(UiCanvas canvas, int x, int y, string value, string unit)
    {
        Ui.Font.DrawRight(canvas, $"{value} {unit}", 408 + x, y);
    }

    private string TimeUnit(int unit) => Ui.Assets.Text("AUSWAHL.TXT", unit + 1, "Tage");

    private void PaintPreview(UiCanvas canvas, int width, int height, int type)
    {
        // The teal grid behind the building is the background tile of the NH*.BMP pictures.
        var grid = Ui.Assets.Image("NHVILLA");
        canvas.Tile(grid, new UiRect(0, 0, 32, 16), new UiRect(0, 0, width, height));
        if (Ui.Renderer is not { } renderer)
        {
            return;
        }

        var items = renderer.ComposeBuilding(type);
        if (items.Count == 0)
        {
            return;
        }

        var (left, top, right, bottom) = OpaqueBounds(items);
        var dx = ((width - (right - left)) / 2) - left;
        var dy = ((height - (bottom - top)) / 2) - top;
        foreach (var item in items)
        {
            canvas.Draw(item.Image, item.X + dx, item.Y + dy);
        }
    }

    private static (int Left, int Top, int Right, int Bottom) OpaqueBounds(List<DrawItem> items)
    {
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        foreach (var item in items)
        {
            for (var y = 0; y < item.Image.Height; y++)
            {
                for (var x = 0; x < item.Image.Width; x++)
                {
                    if (item.Image.Pixels[(((y * item.Image.Width) + x) * 4) + 3] != 0)
                    {
                        left = Math.Min(left, item.X + x);
                        top = Math.Min(top, item.Y + y);
                        right = Math.Max(right, item.X + x + 1);
                        bottom = Math.Max(bottom, item.Y + y + 1);
                    }
                }
            }
        }

        return left > right ? (0, 0, 0, 0) : (left, top, right, bottom);
    }
}
