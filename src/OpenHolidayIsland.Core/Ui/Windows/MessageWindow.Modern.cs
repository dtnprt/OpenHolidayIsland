using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

public sealed partial class MessageWindow
{
    private const int ModernWidth = 400;

    private int ModernHeight => 100 + (Math.Max(1, Type.Wrap(_text, ModernWidth - 32).Count()) * 20);

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, _title);
        var y = 46;
        foreach (var line in Type.Wrap(_text, Width - 32))
        {
            Type.Draw(canvas, line, Width / 2, y, Theme.Text, align: TextAlign.Center);
            y += 20;
        }

        ModernButton(canvas, new UiRect((Width - 120) / 2, Height - 44, 120, 30), "OK", Close, tint: Theme.Accent);
    }
}
