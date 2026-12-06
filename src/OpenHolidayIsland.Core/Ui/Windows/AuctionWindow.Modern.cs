using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The auction in the modern look (not in the original).</summary>
public sealed partial class AuctionWindow
{
    private const int ModernWidth = 360;
    private const int ModernHeight = 236;

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        var auction = _auction!;
        ModernFrame(canvas, "Auktion");
        Type.Draw(canvas, Type.Fit(Lot(state), Width - 28, FontFace.Strong), Width / 2, 44, Theme.White, FontFace.Strong, TextAlign.Center);
        Type.Draw(canvas, auction.Leader == 0 ? "Mindestgebot" : "Höchstgebot", Width / 2, 72, Theme.Muted, FontFace.Small, TextAlign.Center);
        Type.Draw(canvas, Ui.Money(auction.Price), Width / 2, 90, Theme.Warn, FontFace.Title, TextAlign.Center);
        var color = auction.Closed ? (auction.Leader == GameState.PlayerOwner ? Theme.Good : Theme.Bad) : Theme.Text;
        Type.Draw(canvas, Type.Fit(Status(), Width - 28), Width / 2, 128, color, align: TextAlign.Center);
        Type.Draw(canvas, $"Guthaben {Ui.Money(state.Money)}", Width / 2, 154, Theme.Muted, FontFace.Small, TextAlign.Center);
        if (auction.Closed)
        {
            ModernButton(canvas, new UiRect((Width - 120) / 2, Height - 46, 120, 32), "OK", Close, tint: Theme.Accent);
        }
        else
        {
            var can = auction.Leader != GameState.PlayerOwner && auction.NextPrice <= state.Money;
            ModernButton(canvas, new UiRect(14, Height - 46, 120, 32), "Aussteigen", Close);
            ModernButton(canvas, new UiRect(142, Height - 46, Width - 156, 32), _started ? $"Bieten  ·  {Ui.Money(auction.NextPrice)}" : "Auktion starten", Bid, enabled: can || !_started, tint: can || !_started ? Theme.Accent : null);
        }
    }
}
