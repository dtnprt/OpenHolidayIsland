using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The grey title picture behind the start dialogs.</summary>
public sealed partial class BackdropWindow : UiWindow
{
    private static readonly (string Name, int Width, int Height)[] Pictures =
        [("BCK64X48", 640, 480), ("BCK80X60", 800, 600), ("BCK10X76", 1024, 768), ("BCK11X87", 1152, 870), ("BCK12X10", 1280, 1024)];

    public BackdropWindow(GameUi ui)
        : base(ui)
    {
        Placed = true;
    }

    public override bool Floating => false;

    public override int Width => Ui.Width;

    public override int Height => Ui.Height;

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintPanorama(canvas);
            return;
        }

        var picture = Pictures.FirstOrDefault(p => p.Width >= Width && p.Height >= Height);
        if (picture.Name is null)
        {
            picture = Pictures[^1];
        }

        canvas.DrawPart(Ui.Assets.Image(picture.Name), 0, 0, picture.Width, picture.Height, (Width - picture.Width) / 2, (Height - picture.Height) / 2);

        // The way back from the original start screen (not in the original).
        const string label = "Moderne Oberfläche";
        var back = new UiRect(Width - Ui.Font.Measure(label) - 28, Height - 28, Ui.Font.Measure(label) + 20, 20);
        AddRegion(back, () => Ui.Settings.Modern = true);
        canvas.DrawScaled(Ui.Assets.Image("INFOLEI"), new UiRect(1, 1, 230, 15), back);
        canvas.Frame(back.X, back.Y, back.Width, back.Height, new UiColor(63, 63, 63));
        Ui.Font.Draw(canvas, label, back.X + 10, back.Y + 3);
    }
}

/// <summary>
/// The start dialogs (START1.BMP: new standard game, STARTSZE.BMP: scenarios). A standard game uses
/// <see cref="IslandGenerator"/>, which is not the original generator; its rivers follow the original's rules.
/// </summary>
public sealed partial class StartWindow : UiWindow
{
    private static readonly string[] ColorBitmaps = ["STGELB", "STORAN", "STROT", "STLILA", "STROSA", "STCYAN", "STBLAU", "STGRUE"];

    // The expansion's dialog STARTSZ1 holds four columns of three scenarios; left edge and width of their
    // buttons (expansion 1058:4855 .. 4AC6).
    private static readonly (int X, int Width)[] ExpansionColumns = [(5, 111), (119, 129), (251, 120), (374, 120)];

    private readonly List<(ScenarioDefinition Definition, string Path)> _scenarios = [];

    // computer opponents, relief, land, rivers (DS:0092: the number of rivers, 0..10, 5 at the start)
    private readonly int[] _sliders = [7, 1, 1, 5];
    private const int MostRivers = 10;
    private bool _scenarioPage;
    private int _scenario;
    private int _difficulty;
    private int _shape = 1;

    public StartWindow(GameUi ui)
        : base(ui)
    {
        // The base game's scenarios are always offered; those of the expansion only where their file is.
        foreach (var definition in ScenarioDefinition.All)
        {
            var path = $"SZENARIO/{definition.File}.HIS";
            if (definition.IsExpansion)
            {
                var upgrade = $"{GameDataInstallation.UpgradeDirectory}/{definition.File}.HIS";
                path = Exists(upgrade) ? upgrade : path;
                if (!Exists(path))
                {
                    continue;
                }
            }

            _scenarios.Add((definition, path));
        }
    }

    private bool HasExpansion => _scenarios.Any(s => s.Definition.IsExpansion);

    private bool Exists(string path)
    {
        if (!Ui.Installation.Files.TryOpenRead(Ui.Installation.RootPrefix + path, out var stream) || stream is null)
        {
            return false;
        }

        stream.Dispose();
        return true;
    }

    private string Title(ScenarioDefinition definition) =>
        Ui.Assets.Text("SZENARIO.TXT", definition.TextLine, definition.File);

    private string Description(ScenarioDefinition definition) =>
        Ui.Localize(Ui.Assets.Text("SZENARIO.TXT", definition.TextLine + 1));

    public override bool Floating => !Modern;

    public override int Width => Modern ? Ui.Width : 500;

    public override int Height => Modern ? Ui.Height : 333;

    public bool ScenarioPage
    {
        get => _scenarioPage;
        set
        {
            _scenarioPage = value;
            _page = value ? StartPage.Scenarios : StartPage.Standard;
        }
    }

    public override void Close() => Ui.Open(() => new ExitWindow(Ui));

    public override bool Character(char character)
    {
        if (Ui.Windows[^1] == this && !char.IsControl(character) && Ui.Font.Measure(Ui.PlayerName + character) < 150)
        {
            Ui.PlayerName += character;
        }

        return true;
    }

    public override bool Key(UiKey key)
    {
        switch (key)
        {
            case UiKey.Backspace when Ui.PlayerName.Length > 0:
                Ui.PlayerName = Ui.PlayerName[..^1];
                return true;
            case UiKey.Enter when Modern:
                Confirm();
                return true;
            case UiKey.Enter:
                Start();
                return true;
            default:
                return false;
        }
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        var background = !_scenarioPage ? "START1" : HasExpansion ? "STARTSZ1" : "STARTSZE";
        canvas.DrawPart(Ui.Assets.Image(background), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, string.Empty);
        Ui.Font.Draw(canvas, T(1, "Ein Spiel von:"), 17, 87, FontColor.White);

        Ui.Font.DrawRight(canvas, T(18, "Name:"), 69, 176);
        Ui.Font.DrawCentered(canvas, Ui.PlayerName, 74, 230, 176);
        Ui.Font.DrawRight(canvas, T(3, "Farbe:"), 69, 196);
        for (var i = 0; i < ColorBitmaps.Length; i++)
        {
            var index = i;
            var rect = new UiRect(74 + (i * 20), 194, 16, 16);
            if (Ui.PlayerColor == i)
            {
                canvas.Draw(Ui.Assets.Image(ColorBitmaps[i] + "PR"), rect.X, rect.Y);
            }

            AddRegion(rect, () => Ui.PlayerColor = index);
        }

        Ui.Font.DrawCentered(canvas, T(24, "Schwierigkeitsgrad:"), 300, 440, 176);
        Ui.Font.DrawRight(canvas, T(25, "leicht"), 312, 196);
        Slider(canvas, 322, 194, _difficulty, 3, v => _difficulty = v);
        Ui.Font.Draw(canvas, T(26, "schwer"), 427, 196);

        if (_scenarioPage)
        {
            PaintScenarios(canvas);
        }
        else
        {
            PaintStandard(canvas);
        }

        Push(canvas, 17, _scenarioPage ? "Standardspiel" : T(23, "Szenarien"), () => ScenarioPage = !_scenarioPage);
        Push(canvas, 177, T(21, "Altes Spiel fortsetzen"), Continue);
        Push(canvas, 337, T(2, "Start"), Start);
    }

    private string T(int line, string fallback) => Ui.Assets.Text("START.TXT", line, fallback);

    private void PaintStandard(UiCanvas canvas)
    {
        Ui.Font.Draw(canvas, T(5, "Inselform:"), 17, 222, FontColor.White);
        for (var i = 0; i < 3; i++)
        {
            Radio(canvas, 17, 240 + (i * 20), T(6 + i, string.Empty), _shape == i, i, v => _shape = v);
        }

        Ui.Font.Draw(canvas, T(4, "Computergegner:"), 169, 222, FontColor.White);
        Ui.Font.DrawCentered(canvas, _sliders[0].ToString(System.Globalization.CultureInfo.InvariantCulture), 303, 318, 221);
        Slider(canvas, 322, 220, _sliders[0], 8, v => _sliders[0] = v);
        (int Label, int Low, int High)[] rows = [(9, 10, 11), (12, 13, 14), (15, 16, 17)];
        for (var i = 0; i < rows.Length; i++)
        {
            var index = i + 1;
            var y = 240 + (i * 20);
            Ui.Font.Draw(canvas, T(rows[i].Label, string.Empty), 169, y + 2, FontColor.White);
            Ui.Font.DrawRight(canvas, T(rows[i].Low, string.Empty), 311, y + 2, FontColor.White);
            Slider(canvas, 322, y, _sliders[index], index == 3 ? MostRivers + 1 : 3, v => _sliders[index] = v);
            Ui.Font.Draw(canvas, T(rows[i].High, string.Empty), 427, y + 2, FontColor.White);
        }
    }

    private void PaintScenarios(UiCanvas canvas)
    {
        var expansion = HasExpansion;
        for (var i = 0; i < _scenarios.Count; i++)
        {
            var title = Title(_scenarios[i].Definition);
            if (!expansion)
            {
                Radio(canvas, 17 + (i / 2 * 161), 220 + (i % 2 * 20), title, _scenario == i, i, v => _scenario = v);
                continue;
            }

            var (x, width) = ExpansionColumns[i / 3];
            var y = 219 + (i % 3 * 17);
            var index = i;
            // the button is the upper left 13 x 13 pixels of its bitmap
            canvas.DrawPart(Ui.Assets.Image(_scenario == i ? "STRAKN2P" : "STRAKN2"), 0, 0, 13, 13, x, y);
            Ui.Font.Draw(canvas, title.TrimEnd(':'), x + 19, y + 1, FontColor.White);
            AddRegion(new UiRect(x, y, width, 16), () => _scenario = index);
        }

        var line = expansion ? 271 : 262;
        foreach (var text in TextLayout.Wrap(Ui.Font, Description(_scenarios[_scenario].Definition), Width - 40).Take(2))
        {
            Ui.Font.DrawCentered(canvas, text, 0, Width - 1, line, FontColor.White);
            line += expansion ? 14 : 15;
        }
    }

    private void Radio(UiCanvas canvas, int x, int y, string label, bool selected, int value, Action<int> set)
    {
        canvas.Draw(Ui.Assets.Image(selected ? "STRAKNPR" : "STRAKN"), x, y);
        Ui.Font.Draw(canvas, label, x + 32, y + 2, FontColor.White);
        AddRegion(new UiRect(x, y, 140, 17), () => set(value));
    }

    private void Slider(UiCanvas canvas, int x, int y, int value, int steps, Action<int> set)
    {
        AddRegion(new UiRect(x, y, 16, 16), () => set(Math.Max(0, value - 1)));
        AddRegion(new UiRect(x + 81, y, 16, 16), () => set(Math.Min(steps - 1, value + 1)));
        canvas.Draw(Ui.Assets.Image("MENUSCLI"), x + 17 + (48 * value / Math.Max(1, steps - 1)), y);
        AddRegion(new UiRect(x + 17, y, 64, 16), drag: (mx, _) => set(Math.Clamp((mx - x - 17) * steps / 64, 0, steps - 1)));
    }

    private void Push(UiCanvas canvas, int x, string label, Action click)
    {
        var rect = new UiRect(x, 305, 145, 22);
        Button(canvas, rect, click, "STKNPR", label: label);
    }

    private IslandHeightTables? _heightTables;
    private bool _heightTablesLoaded;

    private IslandOptions Island(int seed)
    {
        if (!_heightTablesLoaded)
        {
            _heightTablesLoaded = true;
            _heightTables = IslandHeightTables.Load(Ui.Installation);
        }

        return new((IslandShape)_shape, _sliders[1], _sliders[2], seed, _sliders[3], _heightTables);
    }

    private void Continue()
    {
        var saves = Ui.SaveFiles();
        if (saves.Count > 0)
        {
            Ui.LoadGame(saves[0]);
        }
        else
        {
            Ui.Open(() => new MessageWindow(Ui)).Show("HOLIDAY ISLAND", "Es gibt noch keinen Spielstand.");
        }
    }

    private void Start()
    {
        if (!_scenarioPage)
        {
            Ui.StartIsland(Island(Modern ? _seed : Environment.TickCount), (Difficulty)_difficulty, _sliders[0]);
            return;
        }

        var wanted = _scenarios[_scenario].Path;
        if (!Exists(wanted))
        {
            Ui.Open(() => new MessageWindow(Ui)).Show("HOLIDAY ISLAND", $"{wanted} fehlt.");
            return;
        }

        var path = Ui.Installation.RootPrefix + wanted;
        Ui.StartScenario(path, (Difficulty)_difficulty);
    }
}
