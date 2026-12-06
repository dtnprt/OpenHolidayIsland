using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Platform;

/// <summary>Buttons of a game controller (by position, as SDL names them: A is the lower one).</summary>
public enum PadButton
{
    A,
    B,
    X,
    Y,
    LeftShoulder,
    RightShoulder,
    Start,
    Back,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
}

/// <summary>
/// Plays the game with a controller (not in the original): the left stick moves the pointer, A clicks, B closes
/// or cancels, the right stick scrolls the map, the cross jumps between the buttons of an open window (or
/// scrolls the map when none is open), X opens the build menu, Y the demolition tool, the shoulders zoom,
/// Start the options and Back the overview. Everything goes through the same <see cref="GameUi"/> calls as
/// mouse and keyboard, so every window works without further changes.
/// </summary>
public sealed class GamepadInput
{
    public const double Deadzone = 0.22;
    public const double PointerSpeed = 560; // screen pixels per second at full tilt
    public const double ScrollThreshold = 0.45;

    private readonly HashSet<UiKey> _held = [];
    private double _x;
    private double _y;
    private bool _aDown;

    /// <summary>The pointer moves with the stick; true after a stick was used.</summary>
    public bool Active { get; private set; }

    public void Press(GameUi ui, PadButton button)
    {
        ArgumentNullException.ThrowIfNull(ui);
        Active = true;
        switch (button)
        {
            case PadButton.A:
                if (!_aDown)
                {
                    _aDown = true;
                    ui.PointerDown(ui.MouseX, ui.MouseY, UiButton.Left);
                }

                break;
            case PadButton.B:
                Tap(ui, UiKey.Escape);
                break;
            case PadButton.X:
                Tap(ui, UiKey.BuildMenu);
                break;
            case PadButton.Y:
                Tap(ui, UiKey.Demolish);
                break;
            case PadButton.LeftShoulder:
                Tap(ui, UiKey.ZoomOut);
                break;
            case PadButton.RightShoulder:
                Tap(ui, UiKey.ZoomIn);
                break;
            case PadButton.Start:
                Tap(ui, UiKey.Options);
                break;
            case PadButton.Back:
                Tap(ui, UiKey.Overview);
                break;
            case PadButton.DPadUp:
                Direction(ui, 0, -1, UiKey.Up);
                break;
            case PadButton.DPadDown:
                Direction(ui, 0, 1, UiKey.Down);
                break;
            case PadButton.DPadLeft:
                Direction(ui, -1, 0, UiKey.Left);
                break;
            case PadButton.DPadRight:
                Direction(ui, 1, 0, UiKey.Right);
                break;
        }
    }

    public void Release(GameUi ui, PadButton button)
    {
        ArgumentNullException.ThrowIfNull(ui);
        switch (button)
        {
            case PadButton.A:
                if (_aDown)
                {
                    _aDown = false;
                    ui.PointerUp(ui.MouseX, ui.MouseY, UiButton.Left);
                }

                break;
            case PadButton.DPadUp:
                Let(ui, UiKey.Up);
                break;
            case PadButton.DPadDown:
                Let(ui, UiKey.Down);
                break;
            case PadButton.DPadLeft:
                Let(ui, UiKey.Left);
                break;
            case PadButton.DPadRight:
                Let(ui, UiKey.Right);
                break;
        }
    }

    /// <summary>Called once per frame with the sticks (-1..1, down and right positive).</summary>
    public void Update(GameUi ui, double seconds, double leftX, double leftY, double rightX, double rightY)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var (sx, sy) = (Curve(leftX), Curve(leftY));
        if (sx != 0 || sy != 0)
        {
            Active = true;
            if (Math.Abs(ui.MouseX - _x) > 1.5 || Math.Abs(ui.MouseY - _y) > 1.5)
            {
                (_x, _y) = (ui.MouseX, ui.MouseY); // somebody else moved the pointer
            }

            _x = Math.Clamp(_x + (sx * PointerSpeed * seconds), 0, Math.Max(0, ui.Width - 1));
            _y = Math.Clamp(_y + (sy * PointerSpeed * seconds), 0, Math.Max(0, ui.Height - 1));
            ui.PointerMove((int)_x, (int)_y);
        }

        Hold(ui, UiKey.Left, rightX < -ScrollThreshold);
        Hold(ui, UiKey.Right, rightX > ScrollThreshold);
        Hold(ui, UiKey.Up, rightY < -ScrollThreshold);
        Hold(ui, UiKey.Down, rightY > ScrollThreshold);
    }

    /// <summary>Releases everything that is held (controller removed, window lost the focus).</summary>
    public void ReleaseAll(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        foreach (var key in _held.ToList())
        {
            Let(ui, key);
        }

        if (_aDown)
        {
            _aDown = false;
            ui.PointerUp(ui.MouseX, ui.MouseY, UiButton.Left);
        }
    }

    private static double Curve(double value)
    {
        var magnitude = Math.Abs(value);
        if (magnitude < Deadzone)
        {
            return 0;
        }

        var scaled = (magnitude - Deadzone) / (1 - Deadzone);
        return Math.Sign(value) * scaled * scaled;
    }

    private static void Tap(GameUi ui, UiKey key)
    {
        ui.KeyDown(key);
        ui.KeyUp(key);
    }

    private void Direction(GameUi ui, int dx, int dy, UiKey key)
    {
        if (!ui.FocusStep(dx, dy))
        {
            Hold(ui, key, true);
        }
    }

    private void Hold(GameUi ui, UiKey key, bool down)
    {
        if (down && _held.Add(key))
        {
            ui.KeyDown(key);
        }
        else if (!down)
        {
            Let(ui, key);
        }
    }

    private void Let(GameUi ui, UiKey key)
    {
        if (_held.Remove(key))
        {
            ui.KeyUp(key);
        }
    }
}
