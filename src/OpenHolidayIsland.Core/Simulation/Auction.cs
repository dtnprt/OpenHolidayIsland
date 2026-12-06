namespace OpenHolidayIsland.Core.Simulation;

public enum AuctionKind
{
    /// <summary>A wonder or a contest stadium: the winner gets a building of <see cref="Auction.Type"/>.</summary>
    Building,

    /// <summary>One building offered for sale (news group 21).</summary>
    Sale,

    /// <summary>Everything a bankrupt player owned (news group 22).</summary>
    Estate,
}

/// <summary>
/// A running auction as the original holds it (1028:0DDE, 15EF, 1977, 1AFC, 0C82; limits 10A8:0373): every
/// computer player has a secret limit between the opening price and three times that; every bid raises the
/// price by a twentieth; once somebody has bid, the auctioneer calls three times and the hammer falls.
/// <para><b>Not original</b>: the length of a tick (<see cref="TickSeconds"/>).</para>
/// </summary>
public sealed class Auction
{
    public const double TickSeconds = 0.1;

    private const int Calls = 3;
    private const int Rivals = 7;

    private readonly long[] _limits;
    private readonly Random _random;
    private int _pause;

    internal SimulationTuning Tuning { get; init; } = new();

    internal Auction(NewsItem news, AuctionKind kind, long price, long[] limits, Random random)
    {
        News = news;
        Kind = kind;
        Price = price;
        _limits = limits;
        _random = random;
    }

    /// <summary>The news item that opened the auction.</summary>
    public NewsItem News { get; }

    public AuctionKind Kind { get; }

    /// <summary>The building type up for auction, -1 for the estate of a bankrupt player.</summary>
    public int Type { get; init; } = -1;

    /// <summary>Owner of the building or estate being sold, 0 for none.</summary>
    public int Seller { get; init; }

    /// <summary>Top-left cell of a building being sold.</summary>
    public MapPoint? Site { get; init; }

    /// <summary>News group announcing the result.</summary>
    public int ResultGroup { get; init; }

    /// <summary>The current price; the opening price until somebody has bid.</summary>
    public long Price { get; private set; }

    /// <summary>Owner of the highest bid, 0 while nobody has bid.</summary>
    public int Leader { get; private set; }

    /// <summary>How often the auctioneer has called the current bid, 0..3.</summary>
    public int Call { get; private set; }

    public bool Closed { get; private set; }

    /// <summary>The next bid: the price plus a twentieth, in whole currency units.</summary>
    public long NextPrice => Price + Step;

    private long Step => Math.Max(1, Price / 20);

    /// <summary>The most a computer player is prepared to pay.</summary>
    public long LimitOf(int owner) => owner >= 0 && owner < _limits.Length ? _limits[owner] : 0;

    /// <summary>Raises the price by a twentieth in the name of <paramref name="owner"/>.</summary>
    internal void Bid(int owner)
    {
        Price = NextPrice;
        Leader = owner;
        Call = 0;
        _pause = 0;
    }

    /// <summary>One step of the auctioneer and the rivals. Returns true if something happened.</summary>
    internal bool Tick()
    {
        if (Closed)
        {
            return false;
        }

        var happened = false;
        if (Leader != 0 && ++_pause > Tuning.AuctionCallPause && _random.Next(Tuning.AuctionCallChance) == 1)
        {
            _pause = 0;
            happened = true;
            if (++Call >= Calls)
            {
                Closed = true;
                return true;
            }
        }

        var rival = _random.Next(Rivals) + 2;
        if (rival != Leader && _random.Next(Tuning.AuctionBidChance) == 1 && LimitOf(rival) > Price)
        {
            Bid(rival);
            happened = true;
        }

        return happened;
    }

    /// <summary>
    /// The player stays away: if some rival would pay more, one of those who can pay a random raise gets it
    /// (1028:0C82).
    /// </summary>
    internal void Abandon()
    {
        if (Closed)
        {
            return;
        }

        Closed = true;
        var leader = 0;
        if (_limits.Skip(2).DefaultIfEmpty().Max() > Price)
        {
            for (var i = 0; i <= 100 && leader == 0; i++)
            {
                var price = Price + (_random.Next(20) * Step);
                var rival = _random.Next(Rivals) + 2;
                if (LimitOf(rival) >= price)
                {
                    Price = price;
                    leader = rival;
                }
            }
        }

        Leader = leader;
    }
}
