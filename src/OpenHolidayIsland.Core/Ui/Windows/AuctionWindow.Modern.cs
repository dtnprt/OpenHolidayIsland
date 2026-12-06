using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>The auction in the modern look (not in the original).</summary>
public sealed partial class AuctionWindow
{
    private const int ModernWidth = 360;
    private const int ModernHeight = 236;

    private double _shownPrice;
    private double _flash;

    /// <summary>Lets the price run up to the bid and a short flash show that somebody bid (modern look only).</summary>
    private void AnimateModern(double seconds)
    {
        if (_auction is null)
        {
            return;
        }

        var target = (double)_auction.Price;
        if (Math.Abs(_shownPrice - target) > 0.5)
        {
            if (target < _shownPrice || _shownPrice <= 0)
            {
                _shownPrice = target;
            }
            else
            {
                _shownPrice += (target - _shownPrice) * Math.Min(1, seconds * 9);
                if (target - _shownPrice < 1)
                {
                    _shownPrice = target;
                }

                _flash = 0.35;
            }

            Ui.Invalidate();
        }

        if (_flash > 0)
        {
            _flash = Math.Max(0, _flash - seconds);
            Ui.Invalidate();
        }
    }

    /// <summary>Three marks for "zum ersten, zum zweiten, zum dritten".</summary>
    private void PaintCalls(UiCanvas canvas, Auction auction)
    {
        if (auction.Leader == 0 && !auction.Closed)
        {
            return;
        }

        var calls = auction.Closed ? 3 : auction.Call;
        for (var i = 0; i < 3; i++)
        {
            canvas.Fill((Width / 2) - 24 + (i * 18), 114, 12, 4, i < calls ? (auction.Closed ? Theme.Good : Theme.Warn) : Theme.Muted);
        }
    }

    private void PaintModern(UiCanvas canvas, GameState state)
    {
        var auction = _auction!;
        ModernFrame(canvas, "Auktion");
        Type.Draw(canvas, Type.Fit(Lot(state), Width - 28, FontFace.Strong), Width / 2, 44, Theme.White, FontFace.Strong, TextAlign.Center);
        Type.Draw(canvas, auction.Leader == 0 ? "Mindestgebot" : "Höchstgebot", Width / 2, 72, Theme.Muted, FontFace.Small, TextAlign.Center);
        Type.Draw(canvas, Ui.Money((long)Math.Round(_shownPrice)), Width / 2, 90, _flash > 0 ? Theme.White : Theme.Warn, FontFace.Title, TextAlign.Center);
        PaintCalls(canvas, auction);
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
