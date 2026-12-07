namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Auctions of wonders, contest stadiums, buildings offered for sale and the estates of bankrupt players,
/// with the computer players as rival bidders (1028:08E7 awards).
/// </summary>
public sealed partial class GameState
{
    private const int SaleNews = 21;
    private const int SaleDoneNews = 41;
    private const int BankruptcyNews = 22;
    private const int SoldNews = 42;

    /// <summary>Days between the announcement of a sale or bankruptcy and its auction (EREIGNIS rows 9 and 10).</summary>
    private const int SaleDelay = 5;

    private readonly Queue<Auction> _auctions = new();

    /// <summary>The auction waiting for the player, or null.</summary>
    public Auction? PendingAuction => _auctions.Count > 0 ? _auctions.Peek() : null;

    /// <summary>The building covering a cell that is offered for sale at the moment, if any.</summary>
    public bool IsOnSale(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        return _schedule.Any(s => s.Event == SaleEvent && s.Row == building.Row && s.Col == building.Col)
            || _auctions.Any(a => a.Kind == AuctionKind.Sale && a.Site == new MapPoint(building.Row, building.Col));
    }

    /// <summary>The opening price of a sale: a quarter of the price, twice the turnover for a wonder (1038:268E).</summary>
    public long SalePrice(BuildingInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return info.Price / Economy.CurrencyFactor <= 10 ? info.MonthlyIncome * 2 : info.Price / 4;
    }

    /// <summary>Offers one of the player's buildings for sale; only one sale can run at a time.</summary>
    public BuildResult OfferForSale(PlacedBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (building.Owner != PlayerOwner)
        {
            return BuildResult.NotYours;
        }

        return AnnounceSale(building) ? BuildResult.Ok : BuildResult.Occupied;
    }

    private bool AnnounceSale(PlacedBuilding building)
    {
        if (_schedule.Any(s => s.Event == SaleEvent))
        {
            return false;
        }

        _schedule.Add(new ScheduledEvent(Today + SaleDelay, SaleEvent, 1)
        {
            Owner = building.Owner,
            Row = building.Row,
            Col = building.Col,
            Cost = SalePrice(building.Info),
        });
        Publish(SaleNews, EventKind.PlayerSells, building.Type, new MapPoint(building.Row, building.Col));
        return true;
    }

    private void AnnounceBankruptcy(int owner)
    {
        // The estate goes for three fifths of the value of the buildings plus a thousand units (1008:4BBF).
        var price = ((BuildingValue(owner) / Economy.CurrencyFactor / 5 * 3) + 1_000) * Economy.CurrencyFactor;
        _schedule.Add(new ScheduledEvent(Today + SaleDelay, BankruptcyEvent, 1) { Owner = owner, Cost = price });
        Publish(BankruptcyNews, EventKind.Bankruptcy, owner);
    }

    private void OpenBuildingAuction(int group, EventKind kind, int type, int resultGroup, long price)
    {
        var news = new NewsItem(Date, group, _random.Next(3), kind, type, NewsOffer.Auction, price);
        Open(new Auction(news, AuctionKind.Building, price, RivalLimits(price, AuctionKind.Building, 0), _random)
        {
            Tuning = Tuning,
            Type = type,
            ResultGroup = resultGroup,
        });
    }

    private void OpenSale(ScheduledEvent due)
    {
        if (BuildingAt(due.Row, due.Col) is not { } building || building.Owner != due.Owner)
        {
            return; // pulled down in the meantime
        }

        var news = new NewsItem(Date, SaleNews, _random.Next(3), EventKind.PlayerSells, building.Type, NewsOffer.Auction, due.Cost, new MapPoint(building.Row, building.Col));
        var auction = new Auction(news, AuctionKind.Sale, due.Cost, RivalLimits(due.Cost, AuctionKind.Sale, due.Owner), _random)
        {
            Tuning = Tuning,
            Type = building.Type,
            Seller = due.Owner,
            Site = new MapPoint(building.Row, building.Col),
            ResultGroup = SaleDoneNews,
        };
        if (due.Owner == PlayerOwner)
        {
            // the player does not watch his own sale (1028:0DDE)
            auction.Abandon();
            NewsPublished?.Invoke(news with { Offer = NewsOffer.None });
            Award(auction);
        }
        else
        {
            Open(auction);
        }
    }

    private void OpenEstate(ScheduledEvent due)
    {
        var news = new NewsItem(Date, BankruptcyNews, _random.Next(3), EventKind.Bankruptcy, due.Owner, NewsOffer.Auction, due.Cost);
        Open(new Auction(news, AuctionKind.Estate, due.Cost, RivalLimits(due.Cost, AuctionKind.Estate, due.Owner), _random)
        {
            Tuning = Tuning,
            Seller = due.Owner,
            ResultGroup = SoldNews,
        });
    }

    private void Open(Auction auction)
    {
        _auctions.Enqueue(auction);
        NewsPublished?.Invoke(auction.News);
    }

    /// <summary>
    /// The limits of the computer players (10A8:0167): nothing if the opening price is more than their cash
    /// minus loan plus the maximum debt, otherwise somewhere between the price and three times the price or
    /// that amount.
    /// </summary>
    private long[] RivalLimits(long price, AuctionKind kind, int seller)
    {
        var limits = new long[Players];
        foreach (var o in _opponents)
        {
            if (o.Bankrupt || o.Owner == seller || (o.CreditExhausted && kind != AuctionKind.Estate))
            {
                continue;
            }

            var funds = o.Money - o.Loan + MaxDebt;
            if (price <= funds)
            {
                var most = Math.Min(funds, price * 3);
                limits[o.Owner] = price + (_random.Next(1000) * (most - price) / 999);
            }
        }

        return limits;
    }

    /// <summary>The player raises the pending auction by one step.</summary>
    public BuildResult BidInAuction()
    {
        if (PendingAuction is not { Closed: false } auction)
        {
            return BuildResult.UnknownType;
        }

        if (auction.NextPrice > Money)
        {
            return BuildResult.NotEnoughMoney;
        }

        auction.Bid(PlayerOwner);
        return BuildResult.Ok;
    }

    /// <summary>Lets time pass in the pending auction; settles it when the hammer falls. Returns true on any change.</summary>
    public bool TickAuction()
    {
        if (PendingAuction is not { } auction || !auction.Tick())
        {
            return false;
        }

        if (auction.Closed)
        {
            _auctions.Dequeue();
            Award(auction);
        }

        return true;
    }

    /// <summary>The player leaves the pending auction to the others.</summary>
    public void LeaveAuction()
    {
        if (PendingAuction is not { } auction)
        {
            return;
        }

        _auctions.Dequeue();
        auction.Abandon();
        Award(auction);
    }

    private void LeaveAllAuctions()
    {
        while (_auctions.Count > 0)
        {
            LeaveAuction();
        }
    }

    private void Award(Auction auction)
    {
        var winner = auction.Leader;
        if (winner == 0)
        {
            if (auction.Kind == AuctionKind.Estate)
            {
                Clear(auction.Seller); // nobody wants it: everything is pulled down (10A0:09EA)
            }

            return;
        }

        if (winner == PlayerOwner)
        {
            Book(LedgerItem.Misc, -auction.Price);
        }
        else if (OpponentOf(winner) is { } rival)
        {
            Charge(rival, -auction.Price);
        }

        switch (auction.Kind)
        {
            case AuctionKind.Building:
                Grant(winner, auction.Type);
                break;
            case AuctionKind.Sale:
                if (auction.Site is { } site && BuildingAt(site.Row, site.Col) is { } building)
                {
                    Transfer(building, winner);
                    Credit(auction.Seller, auction.Price);
                }

                break;
            case AuctionKind.Estate:
                TakeOver(auction.Seller, winner);
                break;
        }

        Publish(auction.ResultGroup, auction.News.Kind, auction.Kind == AuctionKind.Estate ? auction.Seller : auction.Type);
    }

    private void Credit(int owner, long amount)
    {
        if (owner == PlayerOwner)
        {
            Book(LedgerItem.Misc, amount);
        }
        else if (OpponentOf(owner) is { } other)
        {
            Charge(other, amount);
        }
    }

    /// <summary>The player may place a won building once; a computer player sets out to build it (10A0:0691).</summary>
    private void Grant(int owner, int type)
    {
        if (Rules.Get(type) is null)
        {
            return;
        }

        if (owner == PlayerOwner)
        {
            _wonders.Add(type);
        }
        else if (OpponentOf(owner) is { } o)
        {
            o.Type = type;
            o.RoadTries = 0;
            o.Strategy = OpponentStrategy.Build;
            o.Step = OpponentStep.FindRoad;
        }
    }

    private void Transfer(PlacedBuilding building, int owner)
    {
        for (var dr = 0; dr < building.Info.Rows; dr++)
        {
            for (var dc = 0; dc < building.Info.Cols; dc++)
            {
                _session.RuntimeGrids[OwnerLayer].SetValue(building.Row + dr, building.Col + dc, (byte)owner);
            }
        }

        building.Owner = owner;
        _opponentSurvey = null;
        MapChanged?.Invoke();
    }

    /// <summary>Hands everything one owner had to another.</summary>
    private void TakeOver(int from, int to)
    {
        var grid = _session.RuntimeGrids[OwnerLayer];
        for (var r = FirstCell; r <= LastCell; r++)
        {
            for (var c = FirstCell; c <= LastCell; c++)
            {
                if (grid.GetValue(r, c) == from)
                {
                    grid.SetValue(r, c, (byte)to);
                }
            }
        }

        foreach (var building in _buildings.Values.Where(b => b.Owner == from))
        {
            building.Owner = to;
        }

        _opponentSurvey = null;
        MapChanged?.Invoke();
    }

    /// <summary>Pulls down all buildings of an owner and frees the land.</summary>
    private void Clear(int owner)
    {
        foreach (var building in EnumerateBuildings().Where(b => b.Owner == owner))
        {
            RemoveBuilding(building.Info, building.Row, building.Col);
        }

        _constructions.RemoveAll(c => _session.RuntimeGrids[OwnerLayer].GetValue(c.Row, c.Col) == owner
            && ClearSite(c));
        var grid = _session.RuntimeGrids[OwnerLayer];
        for (var r = FirstCell; r <= LastCell; r++)
        {
            for (var c = FirstCell; c <= LastCell; c++)
            {
                if (grid.GetValue(r, c) == owner)
                {
                    grid.SetValue(r, c, 0);
                }
            }
        }

        _opponentSurvey = null;
        MapChanged?.Invoke();
    }

    /// <summary>Removes the cells of a construction site; the entry itself is left to the caller.</summary>
    private bool ClearSite(Construction site)
    {
        if (Rules.Get(site.Type) is { } info)
        {
            for (var dr = 0; dr < info.Rows; dr++)
            {
                for (var dc = 0; dc < info.Cols; dc++)
                {
                    SetCell(site.Row + dr, site.Col + dc, NoBuilding, 0);
                    _session.RuntimeGrids[OwnerLayer].SetValue(site.Row + dr, site.Col + dc, 0);
                }
            }
        }

        return true;
    }
}
