using OpenHolidayIsland.Core.Graphics;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The modern main screen (not in the original): the map fills the window. With the tools at the top or bottom
/// (<see cref="UiSettings.Toolbar"/>) key figures, tools and speed share one bar across the screen, like the tool bar
/// of the original; where it is too narrow for that, and with the tools at a side, the tools sit in a dock of their
/// own and figures and speed float at the top (at the bottom if the dock is up there). Plus zoom buttons, notices
/// and information next to the mouse pointer.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>Height kept free for a lying dock and for the figures, width for an upright dock.</summary>
    internal const int DockSpace = 66;

    internal const int HudSpace = 64;

    /// <summary>Width the zoom buttons take at the right edge.</summary>
    internal const int ZoomSpace = 42;

    internal const int SideSpace = 96;

    private const int Tile = 36;
    private const int TileGap = 2;
    private const int GroupGap = 11;
    private const int BuildWidth = 90;

    // Tool bar button of the original and its shortcut; -1 separates groups, -2 buildings, -3 "Bauen".
    private static readonly (int Button, string? Key)[] DockItems =
        [(0, "F5 sichert"), (2, "O"), (3, null), (-1, null), (4, "F"), (-2, "G"), (5, "M"), (-1, null), (22, "I"), (16, "R"), (8, "X"), (6, null), (7, null), (-1, null), (-3, "B"), (21, null)];

    private static readonly (string Help, double Speed)[] Speeds =
        [("Pause (Leertaste)", -1), ("Langsam (1)", 0.4), ("Normal (2)", 0.65), ("Schnell (3)", 0.95)];

    // Speed buttons and the button for fast forward to the next event.
    private const int ClockButtons = 5;

    private const int BarHeight = Tile + 14;
    private const int ClockWidth = 291;

    /// <summary>Room the figures get at least in the one bar: the balance.</summary>
    private const int LeastFigures = 150;

    private readonly List<UiRect> _hud = [];

    // While the one bar is painted its parts draw no panels of their own.
    private bool _inBar;
    private ButtonIcons? _icons;

    /// <summary>Column of a tool bar button in BUTTOFF.BMP.</summary>
    internal static int ButtonOffset(int button) => ButtonOffsets[button];

    /// <summary>The part of the screen between the dock and the figures, where windows are put.</summary>
    internal static UiRect FreeArea(GameUi ui) => ui.TouchMode ? TouchFreeArea(ui) : OneBar(ui) ? ui.Settings.Toolbar == ToolbarSide.Top
            ? new UiRect(0, DockSpace, ui.Width, ui.Height - DockSpace - 8)
            : new UiRect(0, 8, ui.Width, ui.Height - DockSpace - 8)
        : ui.Settings.Toolbar switch
        {
            ToolbarSide.Top => new UiRect(0, DockSpace, ui.Width, ui.Height - DockSpace - HudSpace),
            ToolbarSide.Left => new UiRect(SideSpace, HudSpace, ui.Width - SideSpace, ui.Height - HudSpace - 8),
            ToolbarSide.Right => new UiRect(0, HudSpace, ui.Width - SideSpace, ui.Height - HudSpace - 8),
            _ => new UiRect(0, HudSpace, ui.Width, ui.Height - HudSpace - DockSpace),
        };

    private static int DockWidth => 14 + DockItems.Sum(i => (i.Button == -1 ? GroupGap : i.Button == -3 ? BuildWidth : Tile) + (i.Button == -1 ? 0 : TileGap));

    /// <summary>Whether figures, tools and speed share one bar at the top or bottom edge.</summary>
    public static bool OneBar(GameUi ui) =>
        !ui.TouchMode && ui.Settings.Toolbar is ToolbarSide.Top or ToolbarSide.Bottom &&
        ui.Width >= 8 + LeastFigures + 10 + DockWidth + 10 + ClockWidth + 8;

    // Centred, moved right if the figures need the room, but clear of the clock.
    private int BarDockX(int width)
    {
        var figures = 8 + FigureWidths(Figures()).Sum() + 4 + 10;
        return Math.Min(Math.Max((Width - width) / 2, figures), Width - ClockWidth - 8 - 10 - width);
    }

    private static int BarTop(GameUi ui) => ui.Settings.Toolbar == ToolbarSide.Top ? 8 : ui.Height - BarHeight - 8;

    private int FiguresTop => Ui.TouchMode ? 8 : OneBar(Ui) ? BarTop(Ui) + 2 : Ui.Settings.Toolbar == ToolbarSide.Top ? Height - 54 : 8;

    private bool OverHud(int x, int y) => _hud.Any(r => r.Contains(x, y));

    private void PaintModern(UiCanvas canvas)
    {
        PaintMap(canvas.Sub(0, 0, Width, Height));
        _hud.Clear();
        if (Ui.TouchMode)
        {
            PaintTouch(canvas);
        }
        else if (OneBar(Ui))
        {
            PaintBar(canvas);
        }
        else
        {
            var clockLeft = PaintClock(canvas);
            PaintFigures(canvas, clockLeft - 10);
            PaintDock(canvas);
        }

        if (!Ui.TouchMode)
        {
            PaintZoomButtons(canvas); // fingers zoom with two, turning is in the tool column
        }

        PaintMinimap(canvas);
        PaintLayerBar(canvas);
        PaintNotices(canvas);
        PaintToast(canvas);
        if (Ui.TouchMode)
        {
            PaintPendingBuild(canvas); // no pointer rests anywhere: the card would stick to the last tap
        }
        else
        {
            PaintPointerInfo(canvas);
        }
    }

    /// <summary>One bar across the screen: figures at the left, tools in the middle, date and speed at the right.</summary>
    private void PaintBar(UiCanvas canvas)
    {
        Hud(canvas, new UiRect(8, BarTop(Ui), Width - 16, BarHeight));
        _inBar = true;
        try
        {
            PaintClock(canvas);
            var dock = PaintDock(canvas);
            PaintFigures(canvas, dock.X - 10);
            foreach (var x in new[] { dock.X - 4, dock.Right + 4 })
            {
                canvas.Round(new UiRect(x, dock.Y + 10, 1, dock.Height - 20), 0, Theme.White, 50);
            }
        }
        finally
        {
            _inBar = false;
        }
    }

    // A panel of the main screen: clicks on it must not reach the map; in the one bar only its region.
    private void Panel(UiCanvas canvas, UiRect rect)
    {
        if (_inBar)
        {
            AddRegion(rect, sound: null);
        }
        else
        {
            Hud(canvas, rect);
        }
    }

    // A panel of the main screen: clicks on it must not reach the map.
    private void Hud(UiCanvas canvas, UiRect rect)
    {
        _hud.Add(rect);
        Glass(canvas, rect);
        AddRegion(rect, sound: null);
    }

    private int PaintClock(UiCanvas canvas)
    {
        var panel = new UiRect(Width - ClockWidth - 8, FiguresTop, ClockWidth, 46);
        Panel(canvas, panel);
        var date = Ui.FormatDate(_state.Date);
        Type.Draw(canvas, Ui.Paused ? "Pause" : "Datum", panel.X + 12, panel.Y + 5, Ui.Paused ? Theme.Warn : Theme.Muted, FontFace.Small);
        Type.Draw(canvas, date, panel.X + 12, panel.Y + 21, Theme.Text, FontFace.Strong);
        for (var i = 0; i < Speeds.Length; i++)
        {
            var (help, speed) = Speeds[i];
            var active = speed < 0 ? Ui.Paused : !Ui.Paused && Math.Abs(Ui.Settings.GameSpeed - speed) < 0.1;
            var rect = new UiRect(panel.Right - 8 - ((ClockButtons - i) * 29), panel.Y + 9, 28, 28);
            ModernButton(canvas, rect, string.Empty, () => Ui.SetSpeed(speed), active, help: help);
            if (i == 0)
            {
                canvas.Round(new UiRect(rect.X + 9, rect.Y + 8, 3, 12), 1, Theme.White);
                canvas.Round(new UiRect(rect.X + 16, rect.Y + 8, 3, 12), 1, Theme.White);
            }
            else
            {
                var left = rect.X + 14 - (i * 7 / 2);
                for (var arrow = 0; arrow < i; arrow++)
                {
                    Triangle(canvas, left + (arrow * 7), rect.Y + 9, 6, 10);
                }
            }
        }

        // to the next event: a triangle against a bar
        var skip = new UiRect(panel.Right - 8 - 29, panel.Y + 9, 28, 28);
        ModernButton(canvas, skip, string.Empty, Ui.FastForward, Ui.FastForwarding, help: "Bis zum nächsten Ereignis (4)");
        Triangle(canvas, skip.X + 9, skip.Y + 9, 6, 10);
        canvas.Round(new UiRect(skip.X + 16, skip.Y + 9, 2, 10), 1, Theme.White);

        return panel.X;
    }

    // A "play" triangle pointing right.
    private static void Triangle(UiCanvas canvas, int x, int y, int width, int height)
    {
        for (var column = 0; column < width; column++)
        {
            var half = (height / 2.0) * (width - column) / width;
            var top = y + (height / 2.0) - half;
            var first = (int)Math.Ceiling(top);
            var last = (int)Math.Floor(top + (2 * half));
            canvas.Round(new UiRect(x + column, first, 1, last - first), 0, Theme.White);
            canvas.Round(new UiRect(x + column, first - 1, 1, 1), 0, Theme.White, (int)(255 * (first - top)));
            canvas.Round(new UiRect(x + column, last, 1, 1), 0, Theme.White, (int)(255 * (top + (2 * half) - last)));
        }
    }

    private void PaintFigures(UiCanvas canvas, int right)
    {
        var figures = Figures();
        var widths = FigureWidths(figures);
        var count = figures.Count;
        while (count > 1 && 8 + widths.Take(count).Sum() + 4 > right)
        {
            count--;
        }

        var panel = new UiRect(8, FiguresTop, widths.Take(count).Sum() + 4, 46);
        Panel(canvas, panel);
        var x = panel.X + 2;
        for (var i = 0; i < count; i++)
        {
            var (label, value, color, click) = figures[i];
            var cell = new UiRect(x, panel.Y + 3, widths[i], panel.Height - 6);
            if (click is not null)
            {
                ModernButton(canvas, cell, string.Empty, click, flat: true);
            }

            Type.Draw(canvas, label, x + 11, panel.Y + 5, Theme.Muted, FontFace.Small);
            Type.Draw(canvas, value, x + 11, panel.Y + 21, color, FontFace.Strong);
            x += widths[i];
        }
    }

    private List<int> FigureWidths(List<(string Label, string Value, UiColor Color, Action? Click)> figures) =>
        figures.Select(f => Math.Max(Type.Measure(f.Label, FontFace.Small), Type.Measure(f.Value, FontFace.Strong)) + 22).ToList();

    private List<(string Label, string Value, UiColor Color, Action? Click)> Figures()
    {
        var figures = new List<(string Label, string Value, UiColor Color, Action? Click)>
        {
            ("Guthaben", Ui.Money(_state.Money), _state.Money < 0 ? Theme.Bad : Theme.Text, () => ShowFinance(FinancePage.Desk)),
        };
        if (_state.History.Count > 1)
        {
            var change = _state.History[^1].Money - _state.History[^2].Money;
            figures.Add(("Monat", (change > 0 ? "+" : string.Empty) + GameUi.Number(change), change < 0 ? Theme.Bad : Theme.Good, () => ShowFinance(FinancePage.Balance)));
        }

        // Before guests, reputation and goal: on a small screen the figures at the end are left out.
        var problems = CurrentProblems.Count;
        figures.Add(("Probleme", GameUi.Number(problems), problems > 0 ? Theme.Warn : Theme.Good, () => Ui.Toggle(() => new ProblemsWindow(Ui))));
        figures.Add(("Urlauber", GameUi.Number(_state.Guests), Theme.Text, () => ShowFinance(FinancePage.GuestGraph)));
        figures.Add(("Ruf", GameUi.Number(_state.Reputation), Theme.Level(_state.Reputation), () => ShowFinance(FinancePage.ReputationGraph)));
        if (_state.Goal.Kind != GoalKind.None || _state.Goal.Scenario is not null)
        {
            var percent = _state.GoalPercent;
            figures.Add(("Ziel", $"{percent} %", percent >= 100 ? Theme.Good : Theme.Text, () => Ui.Open(() => new MessageWindow(Ui)).Show(_state.Goal.Title, _state.Goal.Description)));
        }

        // The list holds the sites of the computer players as well.
        var owners = _state.Session.RuntimeGrids[5];
        var sites = _state.Constructions.Count(c => owners.GetValue(c.Row, c.Col) == GameState.PlayerOwner);
        if (sites > 0)
        {
            figures.Add(("Baustellen", GameUi.Number(sites), Theme.Warn, null));
        }

        return figures;
    }

    private void ShowFinance(FinancePage page) => Ui.Open(() => new FinanceWindow(Ui)).Page = page;

    private UiRect PaintDock(UiCanvas canvas)
    {
        var places = DockLayout(out var panel);
        Panel(canvas, panel);
        _icons ??= new ButtonIcons(Ui.Assets);
        foreach (var (button, key, rect) in places)
        {
            if (button == -1)
            {
                var line = rect.Width > rect.Height
                    ? new UiRect(rect.X + 6, rect.Y + (rect.Height / 2) - 1, rect.Width - 12, 1)
                    : new UiRect(rect.X + (rect.Width / 2) - 1, rect.Y + 6, 1, rect.Height - 12);
                canvas.Round(line, 0, Theme.White, 50);
            }
            else if (button == -3)
            {
                ModernButton(canvas, rect, string.Empty, () => Ui.Toggle(() => new BuildWindow(Ui)), Ui.IsOpen<BuildWindow>(), help: $"Baumenü ({key})", tint: Theme.Accent);
                var wide = rect.Width >= BuildWidth;
                if (wide)
                {
                    canvas.Draw(_icons.Get(ButtonOffsets[9]), rect.X + 9, rect.Y + 6);
                }

                var text = wide ? rect.X + 40 : rect.X + ((rect.Width - Type.Measure("Bauen", FontFace.Strong)) / 2);
                Type.Draw(canvas, "Bauen", text, rect.Y + 9, Theme.White, FontFace.Strong);
            }
            else if (button == -2)
            {
                IconTile(canvas, rect, () => Ui.Toggle(() => new BuildingsWindow(Ui)), Ui.IsOpen<BuildingsWindow>(), $"Gebäudeübersicht ({key})");
                for (var line = 0; line < 3; line++)
                {
                    canvas.Round(new UiRect(rect.X + 9, rect.Y + 11 + (line * 6), 3, 3), 1, Theme.Accent);
                    canvas.Round(new UiRect(rect.X + 15, rect.Y + 11 + (line * 6), 13, 3), 1, Theme.Panel);
                }
            }
            else
            {
                var index = button;
                var help = Ui.Assets.TextAfter("SONSTIGE.TXT", "___ButtontoTextHilfetexte____", index + 1);
                if (key is not null)
                {
                    help += $" ({key})";
                }

                IconTile(canvas, rect, () => ToolbarClicked(index), IsActive(index), help);
                canvas.Draw(_icons.Get(ButtonOffsets[index]), rect.X + ((Tile - ButtonIcons.Width) / 2), rect.Y + ((Tile - ButtonIcons.Height) / 2));
            }
        }

        return panel;
    }

    // Where the buttons go: one row at the bottom or top, two columns at the sides.
    private List<(int Button, string? Key, UiRect Rect)> DockLayout(out UiRect panel)
    {
        var places = new List<(int, string?, UiRect)>();
        if (Ui.Settings.Toolbar is ToolbarSide.Bottom or ToolbarSide.Top)
        {
            var width = DockWidth;
            panel = OneBar(Ui)
                ? new UiRect(BarDockX(width), BarTop(Ui), width, BarHeight)
                : new UiRect((Width - width) / 2, Ui.Settings.Toolbar == ToolbarSide.Top ? 8 : Height - Tile - 22, width, Tile + 14);
            var x = panel.X + 8;
            foreach (var (button, key) in DockItems)
            {
                var size = button == -1 ? GroupGap : button == -3 ? BuildWidth : Tile;
                places.Add((button, key, new UiRect(x, panel.Y + 7, size, Tile)));
                x += size + (button == -1 ? 0 : TileGap);
            }

            return places;
        }

        const int columns = (2 * Tile) + TileGap;
        var height = 0;
        var column = 0;
        foreach (var (button, key) in DockItems)
        {
            if (button is -1 or -3 && column > 0)
            {
                height += Tile + TileGap;
                column = 0;
            }

            if (button == -1)
            {
                places.Add((button, key, new UiRect(0, height, columns, GroupGap)));
                height += GroupGap;
            }
            else if (button == -3)
            {
                places.Add((button, key, new UiRect(0, height, columns, Tile)));
                height += Tile + TileGap;
            }
            else
            {
                places.Add((button, key, new UiRect(column * (Tile + TileGap), height, Tile, Tile)));
                if (++column == 2)
                {
                    height += Tile + TileGap;
                    column = 0;
                }
            }
        }

        if (column > 0)
        {
            height += Tile + TileGap;
            var last = places[^1];
            places[^1] = (last.Item1, last.Item2, last.Item3 with { X = (columns - Tile) / 2 }); // alone in its row
        }

        var free = FreeArea(Ui);
        var left = Ui.Settings.Toolbar == ToolbarSide.Left ? 8 : Width - columns - 22;
        panel = new UiRect(left, free.Y + Math.Max(0, (free.Height - height - 12) / 2), columns + 14, height + 12);
        var origin = panel;
        return places.Select(p => (p.Item1, p.Item2, p.Item3.Offset(origin.X + 7, origin.Y + 7))).ToList();
    }

    // The pictures of the original were drawn for a light face; the chosen tool gets an accent ring.
    private void IconTile(UiCanvas canvas, UiRect rect, Action click, bool active, string help)
    {
        AddRegion(rect, click, help);
        var face = IsDown(rect) ? Theme.Muted : IsHover(rect) || active ? Theme.White : Theme.Face;
        canvas.Round(rect, Theme.SmallRadius, face, 240);
        if (active)
        {
            canvas.Outline(rect, Theme.SmallRadius, Theme.Accent);
            canvas.Outline(new UiRect(rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2), Theme.SmallRadius - 1, Theme.Accent);
            canvas.Round(new UiRect(rect.X + 9, rect.Bottom + 2, rect.Width - 18, 3), 1, Theme.Accent);
        }
    }

    private void PaintZoomButtons(UiCanvas canvas)
    {
        var free = FreeArea(Ui);
        var panel = new UiRect(Ui.Settings.Toolbar == ToolbarSide.Right ? free.Right - 38 : Width - 44, free.Bottom - 164, 36, 158);
        Hud(canvas, panel);
        ModernButton(canvas, new UiRect(panel.X + 4, panel.Y + 4, 28, 28), "+", () => ZoomBy(1), flat: true, help: "Vergrößern (+, Strg+Rad)");
        ModernButton(canvas, new UiRect(panel.X + 4, panel.Y + 33, 28, 28), "1:1", () => SetZoom(Ui.MapEnlargement), flat: Zoom != Ui.MapEnlargement, help: "Normalgröße (0)");
        ModernButton(canvas, new UiRect(panel.X + 4, panel.Y + 62, 28, 28), "−", () => ZoomBy(-1), flat: true, help: "Verkleinern (-, Strg+Rad)");
        canvas.Round(new UiRect(panel.X + 8, panel.Y + 95, 20, 1), 0, Theme.White, 40);
        var left = new UiRect(panel.X + 4, panel.Y + 97, 28, 28);
        var right = new UiRect(panel.X + 4, panel.Y + 126, 28, 28);
        ModernButton(canvas, left, string.Empty, () => Rotate(-1), flat: true, help: "Karte links herum drehen (Q)");
        ModernButton(canvas, right, string.Empty, () => Rotate(1), flat: true, help: "Karte rechts herum drehen (E)");
        canvas.DrawSharp(RotateIcon(canvas.ToPixels(IconSize), clockwise: false), left.X + ((left.Width - IconSize) / 2), left.Y + ((left.Height - IconSize) / 2));
        canvas.DrawSharp(RotateIcon(canvas.ToPixels(IconSize), clockwise: true), right.X + ((right.Width - IconSize) / 2), right.Y + ((right.Height - IconSize) / 2));
    }

    private const int IconSize = 20;

    private const int PinSize = 22;

    /// <summary>
    /// Whether a folded panel is open for a look: the pointer on its pin opens it, and it stays open while the pointer
    /// is on the panel. Fingers have no pointer resting there; they tap the pin.
    /// </summary>
    private bool Peek(UiRect tab, UiRect panel, bool open) =>
        !Ui.TouchMode && (tab.Contains(Ui.MouseX, Ui.MouseY) || (open && panel.Contains(Ui.MouseX, Ui.MouseY)));

    /// <summary>
    /// A small pin that folds a panel away or brings it back: standing upright while the panel is shown, lying on
    /// its side when it is folded.
    /// </summary>
    private void Pin(UiCanvas canvas, UiRect rect, bool pinned, Action click, string help)
    {
        ModernButton(canvas, rect, string.Empty, click, flat: true, help: help);
        var color = pinned ? Theme.White : Theme.Muted;
        int cx = rect.X + (rect.Width / 2), cy = rect.Y + (rect.Height / 2);
        if (pinned)
        {
            canvas.Round(new UiRect(cx - 4, cy - 7, 8, 7), 3, color); // head
            canvas.Round(new UiRect(cx - 5, cy - 1, 10, 2), 1, color); // collar
            canvas.Round(new UiRect(cx, cy + 1, 1, 6), 0, color); // needle
        }
        else
        {
            canvas.Round(new UiRect(cx - 7, cy - 4, 7, 8), 3, color);
            canvas.Round(new UiRect(cx - 1, cy - 5, 2, 10), 1, color);
            canvas.Round(new UiRect(cx + 1, cy, 6, 1), 0, color);
        }
    }

    private readonly Dictionary<(int Size, bool Clockwise), RgbaImage> _rotateIcons = [];

    /// <summary>
    /// A turning arrow drawn smooth in display pixels (the font has no such sign): three quarters of a ring with a
    /// filled head, open at the top; clockwise or mirrored.
    /// </summary>
    private RgbaImage RotateIcon(int size, bool clockwise)
    {
        if (_rotateIcons.TryGetValue((size, clockwise), out var cached))
        {
            return cached;
        }

        const int samples = 4;
        const double start = 40, end = 300; // degrees, clockwise from the top
        double c = size / 2.0, radius = size * 0.30, half = size * 0.065, head = size * 0.24, wing = size * 0.17;
        var rad = end * Math.PI / 180;
        double bx = c + (radius * Math.Sin(rad)), by = c - (radius * Math.Cos(rad));
        double tx = Math.Cos(rad), ty = Math.Sin(rad); // the way the ring runs on
        double nx = Math.Sin(rad), ny = -Math.Cos(rad); // outwards
        (double X, double Y) tip = (bx + (tx * head), by + (ty * head));
        (double X, double Y) a = (bx + (nx * wing), by + (ny * wing));
        (double X, double Y) b = (bx - (nx * wing), by - (ny * wing));
        static double Side((double X, double Y) p, (double X, double Y) q, double x, double y) => ((q.X - p.X) * (y - p.Y)) - ((q.Y - p.Y) * (x - p.X));

        var image = new RgbaImage(size, size);
        for (var py = 0; py < size; py++)
        {
            for (var px = 0; px < size; px++)
            {
                var hits = 0;
                for (var sy = 0; sy < samples; sy++)
                {
                    for (var sx = 0; sx < samples; sx++)
                    {
                        var x = px + ((sx + 0.5) / samples);
                        var y = py + ((sy + 0.5) / samples);
                        var mx = clockwise ? x : size - x; // the other way round is the mirror image
                        double dx = mx - c, dy = y - c;
                        var angle = (Math.Atan2(dx, -dy) * 180 / Math.PI + 360) % 360;
                        var ring = Math.Abs(Math.Sqrt((dx * dx) + (dy * dy)) - radius) <= half && angle >= start && angle <= end;
                        double s1 = Side(a, tip, mx, y), s2 = Side(tip, b, mx, y), s3 = Side(b, a, mx, y);
                        var arrow = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
                        hits += ring || arrow ? 1 : 0;
                    }
                }

                image.SetPixel(px, py, 255, 255, 255, (byte)(hits * 255 / (samples * samples)));
            }
        }

        _rotateIcons[(size, clockwise)] = image;
        return image;
    }

    private void PaintNotices(UiCanvas canvas)
    {
        var free = FreeArea(Ui);
        var y = free.Y;
        foreach (var notice in Ui.Notices.ToList())
        {
            const int width = 320;
            var lines = Type.Wrap(Ui.NewsText(notice.Item), width - 48, FontFace.Small).Take(3).ToList();
            var rect = new UiRect(free.Right - width - 8, y, width, 14 + (lines.Count * Type.LineHeight(FontFace.Small)));
            if (Ui.Find<BuildWindow>() is { } menu && Covered(rect))
            {
                // Out of the way of the build menu: beside it, or below if there is no room.
                rect = menu.X - width - 8 >= 8
                    ? rect with { X = menu.X - width - 8 }
                    : rect with { Y = Math.Max(rect.Y, menu.Bounds.Bottom + 8) };
                y = rect.Y;
            }

            Hud(canvas, rect);
            var item = notice.Item;
            ModernButton(canvas, rect, string.Empty, () => Ui.OpenNotice(item), flat: true, help: "Im Fernseher ansehen");
            canvas.Round(new UiRect(rect.X + 6, rect.Y + 8, 3, rect.Height - 16), 1, Theme.Accent);
            for (var i = 0; i < lines.Count; i++)
            {
                Type.Draw(canvas, lines[i], rect.X + 17, rect.Y + 7 + (i * Type.LineHeight(FontFace.Small)), Theme.Text, FontFace.Small);
            }

            var close = new UiRect(rect.Right - 24, rect.Y + 4, 20, 20);
            ModernButton(canvas, close, string.Empty, () => Ui.DismissNotice(item), flat: true);
            Cross(canvas, close.X + 10, close.Y + 10, 3, Theme.Muted);
            y += rect.Height + 6;
        }
    }

    private void PaintToast(UiCanvas canvas)
    {
        if (Ui.Message.Length == 0)
        {
            return;
        }

        var text = Type.Fit(Ui.Message, Width - 120);
        var width = Type.Measure(text) + 28;
        var free = FreeArea(Ui);
        var rect = new UiRect(free.X + ((free.Width - width) / 2), free.Bottom - 32, width, 28);
        if (rect.X < _layerBar.Right && rect.Bottom > _layerBar.Y)
        {
            rect = rect with { Y = _layerBar.Y - rect.Height - 6 }; // above the layer switch
        }

        Glass(canvas, rect, 14);
        Type.Draw(canvas, text, rect.X + 14, rect.Y + 5, Theme.Text);
    }

    /// <summary>A card next to the pointer: building figures, or price and verdict of the active tool.</summary>
    private void PaintPointerInfo(UiCanvas canvas)
    {
        if (HoverCell() is not { } cell || (Tool == ToolKind.Info && _state.BuildingAt(cell.Row, cell.Col) is null && !PointerRested))
        {
            return;
        }

        var lines = PointerLines(cell.Row, cell.Col);
        if (lines.Count == 0)
        {
            return;
        }

        var width = lines.Select((l, i) => Type.Measure(l.Text, i == 0 ? FontFace.Strong : FontFace.Small)).Max() + 22;
        var height = 14 + 20 + ((lines.Count - 1) * Type.LineHeight(FontFace.Small));
        var x = Ui.MouseX + 18;
        var y = Ui.MouseY + 18;
        var area = FreeArea(Ui);
        if (x + width > area.Right)
        {
            x = Ui.MouseX - width - 8;
        }

        // Flip above the pointer rather than slide under the dock or an open window.
        if (y + height > area.Bottom || Covered(new UiRect(x, y, width, height)))
        {
            y = Ui.MouseY - height - 8;
        }

        Glass(canvas, new UiRect(x, y, width, height), Theme.SmallRadius);
        var line = y + 6;
        for (var i = 0; i < lines.Count; i++)
        {
            var face = i == 0 ? FontFace.Strong : FontFace.Small;
            Type.Draw(canvas, lines[i].Text, x + 11, line, lines[i].Color, face);
            line += i == 0 ? 21 : Type.LineHeight(FontFace.Small);
        }
    }

    private bool Covered(UiRect rect) => Ui.Windows.Any(w => w != this && w.Floating &&
        rect.X < w.Bounds.Right && rect.Right > w.Bounds.X && rect.Y < w.Bounds.Bottom && rect.Bottom > w.Bounds.Y);

    private bool PointerRested => _resting >= Ui.Settings.TooltipSeconds;

    /// <summary>Counts how long the pointer has been on the same spot of the map.</summary>
    private void Rest(double seconds)
    {
        var spot = (Ui.MouseX, Ui.MouseY, HoverCell());
        if (spot != _spot)
        {
            _spot = spot;
            _resting = 0;
            return;
        }

        var rested = PointerRested;
        _resting += seconds;
        if (!rested && PointerRested && Modern && Tool == ToolKind.Info)
        {
            Ui.Invalidate();
        }
    }

    private void AddLandLines(List<(string, UiColor)> lines, int row, int col)
    {
        var grids = _state.Session.RuntimeGrids;
        int type = grids[2].GetValue(row, col);
        if (type == GameRules.ConstructionSiteType)
        {
            return; // construction sites have their card
        }

        int height = grids[0].GetValue(row, col);
        lines.Add((_state.Rules.Get(type)?.Name ?? InfoWindow.GroundName(Ui, grids[1].GetValue(row, col), height), Theme.Text));
        lines.Add(($"Höhe {height}   Lage {_state.Location.At(row, col)}", Theme.Muted));
        int owner = grids[5].GetValue(row, col);
        if (owner > GameState.PlayerOwner)
        {
            lines.Add(($"gehört {Ui.OwnerName(owner)}", Theme.Warn));
        }

        lines.Add(($"Feld {row}, {col}", Theme.Muted));
    }

    private List<(string Text, UiColor Color)> PointerLines(int row, int col)
    {
        var lines = new List<(string, UiColor)>();
        switch (Tool)
        {
            case ToolKind.Info:
                if (_state.BuildingAt(row, col) is { } building)
                {
                    lines.Add((building.Name, Theme.Text));
                    lines.Add(($"Auslastung {building.Utilisation} %   Zustand {building.Condition} %", Theme.Level(building.Utilisation)));
                    lines.Add(($"Qualität {_state.Stars(building)}   Lage {_state.Location.At(building.Row, building.Col)}", Theme.Muted));
                    if (building.Owner > GameState.PlayerOwner)
                    {
                        lines.Add(($"gehört {Ui.OwnerName(building.Owner)}", Theme.Warn));
                    }
                    else if (building.Owner == GameState.PlayerOwner)
                    {
                        lines.Add(($"Gewinn {Ui.Money(building.MonthlyProfit)}", building.MonthlyProfit < 0 ? Theme.Bad : Theme.Good));
                    }
                }
                else if (!IsWater(row, col))
                {
                    AddLandLines(lines, row, col);
                }

                break;
            case ToolKind.Build when BuildType >= 0:
                var target = _state.ResolveOrientation(BuildType, row, col, Anchor);
                var info = _state.Rules.Get(target.Type)!;
                lines.Add(($"{info.Name}   {Ui.Money(info.Price)}", Theme.Text));
                if (target.Result != BuildResult.Ok)
                {
                    lines.Add((Ui.ErrorText(target.Result, IsWater(row, col)), Theme.Bad));
                }
                else
                {
                    AddPreviewLines(lines, info, target.Row, target.Col);
                }

                break;
            case ToolKind.Road:
                var road = _state.CanBuildRoad(row, col);
                lines.Add(road == BuildResult.Ok ? ($"Straße   {Ui.Money(_state.Economy.RoadCost)}", Theme.Text) : (Ui.ErrorText(road, IsWater(row, col)), Theme.Bad));
                break;
            case ToolKind.Sabotage:
                var entry = _state.Rules.Sabotage[(int)SabotageKind];
                var check = _state.CanSabotage(SabotageKind, row, col);
                lines.Add(($"{entry.Name}   {Ui.Money(entry.Cost)}", Theme.Text));
                lines.Add(check == SabotageResult.Done ? ("Klicken zum Zuschlagen", Theme.Warn) : (Ui.SabotageText(check), Theme.Bad));
                break;
            case ToolKind.Raise:
            case ToolKind.Lower:
                var change = _state.ChangeHeight(row, col, Tool == ToolKind.Raise ? 1 : -1, apply: false);
                lines.Add(change == BuildResult.Ok
                    ? (Tool == ToolKind.Raise ? "Land anheben" : "Land absenken", Theme.Text)
                    : (Ui.ErrorText(change, IsWater(row, col)), Theme.Bad));
                break;
        }

        return lines;
    }

    // What the building would get here: the figures the settlement rates it by.
    private void AddPreviewLines(List<(string, UiColor)> lines, BuildingInfo info, int row, int col)
    {
        var preview = _state.Preview(info, row, col);
        var share = preview.BaseStars <= 0 ? 100 : preview.Stars * 100 / preview.BaseStars;
        lines.Add(($"Qualität {preview.Stars} (Grundwert {preview.BaseStars})", Theme.Level(share)));
        lines.Add((preview.Connection == 0 ? "Keine Straße in der Nähe" : $"Anschluss {preview.Connection} %", Theme.Level(preview.Connection)));
        lines.Add(($"Lage {preview.Location}", Theme.Level(preview.Location * 100 / 255)));
    }

    private bool IsWater(int row, int col) => _state.Session.RuntimeGrids[1].GetValue(row, col) == 2;
}
