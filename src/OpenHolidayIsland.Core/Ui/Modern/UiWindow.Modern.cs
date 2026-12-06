using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Building blocks of the modern interface (not in the original): frosted panels, flat buttons, switches,
/// sliders and bars. Windows choose between this and the original skin by <see cref="UiSettings.Modern"/>.
/// </summary>
public abstract partial class UiWindow
{
    protected static ModernFont Type => ModernFont.Shared;

    private protected bool IsHover(UiRect rect) =>
        Ui.WindowAt(Ui.MouseX, Ui.MouseY) == this && rect.Contains(Ui.MouseX - X, Ui.MouseY - Y);

    /// <summary>A floating panel: blurred and tinted backdrop with a thin light edge.</summary>
    private protected void Glass(UiCanvas canvas, UiRect rect, int radius = Theme.Radius, double? opacity = null)
    {
        canvas.Frost(rect, radius, Theme.Panel, (int)Math.Round((opacity ?? Ui.Settings.WindowOpacity) * 255));
        canvas.Outline(rect, radius, Theme.White, 38);
    }

    /// <summary>Panel, title, close button and drag area of a floating modern window.</summary>
    private protected void ModernFrame(UiCanvas canvas, string title, bool close = true)
    {
        Glass(canvas, new UiRect(0, 0, Width, Height));
        Type.Draw(canvas, title, 14, 7, Theme.Text, FontFace.Strong);
        canvas.Round(new UiRect(12, Theme.HeaderHeight - 1, Width - 24, 1), 0, Theme.White, 26);
        AddRegion(new UiRect(0, 0, Width, Theme.HeaderHeight), drag: Ui.StartWindowDrag(this), sound: null);
        if (close)
        {
            var rect = new UiRect(Width - 30, 6, 22, 22);
            ModernButton(canvas, rect, string.Empty, Close, flat: true);
            var color = IsHover(rect) ? Theme.White : Theme.Muted;
            Cross(canvas, rect.X + 11, rect.Y + 11, 4, color);
        }
    }

    private protected static void Cross(UiCanvas canvas, int x, int y, int size, UiColor color)
    {
        for (var i = -size; i <= size; i++)
        {
            canvas.Round(new UiRect(x + i - 1, y + i - 1, 2, 2), 1, color);
            canvas.Round(new UiRect(x + i - 1, y - i - 1, 2, 2), 1, color);
        }
    }

    /// <summary>A flat button; <paramref name="active"/> fills it with the accent colour.</summary>
    private protected void ModernButton(
        UiCanvas canvas,
        UiRect rect,
        string label,
        Action click,
        bool active = false,
        bool enabled = true,
        bool flat = false,
        bool repeat = false,
        string? help = null,
        UiColor? tint = null)
    {
        AddRegion(rect, enabled ? click : null, help, repeat, sound: enabled ? "CLICLA8B" : null);
        var hover = enabled && IsHover(rect);
        var down = enabled && IsDown(rect);
        if (active || tint is not null)
        {
            canvas.Round(rect, Theme.SmallRadius, tint ?? Theme.Accent, down ? 255 : hover ? 235 : 205);
        }
        else if (!flat || hover || down)
        {
            canvas.Round(rect, Theme.SmallRadius, Theme.White, down ? 62 : hover ? 46 : enabled ? 24 : 10);
        }

        if (label.Length > 0)
        {
            var face = rect.Height >= 24 ? FontFace.Body : FontFace.Small;
            Type.Draw(
                canvas,
                label,
                rect.X + (rect.Width / 2),
                rect.Y + ((rect.Height - Type.LineHeight(face)) / 2),
                enabled ? Theme.White : Theme.Muted,
                face,
                TextAlign.Center,
                enabled ? 255 : 150);
        }
    }

    /// <summary>An on/off switch with its label to the right.</summary>
    private protected void Switch(UiCanvas canvas, int x, int y, string label, bool on, Action click, int width = 200)
    {
        var rect = new UiRect(x, y, width, 22);
        AddRegion(rect, click);
        var track = new UiRect(x, y + 3, 30, 16);
        canvas.Round(track, 8, on ? Theme.Accent : Theme.White, on ? 235 : IsHover(rect) ? 60 : 40);
        canvas.Round(new UiRect(on ? track.Right - 14 : track.X + 2, track.Y + 2, 12, 12), 6, Theme.White);
        Type.Draw(canvas, label, x + 40, y + 2, Theme.Text);
    }

    /// <summary>A horizontal slider for a value 0..1.</summary>
    private protected void ModernSlider(UiCanvas canvas, UiRect rect, double value, Action<double> set)
    {
        value = Math.Clamp(value, 0, 1);
        var middle = rect.Y + (rect.Height / 2);
        var track = new UiRect(rect.X + 7, middle - 2, rect.Width - 14, 4);
        canvas.Round(track, 2, Theme.White, 40);
        canvas.Round(track with { Width = (int)(track.Width * value) }, 2, Theme.Accent);
        var knob = track.X + (int)(track.Width * value);
        canvas.Round(new UiRect(knob - 7, middle - 7, 14, 14), 7, Theme.White);
        AddRegion(rect, drag: (x, _) => set(Math.Clamp((x - track.X) / (double)track.Width, 0, 1)), sound: null);
    }

    /// <summary>Minus button, value, plus button.</summary>
    private protected void ModernStepper(UiCanvas canvas, UiRect rect, string value, Action<int> change, bool enabled = true)
    {
        var minus = new UiRect(rect.X, rect.Y, rect.Height, rect.Height);
        var plus = new UiRect(rect.Right - rect.Height, rect.Y, rect.Height, rect.Height);
        ModernButton(canvas, minus, "−", () => change(-1), enabled: enabled, repeat: true);
        ModernButton(canvas, plus, "+", () => change(1), enabled: enabled, repeat: true);
        canvas.Round(new UiRect(minus.Right + 3, rect.Y, rect.Width - (2 * rect.Height) - 6, rect.Height), Theme.SmallRadius, Theme.White, 10);
        Type.Draw(canvas, value, rect.X + (rect.Width / 2), rect.Y + ((rect.Height - Type.LineHeight(FontFace.Body)) / 2), Theme.Text, align: TextAlign.Center);
    }

    private protected static void Meter(UiCanvas canvas, UiRect rect, int percent, UiColor color)
    {
        canvas.Round(rect, rect.Height / 2, Theme.White, 34);
        var width = rect.Width * Math.Clamp(percent, 0, 100) / 100;
        if (width > 0)
        {
            canvas.Round(rect with { Width = Math.Max(rect.Height, width) }, rect.Height / 2, color);
        }
    }

    private const int FactGap = 6;

    /// <summary>A muted caption on the left and its value right-aligned at <paramref name="right"/>.</summary>
    private protected static void Fact(UiCanvas canvas, int x, int right, int y, string label, string value, UiColor? color = null)
    {
        // A label that would run into its value is set smaller and cut off if need be.
        var room = right - x - Type.Measure(value) - FactGap;
        var face = Type.Measure(label) <= room ? FontFace.Body : FontFace.Small;
        Type.Draw(canvas, Type.Fit(label, room, face), x, face == FontFace.Body ? y : y + 1, Theme.Muted, face);
        Type.Draw(canvas, value, right, y, color ?? Theme.Text, align: TextAlign.Right);
    }
}
