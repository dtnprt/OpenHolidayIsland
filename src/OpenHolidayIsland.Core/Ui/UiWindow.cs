namespace OpenHolidayIsland.Core.Ui;

public enum UiButton
{
    Left,
    Right,
    Middle,
}

public enum UiKey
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
    Speed1,
    Speed2,
    Speed3,
    FastForward,
    Save,
    ZoomIn,
    ZoomOut,
    ZoomReset,
    RotateLeft,
    RotateRight,
    Finance,
    Overview,
    Buildings,
    BuildMenu,
    Options,
    Road,
    Demolish,
    Info,
    Debug,
    Layer,
    Problems,
    Minimap,
    Undo,
}

/// <summary>A clickable area of a window, rebuilt on every paint.</summary>
public sealed class UiRegion
{
    public required UiRect Rect { get; init; }

    /// <summary>Invoked when the left button is released inside the pressed region.</summary>
    public Action? Click { get; init; }

    /// <summary>Invoked on press and while dragging, with window coordinates.</summary>
    public Action<int, int>? Drag { get; init; }

    /// <summary>Repeats <see cref="Click"/> while the button is held (scroll arrows, +/-).</summary>
    public bool Repeat { get; init; }

    /// <summary>Text of the yellow button help strip.</summary>
    public string? Help { get; init; }

    public string? Sound { get; init; } = "CLICLA8B";
}

/// <summary>Base class of all windows of the original-style desktop.</summary>
public abstract partial class UiWindow
{
    private readonly List<UiRegion> _regions = [];

    protected UiWindow(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        Ui = ui;
    }

    protected GameUi Ui { get; }

    public int X { get; set; }

    public int Y { get; set; }

    public abstract int Width { get; }

    public abstract int Height { get; }

    /// <summary>A modal window takes all input until it is closed.</summary>
    public virtual bool Modal => false;

    /// <summary>A floating window that casts a shadow in the modern interface.</summary>
    public virtual bool Floating => true;

    /// <summary>The window paints the whole screen opaquely: whatever lies below need not be painted.</summary>
    public virtual bool CoversScreen => false;

    /// <summary>True while the window takes typed text, so that letters are no shortcuts.</summary>
    public virtual bool WantsText => false;

    /// <summary>True while the window is drawn in the modern look instead of the original skin.</summary>
    protected bool Modern => Ui.Settings.Modern;

    /// <summary>The window has been placed once (keeps the position when reopened).</summary>
    public bool Placed { get; set; }

    public UiRect Bounds => new(X, Y, Width, Height);

    public IReadOnlyList<UiRegion> Regions => _regions;

    public void Paint(UiCanvas canvas)
    {
        _regions.Clear();
        OnPaint(canvas.Sub(X, Y, Width, Height));
    }

    /// <summary>The topmost region containing the window coordinates.</summary>
    public UiRegion? RegionAt(int x, int y)
    {
        for (var i = _regions.Count - 1; i >= 0; i--)
        {
            if (_regions[i].Rect.Contains(x, y))
            {
                return _regions[i];
            }
        }

        return null;
    }

    /// <summary>Called once per frame for open windows.</summary>
    public virtual void Update(double seconds)
    {
    }

    public virtual void Wheel(int x, int y, int delta)
    {
    }

    /// <summary>Sideways scrolling (tilt wheel, touchpad, Shift + wheel); positive = to the right.</summary>
    public virtual void ScrollSideways(int delta)
    {
    }

    /// <summary>Returns true if the key was consumed.</summary>
    public virtual bool Key(UiKey key) => false;

    /// <summary>Text input for edit fields; returns true if consumed.</summary>
    public virtual bool Character(char character) => false;

    public virtual void Close() => Ui.Close(this);

    protected abstract void OnPaint(UiCanvas canvas);

    protected UiRegion AddRegion(UiRect rect, Action? click = null, string? help = null, bool repeat = false, Action<int, int>? drag = null, string? sound = "CLICLA8B")
    {
        var region = new UiRegion { Rect = rect, Click = click, Help = help, Repeat = repeat, Drag = drag, Sound = sound };
        _regions.Add(region);
        return region;
    }

    /// <summary>True while the mouse button is held on the region with this rectangle.</summary>
    protected bool IsDown(UiRect rect) => Ui.IsPressed(this, rect);

    /// <summary>
    /// A button that is already part of the window bitmap: registers the region and draws the pressed
    /// graphic while it is held down.
    /// </summary>
    protected void Button(UiCanvas canvas, UiRect rect, Action click, string? pressedImage = null, int sourceX = 0, string? label = null, bool repeat = false, string? help = null)
    {
        AddRegion(rect, click, help, repeat);
        var down = IsDown(rect);
        if (down && pressedImage is not null)
        {
            canvas.DrawPart(Ui.Assets.Image(pressedImage), sourceX, 0, rect.Width, rect.Height, rect.X, rect.Y);
        }

        if (label is not null)
        {
            var shift = down ? 1 : 0;
            Ui.Font.DrawCentered(canvas, label, rect.X + shift, rect.Right - 1 + shift, rect.Y + ((rect.Height - LegacyFont.LineHeight + 1) / 2) + shift);
        }
    }

    /// <summary>Title text, close box and drag area of a floating window.</summary>
    protected void TitleBar(UiCanvas canvas, string title, FontColor color = FontColor.Yellow, int right = -1, Action? close = null)
    {
        var width = right < 0 ? Width : right;
        Ui.Font.DrawCentered(canvas, title, 16, width - 16, 1, color);
        AddRegion(new UiRect(16, 0, width - 16, 16), drag: Ui.StartWindowDrag(this), sound: null);
        var box = new UiRect(0, 0, 16, 16);
        AddRegion(box, close ?? Close);
        if (IsDown(box))
        {
            canvas.Draw(Ui.Assets.Image("CLOSEPRE"), 0, 0);
        }
    }
}
