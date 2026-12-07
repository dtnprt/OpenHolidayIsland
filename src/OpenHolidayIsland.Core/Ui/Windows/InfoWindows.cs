using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>Base of the grey info boxes (INFOBOX.BMP with INFOLEI.BMP as title bar).</summary>
public abstract class BoxWindow : UiWindow
{
    protected BoxWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 232;

    public override int Height => 206;

    protected void PaintBox(UiCanvas canvas, string title)
    {
        var body = Ui.Assets.Image("INFOBOX");
        canvas.Fill(0, 0, Width, Height, new UiColor(0, 0, 0));
        canvas.DrawPart(body, 1, 1, Width - 2, Height - 2, 1, 1);
        canvas.Frame(1, 1, Width - 2, Height - 2, new UiColor(179, 179, 179));
        canvas.DrawPart(Ui.Assets.Image("INFOLEI"), 0, 0, Width, 18, 0, 0);
        Ui.Font.DrawCentered(canvas, title, 16, Width - 16, 2);
        AddRegion(new UiRect(16, 0, Width - 32, 18), drag: Ui.StartWindowDrag(this), sound: null);
        var close = new UiRect(1, 1, 16, 16);
        canvas.Draw(Ui.Assets.Image(IsDown(close) ? "CLOSEPRE" : "CLOSE"), 1, 1);
        AddRegion(close, Close);
    }

    protected void BoxButton(UiCanvas canvas, int x, int y, string label, Action click)
    {
        var rect = new UiRect(x, y, 84, 19);
        AddRegion(rect, click);
        canvas.DrawPart(Ui.Assets.Image(IsDown(rect) ? "IBBUTPRE" : "IBBUTTON"), 0, 0, rect.Width, rect.Height, x, y);
        Ui.Font.DrawCentered(canvas, label, rect.X, rect.Right - 1, y + 3);
    }

    protected void Pair(UiCanvas canvas, int y, string label, string value, string unit = "")
    {
        Ui.Font.Draw(canvas, label, 10, y, FontColor.White);
        Ui.Font.DrawRight(canvas, value, unit.Length > 0 ? 170 : 222, y, FontColor.White);
        Ui.Font.Draw(canvas, unit, 176, y, FontColor.White);
    }
}

/// <summary>Information about a building or a piece of land.</summary>
public sealed partial class InfoWindow : BoxWindow
{
    private int _row = 1;
    private int _col = 1;

    public InfoWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : base.Width;

    public override int Height => Modern ? ModernHeight : base.Height;

    public void Show(int row, int col)
    {
        _row = row;
        _col = col;
        _confirmDemolish = false;
        if (Ui.TouchMode && Modern)
        {
            Ui.Place(this); // a sheet sits on the bottom edge, and the card's height depends on the building
        }

        Ui.Invalidate();
    }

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

        var grids = state.Session.RuntimeGrids;
        if (state.BuildingAt(_row, _col) is { } building)
        {
            PaintBuilding(canvas, state, building);
            return;
        }

        int type = grids[2].GetValue(_row, _col);
        if (type == GameRules.ConstructionSiteType)
        {
            PaintBox(canvas, I(5, "Baustelle"));
            var site = state.Constructions.FirstOrDefault(c =>
                state.Rules.Get(c.Type) is { } i && _row >= c.Row && _row < c.Row + i.Rows && _col >= c.Col && _col < c.Col + i.Cols);
            if (site is not null)
            {
                Pair(canvas, 28, state.Rules.Get(site.Type)!.Name, string.Empty);
                Pair(canvas, 46, $"{I(23, "Fertig")} {Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTIBin_", 1, "in")}", site.DaysLeft.ToString(System.Globalization.CultureInfo.InvariantCulture), Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTIBTagen_", 1, "Tagen"));
            }
        }
        else
        {
            int ground = grids[1].GetValue(_row, _col);
            PaintBox(canvas, state.Rules.Get(type)?.Name ?? GroundName(ground, grids[0].GetValue(_row, _col)));
            Pair(canvas, 28, I(25, "Hoehe:"), grids[0].GetValue(_row, _col).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Ui.Font.Draw(canvas, $"Feld {_row}, {_col}", 10, 46, FontColor.White);
        }

        BoxButton(canvas, 74, 178, "OK", Close);
    }

    private string I(int line, string fallback) => Ui.Assets.Text("INFOBOX.TXT", line, fallback);

    private string GroundName(int ground, int height) => GroundName(Ui, ground, height);

    internal static string GroundName(GameUi ui, int ground, int height)
    {
        string I(int line, string fallback) => ui.Assets.Text("INFOBOX.TXT", line, fallback);
        return ground switch
        {
            0 => I(39, "Sand"),
            1 => I(38, "Grasland"),
            2 => height == 0 ? I(36, "Ozean") : I(37, "Ufer"),
            4 => I(40, "Übergang Gras-Sand"),
            >= 10 and <= 24 => I(41, "Straße auf Sand"),
            >= 25 and <= 39 => I(42, "Straße auf Gras"),
            >= 40 and <= 54 => I(43, "Straße auf Gras-Sand"),
            >= 55 and <= 94 => I(45, "Fluß"),
            _ => I(38, "Grasland"),
        };
    }

    private void PaintBuilding(UiCanvas canvas, GameState state, PlacedBuilding building)
    {
        var info = state.Rules.Get(building.Type)!;
        PaintBox(canvas, building.Name);
        var owners = state.Session.Scenario.NameTables[0];
        var owner = building.Owner switch
        {
            GameState.PlayerOwner => Ui.PlayerName,
            >= 2 when building.Owner <= owners.Count => owners[building.Owner - 1],
            _ => "-",
        };
        Pair(canvas, 26, I(7, "Besitzer:"), owner);
        Pair(canvas, 44, I(9, "Einnahmen:"), GameUi.Number(building.LastIncome), I(10, "DM/M"));
        Pair(canvas, 60, I(11, "Kosten:"), GameUi.Number(info.MonthlyCost), I(12, "DM/M"));
        Pair(canvas, 76, I(15, "Auslastung:"), building.Utilisation.ToString(System.Globalization.CultureInfo.InvariantCulture), "%");
        if (building.DefaultPrice > 0)
        {
            var lodging = info.IsLodging;
            Pair(canvas, 92, lodging ? I(17, "Miete:") : "Preis:", GameUi.Decimal(building.Price), lodging ? I(18, "DM/W") : "DM");
        }

        Pair(canvas, 108, I(21, "Zustand:"), building.Condition.ToString(System.Globalization.CultureInfo.InvariantCulture), "%");
        if (building.Owner == GameState.PlayerOwner)
        {
            Pair(canvas, 130, "Renovierung:", GameUi.Number(state.RenovationCost(building)), Ui.Currency);
            BoxButton(canvas, 12, 152, "Renovieren", () =>
            {
                var result = state.Renovate(building);
                Ui.ShowError(result);
            });
            BoxButton(canvas, 134, 152, "Übersicht", () =>
            {
                Ui.Open(() => new BuildingsWindow(Ui)).ShowCategory(info.Category);
            });
        }

        if (building.Owner != GameState.PlayerOwner)
        {
            BoxButton(canvas, 74, 178, "OK", Close);
            return;
        }

        BoxButton(canvas, 12, 178, "Verkaufen", () => Sell(state, building));
        BoxButton(canvas, 134, 178, "OK", Close);
    }

    private void Sell(GameState state, PlacedBuilding building)
    {
        if (state.IsOnSale(building))
        {
            Ui.ShowMessage("Steht schon zum Verkauf.");
            return;
        }

        var result = state.OfferForSale(building);
        Ui.ShowMessage(result == BuildResult.Ok ? "Wird in wenigen Tagen versteigert." : "Es läuft schon ein Verkauf.");
    }
}

/// <summary>A titled text box, used for scenario goals and notices.</summary>
public sealed partial class MessageWindow : BoxWindow
{
    private string _title = string.Empty;
    private string _text = string.Empty;

    public MessageWindow(GameUi ui)
        : base(ui)
    {
    }

    public override bool Modal => true;

    public override int Width => Modern ? ModernWidth : base.Width;

    public override int Height => Modern ? ModernHeight : base.Height;

    public void Show(string title, string text)
    {
        _title = title;
        _text = Ui.Localize(text);
        Ui.Invalidate();
    }

    public override bool Key(UiKey key)
    {
        if (key is UiKey.Enter or UiKey.Escape or UiKey.Space)
        {
            Close();
        }

        return true;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        PaintBox(canvas, _title);
        var y = 40;
        foreach (var line in TextLayout.Wrap(Ui.Font, _text, Width - 24))
        {
            Ui.Font.DrawCentered(canvas, line, 0, Width - 1, y, FontColor.White);
            y += 16;
        }

        BoxButton(canvas, 74, 178, "OK", Close);
    }
}
