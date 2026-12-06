using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>ÜBERSICHTSKARTE: scrollable overview map with the view rectangle and five display modes.</summary>
public sealed partial class OverviewWindow : UiWindow
{
    private const int MapWidth = 405;
    private const int MapHeight = 275;
    private const int WorldScale = 16;

    private static readonly int[] ButtonX = [74, 110, 146, 182, 218];

    private RgbaImage? _map;
    private object? _mapState;
    private DateOnly _mapDate;

    private int _mapRotation;
    private int _scrollX;
    private int _scrollY;
    private bool _follow = true;

    public OverviewWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 421;

    public override int Height => Modern ? ModernHeight : 347;

    public MinimapMode Mode { get; private set; }

    public void SetMode(MinimapMode mode)
    {
        Mode = mode;
        _map = null;
        Ui.Invalidate();
    }

    public override void Wheel(int x, int y, int delta)
    {
        _follow = false;
        _scrollY = Math.Clamp(_scrollY - (delta * 24), 0, MapOverview.MinimapHeight - MapHeight);
    }

    public override void ScrollSideways(int delta)
    {
        _follow = false;
        _scrollX = Math.Clamp(_scrollX + (delta * 24), 0, MapOverview.MinimapWidth - MapWidth);
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Ui.State is not { } state || Ui.Main is not { } main)
        {
            return;
        }

        if (Modern)
        {
            PaintModern(canvas, state, main);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("UEBIGUEB"), 0, 0, 405, 16, 0, 0);
        TitleBar(canvas, Ui.Assets.Text("UEBERMAP.TXT", 1, "ÜBERSICHTSKARTE"), FontColor.Black, 389);
        var close = new UiRect(405, 0, 16, 16);
        canvas.Draw(Ui.Assets.Image(IsDown(close) ? "UESCHPRE" : "UESCHBUT"), close.X, 0);
        AddRegion(close, Close);
        AddRegion(new UiRect(389, 0, 16, 16), () => _follow = true, "Auf Ausschnitt zentrieren");

        var (viewX, viewY, viewWidth, viewHeight) = ScrollTo(state, main);

        var area = canvas.Sub(0, 16, MapWidth, MapHeight);
        area.DrawPart(_map!, _scrollX, _scrollY, MapWidth, MapHeight, 0, 0);
        var white = new UiColor(255, 255, 255);
        var rx = viewX - _scrollX;
        var ry = viewY - _scrollY;
        area.Frame(rx, ry, viewWidth, viewHeight, white);
        var tip = rx + (viewWidth / 2);
        area.Line(tip, ry + viewHeight + 1, tip - 5, ry + viewHeight + 9, white);
        area.Line(tip, ry + viewHeight + 1, tip + 5, ry + viewHeight + 9, white);
        area.Line(tip - 5, ry + viewHeight + 9, tip + 5, ry + viewHeight + 9, white);
        AddRegion(
            new UiRect(0, 16, MapWidth, MapHeight),
            drag: (x, y) =>
            {
                // Keep the map still while dragging, otherwise it would run away under the mouse.
                _follow = false;
                main.SetCenter((x + _scrollX - (MapOverview.MinimapWidth / 2)) * WorldScale, (y - 16 + _scrollY) * WorldScale);
            });

        PaintScrollBars(canvas);
        canvas.DrawPart(Ui.Assets.Image("UEBIGMEN"), 0, 16, 421, 40, 0, 307);
        var modes = Enum.GetValues<MinimapMode>();
        for (var i = 0; i < modes.Length; i++)
        {
            var mode = modes[i];
            var rect = new UiRect(ButtonX[i], 311, 32, 32);
            AddRegion(rect, () => SetMode(mode), Ui.Assets.TextAfter("SONSTIGE.TXT", "___Buttonhilfe____", i + 1));
            if (Mode == mode || IsDown(rect))
            {
                canvas.DrawPart(Ui.Assets.Image("UEMENPRE"), i * 36, 0, 32, 32, rect.X, rect.Y);
            }
        }

        var shut = new UiRect(254, 311, 95, 32);
        Button(canvas, shut, Close);
        if (IsDown(shut))
        {
            canvas.DrawPart(Ui.Assets.Image("UEMENPRE"), 180, 0, 95, 32, shut.X, shut.Y);
        }

        Ui.Font.DrawCentered(canvas, Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTSchliessen_", 1, "Schließen"), shut.X, shut.Right - 1, 320);
    }

    /// <summary>Prepares the map picture and returns the main window's view on it, scrolling along if wanted.</summary>
    private (int X, int Y, int Width, int Height) ScrollTo(Simulation.GameState state, MainWindow main)
    {
        EnsureMap(state);
        var origin = main.ViewOrigin;
        var viewX = (int)Math.Round((double)origin.X / WorldScale) + (MapOverview.MinimapWidth / 2);
        var viewY = (int)Math.Round((double)origin.Y / WorldScale);
        var viewWidth = (int)(main.MapArea.Width / (main.Zoom * WorldScale));
        var viewHeight = (int)(main.MapArea.Height / (main.Zoom * WorldScale));
        if (_follow)
        {
            _scrollX = viewX + (viewWidth / 2) - (MapWidth / 2);
            _scrollY = viewY + (viewHeight / 2) - (MapHeight / 2);
        }

        _scrollX = Math.Clamp(_scrollX, 0, MapOverview.MinimapWidth - MapWidth);
        _scrollY = Math.Clamp(_scrollY, 0, MapOverview.MinimapHeight - MapHeight);
        return (viewX, viewY, viewWidth, viewHeight);
    }

    private void EnsureMap(Simulation.GameState state)
    {
        if (!ReferenceEquals(_mapState, state))
        {
            _mapState = state;
            _map = null;
            _follow = true;
            state.MapChanged += () => _map = null;
        }

        var rotation = Ui.Main?.Rotation ?? 0;
        if (_map is not null && _mapDate.Month == state.Date.Month && _mapRotation == rotation)
        {
            return;
        }

        _mapDate = state.Date;
        _mapRotation = rotation;
        var swatches = Ui.Assets.Image("MENUAUS");
        _map = MapOverview.RenderMinimap(state.Session, Mode, (r, c) =>
        {
            if (state.BuildingAt(r, c) is not { } building)
            {
                return null;
            }

            var colour = MainWindow.UtilisationColor(swatches, building.Utilisation);
            return (colour.R, colour.G, colour.B);
        }, rotation);
    }

    private void PaintScrollBars(UiCanvas canvas)
    {
        var vertical = Ui.Assets.Image("UEBIGNS");
        canvas.DrawPart(vertical, 0, 0, 16, 275, 405, 16);
        var horizontal = Ui.Assets.Image("UEBIGMEN");
        canvas.DrawPart(horizontal, 0, 0, 421, 16, 0, 291);

        var thumbs = Ui.Assets.Image("SCROLL1");
        const int vTrack = 275 - 48;
        const int hTrack = 405 - 48;
        var maxY = MapOverview.MinimapHeight - MapHeight;
        var maxX = MapOverview.MinimapWidth - MapWidth;
        canvas.DrawPart(thumbs, 20, 1, 16, 15, 405, 32 + (vTrack * _scrollY / Math.Max(1, maxY)));
        canvas.DrawPart(thumbs, 17, 16, 14, 16, 16 + (hTrack * _scrollX / Math.Max(1, maxX)), 291);

        void Scroll(int dx, int dy)
        {
            _follow = false;
            _scrollX += dx;
            _scrollY += dy;
        }

        AddRegion(new UiRect(405, 16, 16, 16), () => Scroll(0, -16), repeat: true, sound: null);
        AddRegion(new UiRect(405, 275, 16, 16), () => Scroll(0, 16), repeat: true, sound: null);
        AddRegion(new UiRect(0, 291, 16, 16), () => Scroll(-16, 0), repeat: true, sound: null);
        AddRegion(new UiRect(389, 291, 16, 16), () => Scroll(16, 0), repeat: true, sound: null);
        AddRegion(
            new UiRect(405, 32, 16, vTrack + 16),
            drag: (_, y) =>
            {
                _follow = false;
                _scrollY = (y - 40) * maxY / vTrack;
            },
            sound: null);
        AddRegion(
            new UiRect(16, 291, hTrack + 16, 16),
            drag: (x, _) =>
            {
                _follow = false;
                _scrollX = (x - 24) * maxX / hTrack;
            },
            sound: null);
    }
}
