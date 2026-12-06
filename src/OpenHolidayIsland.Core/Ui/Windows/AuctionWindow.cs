using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// The auction (TAuktionsform): the lot with its current price and the auctioneer's calls. Bidding raises by
/// the original's step; leaving hands the lot to the others.
/// <para>The original look uses the original's pictures (AUKTLEIS, AUKTBILD, AUKTFENS) with the news picture on
/// the auctioneer's screen. The auctioneer moves as in 1028:0221 (AUKTANIM). <b>Not original</b>: wording and place of the
/// texts, the hands of the bidders (AUKTHAND) take the row of the bidder's number, and the modern look has no auctioneer.</para>
/// </summary>
public sealed partial class AuctionWindow : UiWindow
{
    private const int ClassicWidth = 340;
    private const int ClassicHeight = 316;
    private const int HallHeight = 235;
    private const int PictureX = 54;
    private const int PictureY = 42;
    private const int PictureSize = 125;

    // Frames of AUKTANIM (1028:0221): mouth 20x18 at (240,77), eyes 24x8 at (237,53), brows 32x15 at (234,37), hammer
    // 54x34 at (194,124) in seven steps, the other hand 52x30 at (282,149) in four.
    private static readonly (int X, int Y)[] HammerFrames = [(0, 41), (54, 41), (108, 41), (0, 75), (54, 75), (108, 75), (0, 109)];
    private static readonly (int X, int Y)[] HandFrames = [(54, 109), (106, 109), (0, 143), (52, 143)];
    private const double TalkSeconds = 0.8;
    private const int HammerKnock = 5;

    private readonly Random _random = new();
    private Auction? _auction;
    private double _time;
    private double _animTime;
    private double _talking;
    private int _hammer = -1;
    private int _hand = -1;
    private int _mouth;
    private int _eyes;
    private int _brows;
    private bool _started = true;
    private int _raiseStep = -1;
    private int _raiseRow;
    private double _raiseTime;

    // The hand of the bidder (seg6:15ef): 22 steps of 25 ms from 0xEB to 0xA7 and back, a row of AUKTHAND per bidder.
    private const int RaiseSteps = 22;
    private const double RaiseStepSeconds = 0.025;
    private const int HandWidth = 0x44;
    private const int HandHeight = 0x18;

    public AuctionWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => Modern ? ModernWidth : ClassicWidth;

    public override int Height => Modern ? ModernHeight : ClassicHeight;

    public override bool Modal => true;

    public Auction? Auction => _auction;

    public void Show(Auction auction)
    {
        ArgumentNullException.ThrowIfNull(auction);
        _auction = auction;
        _time = 0;
        _animTime = 0;
        _talking = 0;
        _hammer = _hand = -1;
        _mouth = _eyes = _brows = 0;
        _raiseStep = -1;
        _shownPrice = auction.Price;
        _flash = 0;
        _started = !Ui.Settings.AuctionWaits; // option "Auktion wartet": the lot waits for the button "starten"
        Ui.Invalidate();
    }

    /// <summary>One step of the auctioneer (every tenth of a second, 1028:0221).</summary>
    private void Animate()
    {
        _talking = Math.Max(0, _talking - Simulation.Auction.TickSeconds);
        _mouth = _talking > 0 ? _random.Next(7) : 0;
        _eyes = _random.Next(20) == 1 ? _random.Next(4) + 1 : 0;
        _brows = _random.Next(20) == 1 ? _random.Next(4) + 1 : 0;
        if (_hammer >= 0)
        {
            if (++_hammer == HammerKnock)
            {
                Ui.PlaySound("AUKHA8B");
            }

            if (_hammer == HammerFrames.Length)
            {
                _hammer = -1;
            }
        }
        else if (_hand >= 0)
        {
            _hand = _hand + 1 == HandFrames.Length ? -1 : _hand + 1;
        }
        else if (_random.Next(15) == 1)
        {
            _hand = 0;
        }

        Ui.Invalidate();
    }

    /// <summary>The auctioneer calls or somebody bids: he talks for a moment and the hammer taps.</summary>
    private void Speak(bool hammer)
    {
        _talking = TalkSeconds;
        if (hammer && _hammer < 0)
        {
            _hammer = 0;
            _hand = -1;
        }
    }

    public override void Update(double seconds)
    {
        if (Modern)
        {
            AnimateModern(Math.Min(seconds, 0.5));
        }

        if (!Modern && _raiseStep >= 0)
        {
            _raiseTime += Math.Min(seconds, 0.5);
            while (_raiseTime >= RaiseStepSeconds && _raiseStep >= 0)
            {
                _raiseTime -= RaiseStepSeconds;
                _raiseStep = _raiseStep + 1 == RaiseSteps ? -1 : _raiseStep + 1;
                Ui.Invalidate();
            }
        }

        if (!Modern)
        {
            _animTime += Math.Min(seconds, 0.5);
            while (_animTime >= Simulation.Auction.TickSeconds)
            {
                _animTime -= Simulation.Auction.TickSeconds;
                Animate();
            }
        }

        if (Ui.State is not { } state || _auction is not { Closed: false } || state.PendingAuction != _auction || !_started)
        {
            return;
        }

        _time += Math.Min(seconds, 0.5);
        while (_time >= Simulation.Auction.TickSeconds && !_auction.Closed)
        {
            _time -= Simulation.Auction.TickSeconds;
            var call = _auction.Call;
            var price = _auction.Price;
            if (state.TickAuction())
            {
                if (_auction.Call > call || _auction.Closed)
                {
                    Speak(hammer: true);
                    if (!_auction.Closed)
                    {
                        Ui.PlaySound("CLICLA8B");
                    }

                    // "zum ersten", "zum zweiten", "zum dritten" (seg6:19e0); the third is the sale
                    Ui.PlaySpeech($"ZUM{(_auction.Closed ? 3 : _auction.Call)}");
                }
                else if (_auction.Price != price)
                {
                    Speak(hammer: false);
                    Raise(_auction.Leader);
                }

                Ui.Invalidate();
            }
        }
    }

    public override bool Key(UiKey key)
    {
        if (key == UiKey.Escape || (key == UiKey.Enter && _auction?.Closed != false))
        {
            Close();
        }
        else if (key == UiKey.Enter)
        {
            Bid();
        }

        return true;
    }

    public override void Close()
    {
        if (_auction is { Closed: false } && Ui.State?.PendingAuction == _auction)
        {
            Ui.State.LeaveAuction();
        }

        base.Close();
    }

    private void Raise(int bidder)
    {
        _raiseRow = Math.Max(0, bidder - 1) % 3;
        _raiseStep = 0;
        _raiseTime = 0;
    }

    private void Bid()
    {
        if (!_started)
        {
            _started = true;
            Ui.Invalidate();
            return;
        }

        if (Ui.State is { } state && state.PendingAuction == _auction && _auction?.Leader != GameState.PlayerOwner)
        {
            var before = _auction!.Price;
            Ui.ShowError(state.BidInAuction());
            Speak(hammer: false);
            if (_auction.Price != before)
            {
                Raise(GameState.PlayerOwner);
            }

            _time = 0;
        }
    }

    private string Lot(GameState state) => _auction switch
    {
        null => "-",
        { Kind: AuctionKind.Estate } a => $"Konkursmasse von {Ui.OwnerName(a.Seller)}",
        { Kind: AuctionKind.Sale } a => $"{state.Rules.Get(a.Type)?.Name} ({Ui.OwnerName(a.Seller)})",
        var a => state.Rules.Get(a.Type)?.Name ?? "-",
    };

    private string Status() => _auction switch
    {
        null => string.Empty,
        { Closed: true, Leader: 0 } => "Kein Zuschlag.",
        { Closed: true } a => $"Zuschlag an {Ui.OwnerName(a.Leader)}.",
        _ when !_started => "Startgebot",
        { Leader: 0 } => "Wer bietet?",
        { Call: 0 } a => $"{Ui.OwnerName(a.Leader)} bietet.",
        { Call: 1 } a => $"{Ui.OwnerName(a.Leader)} zum ersten ...",
        var a => $"{Ui.OwnerName(a.Leader)} zum zweiten ...",
    };

    protected override void OnPaint(UiCanvas canvas)
    {
        if (Ui.State is not { } state || _auction is null)
        {
            return;
        }

        if (Modern)
        {
            PaintModern(canvas, state);
            return;
        }

        canvas.Draw(Ui.Assets.Image("AUKTLEIS"), 0, 0);
        TitleBar(canvas, "AUKTION");
        var hall = canvas.Sub(0, 16, Width, HallHeight);
        hall.Draw(Ui.Assets.Image("AUKTBILD"), 0, 0);
        if (NewsWindow.Picture(Ui, _auction.News.Group) is { } picture)
        {
            hall.DrawPart(picture, 0, 0, PictureSize, PictureSize, PictureX, PictureY);
        }

        PaintAuctioneer(hall);
        PaintHand(hall);
        Ui.Font.DrawCentered(hall, Status(), 8, 196, 194, FontColor.Yellow);
        if (!_auction.Closed)
        {
            Ui.Font.DrawCentered(hall, $"Nächstes: {Ui.Money(_auction.NextPrice)}", 8, 196, 212, FontColor.White);
        }

        var panel = 16 + HallHeight;
        canvas.Draw(Ui.Assets.Image("AUKTFENS"), 0, panel);
        var y = panel + 8;
        foreach (var line in TextLayout.Wrap(Ui.Font, Lot(state), 124).Take(2))
        {
            Ui.Font.DrawCentered(canvas, line, 46, 174, y, FontColor.White);
            y += 14;
        }

        Ui.Font.DrawCentered(canvas, Ui.Money(_auction.Price), 46, 174, panel + 40, FontColor.Yellow);
        if (_auction.Closed)
        {
            Choice(canvas, panel + 34, "OK", Close);
        }
        else
        {
            Choice(canvas, panel + 6, _started ? "Bieten" : "Starten", Bid);
            Choice(canvas, panel + 34, "Aussteigen", Close);
        }
    }

    private void PaintHand(UiCanvas hall)
    {
        if (_raiseStep < 0)
        {
            return;
        }

        var x = _raiseStep <= 11 ? 0xeb - (4 * _raiseStep) : 0xa7 + (4 * (_raiseStep - 11));
        hall.DrawPart(Ui.Assets.Image("AUKTHAND"), 0, _raiseRow * HandHeight, HandWidth, HandHeight, x, (_raiseRow * 0x28) - 0x14);
    }

    private void PaintAuctioneer(UiCanvas hall)
    {
        var sheet = Ui.Assets.Image("AUKTANIM");
        hall.DrawPart(sheet, _mouth * 20, 0, 20, 18, 240, 77);
        hall.DrawPart(sheet, _eyes * 24, 18, 24, 8, 237, 53);
        hall.DrawPart(sheet, _brows * 32, 26, 32, 15, 234, 37);
        var hammer = HammerFrames[Math.Max(0, _hammer)];
        hall.DrawPart(sheet, hammer.X, hammer.Y, 54, 34, 194, 124);
        var hand = HandFrames[Math.Max(0, _hand)];
        hall.DrawPart(sheet, hand.X, hand.Y, 52, 30, 282, 149);
    }

    private void Choice(UiCanvas canvas, int y, string label, Action click)
    {
        var rect = new UiRect(196, y, 101, 24);
        AddRegion(rect, click);
        var pressed = IsDown(rect) ? 1 : 0;
        Ui.Font.DrawCentered(canvas, label, rect.X + pressed, rect.Right - 1 + pressed, y + 5 + pressed, FontColor.White);
    }
}
