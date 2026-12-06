using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// SABOTAGE: the catalogue of TEXTE/SABOTAGE.TXT; the target is then chosen on the map.
/// </summary>
public sealed partial class SabotageWindow : UiWindow
{
    private int _selected;

    public SabotageWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : 412;

    public override int Height => Modern ? ModernHeight : 217;

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Modern)
        {
            PaintModern(canvas);
            return;
        }

        canvas.DrawPart(Ui.Assets.Image("SAMENU"), 0, 0, Width, Height, 0, 0);
        TitleBar(canvas, S("_TXTSabotagemenuueberschrift_", "SABOTAGE"));
        var entries = Entries;
        for (var i = 0; i < entries.Count && i < 9; i++)
        {
            var index = i;
            Ui.Font.Draw(canvas, entries[i].Name, 13, 46 + (i * 14), i == _selected ? FontColor.Red : FontColor.Black);
            AddRegion(new UiRect(10, 46 + (i * 14), 100, 14), () => _selected = index);
        }

        if (_selected < entries.Count)
        {
            var entry = entries[_selected];
            var picture = Ui.Assets.Image(entry.Picture);
            canvas.DrawPart(picture, 0, 0, 126, 127, 115, 44);
            Ui.Font.DrawCentered(canvas, entry.Name, 115, 240, 175);
            var y = 46;
            foreach (var line in TextLayout.Wrap(Ui.Font, entry.Description, 148))
            {
                Ui.Font.DrawCentered(canvas, line, 245, 400, y);
                y += 14;
            }

            Ui.Font.DrawCentered(canvas, Ui.Assets.Text("SABOTAGE.TXT", 0, "Anwendbar auf:"), 245, 400, 137);
            Ui.Font.DrawCentered(canvas, entry.Target, 245, 400, 151);
            Ui.Font.DrawCentered(canvas, Ui.Assets.Text("SABOTAGE.TXT", 1, "Kosten:"), 245, 400, 165);
            Ui.Font.DrawCentered(canvas, Ui.Money(entry.Cost), 245, 400, 178);
        }

        Button(canvas, new UiRect(245, 192, 76, 16), Close, "SABUPR", label: S("_TXTSchliessen_", "Schließen"));
        Button(canvas, new UiRect(326, 192, 76, 16), Choose, "SABUPR", label: S("_TXTSabotieren_", "Sabotieren"));
    }

    private string S(string marker, string fallback) => Ui.Assets.TextAfter("SONSTIGE.TXT", marker, 1, fallback);

    private IReadOnlyList<SabotageEntry> Entries => Ui.State?.Rules.Sabotage ?? [];

    private void Choose()
    {
        Ui.Main?.SelectSabotage((SabotageKind)_selected);
        Close();
        Ui.ShowMessage($"{Entries[_selected].Name}: Ziel anklicken (Esc bricht ab).");
    }
}
