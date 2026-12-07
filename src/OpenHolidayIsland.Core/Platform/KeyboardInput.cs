using OpenHolidayIsland.Core.Ui;

namespace OpenHolidayIsland.Core.Platform;

/// <summary>Keys of the host keyboard the game reacts to (by their label in the active layout).</summary>
public enum HostKey
{
    Left,
    Right,
    Up,
    Down,
    Shift,
    Space,
    Escape,
    Enter,
    Backspace,
    Digit0,
    Digit1,
    Digit2,
    Digit3,
    Digit4,
    Plus,
    Minus,
    F5,
    F11,
    F12,
    A,
    B,
    D,
    E,
    F,
    G,
    I,
    L,
    M,
    N,
    O,
    P,
    Q,
    R,
    S,
    W,
    X,
    Z,
}

/// <summary>
/// Maps the host keyboard to <see cref="GameUi"/>. While no game runs a name can be typed, so letters,
/// digits and space are text then; otherwise they are shortcuts (WASD scrolls).
/// </summary>
public sealed class KeyboardInput
{
    private readonly Dictionary<HostKey, UiKey> _held = [];

    /// <summary>True while the frontend should deliver typed text.</summary>
    public static bool IsTyping(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        return ui.State is null || ui.WantsText;
    }

    public static UiKey? Map(HostKey key, bool typing) => key switch
    {
        HostKey.Left => UiKey.Left,
        HostKey.Right => UiKey.Right,
        HostKey.Up => UiKey.Up,
        HostKey.Down => UiKey.Down,
        HostKey.Shift => UiKey.Shift,
        HostKey.Escape => UiKey.Escape,
        HostKey.Enter => UiKey.Enter,
        HostKey.Backspace => UiKey.Backspace,
        HostKey.F5 => UiKey.Save,
        HostKey.F12 => UiKey.Debug,
        _ when typing => null,
        HostKey.A => UiKey.Left,
        HostKey.D => UiKey.Right,
        HostKey.W => UiKey.Up,
        HostKey.S => UiKey.Down,
        HostKey.Space => UiKey.Space,
        HostKey.Digit1 => UiKey.Speed1,
        HostKey.Digit2 => UiKey.Speed2,
        HostKey.Digit3 => UiKey.Speed3,
        HostKey.Digit4 => UiKey.FastForward,
        HostKey.F => UiKey.Finance,
        HostKey.M => UiKey.Overview,
        HostKey.G => UiKey.Buildings,
        HostKey.B => UiKey.BuildMenu,
        HostKey.O => UiKey.Options,
        HostKey.R => UiKey.Road,
        HostKey.X => UiKey.Demolish,
        HostKey.I => UiKey.Info,
        HostKey.L => UiKey.Layer,
        HostKey.P => UiKey.Problems,
        HostKey.N => UiKey.Minimap,
        HostKey.Z => UiKey.Undo,
        HostKey.Plus => UiKey.ZoomIn,
        HostKey.Minus => UiKey.ZoomOut,
        HostKey.Digit0 => UiKey.ZoomReset,
        HostKey.Q => UiKey.RotateLeft,
        HostKey.E => UiKey.RotateRight,
        _ => null,
    };

    public void Down(GameUi ui, HostKey key, bool repeat)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (repeat && key != HostKey.Backspace)
        {
            return;
        }

        if (key == HostKey.F11)
        {
            ui.ToggleFullscreen(); // belongs to the window, not to the game: no UiKey
            return;
        }

        if (Map(key, IsTyping(ui)) is { } mapped)
        {
            _held[key] = mapped;
            ui.KeyDown(mapped);
        }
    }

    /// <summary>Releases what the key pressed, even if the typing state changed in between.</summary>
    public void Up(GameUi ui, HostKey key)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (_held.Remove(key, out var mapped))
        {
            ui.KeyUp(mapped);
        }
    }

    /// <summary>For a lost keyboard focus: the release events will not arrive.</summary>
    public void ReleaseAll(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        foreach (var mapped in _held.Values)
        {
            ui.KeyUp(mapped);
        }

        _held.Clear();
    }

    /// <summary>Typed text; the original font only knows Windows-1252 / Latin-1 characters.</summary>
    public static void Text(GameUi ui, string text)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(text);
        foreach (var character in text)
        {
            if (!IsTyping(ui))
            {
                return;
            }

            if (character is >= ' ' and < (char)256)
            {
                ui.Character(character);
            }
        }
    }
}
