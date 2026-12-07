using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Windows;

public enum ToolKind
{
    Info,
    Build,
    Road,
    Demolish,
    Raise,
    Lower,

    /// <summary>Choosing the target of a sabotage.</summary>
    Sabotage,
}

/// <summary>
/// The "HOLIDAY ISLAND" main window filling the screen: title, money and date, icon bar, isometric map,
/// scroll bars and the message panel.
/// </summary>
public sealed partial class MainWindow : UiWindow
{
    /// <summary>Upper edge of the map in the original layout: below title bar, status bar and tool bar.</summary>
    private const int OriginalMapTop = 60;

    private const int ScrollSize = 16;
    private const int PanelWidth = 220;
    private const double WorldMinX = -32 * 200;
    private const double WorldMaxX = 32 * 200;
    private const double WorldMaxY = 16 * 500;

    private static readonly UiColor Red = new(255, 0, 0);
    private static readonly UiColor White = new(255, 255, 255);

    // Offsets of the buttons inside BUTTOFF.BMP / BUTTON.BMP with the help line in SONSTIGE.TXT.
    private static readonly int[] ButtonOffsets =
        [0, 25, 50, 88, 113, 138, 176, 201, 226, 264, 289, 314, 339, 364, 389, 414, 439, 464, 489, 514, 539, 577, 615];

    /// <summary>The zoom factors of the map (the original has only 1).</summary>
    public static readonly IReadOnlyList<double> ZoomLevels = [0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4];

    private readonly GameState _state;
    private RgbaImage? _layer;
    private (int X, int Y, double Zoom, bool Owner, int Figures, MapLayer Layer, DateOnly Day)? _layerKey;
    private double _layerDetail;

    // Shown where an enlarged picture of the map does not reach while the zoom glides.
    private static readonly UiColor Sea = new(36, 92, 168);
    private readonly IsoMapRenderer _renderer;
    private readonly List<(int Row, int Col, string Text, double Left)> _popups = [];
    private (int Row, int Col) _lastPainted = (-1, -1);
    private bool _painting;
    private (int X, int Y, (int Row, int Col)? Cell) _spot;
    private double _resting;

    public MainWindow(GameUi ui, GameState state, IsoMapRenderer renderer)
        : base(ui)
    {
        _state = state;
        _renderer = renderer;
        state.MapChanged += () => _layerKey = null;
        Zoom = ui.MapEnlargement;
        if (state.Session.Scenario.State?.ViewOrigin is { } origin && renderer.Rotation == 0)
        {
            // The view the file was saved with: at 640 x 480 the cell's top sits in the corner of the 624 x 404 map;
            // larger screens show the same middle.
            var (x, y) = IsoMapRenderer.CellToWorld(origin.Row, origin.Col);
            SetCenter(x + (OriginalMapWidth / 2), y + (OriginalMapHeight / 2));
        }
        else
        {
            var (row, col) = MapOverview.FindDensestCell(state.Session);
            CenterOn(row, col);
        }
    }

    private const int OriginalMapWidth = 624;
    private const int OriginalMapHeight = 404;

    public override int Width => Ui.Width;

    public override int Height => Ui.Height;

    public ToolKind Tool { get; private set; }

    public int BuildType { get; private set; } = -1;

    /// <summary>World pixel at the centre of the map view.</summary>
    public double CenterX { get; private set; }

    public double CenterY { get; private set; }

    /// <summary>The part of the screen that shows the map; the modern interface floats on top of it.</summary>
    public UiRect MapArea => Modern
        ? new(0, 0, Width, Height)
        : new(0, OriginalMapTop, Width - ScrollSize, Height - OriginalMapTop - ScrollSize);

    /// <summary>Screen pixels per world pixel.</summary>
    public double Zoom { get; private set; } = 1;

    /// <summary>World pixel shown at the upper left corner of the map.</summary>
    public (int X, int Y) ViewOrigin =>
        ((int)Math.Round(CenterX - (MapArea.Width / (2 * Zoom))), (int)Math.Round(CenterY - (MapArea.Height / (2 * Zoom))));

    /// <summary>Goes <paramref name="steps"/> zoom levels in or out around a screen position (default: the centre).</summary>
    public void ZoomBy(int steps, int? screenX = null, int? screenY = null)
    {
        var index = 0;
        var current = _zooming ? _zoomTarget : Zoom;
        for (var i = 0; i < ZoomLevels.Count; i++)
        {
            if (ZoomLevels[i] <= current + 0.001)
            {
                index = i;
            }
        }

        SetZoom(ZoomLevels[Math.Clamp(index + steps, 0, ZoomLevels.Count - 1)], screenX, screenY);
    }

    public void SetZoom(double zoom, int? screenX = null, int? screenY = null)
    {
        zoom = Math.Clamp(zoom, ZoomLevels[0], ZoomLevels[^1]);
        if (zoom == (_zooming ? _zoomTarget : Zoom))
        {
            return;
        }

        var dx = (screenX ?? (MapArea.X + (MapArea.Width / 2))) - MapArea.X - (MapArea.Width / 2.0);
        var dy = (screenY ?? (MapArea.Y + (MapArea.Height / 2))) - MapArea.Y - (MapArea.Height / 2.0);
        Ui.ShowMessage($"Zoom {Math.Round(zoom / Ui.MapEnlargement * 100)} %");
        if (Modern && Ui.SmoothTransitions && Ui.Settings.Animations && _layer is not null)
        {
            // glides there in Update (not in the original)
            _zoomTarget = zoom;
            _zoomAnchor = (dx, dy);
            _zooming = true;
            Ui.Invalidate();
            return;
        }

        _zooming = false;
        ZoomAround(zoom, dx, dy);
    }

    // Zoom and centre so that the world point at (dx, dy) from the middle of the map stays where it is.
    private void ZoomAround(double zoom, double dx, double dy)
    {
        var worldX = CenterX + (dx / Zoom);
        var worldY = CenterY + (dy / Zoom);
        Zoom = zoom;
        SetCenter(worldX - (dx / zoom), worldY - (dy / zoom));
    }

    private bool _zooming;
    private double _zoomTarget;
    private (double X, double Y) _zoomAnchor;

    /// <summary>Seconds in which an animated zoom covers about two thirds of the way.</summary>
    private const double ZoomGlide = 0.06;

    /// <summary>Ends a gliding zoom at its goal at once.</summary>
    public void SettleZoom()
    {
        if (_zooming)
        {
            _zooming = false;
            ZoomAround(_zoomTarget, _zoomAnchor.X, _zoomAnchor.Y);
        }
    }

    private void GlideZoom(double seconds)
    {
        if (!_zooming)
        {
            return;
        }

        var from = Math.Log(Zoom);
        var to = Math.Log(_zoomTarget);
        var next = from + ((to - from) * (1 - Math.Exp(-seconds / ZoomGlide)));
        if (Math.Abs(to - next) < 0.01 || !Modern)
        {
            _zooming = false;
            next = to;
        }

        ZoomAround(_zooming ? Math.Exp(next) : _zoomTarget, _zoomAnchor.X, _zoomAnchor.Y);
    }

    /// <summary>Follows a change of the interface size around the centre of the view.</summary>
    internal void Rescale(double change)
    {
        _zooming = false;
        Zoom = Math.Clamp(Zoom * change, ZoomLevels[0], ZoomLevels[^1]);
        Ui.Invalidate();
    }

    public void CenterOn(int row, int col)
    {
        var (x, y) = _renderer.MapCellToWorld(row, col);
        var height = Inside(row, col) ? _renderer.Lift(row, col) : 0;
        SetCenter(x + 32, y + 16 - (height * IsoMapRenderer.HeightStep));
    }

    /// <summary>The view, 0..3 (a quarter turn of the map each).</summary>
    public int Rotation => _renderer.Rotation;

    /// <summary>The map cell in the middle of the view.</summary>
    public (int Row, int Col) CenterCell => _renderer.PickCell(CenterX, CenterY);

    /// <summary>Turns the map by quarters (positive: clockwise), keeping the cell in the middle of the view.</summary>
    public void Rotate(int quarters)
    {
        var (row, col) = CenterCell;
        _renderer.Rotation += quarters;
        _state.SetView(_renderer.Rotation);
        _layerKey = null;
        CenterOn(Math.Clamp(row, 1, 249), Math.Clamp(col, 1, 249));
        Ui.Invalidate();
    }

    /// <summary>Puts the view back where it was (after undoing), without the zoom message.</summary>
    internal void RestoreView(double x, double y, double zoom)
    {
        _zooming = false;
        Zoom = Math.Clamp(zoom, ZoomLevels[0], ZoomLevels[^1]);
        SetCenter(x, y);
    }

    public void SetCenter(double x, double y)
    {
        CenterX = Math.Clamp(x, WorldMinX, WorldMaxX);
        CenterY = Math.Clamp(y, 0, WorldMaxY);
        Ui.Invalidate();
    }

    /// <summary>Moves the view by screen pixels.</summary>
    public void Pan(double dx, double dy) => SetCenter(CenterX + (dx / Zoom), CenterY + (dy / Zoom));

    /// <summary>The sabotage to be placed with <see cref="ToolKind.Sabotage"/>.</summary>
    public SabotageKind SabotageKind { get; private set; }

    public void SelectSabotage(SabotageKind kind)
    {
        SabotageKind = kind;
        SelectTool(ToolKind.Sabotage);
    }

    public void SelectTool(ToolKind tool, int buildType = -1)
    {
        Tool = tool;
        BuildType = buildType;
        _painting = false;
        _pending = null;
        Ui.Invalidate();
    }

    public void ResetTool() => SelectTool(ToolKind.Info);

    public void AddPopup(int row, int col, string text) => _popups.Add((row, col, text, 3));

    public override void Update(double seconds)
    {
        GlideZoom(seconds);
        Rest(seconds);
        for (var i = _popups.Count - 1; i >= 0; i--)
        {
            var p = _popups[i];
            if (p.Left <= seconds)
            {
                _popups.RemoveAt(i);
                Ui.Invalidate();
            }
            else
            {
                _popups[i] = p with { Left = p.Left - seconds };
            }
        }
    }

    /// <summary>The map cell under the mouse, or null if the mouse is not over the map.</summary>
    public (int Row, int Col)? HoverCell()
    {
        if (Ui.WindowAt(Ui.MouseX, Ui.MouseY) != this || !MapArea.Contains(Ui.MouseX, Ui.MouseY) || OverHud(Ui.MouseX, Ui.MouseY))
        {
            return null;
        }

        var (vx, vy) = ViewOrigin;
        var cell = _renderer.PickCell(vx + ((Ui.MouseX - MapArea.X) / Zoom), vy + ((Ui.MouseY - MapArea.Y) / Zoom));
        return Inside(cell.Row, cell.Col) ? cell : null;
    }

    public void MapPressed()
    {
        if (HoverCell() is not { } cell || HoldBack(cell))
        {
            return;
        }

        _lastPainted = cell;
        _painting = Tool is ToolKind.Road or ToolKind.Demolish;
        if (Tool is ToolKind.Build or ToolKind.Road or ToolKind.Demolish or ToolKind.Raise or ToolKind.Lower)
        {
            Ui.BeginUndoStep();
        }

        if (Tool == ToolKind.Road && _state.Session.RuntimeGrids[1].GetValue(cell.Row, cell.Col) is 2 or 3)
        {
            _bridgeStart = cell; // a road that starts on water is a bridge, laid when the button is let go
            return;
        }

        Apply(cell.Row, cell.Col);
    }

    public void MapReleased()
    {
        _painting = false;
        try
        {
            ReleaseBridge();
        }
        finally
        {
            Ui.EndUndoStep();
        }
    }

    private void ReleaseBridge()
    {
        if (_bridgeStart is { } start)
        {
            _bridgeStart = null;
            var end = HoverCell() ?? _lastPainted;
            var result = _state.BuildBridge(start, end);
            if (result == BuildResult.Ok)
            {
                Ui.PlaySound("STRASB8B");
            }
            else
            {
                Ui.ShowError(result, true);
            }
        }
    }

    private (int Row, int Col)? _bridgeStart;

    public void MouseMoved()
    {
        if (_painting && _bridgeStart is null && HoverCell() is { } cell && cell != _lastPainted)
        {
            var step = (cell.Row - _lastPainted.Row, cell.Col - _lastPainted.Col);
            _lastPainted = cell;
            Apply(cell.Row, cell.Col, step);
        }
    }

    public override void Wheel(int x, int y, int delta) => Pan(0, -delta * 64);

    public override void ScrollSideways(int delta) => Pan(delta * 64, 0);

    public override void Close() => Ui.Open<ExitWindow>(() => new ExitWindow(Ui));

    private void Apply(int row, int col, (int Row, int Col)? step = null)
    {
        var water = _state.Session.RuntimeGrids[1].GetValue(row, col) == 2;
        switch (Tool)
        {
            case ToolKind.Build when BuildType >= 0:
                var target = _state.ResolveOrientation(BuildType, row, col, Anchor);
                var result = _state.Build(target.Type, target.Row, target.Col);
                if (result == BuildResult.Ok)
                {
                    Ui.PlaySound("HAMMER");
                }
                else
                {
                    Ui.ShowError(result, water);
                }

                break;
            case ToolKind.Road:
                var road = _state.BuildRoad(row, col, step);
                if (road == BuildResult.Ok)
                {
                    Ui.PlaySound("STRASB8B");
                }
                else if (road != BuildResult.RoadInTheWay)
                {
                    Ui.ShowError(road, water);
                }

                break;
            case ToolKind.Demolish:
                if (_state.IsSeaBridge(row, col) ? _state.RemoveSeaBridge(row, col) : _state.IsRoad(row, col) ? _state.RemoveRoad(row, col) : _state.Demolish(row, col))
                {
                    Ui.PlaySound("ABRIS18B");
                }
                else if (_state.CanDemolish(row, col) is var why && why != BuildResult.UnknownType)
                {
                    Ui.ShowError(why);
                }

                break;
            case ToolKind.Raise:
            case ToolKind.Lower:
                var change = _state.ChangeHeight(row, col, Tool == ToolKind.Raise ? 1 : -1);
                if (change == BuildResult.Ok)
                {
                    Ui.PlaySound("PRESSL");
                }
                else
                {
                    Ui.ShowError(change, water);
                }

                break;
            case ToolKind.Sabotage:
                var outcome = _state.Sabotage(SabotageKind, row, col);
                if (outcome is SabotageResult.Done or SabotageResult.Caught or SabotageResult.Swindled)
                {
                    // whether it worked comes out in the news
                    Ui.ShowMessage("Der Saboteur ist unterwegs.");
                    ResetTool();
                }
                else
                {
                    Ui.ShowMessage(Ui.SabotageText(outcome));
                    Ui.PlaySound("BUTTLO8B");
                }

                break;
            default:
                // the modern interface tells about land next to the pointer, it needs no window
                if (Modern && _state.BuildingAt(row, col) is null && _state.Session.RuntimeGrids[2].GetValue(row, col) != GameRules.ConstructionSiteType)
                {
                    if (Ui.Find<InfoWindow>() is { } card && Ui.IsOpen<InfoWindow>())
                    {
                        card.Close();
                    }

                    break;
                }

                Ui.Open<InfoWindow>(() => new InfoWindow(Ui)).Show(row, col);
                break;
        }
    }

    // ------------------------------------------------------------------ painting

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        _hud.Clear();
        PaintMap(canvas.Sub(MapArea.X, MapArea.Y, MapArea.Width, MapArea.Height));
        PaintTitle(canvas);
        PaintStatus(canvas);
        PaintToolbar(canvas);
        PaintScrollBars(canvas);
    }

    private void PaintTitle(UiCanvas canvas)
    {
        var texture = Ui.Assets.Image("MENULEI3");
        canvas.Tile(texture, new UiRect(0, 0, texture.Width, 16), new UiRect(0, 0, Width, 16));
        var close = new UiRect(0, 0, 16, 16);
        canvas.Draw(Ui.Assets.Image(IsDown(close) ? "CLOSEPRE" : "CLOSE"), 0, 0);
        AddRegion(close, Close);
        var minimise = new UiRect(Width - 16, 0, 16, 16);
        canvas.Draw(Ui.Assets.Image(IsDown(minimise) ? "MINIMIZP" : "MINIMIZE"), minimise.X, 0);
        AddRegion(minimise, CloseAllFloating);
        Ui.Font.DrawCentered(canvas, Ui.Assets.TextAfter("HAUPTSCH.TXT", "TextSpielname =", 1, "HOLIDAY ISLAND"), 0, Width - 1, 1, FontColor.Yellow);
    }

    private void CloseAllFloating()
    {
        foreach (var window in Ui.Windows.Where(w => w != this).ToList())
        {
            window.Close();
        }
    }

    private void PaintStatus(UiCanvas canvas)
    {
        var wood = Ui.Assets.Image("STATUSLE");
        canvas.Tile(wood, new UiRect(0, 0, wood.Width, 18), new UiRect(0, 16, Width, 18));
        Ui.Font.DrawRight(canvas, Ui.Money(_state.Money), 124, 18, FontColor.White);
        Ui.Font.DrawRight(canvas, Ui.FormatDate(_state.Date), Width - 9, 18, FontColor.White);
    }

    private void PaintToolbar(UiCanvas canvas)
    {
        const int top = 34;
        var up = Ui.Assets.Image("BUTTOFF");
        var pressed = Ui.Assets.Image("BUTTON");
        canvas.DrawPart(up, 0, 0, 640, 26, 0, top);
        if (Width > 640)
        {
            canvas.Tile(up, new UiRect(565, 0, 11, 26), new UiRect(640, top, Width - 640, 26));
        }

        for (var i = 0; i < ButtonOffsets.Length; i++)
        {
            var index = i;
            var rect = new UiRect(ButtonOffsets[i], top, 25, 26);
            var help = Ui.Assets.TextAfter("SONSTIGE.TXT", "___ButtontoTextHilfetexte____", i + 1);
            AddRegion(rect, () => ToolbarClicked(index), help);
            if (IsDown(rect) || IsActive(i))
            {
                canvas.DrawPart(pressed, ButtonOffsets[i], 0, 25, 25, rect.X, top);
            }
        }
    }

    private bool IsActive(int button) => button switch
    {
        1 => Ui.Paused,
        2 => Ui.IsOpen<OptionsWindow>(),
        3 => Ui.IsOpen<NewsWindow>(),
        4 => Ui.IsOpen<FinanceWindow>(),
        5 => Ui.IsOpen<OverviewWindow>(),
        6 => Tool == ToolKind.Raise,
        7 => Tool == ToolKind.Lower,
        8 => Tool == ToolKind.Demolish,
        16 => Tool == ToolKind.Road,
        >= 9 and <= 20 => Ui.IsOpen<BuildWindow>() && Ui.Find<BuildWindow>()?.Category == button - 9,
        22 => Tool == ToolKind.Info,
        _ => false,
    };

    private void ToolbarClicked(int button)
    {
        switch (button)
        {
            case 0:
                Ui.Toggle(() => new FileWindow(Ui));
                break;
            case 1:
                Ui.SetPaused(!Ui.Paused);
                break;
            case 2:
                Ui.Toggle(() => new OptionsWindow(Ui));
                break;
            case 3:
                Ui.Toggle(() => new NewsWindow(Ui));
                break;
            case 4:
                Ui.Toggle(() => new FinanceWindow(Ui));
                break;
            case 5:
                Ui.Toggle(() => new OverviewWindow(Ui));
                break;
            case 6:
                SelectTool(ToolKind.Raise);
                break;
            case 7:
                SelectTool(ToolKind.Lower);
                break;
            case 8:
                SelectTool(ToolKind.Demolish);
                break;
            case 16:
                SelectTool(ToolKind.Road);
                Ui.ShowMessage($"Straße: {Ui.Money(_state.Economy.RoadCost)}");
                break;
            case 9 + (int)BuildingCategory.Hotel when _state.Goal.Scenario?.NoHotels == true:
                Ui.ShowMessage("In diesem Szenario gibt es keine Hotels.");
                break;
            case >= 9 and <= 20:
                Ui.Open(() => new BuildWindow(Ui)).ShowCategory(button - 9);
                break;
            case 21:
                Ui.Toggle(() => new SabotageWindow(Ui));
                break;
            default:
                ResetTool();
                break;
        }
    }

    private void PaintScrollBars(UiCanvas canvas)
    {
        var vertical = Ui.Assets.Image("SCRONOSU");
        var horizontal = Ui.Assets.Image("SCROWEOS");
        var thumbs = Ui.Assets.Image("SCROLL1");
        var x = Width - ScrollSize;
        var bottom = Height - ScrollSize;
        ScrollBar.Vertical(canvas, vertical, x, OriginalMapTop, bottom - OriginalMapTop);
        ScrollBar.Horizontal(canvas, horizontal, PanelWidth, bottom, x - PanelWidth);

        var track = bottom - OriginalMapTop - 48;
        var ty = OriginalMapTop + 16 + (int)(track * CenterY / WorldMaxY);
        canvas.DrawPart(thumbs, 20, 1, 16, 15, x, ty);
        var hTrack = x - PanelWidth - 48;
        var tx = PanelWidth + 16 + (int)(hTrack * (CenterX - WorldMinX) / (WorldMaxX - WorldMinX));
        canvas.DrawPart(thumbs, 17, 16, 14, 16, tx, bottom);

        AddRegion(new UiRect(x, OriginalMapTop, 16, 16), () => Pan(0, -64), repeat: true, sound: null);
        AddRegion(new UiRect(x, bottom - 16, 16, 16), () => Pan(0, 64), repeat: true, sound: null);
        AddRegion(
            new UiRect(x, OriginalMapTop + 16, 16, bottom - OriginalMapTop - 32),
            drag: (_, y) => SetCenter(CenterX, (y - OriginalMapTop - 24) * WorldMaxY / Math.Max(1, track)),
            sound: null);
        AddRegion(new UiRect(PanelWidth, bottom, 16, 16), () => Pan(-64, 0), repeat: true, sound: null);
        AddRegion(new UiRect(x - 16, bottom, 16, 16), () => Pan(64, 0), repeat: true, sound: null);
        AddRegion(
            new UiRect(PanelWidth + 16, bottom, x - PanelWidth - 32, 16),
            drag: (mx, _) => SetCenter(WorldMinX + ((mx - PanelWidth - 24) * (WorldMaxX - WorldMinX) / Math.Max(1, hTrack)), CenterY),
            sound: null);

        canvas.DrawPart(Ui.Assets.Image("INFOLEI"), 0, 1, PanelWidth, 16, 0, bottom);
        Ui.Font.Draw(canvas.Sub(0, bottom, PanelWidth - 2, 16), Ui.Message, 4, 1);
        var corner = new UiRect(x, bottom, 16, 16);
        // The corner switches the compass window (Haupt+0x40C); it stays pressed while the compass is open.
        canvas.Draw(Ui.Assets.Image(IsDown(corner) || Ui.IsOpen<CompassWindow>() ? "KOMPKNPR" : "KOMPKN"), x, bottom);
        AddRegion(corner, () => Ui.Toggle(() => new CompassWindow(Ui)), "Kompass");
    }

    private void PaintMap(UiCanvas canvas)
    {
        var (vx, vy) = ViewOrigin;
        PaintTerrain(canvas, vx, vy);
        if (Modern && Layer != MapLayer.None)
        {
            PaintLayer(canvas, vx, vy);
        }
        else if (Ui.Settings.Border == BorderMode.Utilisation)
        {
            PaintUtilisationBorders(canvas, vx, vy);
        }

        PaintCursor(canvas, vx, vy);
        foreach (var popup in _popups)
        {
            var (wx, wy) = _renderer.MapCellToWorld(popup.Row, popup.Col);
            var lift = _renderer.Lift(popup.Row, popup.Col) * IsoMapRenderer.HeightStep;
            var (sx, sy) = ToScreen((wx + 32, wy - lift + 8), vx, vy);
            var py = sy - (int)((3 - popup.Left) * 6);
            if (Modern)
            {
                Type.Draw(canvas, popup.Text, sx + 1, py + 1, Theme.Panel, FontFace.Strong, TextAlign.Center, 200);
                Type.Draw(canvas, popup.Text, sx, py, Theme.Warn, FontFace.Strong, TextAlign.Center);
            }
            else
            {
                Ui.Font.DrawCentered(canvas, popup.Text, sx - 72, sx + 72, py, FontColor.Yellow);
            }
        }
    }

    /// <summary>Terrain and buildings, kept until the view or the map changes (zoomed out this is the expensive part).</summary>
    private void PaintTerrain(UiCanvas canvas, int vx, int vy)
    {
        var area = MapArea;
        // One pixel per unit is enough where both the zoom and the display scale are whole; otherwise the layer
        // is drawn in display pixels, so that no map pixel is enlarged unevenly.
        var detail = Zoom == Math.Floor(Zoom) && canvas.Scale == Math.Floor(canvas.Scale) ? 1 : canvas.Scale;
        // The figures are drawn into the layer (buildings in front hide them), so it follows their ticks.
        // A colour layer tints the buildings themselves; its values change with the days.
        var tinted = Modern && Layer is not (MapLayer.None or MapLayer.Location);
        var key = (vx, vy, Zoom, Ui.Settings.Border == BorderMode.Owner, _state.Figures.Count > 0 ? _state.FigureTick : 0,
            tinted ? Layer : MapLayer.None, tinted ? _state.Date : default);
        var (width, height) = (UiCanvas.ToPixels(area.Width, detail), UiCanvas.ToPixels(area.Height, detail));
        if (_layer is null || _layer.Width != width || _layer.Height != height)
        {
            _layer = new RgbaImage(width, height);
            _layerKey = null;
        }

        // While the zoom glides the last picture is enlarged; the map is drawn anew when it has arrived.
        if (_zooming && _layerKey is { } last && last.Zoom != Zoom && _layerDetail > 0)
        {
            var factor = Zoom / last.Zoom;
            canvas.CopyEnlarged(_layer, _layerDetail, factor, (last.X - vx) * Zoom, (last.Y - vy) * Zoom, Sea);
            return;
        }

        if (_layerKey != key)
        {
            _renderer.ShowOwnership = key.Item4;
            _renderer.BuildingTint = tinted ? LayerTint : null;
            var items = _renderer.Collect(vx, vy, (int)Math.Ceiling(area.Width / Zoom), (int)Math.Ceiling(area.Height / Zoom));
            DrawLayer(new UiCanvas(_layer, detail), area, items, vx, vy);
            _layerKey = key;
            _layerDetail = detail;
        }

        if (detail == 1)
        {
            canvas.CopyOpaque(_layer, 0, 0, 0, 0);
        }
        else
        {
            canvas.CopySharp(_layer, 0, 0);
        }
    }

    // Zoomed out there are many sprites and pixels: horizontal bands are drawn side by side, each in order.
    private void DrawLayer(UiCanvas layer, UiRect area, List<DrawItem> items, int vx, int vy)
    {
        var bands = Math.Clamp(Environment.ProcessorCount, 1, 16);
        var zoom = Zoom;
        Parallel.For(0, bands, band =>
        {
            var top = area.Height * band / bands;
            var strip = layer.Clipped(new UiRect(0, top, area.Width, (area.Height * (band + 1) / bands) - top));
            strip.Fill(0, 0, area.Width, area.Height, new UiColor(59, 143, 215)); // open sea beyond the map edge
            foreach (var item in items)
            {
                strip.DrawZoomed(item.Image, item.X, item.Y, vx, vy, zoom, item.Tint);
            }
        });
    }

    private (int X, int Y) ToScreen((int X, int Y) world, int vx, int vy) =>
        ((int)Math.Floor((world.X - vx) * Zoom), (int)Math.Floor((world.Y - vy) * Zoom));

    private void PaintUtilisationBorders(UiCanvas canvas, int vx, int vy)
    {
        // The original marks every building, whoever owns it (seg11:195E does not look at the owner).
        var swatches = Ui.Assets.Image("MENUAUS");
        foreach (var building in _state.EnumerateBuildings())
        {
            var info = _state.Rules.Get(building.Type)!;
            Outline(canvas, vx, vy, building.Row, building.Col, info.Rows, info.Cols, UtilisationColor(swatches, building.Utilisation), frontOnly: true);
        }

        foreach (var site in _state.Constructions)
        {
            var info = _state.Rules.Get(site.Type)!;
            Outline(canvas, vx, vy, site.Row, site.Col, info.Rows, info.Cols, Red, frontOnly: true);
        }
    }

    /// <summary>Colour of the ten steps of MENUAUS.BMP (green = full, red = empty).</summary>
    public static UiColor UtilisationColor(RgbaImage swatches, int percent)
    {
        ArgumentNullException.ThrowIfNull(swatches);
        var step = Math.Clamp(9 - (percent / 10), 0, 9);
        var o = ((8 * swatches.Width) + (step * 32) + 16) * 4;
        return new UiColor(swatches.Pixels[o], swatches.Pixels[o + 1], swatches.Pixels[o + 2]);
    }

    private void PaintCursor(UiCanvas canvas, int vx, int vy)
    {
        if (CursorCell() is not { } cell || Tool == ToolKind.Info)
        {
            return;
        }

        var (row, col) = cell;
        if (Tool == ToolKind.Build && BuildType >= 0)
        {
            var target = _state.ResolveOrientation(BuildType, row, col, Anchor);
            var ok = target.Result == BuildResult.Ok;
            var tint = ok ? (1f, 1f, 1f, 0.75f) : (1f, 0.45f, 0.45f, 0.65f);
            foreach (var item in _renderer.PreviewBuilding(target.Type, target.Row, target.Col))
            {
                canvas.DrawZoomed(item.Image, item.X, item.Y, vx, vy, Zoom, tint);
            }

            var info = _state.Rules.Get(target.Type)!;
            Outline(canvas, vx, vy, target.Row, target.Col, info.Rows, info.Cols, ok ? White : Red);
            return;
        }

        var valid = Tool switch
        {
            ToolKind.Sabotage => _state.CanSabotage(SabotageKind, row, col) == SabotageResult.Done,
            ToolKind.Road => _state.CanBuildRoad(row, col) == BuildResult.Ok,
            ToolKind.Demolish => _state.IsRoad(row, col) || _state.IsSeaBridge(row, col) || _state.CanDemolish(row, col) == BuildResult.Ok,
            ToolKind.Raise => _state.ChangeHeight(row, col, 1, apply: false) == BuildResult.Ok,
            _ => _state.ChangeHeight(row, col, -1, apply: false) == BuildResult.Ok,
        };
        var color = valid ? White : Red;
        Outline(canvas, vx, vy, row, col, 1, 1, color);
        if (Tool is ToolKind.Raise or ToolKind.Lower)
        {
            var (x, y) = ToScreen(Vertex(row, col, row, col), vx, vy);
            canvas.Fill(x - 2, y - 3, 5, 5, color);
        }
    }

    private void Outline(UiCanvas canvas, int vx, int vy, int row, int col, int rows, int cols, UiColor color, bool frontOnly = false)
    {
        if (Footprint(vx, vy, row, col, rows, cols) is not { } corners)
        {
            return;
        }

        if (frontOnly)
        {
            // The original marks the two lower edges of a building (the V of seg11:195E), in every view.
            var front = Array.IndexOf(corners, corners.MaxBy(p => p.Y));
            var (a, b, c) = (corners[(front + 3) % 4], corners[front], corners[(front + 1) % 4]);
            canvas.Line(a.X, a.Y, b.X, b.Y, color);
            canvas.Line(b.X, b.Y, c.X, c.Y, color);
            return;
        }

        for (var i = 0; i < 4; i++)
        {
            var (p, q) = (corners[i], corners[(i + 1) % 4]);
            canvas.Line(p.X, p.Y, q.X, q.Y, color);
        }
    }

    /// <summary>Screen corners of a footprint on the ground, in order around it; null at the edge of the map.</summary>
    private (int X, int Y)[]? Footprint(int vx, int vy, int row, int col, int rows, int cols)
    {
        var lastRow = row + rows - 1;
        var lastCol = col + cols - 1;
        if (!Inside(row - 1, col - 1) || !Inside(lastRow, lastCol))
        {
            return null;
        }

        return
        [
            ToScreen(Vertex(row - 1, col - 1, row, col), vx, vy),
            ToScreen(Vertex(lastRow, col - 1, lastRow, col), vx, vy),
            ToScreen(Vertex(lastRow, lastCol, lastRow, lastCol), vx, vy),
            ToScreen(Vertex(row - 1, lastCol, row, lastCol), vx, vy),
        ];
    }

    /// <summary>World pixel of the height vertex (vr, vc), seen as a corner of the cell (row, col).</summary>
    private (int X, int Y) Vertex(int vr, int vc, int row, int col)
    {
        var (x, y) = _renderer.MapCellToWorld(row, col);
        var (viewRow, viewCol) = _renderer.MapToView(row, col);
        var (vertexRow, vertexCol) = _renderer.MapVertexToView(vr, vc);
        var down = vertexRow - viewRow + 1;
        var over = vertexCol - viewCol + 1;
        var px = x + 32 + (32 * (down - over));
        var py = y + (16 * (down + over));
        var height = Inside(vr, vc) ? _state.Session.RuntimeGrids[0].GetValue(vr, vc) : 0;
        return (Math.Clamp(px, x, x + 63), py - (height * IsoMapRenderer.HeightStep));
    }

    /// <summary>Centres a multi-cell footprint on the cursor cell.</summary>
    private (int Row, int Col) Anchor(int type, int row, int col)
    {
        var info = _state.Rules.Get(type);
        return info is null ? (row, col) : (row - ((info.Rows - 1) / 2), col - ((info.Cols - 1) / 2));
    }

    private static bool Inside(int row, int col) =>
        row >= LegacyMapGrid.FirstPlayableCoordinate && col >= LegacyMapGrid.FirstPlayableCoordinate &&
        row <= LegacyMapGrid.LastPlayableCoordinate && col <= LegacyMapGrid.LastPlayableCoordinate;
}
