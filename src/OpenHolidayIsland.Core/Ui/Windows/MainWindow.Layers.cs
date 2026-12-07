using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;
using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>A colour layer over the map of the modern interface (not in the original).</summary>
public enum MapLayer
{
    None,
    Utilisation,
    Condition,
    Connection,
    Location,
}

public sealed partial class MainWindow
{
    private const int LayerAlpha = 150;

    // How strongly a building takes the colour of its value, and how dark the buildings of others become.
    private const float TintStrength = 0.65f;
    private const float ForeignShade = 0.5f;

    private static readonly (MapLayer Layer, string Name, string Help)[] Layers =
    [
        (MapLayer.None, "Aus", "Keine Farbebene"),
        (MapLayer.Utilisation, "Auslastung", "Wie voll Ihre Gebäude sind"),
        (MapLayer.Condition, "Zustand", "Wie gut Ihre Gebäude erhalten sind"),
        (MapLayer.Connection, "Anschluss", "Wie nah Ihre Gebäude an einer Straße liegen"),
        (MapLayer.Location, "Lage", "Wie gut sich ein Feld für Unterkünfte eignet"),
    ];

    private UiRect _layerBar;
    private (DateOnly Date, long Money, int Buildings)? _problemKey;
    private IReadOnlyList<Problem> _problems = [];

    private bool _layersPeek;

    private void ToggleLayerBar()
    {
        _layersPeek = false;
        Ui.Settings.LayerBar = !Ui.Settings.LayerBar;
        Ui.SaveSettings();
    }

    /// <summary>The colour layer shown over the map (modern interface only).</summary>
    public MapLayer Layer { get; set; }

    /// <summary>Steps to the next colour layer, after the last back to none.</summary>
    public void NextLayer()
    {
        Layer = (MapLayer)(((int)Layer + 1) % Layers.Length);
        Ui.ShowMessage($"Farbebene: {Layers[(int)Layer].Name} (L)");
    }

    /// <summary>The problem list, worked out again when the day, the money or the buildings change.</summary>
    public IReadOnlyList<Problem> CurrentProblems
    {
        get
        {
            var key = (_state.Date, _state.Money, _state.Constructions.Count + _state.EnumerateBuildings().Count);
            if (_problemKey != key)
            {
                _problemKey = key;
                _problems = _state.Problems();
            }

            return _problems;
        }
    }

    /// <summary>Red through yellow to green for 0 to 100 percent.</summary>
    public static UiColor LayerColor(int percent)
    {
        percent = Math.Clamp(percent, 0, 100);
        var (from, to, t) = percent < 50 ? (Theme.Bad, Theme.Warn, percent / 50.0) : (Theme.Warn, Theme.Good, (percent - 50) / 50.0);
        static byte Mix(byte a, byte b, double t) => (byte)Math.Round(a + ((b - a) * t));
        return new UiColor(Mix(from.R, to.R, t), Mix(from.G, to.G, t), Mix(from.B, to.B, t));
    }

    /// <summary>The value a building shows on a layer, in percent.</summary>
    private int LayerValue(PlacedBuilding building) => Layer switch
    {
        MapLayer.Utilisation => building.Utilisation,
        MapLayer.Condition => building.Condition,
        _ => _state.Connection(building),
    };

    private void PaintLayer(UiCanvas canvas, int vx, int vy)
    {
        // The other layers colour the buildings as they are drawn (LayerTint), so that tall ones are coloured whole.
        if (Layer == MapLayer.Location)
        {
            PaintLocationLayer(canvas, vx, vy);
        }
    }

    /// <summary>
    /// The colour of a building on a cell: the player's in the colour of their value, everybody else's darkened, as their
    /// figures are not the player's business. Palms, holiday makers and empty cells stay as they are.
    /// </summary>
    private (float R, float G, float B, float A)? LayerTint(int row, int col)
    {
        if (_state.BuildingAt(row, col) is not { } building)
        {
            return null;
        }

        if (building.Owner != GameState.PlayerOwner)
        {
            return (ForeignShade, ForeignShade, ForeignShade, 1f);
        }

        var color = LayerColor(LayerValue(building));
        static float Mix(byte channel) => 1f - TintStrength + (TintStrength * channel / 255f);
        return (Mix(color.R), Mix(color.G), Mix(color.B), 1f);
    }

    /// <summary>The location value of every land cell in view (neutral 127 is the middle of the scale).</summary>
    private void PaintLocationLayer(UiCanvas canvas, int vx, int vy)
    {
        var area = MapArea;
        var ground = _state.Session.RuntimeGrids[1];
        for (var row = LegacyMapGrid.FirstPlayableCoordinate; row <= LegacyMapGrid.LastPlayableCoordinate; row++)
        {
            for (var col = LegacyMapGrid.FirstPlayableCoordinate; col <= LegacyMapGrid.LastPlayableCoordinate; col++)
            {
                var (wx, wy) = _renderer.MapCellToWorld(row, col);
                var (sx, sy) = ToScreen((wx, wy), vx, vy);
                if (sx > area.Right || sy > area.Bottom + 100 || sx + (int)(64 * Zoom) < area.X || sy + (int)(32 * Zoom) < area.Y - 100)
                {
                    continue;
                }

                if (ground.GetValue(row, col) == 2 || Footprint(vx, vy, row, col, 1, 1) is not { } corners)
                {
                    continue; // sea
                }

                canvas.Polygon(corners, LayerColor(_state.Location.At(row, col) * 100 / 255), LayerAlpha);
            }
        }
    }

    /// <summary>
    /// The layer switch with its legend, at the lower left of the free area; its pin folds it, then only the pin and
    /// the name of a chosen layer are left.
    /// </summary>
    private void PaintLayerBar(UiCanvas canvas)
    {
        const int segment = 78;
        const int indent = PinSize + 4; // the pin sits at the lower left corner, folded or not
        var free = FreeArea(Ui);
        var legend = Layer != MapLayer.None;
        var panel = new UiRect(free.X + 8, free.Bottom - (legend ? 76 : 46) - 6, indent + 12 + (Layers.Length * (segment + 2)), legend ? 76 : 46);
        var pin = new UiRect(panel.X + 2, panel.Bottom - PinSize - 2, PinSize, PinSize);
        var folded = !Ui.Settings.LayerBar;
        if (folded)
        {
            // Folded only the pin and the name of a chosen layer are left; the pointer on them opens the switch.
            var name = Layer == MapLayer.None ? null : Layers.First(l => l.Layer == Layer).Name;
            var tab = new UiRect(panel.X, pin.Y - 2, PinSize + 4 + (name is null ? 0 : Type.Measure(name, FontFace.Small) + 10), PinSize + 4);
            _layersPeek = Peek(tab, panel, _layersPeek);
            if (!_layersPeek)
            {
                Hud(canvas, tab);
                _layerBar = tab;
                Pin(canvas, pin, pinned: false, ToggleLayerBar, "Farbebenen anheften");
                if (name is not null)
                {
                    Type.Draw(canvas, name, tab.X + PinSize + 6, tab.Y + 7, Theme.Text, FontFace.Small);
                }

                return;
            }
        }

        Hud(canvas, panel);
        _layerBar = panel;
        Pin(canvas, pin, pinned: !folded, ToggleLayerBar, folded ? "Farbebenen anheften" : "Farbebenen ausblenden");
        for (var i = 0; i < Layers.Length; i++)
        {
            var (layer, name, help) = Layers[i];
            var rect = new UiRect(panel.X + indent + 6 + (i * (segment + 2)), panel.Y + 8, segment, 30);
            ModernButton(canvas, rect, name, () => Layer = layer, Layer == layer, flat: Layer != layer, help: $"{help} (L)");
        }

        if (!legend)
        {
            return;
        }

        var (low, high) = Layer switch
        {
            MapLayer.Utilisation => ("leer", "voll"),
            MapLayer.Condition => ("verfallen", "neu"),
            MapLayer.Connection => ("keine Straße", "an der Straße"),
            _ => ("schlecht", "gut"),
        };
        var left = indent + Type.Measure(low, FontFace.Small) + 20;
        var right = Type.Measure(high, FontFace.Small) + 20;
        var bar = new UiRect(panel.X + left, panel.Y + 50, panel.Width - left - right, 10);
        for (var x = 0; x < bar.Width; x++)
        {
            canvas.Round(new UiRect(bar.X + x, bar.Y, 1, bar.Height), 0, LayerColor(x * 100 / Math.Max(1, bar.Width - 1)));
        }

        Type.Draw(canvas, low, bar.X - 8, bar.Y - 4, Theme.Muted, FontFace.Small, TextAlign.Right);
        Type.Draw(canvas, high, bar.Right + 8, bar.Y - 4, Theme.Muted, FontFace.Small);
    }
}
