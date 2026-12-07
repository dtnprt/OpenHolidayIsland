using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The credits of the original (TCreditform, 1030:3C42): CREDITS.BMP of 640 x 480 with its own title bar and close box,
/// a button of 144 x 22 at 248, 452 (STKN.BMP, STKNPR.BMP) with "Schließen" (entry 13 of SONSTIGE.TXT). The original
/// opens it from the options and hides them meanwhile (1030:3E6F shows them again).
/// </summary>
public sealed class CreditsWindow : UiWindow
{
    private const int PictureWidth = 640;
    private const int PictureHeight = 480;
    private const int TitleHeight = 16;

    public CreditsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? PictureWidth + 16 : PictureWidth;

    public override int Height => Modern ? PictureHeight - TitleHeight + 100 : PictureHeight;

    public override bool Modal => true;

    private string CloseLabel => Ui.Assets.TextAfter("SONSTIGE.TXT", "_TXTSchliessen_", 1, "Schließen");

    public override bool Key(UiKey key)
    {
        if (key is UiKey.Enter or UiKey.Escape or UiKey.Space)
        {
            Close();
        }

        return true;
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        var picture = Ui.Assets.Image("CREDITS");
        if (Modern)
        {
            ModernFrame(canvas, "Mitwirkende");
            canvas.DrawPart(picture, 0, TitleHeight, PictureWidth, PictureHeight - TitleHeight, 8, 40);
            Type.Draw(canvas, "Die Mitwirkenden des Originals von 1996", 16, Height - 40, Theme.Muted, FontFace.Small);
            ModernButton(canvas, new UiRect(Width - 146, Height - 46, 130, 32), CloseLabel, Close, tint: Theme.Accent);
            return;
        }

        canvas.DrawPart(picture, 0, 0, PictureWidth, PictureHeight, 0, 0);
        AddRegion(new UiRect(TitleHeight, 0, Width - TitleHeight, TitleHeight), drag: Ui.StartWindowDrag(this), sound: null);
        var box = new UiRect(0, 0, TitleHeight, TitleHeight);
        AddRegion(box, Close);
        if (IsDown(box))
        {
            canvas.Draw(Ui.Assets.Image("CLOSEPRE"), 0, 0);
        }

        var button = new UiRect(248, 452, 144, 22);
        canvas.DrawPart(Ui.Assets.Image("STKN"), 0, 0, button.Width, button.Height, button.X, button.Y);
        Button(canvas, button, Close, "STKNPR", label: CloseLabel);
    }
}
