using System.Globalization;
using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The debug menu (F12, not in the original): every parameter by group, changed with - and + (Shift: ten times
/// the step) or typed after a click on the value.
/// </summary>
public sealed class DebugWindow : UiWindow
{
    private const int Rows = 12;
    private const int RowHeight = 26;
    private const int ListTop = 76;

    private static readonly string[] Groups = ["Anzeige", "Spielstand", "Wirtschaft", "Regeln", "Gewichte", "Gäste", "Gebäude"];

    // the value each parameter had when it was first shown in this game
    private readonly Dictionary<(string, string), double> _initial = [];
    private IReadOnlyList<DebugParameter> _parameters = [];
    private GameState? _state;
    private bool _built;
    private string _group = Groups[0];
    private int _first;
    private DebugParameter? _editing;
    private string _text = string.Empty;

    public DebugWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 560;

    public override int Height => 438;

    public override bool WantsText => _editing is not null;

    public IReadOnlyList<DebugParameter> Parameters
    {
        get
        {
            if (!_built || _state != Ui.State)
            {
                _built = true;
                _state = Ui.State;
                _initial.Clear();
                _editing = null;
                _first = 0;
                _parameters = DebugParameters.For(Ui);
                foreach (var p in _parameters)
                {
                    _initial[(p.Group, p.Name)] = p.Get();
                }
            }

            return _parameters;
        }
    }

    public override void Wheel(int x, int y, int delta)
    {
        _first -= delta * 3;
        Ui.Invalidate();
    }

    public override bool Character(char character)
    {
        if (_editing is null || !(char.IsAsciiDigit(character) || character is '-' or ',' or '.'))
        {
            return _editing is not null;
        }

        _text += character == ',' ? '.' : character;
        return true;
    }

    public override bool Key(UiKey key)
    {
        if (_editing is null)
        {
            return false;
        }

        switch (key)
        {
            case UiKey.Enter:
                Commit();
                break;
            case UiKey.Escape:
                _editing = null;
                break;
            case UiKey.Backspace:
                _text = _text.Length > 0 ? _text[..^1] : _text;
                break;
        }

        return true;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        var parameters = Parameters;
        ModernFrame(canvas, "Debug");
        var x = 12;
        foreach (var group in Groups.Where(g => parameters.Any(p => p.Group == g)))
        {
            var width = Type.Measure(group, FontFace.Small) + 16;
            ModernButton(canvas, new UiRect(x, 40, width, 24), group, () => Select(group), _group == group);
            x += width + 3;
        }

        var shown = parameters.Where(p => p.Group == _group).ToList();
        _first = Math.Clamp(_first, 0, Math.Max(0, shown.Count - Rows));
        for (var i = 0; i < Math.Min(Rows, shown.Count - _first); i++)
        {
            PaintRow(canvas, shown[_first + i], ListTop + (i * RowHeight));
        }

        var bottom = Height - 36;
        canvas.Round(new UiRect(12, bottom - 8, Width - 24, 1), 0, Theme.White, 26);
        ModernButton(canvas, new UiRect(12, bottom, 40, 26), "Auf", () => _first -= Rows, enabled: _first > 0, repeat: true);
        ModernButton(canvas, new UiRect(56, bottom, 40, 26), "Ab", () => _first += Rows, enabled: _first + Rows < shown.Count, repeat: true);
        var range = shown.Count == 0 ? string.Empty : $"{_first + 1}–{Math.Min(shown.Count, _first + Rows)} von {shown.Count}";
        Type.Draw(canvas, range, 106, bottom + 5, Theme.Muted, FontFace.Small);
        Type.Draw(canvas, "Shift: 10-fach · nicht gespeichert", 214, bottom + 5, Theme.Muted, FontFace.Small);
        ModernButton(canvas, new UiRect(Width - 132, bottom, 120, 26), "Zurücksetzen", () => Reset(shown), enabled: shown.Any(Changed));
    }

    private void PaintRow(UiCanvas canvas, DebugParameter parameter, int y)
    {
        var changed = Changed(parameter);
        Type.Draw(canvas, Type.Fit(parameter.Name, 300), 14, y + 3, changed ? Theme.Warn : Theme.Text);
        var minus = new UiRect(322, y, 24, 22);
        var box = new UiRect(minus.Right + 3, y, 146, 22);
        var plus = new UiRect(box.Right + 3, y, 24, 22);
        ModernButton(canvas, minus, "−", () => Change(parameter, -1), repeat: true);
        ModernButton(canvas, plus, "+", () => Change(parameter, 1), repeat: true);
        var editing = _editing is { } e && e.Group == parameter.Group && e.Name == parameter.Name;
        AddRegion(box, () =>
        {
            _editing = parameter;
            _text = string.Empty;
        });
        canvas.Round(box, Theme.SmallRadius, editing ? Theme.Accent : Theme.White, editing ? 200 : IsHover(box) ? 40 : 14);
        var value = editing ? _text + "_" : Format(parameter, parameter.Get());
        Type.Draw(canvas, value, box.X + (box.Width / 2), y + 3, Theme.White, align: TextAlign.Center);
        if (changed)
        {
            ModernButton(canvas, new UiRect(plus.Right + 4, y, 32, 22), "alt", () => parameter.Set(_initial[(parameter.Group, parameter.Name)]), flat: true);
        }
    }

    private static string Format(DebugParameter parameter, double value) => parameter.Decimals == 0
        ? GameUi.Number((long)value)
        : value.ToString("F" + parameter.Decimals, CultureInfo.GetCultureInfo("de-DE"));

    private bool Changed(DebugParameter p) =>
        _initial.TryGetValue((p.Group, p.Name), out var before) && Math.Abs(p.Get() - before) > 1e-9;

    private void Select(string group)
    {
        _group = group;
        _first = 0;
        _editing = null;
    }

    private void Change(DebugParameter parameter, int direction)
    {
        _editing = null;
        parameter.Apply(parameter.Get() + (direction * parameter.Step * (Ui.IsHeld(UiKey.Shift) ? 10 : 1)));
    }

    private void Commit()
    {
        if (_editing is { } p && double.TryParse(_text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            p.Apply(value);
        }

        _editing = null;
    }

    private void Reset(IEnumerable<DebugParameter> parameters)
    {
        foreach (var p in parameters.Where(Changed).ToList())
        {
            p.Set(_initial[(p.Group, p.Name)]);
        }
    }
}
