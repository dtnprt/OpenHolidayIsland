using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

public sealed partial class FinalWindow
{
    private const int ModernWidth = 460;

    private int ModernHeight => 246 + (Type.Wrap(_message, ModernWidth - 48).Count() * 20) + (_end is { Won: true } ? 56 : 0);

    private void PaintModern(UiCanvas canvas, GameEnd end)
    {
        ModernFrame(canvas, Ui.Assets.Text("SCHLUSS.TXT", 0, _title), close: false);
        Type.Draw(canvas, Headline, Width / 2, 44, Theme.Muted, align: TextAlign.Center);
        var y = 72;
        foreach (var line in Type.Wrap(_message, Width - 48))
        {
            Type.Draw(canvas, line, Width / 2, y, end.Won ? Theme.Good : Theme.Bad, FontFace.Strong, TextAlign.Center);
            y += 20;
        }

        y += 14;
        Fact(canvas, 24, Width - 24, y, S(0, Marker), Ui.Money(end.Worth));
        y += 26;
        Fact(canvas, 24, Width - 24, y, S(2, "Im letzten Jahr kamen").TrimEnd(), $"{GameUi.Number(end.Guests)} {S(3, "Urlauber.").TrimEnd('.')}");
        y += 26;
        if (end.Won)
        {
            Fact(canvas, 24, Width - 24, y, S(4, "Endabrechnung"), $"{end.Points} / 100", Theme.Warn);
            y += 26;
            if (end.Entered)
            {
                Type.Draw(canvas, EnteredLine, Width / 2, y, Theme.Muted, FontFace.Small, TextAlign.Center);
            }
        }

        ModernButton(canvas, new UiRect((Width / 2) - 110, Height - 86, 220, 28), "Statistik und Gegner …", () => Ui.Open(() => new StatisticsWindow(Ui)), flat: true);
        var buttons = Buttons;
        var each = (Width - 48 - ((buttons.Length - 1) * 8)) / buttons.Length;
        for (var i = 0; i < buttons.Length; i++)
        {
            ModernButton(canvas, new UiRect(24 + (i * (each + 8)), Height - 48, each, 32), buttons[i].Label, buttons[i].Click, tint: i == 1 ? Theme.Accent : null);
        }
    }
}
