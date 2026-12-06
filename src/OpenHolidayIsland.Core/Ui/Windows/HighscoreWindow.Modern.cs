using OpenHolidayIsland.Core.Data;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

public sealed partial class HighscoreWindow
{
    private const int ModernWidth = 640;
    private const int ModernHeight = 500;

    private void PaintModern(UiCanvas canvas)
    {
        ModernFrame(canvas, T(0, "HIGH-SCORES"));
        var x = 20;
        var y = 46;
        foreach (var goal in Goals)
        {
            var width = Type.Measure(GoalName(goal), FontFace.Small) + 22;
            if (x + width > Width - 20)
            {
                x = 20;
                y += 30;
            }

            ModernButton(canvas, new UiRect(x, y, width, 26), GoalName(goal), () => Select(goal), active: goal == _goal);
            x += width + 6;
        }

        if (Ui.HasExpansionHighscores)
        {
            y += 30;
            ModernButton(canvas, new UiRect(20, y, 150, 26), _expansion ? "Erweiterung" : "Grundspiel", () => Show(!_expansion, 1));
        }

        y += 40;
        var heads = new[] { (T(11, "Plazierung"), 20, TextAlign.Left), (T(12, "Name"), 100, TextAlign.Left), (T(13, "Datum"), 290, TextAlign.Left), (T(14, "Punkte"), 450, TextAlign.Right), (T(15, "Geld"), Width - 20, TextAlign.Right) };
        foreach (var (text, hx, align) in heads)
        {
            Type.Draw(canvas, text, hx, y, Theme.Muted, FontFace.Small, align);
        }

        y += 24;
        var table = Table;
        for (var place = 0; place < HighscoreTable.Places; place++)
        {
            var entry = table[_goal, place];
            var row = new UiRect(14, y - 3, Width - 28, 24);
            canvas.Round(row, 6, Theme.White, place % 2 == 0 ? 14 : 6);
            var color = entry.IsEmpty ? Theme.Muted : place == 0 ? Theme.Warn : Theme.Text;
            Type.Draw(canvas, (place + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 20, y, color);
            if (!entry.IsEmpty)
            {
                Type.Draw(canvas, entry.Name, 100, y, color);
                Type.Draw(canvas, entry.Date, 290, y, color);
                Type.Draw(canvas, entry.Points.ToString(System.Globalization.CultureInfo.InvariantCulture), 450, y, color, align: TextAlign.Right);
                Type.Draw(canvas, entry.Money, Width - 20, y, color, align: TextAlign.Right);
            }

            y += 26;
        }

        ModernButton(canvas, new UiRect(20, Height - 44, 120, 30), T(2, "Löschen"), Clear);
        ModernButton(canvas, new UiRect(Width - 140, Height - 44, 120, 30), T(1, "Schließen"), Close, tint: Theme.Accent);
    }
}
