namespace OpenHolidayIsland.Core.Simulation;

/// <summary>A contest running in a stadium: its first (empty) type, where it stands and the days left.</summary>
public sealed record Contest(int Stadium, int Row, int Col, int DaysLeft);

/// <summary>
/// The contests in the stadiums won at auction (10A0:02AD starts them, 10A0:1442 runs them): shortly after the
/// stadium is finished it fills up, raises the location and the owner's reputation, and empties again.
/// <para><b>Not original</b>: the crowds are not drawn.</para>
/// </summary>
public sealed partial class GameState
{
    private const int TennisStadium = 111;
    private const int FirstSurfStadium = 113;
    private const int LastSurfStadium = 116;
    private const int FirstMissStadium = 121;
    private const int LastMissStadium = 122;
    private const int ContestSlots = 3;

    private readonly List<Contest> _contests = [];

    /// <summary>Contests under way.</summary>
    public IReadOnlyList<Contest> Contests => _contests;

    private void StartContest(PlacedBuilding stadium)
    {
        int? days = stadium.Type switch
        {
            TennisStadium or (>= FirstSurfStadium and <= LastSurfStadium) => 60,
            >= FirstMissStadium and <= LastMissStadium => 30,
            _ => null,
        };
        if (days is { } length && _contests.Count < ContestSlots)
        {
            _contests.Add(new Contest(stadium.Type, stadium.Row, stadium.Col, length));
        }
    }

    private void RunContests()
    {
        for (var i = _contests.Count - 1; i >= 0; i--)
        {
            var contest = _contests[i];
            if (BuildingAt(contest.Row, contest.Col) is { } stadium)
            {
                RunContest(contest, stadium);
            }

            if (contest.DaysLeft <= 0 || BuildingAt(contest.Row, contest.Col) is null)
            {
                _contests.RemoveAt(i);
            }
            else
            {
                _contests[i] = contest with { DaysLeft = contest.DaysLeft - 1 };
            }
        }
    }

    private void RunContest(Contest contest, PlacedBuilding stadium)
    {
        // days left at: filling up, location raised, reputation, news, location back, emptying
        var (full, raise, fame, bonus, report, group, lower, empty, offset) = contest.Stadium switch
        {
            TennisStadium => (55, 54, 53, 50, 52, 88, 2, 1, 1),
            >= FirstSurfStadium and <= LastSurfStadium => (56, 55, 43, 50, 42, 87, 3, 1, 4),
            _ => (25, 24, 23, 30, 20, 89, 2, 1, 2),
        };
        var days = contest.DaysLeft;
        if (days == full)
        {
            Rebuild(stadium, contest.Stadium + offset);
        }
        else if (days == raise || days == lower)
        {
            Location.Influence(contest.Row, contest.Col, Tuning.ContestLocation, remove: days == lower, radius: 1);
        }
        else if (days == fame)
        {
            ChangeReputation(stadium.Owner, bonus);
        }
        else if (days == report)
        {
            Publish(group, EventKind.Contest, stadium.Type, new MapPoint(stadium.Row, stadium.Col));
        }
        else if (days == empty)
        {
            Rebuild(stadium, contest.Stadium);
        }
    }

    private void ChangeReputation(int owner, int change)
    {
        if (owner is > 0 and < Players)
        {
            _reputation[owner] = Math.Clamp(_reputation[owner] + change, 0, 100);
        }
    }

    /// <summary>Swaps a stadium for another of its types, keeping owner and condition.</summary>
    private void Rebuild(PlacedBuilding old, int type)
    {
        if (Rules.Get(type) is not { } info || info.Rows != old.Info.Rows || info.Cols != old.Info.Cols)
        {
            return;
        }

        _buildings.Remove((old.Row, old.Col));
        for (var dr = 0; dr < info.Rows; dr++)
        {
            for (var dc = 0; dc < info.Cols; dc++)
            {
                SetCell(old.Row + dr, old.Col + dc, type, (dc * info.Rows) + dr);
            }
        }

        var building = Register(info, old.Row, old.Col);
        building.Wear = old.Wear;
        Appraise(building);
        MapChanged?.Invoke();
    }
}
