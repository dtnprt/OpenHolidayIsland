namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The compass of the original interface (KOMP.BMP): the corner between the scroll bars opens and closes it, its four
/// buttons choose the view directly. The button of the current view shows the face with open eyes.
/// </summary>
public sealed class CompassWindow : UiWindow
{
    // Buttons of the views 0..3 (south, west, north, east) from the window's upper left corner, 20 x 20 (the pictures
    // and KOMP.BMP carry white padding columns that the original does not show).
    private static readonly (int X, int Y, string Image)[] Buttons =
    [
        (20, 53, "KOMPSU"), (3, 36, "KOMPWE"), (20, 19, "KOMPNO"), (37, 36, "KOMPOS"),
    ];

    public CompassWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 60;

    public override int Height => 76;

    protected override void OnPaint(UiCanvas canvas)
    {
        canvas.DrawPart(Ui.Assets.Image("KOMP"), 0, 0, Width, Height, 0, 0);
        AddRegion(new UiRect(16, 0, Width - 16, 16), drag: Ui.StartWindowDrag(this), sound: null);
        var box = new UiRect(0, 0, 16, 16);
        AddRegion(box, Close);
        if (IsDown(box))
        {
            canvas.Draw(Ui.Assets.Image("CLOSEPRE"), 0, 0);
        }

        if (Ui.Main is not { } main)
        {
            return;
        }

        for (var view = 0; view < Buttons.Length; view++)
        {
            var (x, y, image) = Buttons[view];
            var rect = new UiRect(x, y, 20, 20);
            var current = view == main.Rotation;
            canvas.DrawPart(Ui.Assets.Image(current || IsDown(rect) ? image + "PR" : image), 0, 0, 20, 20, x, y);
            if (!current)
            {
                var target = view;
                AddRegion(rect, () => main.Rotate(target - main.Rotation));
            }
        }
    }
}
