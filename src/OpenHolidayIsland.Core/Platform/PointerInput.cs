using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Platform;

/// <summary>
/// Rules for wheel, tilt wheel, touchpad and pinch. Wheel values are in notches, positive = up / right.
/// Wheel: up/down; Shift + wheel or tilt wheel: left/right; Ctrl + wheel: zoom. With
/// <see cref="UiSettings.WheelZooms"/> wheel and Ctrl + wheel change places over the map. Fractional values come
/// from a touchpad (or a smooth wheel) and move the map by pixels.
/// </summary>
public sealed class PointerInput
{
    private const double PinchIn = 1.2;
    private const double PinchOut = 0.83;

    private double _vertical;
    private double _sideways;
    private double _zoom;
    private double _pinch = 1;

    public void Wheel(GameUi ui, int x, int y, double dx, double dy, bool control, bool shift)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var zooms = control;
        if (ui.Settings.WheelZooms && !shift && !IsFraction(dx) && !IsFraction(dy) && ui.WindowAt(x, y) is Ui.Windows.MainWindow)
        {
            zooms = !control && dy != 0; // lists in other windows still scroll
        }

        if (zooms)
        {
            if (Steps(ref _zoom, dy) is var zoom and not 0)
            {
                ui.Zoom(x, y, zoom);
            }

            dy = 0;
        }
        else if (shift)
        {
            // Some systems already turn Shift + wheel into a horizontal value.
            dx = dy != 0 ? dx - dy : dx;
            dy = 0;
        }
        else if ((IsFraction(dx) || IsFraction(dy)) && ui.WindowAt(x, y) is Ui.Windows.MainWindow)
        {
            ui.ScrollMap(x, y, dx * ui.Settings.TouchpadPixels, -dy * ui.Settings.TouchpadPixels);
            return;
        }

        for (var steps = Steps(ref _sideways, dx); steps != 0; steps -= Math.Sign(steps))
        {
            ui.WheelSideways(x, y, Math.Sign(steps));
        }

        for (var steps = Steps(ref _vertical, dy); steps != 0; steps -= Math.Sign(steps))
        {
            ui.Wheel(x, y, Math.Sign(steps));
        }
    }

    public void PinchBegin() => _pinch = 1;

    /// <summary>Collects the small factors of a pinch until a whole zoom level is reached.</summary>
    public void Pinch(GameUi ui, int x, int y, double factor)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (factor <= 0)
        {
            return;
        }

        _pinch *= factor;
        if (_pinch is > PinchIn or < PinchOut)
        {
            ui.Zoom(x, y, _pinch > 1 ? 1 : -1);
            _pinch = 1;
        }
    }

    private static bool IsFraction(double value) => value != Math.Truncate(value);

    /// <summary>Adds a wheel value and takes out the whole notches; turning back drops the rest.</summary>
    private static int Steps(ref double rest, double value)
    {
        if (value == 0)
        {
            return 0;
        }

        if (Math.Sign(value) != Math.Sign(rest))
        {
            rest = 0;
        }

        rest += value;
        var whole = (int)rest;
        rest -= whole;
        return whole;
    }
}
