using OpenHolidayIsland.Core.Ui;
using OpenHolidayIsland.Core.Ui.Windows;

namespace OpenHolidayIsland.Core.Platform;

/// <summary>
/// Turns fingers into the pointer of <see cref="GameUi"/> (not original). Positions are in game screen units.
/// On buttons and windows a finger acts at once like the left mouse button. On the map it waits: a short tap clicks,
/// dragging moves the map or, with the road and demolish tools, paints; holding still for a moment acts like the
/// right button (cancels the tool, closes a window). Two fingers zoom and move the map.
/// </summary>
public sealed class TouchInput
{
    /// <summary>How far a finger may wander before a tap becomes a drag.</summary>
    public const double TapSlop = 8;

    public const double HoldSeconds = 0.5;

    private const double ZoomIn = 1.25;
    private const double ZoomOut = 0.8;

    private readonly Dictionary<long, (double X, double Y)> _fingers = [];
    private Gesture _gesture;
    private (double X, double Y) _start;
    private (double X, double Y) _last;
    private double _held;
    private double _spread;

    private enum Gesture
    {
        None,

        /// <summary>On the map, not yet known whether tap, drag or hold.</summary>
        Waiting,
        Panning,
        Painting,

        /// <summary>Handed on as the left button.</summary>
        Pressing,
        Pinching,

        /// <summary>Done; the rest is ignored until every finger is up.</summary>
        Spent,
    }

    public int Fingers => _fingers.Count;

    public void Down(GameUi ui, long finger, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(ui);
        _fingers[finger] = (x, y);
        if (_fingers.Count == 1)
        {
            _start = _last = (x, y);
            _held = 0;
            if (ui.WindowAt((int)x, (int)y) is MainWindow main && main.RegionAt((int)x - main.X, (int)y - main.Y) is null)
            {
                _gesture = Gesture.Waiting;
                ui.PointerMove((int)x, (int)y);
            }
            else
            {
                _gesture = Gesture.Pressing;
                ui.PointerDown((int)x, (int)y, UiButton.Left);
            }

            return;
        }

        // A second finger: whatever the first one did ends without a click.
        if (_gesture is Gesture.Pressing or Gesture.Painting)
        {
            ui.PointerUp(-1, -1, UiButton.Left);
        }

        if (_fingers.Count == 2)
        {
            _gesture = Gesture.Pinching;
            _last = Centre();
            _spread = Spread();
        }
    }

    public void Move(GameUi ui, long finger, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (!_fingers.ContainsKey(finger))
        {
            return;
        }

        _fingers[finger] = (x, y);
        switch (_gesture)
        {
            case Gesture.Waiting when Math.Abs(x - _start.X) + Math.Abs(y - _start.Y) > TapSlop:
                if (ui.Main is { Tool: ToolKind.Road or ToolKind.Demolish })
                {
                    _gesture = Gesture.Painting;
                    ui.PointerDown((int)_start.X, (int)_start.Y, UiButton.Left);
                    ui.PointerMove((int)x, (int)y);
                }
                else
                {
                    _gesture = Gesture.Panning;
                    Pan(ui, x, y);
                }

                break;
            case Gesture.Panning:
                Pan(ui, x, y);
                break;
            case Gesture.Painting or Gesture.Pressing:
                ui.PointerMove((int)x, (int)y);
                break;
            case Gesture.Pinching when _fingers.Count >= 2:
                var (cx, cy) = Centre();
                Pan(ui, cx, cy);
                var spread = Spread();
                if (_spread > 0 && spread / _spread is var factor and (> ZoomIn or < ZoomOut))
                {
                    ui.Zoom((int)cx, (int)cy, factor > 1 ? 1 : -1);
                    _spread = spread;
                }

                break;
        }
    }

    public void Up(GameUi ui, long finger, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (!_fingers.Remove(finger))
        {
            return;
        }

        switch (_gesture)
        {
            case Gesture.Waiting:
                ui.PointerDown((int)_start.X, (int)_start.Y, UiButton.Left);
                ui.PointerUp((int)_start.X, (int)_start.Y, UiButton.Left);
                break;
            case Gesture.Painting or Gesture.Pressing:
                ui.PointerUp((int)x, (int)y, UiButton.Left);
                break;
        }

        _gesture = _fingers.Count == 0 ? Gesture.None : Gesture.Spent;
    }

    /// <summary>A finger taken away by the system (another app, a gesture of the system).</summary>
    public void Cancel(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (_gesture is Gesture.Painting or Gesture.Pressing)
        {
            ui.PointerUp(-1, -1, UiButton.Left);
        }

        _fingers.Clear();
        _gesture = Gesture.None;
    }

    /// <summary>Counts the time a finger rests on the map; long enough is a hold.</summary>
    public void Update(GameUi ui, double seconds)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (_gesture != Gesture.Waiting)
        {
            return;
        }

        _held += seconds;
        if (_held >= HoldSeconds)
        {
            _gesture = Gesture.Spent;
            ui.PointerDown((int)_start.X, (int)_start.Y, UiButton.Right);
            ui.PointerUp((int)_start.X, (int)_start.Y, UiButton.Right);
        }
    }

    private void Pan(GameUi ui, double x, double y)
    {
        var dx = x - _last.X;
        var dy = y - _last.Y;
        _last = (x, y);
        ui.ScrollMap((int)x, (int)y, -dx, -dy);
    }

    private (double X, double Y) Centre()
    {
        var points = _fingers.Values.Take(2).ToArray();
        return ((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);
    }

    private double Spread()
    {
        var points = _fingers.Values.Take(2).ToArray();
        return Math.Sqrt(Math.Pow(points[0].X - points[1].X, 2) + Math.Pow(points[0].Y - points[1].Y, 2));
    }
}
