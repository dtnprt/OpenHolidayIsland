using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The main screen for fingers (not in the original; <see cref="GameUi.TouchMode"/>): figures and clock at the top,
/// the windows in a column at the left, tools, turning and a large build button in a column at the right. Building
/// takes two steps: a tap puts the building down as a preview, a button under the finger builds it, so a single tap
/// never costs money.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>Size of a button for a finger, in units of the game screen.</summary>
    internal const int TouchTile = 40;

    private const int TouchGap = 4;
    private const int TouchColumn = TouchTile + 12;

    // Buttons of the original tool bar (and the building list, -2) in the window column.
    private static readonly (int Button, string Help)[] TouchWindows =
        [(0, "Datei"), (2, "Optionen"), (3, "Nachrichten"), (4, "Finanzen"), (-2, "Gebäudeübersicht"), (5, "Übersichtskarte"), (21, "Sabotage")];

    // Tools in the right column, from the top.
    private static readonly int[] TouchTools = [22, 16, 8, 6, 7];

    /// <summary>Where a tapped building waits to be built (touch only).</summary>
    private (int Row, int Col)? _pending;

    /// <summary>Where a tapped building waits to be built, in touch mode.</summary>
    public (int Row, int Col)? PendingBuild => _pending;

    /// <summary>The button that builds the waiting building, on the screen; null while there is none.</summary>
    public UiRect? PendingBuildButton { get; private set; }

    /// <summary>The part of the screen between the columns and below the figures.</summary>
    private static UiRect TouchFreeArea(GameUi ui) =>
        new(8 + TouchColumn + 4, 62, ui.Width - (2 * (8 + TouchColumn + 4)), ui.Height - 62 - 8);

    /// <summary>The cell the tool acts on: the waiting building, else the cell under the pointer.
    /// In touch mode no pointer hovers: a building shows only where it was put down.</summary>
    private (int Row, int Col)? CursorCell() =>
        Ui.TouchMode && Modern && Tool == ToolKind.Build ? _pending : HoverCell();

    /// <summary>In touch mode a tap with a building only puts it down; false if it is to be built at once.</summary>
    private bool HoldBack((int Row, int Col) cell)
    {
        if (!Ui.TouchMode || !Modern || Tool != ToolKind.Build || BuildType < 0)
        {
            return false;
        }

        _pending = cell;
        Ui.Invalidate();
        return true;
    }

    private void BuildPending()
    {
        if (_pending is not { } cell)
        {
            return;
        }

        Ui.BeginUndoStep();
        try
        {
            Apply(cell.Row, cell.Col);
        }
        finally
        {
            Ui.EndUndoStep();
        }

        _pending = null;
    }

    private void PaintTouch(UiCanvas canvas)
    {
        var clockLeft = PaintClock(canvas);
        PaintFigures(canvas, clockLeft - 10);
        _icons ??= new ButtonIcons(Ui.Assets);

        // windows at the left
        var left = new UiRect(8, 0, TouchColumn, 12 + (TouchWindows.Length * (TouchTile + TouchGap)) - TouchGap);
        left = left with { Y = Math.Max(62, Height - 8 - left.Height) }; // within reach of the thumb
        Hud(canvas, left);
        for (var i = 0; i < TouchWindows.Length; i++)
        {
            var (button, help) = TouchWindows[i];
            var rect = new UiRect(left.X + 6, left.Y + 6 + (i * (TouchTile + TouchGap)), TouchTile, TouchTile);
            if (button == -2)
            {
                IconTile(canvas, rect, () => Ui.Toggle(() => new BuildingsWindow(Ui)), Ui.IsOpen<BuildingsWindow>(), help);
                for (var line = 0; line < 3; line++)
                {
                    canvas.Round(new UiRect(rect.X + 11, rect.Y + 13 + (line * 6), 3, 3), 1, Theme.Accent);
                    canvas.Round(new UiRect(rect.X + 17, rect.Y + 13 + (line * 6), 13, 3), 1, Theme.Panel);
                }
            }
            else
            {
                ToolTile(canvas, rect, button, help);
            }
        }

        // turning, tools and the build button at the right, from the bottom up
        var right = new UiRect(Width - 8 - TouchColumn, 0, TouchColumn, 6 + (9 * (TouchTile + TouchGap)) + 12 + TouchTile + 6);
        right = right with { Y = Math.Max(62, Height - 8 - right.Height) };
        Hud(canvas, right);
        var y = right.Y + 6;
        foreach (var (steps, help) in new[] { (1, "Vergrößern"), (-1, "Verkleinern") })
        {
            var rect = new UiRect(right.X + 6, y, TouchTile, TouchTile);
            ModernButton(canvas, rect, string.Empty, () => ZoomBy(steps), flat: true, help: help);
            canvas.Round(new UiRect(rect.X + 12, rect.Y + 18, 16, 4), 1, Theme.White);
            if (steps > 0)
            {
                canvas.Round(new UiRect(rect.X + 18, rect.Y + 12, 4, 16), 1, Theme.White);
            }

            y += TouchTile + TouchGap;
        }

        y += 4;
        foreach (var (quarters, help) in new[] { (-1, "Karte links herum drehen"), (1, "Karte rechts herum drehen") })
        {
            var rect = new UiRect(right.X + 6, y, TouchTile, TouchTile);
            ModernButton(canvas, rect, string.Empty, () => Rotate(quarters), flat: true, help: help);
            canvas.DrawSharp(RotateIcon(canvas.ToPixels(IconSize), clockwise: quarters > 0), rect.X + ((rect.Width - IconSize) / 2), rect.Y + ((rect.Height - IconSize) / 2));
            y += TouchTile + TouchGap;
        }

        y += 4;
        foreach (var button in TouchTools)
        {
            ToolTile(canvas, new UiRect(right.X + 6, y, TouchTile, TouchTile), button, Ui.Assets.TextAfter("SONSTIGE.TXT", "___ButtontoTextHilfetexte____", button + 1));
            y += TouchTile + TouchGap;
        }

        y += 4;
        var build = new UiRect(right.X + 4, y, TouchColumn - 8, TouchTile);
        ModernButton(canvas, build, string.Empty, () => Ui.Toggle(() => new BuildWindow(Ui)), Ui.IsOpen<BuildWindow>(), help: "Baumenü", tint: Theme.Accent);
        canvas.Draw(_icons.Get(ButtonOffsets[9]), build.X + ((build.Width - ButtonIcons.Width) / 2), build.Y + 1);
        Type.Draw(canvas, "Bauen", build.X + (build.Width / 2), build.Bottom - 14, Theme.White, FontFace.Small, TextAlign.Center);
    }

    private void ToolTile(UiCanvas canvas, UiRect rect, int button, string help)
    {
        IconTile(canvas, rect, () => ToolbarClicked(button), IsActive(button), help);
        canvas.Draw(_icons!.Get(ButtonOffsets[button]), rect.X + ((rect.Width - ButtonIcons.Width) / 2), rect.Y + ((rect.Height - ButtonIcons.Height) / 2));
    }

    /// <summary>Above a building put down by a tap: cancel, and build with its price (or why it cannot go there).</summary>
    private void PaintPendingBuild(UiCanvas canvas)
    {
        PendingBuildButton = null;
        if (!Ui.TouchMode || Tool != ToolKind.Build || BuildType < 0 || _pending is not { } cell)
        {
            return;
        }

        var target = _state.ResolveOrientation(BuildType, cell.Row, cell.Col, Anchor);
        var info = _state.Rules.Get(target.Type)!;
        var (vx, vy) = ViewOrigin;
        if (Footprint(vx, vy, target.Row, target.Col, info.Rows, info.Cols) is not { } corners)
        {
            return;
        }

        var ok = target.Result == BuildResult.Ok;
        var label = ok ? $"Bauen · {Ui.Money(info.Price)}" : Ui.ErrorText(target.Result, IsWater(cell.Row, cell.Col));
        var width = TouchTile + 6 + Math.Max(120, Type.Measure(label, FontFace.Strong) + 28) + 12;
        var free = FreeArea(Ui);
        var top = corners.Min(c => c.Y) + MapArea.Y;
        var centre = (corners.Min(c => c.X) + corners.Max(c => c.X)) / 2 + MapArea.X;
        var panel = new UiRect(
            Math.Clamp(centre - (width / 2), free.X, Math.Max(free.X, free.Right - width)),
            Math.Clamp(top - TouchTile - 12 - 40, free.Y, Math.Max(free.Y, free.Bottom - TouchTile - 12)),
            width,
            TouchTile + 12);
        Hud(canvas, panel);
        var cancel = new UiRect(panel.X + 6, panel.Y + 6, TouchTile, TouchTile);
        ModernButton(canvas, cancel, string.Empty, () => _pending = null, flat: true, help: "Nicht bauen");
        Cross(canvas, cancel.X + (cancel.Width / 2), cancel.Y + (cancel.Height / 2), 6, Theme.Text);
        var go = new UiRect(cancel.Right + 6, panel.Y + 6, panel.Right - cancel.Right - 12, TouchTile);
        if (ok)
        {
            ModernButton(canvas, go, label, BuildPending, tint: Theme.Good);
            PendingBuildButton = go with { X = go.X + X, Y = go.Y + Y };
        }
        else
        {
            Type.Draw(canvas, label, go.X + (go.Width / 2), go.Y + 10, Theme.Bad, FontFace.Strong, TextAlign.Center);
        }
    }
}
