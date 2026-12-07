namespace OpenHolidayIsland.Core.Simulation;

public enum NewsOffer
{
    None,

    /// <summary>The item opens <see cref="GameState.PendingAuction"/>.</summary>
    Auction,
}

/// <summary>
/// A news item. <paramref name="Group"/> selects text, picture and film; <paramref name="Subject"/> is the
/// building type concerned (-1 if none), for a bankruptcy the owner. <paramref name="Place"/> is the cell the
/// television's eye shows (news record +0x114, 1048:27fc), if the item has one.
/// </summary>
public sealed record NewsItem(DateOnly Date, int Group, int Variant, EventKind Kind, int Subject, NewsOffer Offer, long Cost, MapPoint? Place = null)
{
    /// <summary>The building type the item is about, or -1.</summary>
    public int BuildingType => Kind == EventKind.Bankruptcy ? -1 : Subject;
}

/// <summary>
/// An event waiting for its day: stage 0 is an event of the list whose time window opens, stage 1 its follow-up,
/// stage <see cref="GameState.CertainStage"/> an event arranged to start on that day without chance. Sales and
/// bankruptcies carry their own data.
/// </summary>
public sealed record ScheduledEvent(int Day, int Event, int Stage)
{
    public int Owner { get; init; }

    public int Row { get; init; }

    public int Col { get; init; }

    public long Cost { get; init; }
}

/// <summary>
/// Events of the scenario's list (EREIGN1..12.DAT, otherwise EREIGNIS.DAT), run as the original does
/// (1010:3084): within its time window an event starts each day with a chance of "Wahrscheinlichkeit" in 65000.
/// New building types become available, contests and wonders are auctioned and (if enabled) catastrophes strike.
/// </summary>
public sealed partial class GameState
{
    public const int CertainStage = -1;

    private const int ProbabilityRange = 65000;
    private const int SaleEvent = -1;
    private const int BankruptcyEvent = -2;

    private static readonly DateOnly FirstDay = new(1996, 1, 1);

    // The building behind each auction, identified by the news group that opens it (1028:08E7), and the group
    // announcing the result.
    private static readonly Dictionary<int, (int Type, int Result)> AuctionGoods = new()
    {
        [1] = (29, 2),     // Osterinsel
        [10] = (30, 11),   // Stonehenge
        [13] = (60, 14),   // Eiffelturm
        [16] = (35, 17),   // Freiheitsstatue
        [19] = (37, 20),   // Schiefer Turm
        [51] = (108, 52),  // Sphinx
        [54] = (125, 55),  // Pyramide
        [57] = (126, 58),  // Brandenburger Tor
        [60] = (110, 61),  // Big Ben
        [7] = (113, 37),   // Surf-WM
        [8] = (111, 40),   // Island-Open
        [85] = (121, 86),  // Miss Holiday
    };

    // Congratulations on the player's worth in currency units (1008:4C1B).
    private static readonly long[] WorthCheers = [100_000, 1_000_000, 10_000_000];

    private readonly List<ScheduledEvent> _schedule = [];
    private readonly List<int> _unlocked = [];
    private readonly List<int> _wonders = [];
    private IReadOnlyList<EventDefinition> _events = [];
    private int _worthCheers;
    private int _nextGuestCheer = 500;

    public event Action<NewsItem>? NewsPublished;

    /// <summary>Catastrophes only happen while this is set ("Katastrophen" in the options).</summary>
    public bool CatastrophesEnabled { get; set; }

    /// <summary>Building types made available by events.</summary>
    public IReadOnlyList<int> UnlockedTypes => _unlocked;

    /// <summary>Wonders and stadiums won at auction and not yet placed.</summary>
    public IReadOnlyList<int> Wonders => _wonders;

    /// <summary>The events of this game.</summary>
    public IReadOnlyList<EventDefinition> Events => _events;

    // HAUSDATA field 6 = 1: wonders and stadiums, gone from the menu once the player builds one (1080:1DBF of
    // the expansion).
    private const int OnceOnly = 1;

    private readonly List<int> _spent = [];

    /// <summary>The types offered in a build menu category.</summary>
    public IReadOnlyList<int> BuildMenuTypes(int category) => BuildMenuRows(category).Select(r => r.First(t => t >= 0)).ToList();

    /// <summary>
    /// The rows of a build menu category, each the views of one type (-1: none): the menu the scenario file starts
    /// with (otherwise BAUMENU), without the struck and used up types, unlocked and won ones appended.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<int>> BuildMenuRows(int category)
    {
        if (category < 0 || category >= Rules.Menu.Count || (Goal.Scenario?.NoHotels == true && category == (int)BuildingCategory.Hotel))
        {
            return [];
        }

        var start = ScenarioMenu is { } menu && category < menu.Count ? menu[category] : Rules.Menu[category].Directions;
        var rows = start.Where(r => r.FirstOrDefault(t => t >= 0, -1) is var type && type >= 0 && !IsGone(type)).ToList();
        rows.AddRange(_unlocked.Concat(_wonders)
            .Distinct()
            .Where(t => Rules.Get(t) is { } info && (int)info.Category == category && !rows.Any(r => r.Contains(t)))
            .Select(t => Rules.Menu[category].Directions.FirstOrDefault(r => r.Contains(t)) ?? [t]));
        return rows;
    }

    // The standard game borrows the tutorial's file but starts with the menu of BAUMENU.
    private IReadOnlyList<IReadOnlyList<IReadOnlyList<int>>>? ScenarioMenu =>
        Goal.Scenario is null ? null : _session.Scenario.State?.BuildMenu;

    private bool IsGone(int type) =>
        !_wonders.Contains(type) && (_spent.Contains(type) || Goal.Scenario?.Struck.Contains(type) == true);

    /// <summary>Takes a once-only building off the offer.</summary>
    private void UseUp(BuildingInfo info)
    {
        _wonders.Remove(info.Type);
        if (info.Availability == OnceOnly && !_wonders.Contains(info.Type) && !_spent.Contains(info.Type))
        {
            _spent.Add(info.Type);
        }
    }

    /// <summary>Lets event <paramref name="index"/> of the list start for certain in <paramref name="days"/> days.</summary>
    public void Arrange(int index, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _events.Count);
        _schedule.RemoveAll(s => s.Event == index);
        _schedule.Add(new ScheduledEvent(Today + Math.Max(1, days), index, CertainStage));
    }

    private int Today => Date.DayNumber - FirstDay.DayNumber;

    private void ScheduleEvents(IReadOnlyList<Data.LegacyEventRow>? saved = null)
    {
        _events = EventDefinition.Load(_session.Installation, _session.ScenarioPath);
        if (saved is { Count: > 0 })
        {
            ResumeEvents(saved);
            return;
        }

        for (var i = 0; i < _events.Count; i++)
        {
            var e = _events[i];
            if (e.Probability > 0 && e.To < 1_000_000 && e.To >= e.From &&
                e.Kind is EventKind.NewBuilding or EventKind.Auction or EventKind.Contest or EventKind.Catastrophe)
            {
                _schedule.Add(new ScheduledEvent(e.From, i, 0));
            }
        }
    }

    // The original's marks in the table: an event that happened has chance 0, a congratulation not yet due chance 1,
    // a sale or bankruptcy about to be announced 0x3FFFC (1010:3006).
    private const int Armed = 0x3fffc;
    private const int NotYet = 1;
    private const int WorthNews = 45;

    /// <summary>
    /// Takes over the event table of a game saved by the original (1010:3084): its own list (a saved game keeps the
    /// one it started with, not that of its scenario file), what has happened already, what is running and for how
    /// long, a pending sale or bankruptcy and the congratulations given.
    /// </summary>
    private void ResumeEvents(IReadOnlyList<Data.LegacyEventRow> rows)
    {
        var file = Goal.Scenario is { } scenario
            ? EventDefinition.Load(_session.Installation, scenario.File)
            : _events;
        _events = rows.Select((r, i) => new EventDefinition(
            r.Chance, r.From, r.To, r.Duration, r.Amount, r.Before, r.Message, r.After, r.Building, (EventKind)r.Kind,
            i < file.Count && file[i].MessageBefore == r.Before ? file[i].Name : string.Empty)).ToList();

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var e = _events[i];
            var left = Math.Max(1, row.Duration - row.Running);
            switch (e.Kind)
            {
                case EventKind.Auction or EventKind.Catastrophe when row.Running > 0:
                    _schedule.Add(new ScheduledEvent(Today + left, i, 1));
                    break;
                case EventKind.NewBuilding or EventKind.Auction or EventKind.Contest or EventKind.Catastrophe
                    when row.Chance > 0 && row.To < 1_000_000 && row.To >= row.From:
                    _schedule.Add(new ScheduledEvent(row.From, i, 0));
                    break;
                case EventKind.PlayerSells or EventKind.Bankruptcy when row.Running > 0 || row.Chance == Armed:
                    _schedule.Add(new ScheduledEvent(Today + (row.Running > 0 ? left : SaleDelay + 1),
                        e.Kind == EventKind.PlayerSells ? SaleEvent : BankruptcyEvent, 1)
                    {
                        Owner = row.Who,
                        Row = row.Place & 0xffff,
                        Col = (row.Place >> 16) & 0xffff,
                        Cost = row.Amount * Economy.CurrencyFactor,
                    });
                    break;
            }
        }

        // What the news of the past brought is in the menus.
        foreach (var row in rows.Where(r => r.Kind == (int)EventKind.NewBuilding && r.Chance == 0))
        {
            if (Rules.Get(row.Building) is not null && !_unlocked.Contains(row.Building))
            {
                _unlocked.Add(row.Building);
            }
        }

        _worthCheers = rows.Count(r => r.Kind == (int)EventKind.Congratulation && r.Before == WorthNews && r.Chance != NotYet);
    }

    private void RunEvents()
    {
        foreach (var due in _schedule.Where(s => s.Day <= Today).ToList())
        {
            if (due.Event == SaleEvent)
            {
                _schedule.Remove(due);
                OpenSale(due);
            }
            else if (due.Event == BankruptcyEvent)
            {
                _schedule.Remove(due);
                OpenEstate(due);
            }
            else if (due.Event < 0 || due.Event >= _events.Count)
            {
                _schedule.Remove(due);
            }
            else if (due.Stage == 0)
            {
                var e = _events[due.Event];
                if (_random.Next(ProbabilityRange) + 1 < e.Probability)
                {
                    _schedule.Remove(due);
                    Start(e, due.Event);
                }
                else if (Today >= e.To)
                {
                    _schedule.Remove(due);
                }
            }
            else
            {
                _schedule.Remove(due);
                if (due.Stage == CertainStage)
                {
                    Start(_events[due.Event], due.Event);
                }
                else
                {
                    Finish(_events[due.Event], due);
                }
            }
        }

        Congratulate();
    }

    private void Start(EventDefinition e, int index)
    {
        switch (e.Kind)
        {
            case EventKind.NewBuilding:
                if (Rules.Get(e.Subject) is not null && !_unlocked.Contains(e.Subject))
                {
                    _unlocked.Add(e.Subject);
                    Publish(e.MessageBefore, e.Kind, e.Subject);
                }

                break;
            case EventKind.Contest:
                var (stadium, result) = AuctionGoods.GetValueOrDefault(e.MessageBefore, (-1, e.MessageAfter));
                OpenBuildingAuction(e.MessageBefore, e.Kind, stadium, result, e.MinimumCost * Economy.CurrencyFactor);
                break;
            case EventKind.Auction:
                var announced = AuctionGoods.GetValueOrDefault(e.Message, (-1, e.MessageAfter));
                Publish(e.MessageBefore, e.Kind, announced.Item1);
                _schedule.Add(new ScheduledEvent(Today + Math.Max(1, e.Duration), index, 1));
                break;
            case EventKind.Catastrophe when CatastrophesEnabled:
                Strike(e, index);
                break;
        }
    }

    private void Finish(EventDefinition e, ScheduledEvent due)
    {
        switch (e.Kind)
        {
            case EventKind.Auction:
                var (type, result) = AuctionGoods.GetValueOrDefault(e.Message, (-1, e.MessageAfter));
                OpenBuildingAuction(e.Message, e.Kind, type, result, e.MinimumCost * Economy.CurrencyFactor);
                break;
            case EventKind.Catastrophe:
                Recover(e, due);
                break;
        }
    }

    private void Congratulate()
    {
        if (_worthCheers < WorthCheers.Length && TotalWorth >= WorthCheers[_worthCheers] * Economy.CurrencyFactor)
        {
            // a game that starts richer does not collect the lower ones one by one
            while (_worthCheers < WorthCheers.Length && TotalWorth >= WorthCheers[_worthCheers] * Economy.CurrencyFactor)
            {
                _worthCheers++;
            }

            Publish(45, EventKind.Congratulation, -1);
        }

        // not original: the thresholds for guests
        if (Guests >= _nextGuestCheer)
        {
            _nextGuestCheer *= 4;
            Publish(46, EventKind.Congratulation, -1);
        }
    }

    private void Publish(int group, EventKind kind, int subject, MapPoint? place = null) =>
        NewsPublished?.Invoke(new NewsItem(Date, group, _random.Next(3), kind, subject, NewsOffer.None, 0, place));
}
