namespace OpenHolidayIsland.Core.Simulation;

public enum SabotageResult
{
    /// <summary>The saboteur is at work.</summary>
    Done,

    /// <summary>Caught in the act: the news name the attempt and the reputation suffers.</summary>
    Caught,

    /// <summary>The saboteur made off with the money.</summary>
    Swindled,

    OutOfMap,
    OwnProperty,
    NotEnoughMoney,
    WrongTarget,
}

/// <summary>A sabotage still having effects (the original keeps five, DS:705A).</summary>
public sealed record SabotageAct(int Saboteur, int Victim, SabotageKind Kind, int Row, int Col, int DaysLeft)
{
    /// <summary>A plane has slid off the soaped runway (seg21:0E17); the news follow the next day.</summary>
    public bool Crashed { get; init; }
}

/// <summary>
/// Sabotage against the computer players (10A0:1F65 checks, 1D5E carries out, 117E runs it day by day). Three
/// times in ten it fails; half of those the saboteur is caught and the culprit loses 50 points of reputation.
/// Computer players never sabotage in the original.
/// Soft soap works when the next plane touches down on the airport within 90 days: it slides off the end of the
/// runway and explodes there (see the planes).
/// </summary>
public sealed partial class GameState
{
    private const int SabotageSlots = 5;
    private const int GoneNews = 28;

    private static readonly int[] SabotageDays = [120, 10, 90, 120, 90, 90, 10, 10, 10];
    private static readonly int[] PreventedNews = [27, 29, 62, 32, 63, 64, 30, 31, 65];

    // news published when the sabotage succeeds; -1 = nothing yet
    private static readonly int[] StartNews = [33, -1, 47, -1, 48, -1, 24, 25, 26];

    private readonly List<SabotageAct> _sabotage = [];

    /// <summary>Sabotage still having effects.</summary>
    public IReadOnlyList<SabotageAct> ActiveSabotage => _sabotage;

    /// <summary>Whether the sabotage can be tried on a cell.</summary>
    public SabotageResult CanSabotage(SabotageKind kind, int row, int col)
    {
        if (!Inside(row, col) || (int)kind >= Rules.Sabotage.Count || kind < 0)
        {
            return SabotageResult.OutOfMap;
        }

        if (_session.RuntimeGrids[OwnerLayer].GetValue(row, col) == PlayerOwner)
        {
            return SabotageResult.OwnProperty;
        }

        var entry = Rules.Sabotage[(int)kind];
        if (entry.Cost > Money)
        {
            return SabotageResult.NotEnoughMoney;
        }

        int type = _session.RuntimeGrids[BuildingLayer].GetValue(row, col);
        var ground = _session.RuntimeGrids[GroundLayer].GetValue(row, col);
        var building = BuildingAt(row, col);
        var valid = kind switch
        {
            SabotageKind.Piranhas => building is not null && entry.Types.Contains(type),
            SabotageKind.Shark => IsOpenSea(row, col),
            SabotageKind.SoftSoap => building?.Info.Category == BuildingCategory.Airport,
            SabotageKind.Delay => type == GameRules.ConstructionSiteType,
            SabotageKind.Road => IsRoadValue(ground),
            _ => building is not null,
        };
        return valid ? SabotageResult.Done : SabotageResult.WrongTarget;
    }

    /// <summary>Pays a saboteur to strike at a cell.</summary>
    public SabotageResult Sabotage(SabotageKind kind, int row, int col)
    {
        var check = CanSabotage(kind, row, col);
        if (check != SabotageResult.Done)
        {
            return check;
        }

        var cost = Rules.Sabotage[(int)kind].Cost;
        Book(LedgerItem.Misc, -cost);
        Spent?.Invoke(row, col, cost);

        var building = BuildingAt(row, col);
        if (building is not null)
        {
            (row, col) = (building.Row, building.Col);
        }
        else if (_constructions.FirstOrDefault(c => Covers(c, row, col)) is { } site)
        {
            (row, col) = (site.Row, site.Col);
        }

        var victim = _session.RuntimeGrids[OwnerLayer].GetValue(row, col);
        var subject = building?.Type ?? -1;
        if (_random.Next(100) < Tuning.SabotageFailurePercent)
        {
            if (_random.Next(100) < 50)
            {
                Publish(GoneNews, EventKind.Sabotage, subject, new MapPoint(row, col));
                return SabotageResult.Swindled;
            }

            ChangeReputation(PlayerOwner, -Tuning.SabotageCaughtPenalty);
            Publish(PreventedNews[(int)kind], EventKind.Sabotage, subject, new MapPoint(row, col));
            return SabotageResult.Caught;
        }

        if (_sabotage.Count >= SabotageSlots)
        {
            Publish(GoneNews, EventKind.Sabotage, subject, new MapPoint(row, col));
            return SabotageResult.Swindled;
        }

        var act = new SabotageAct(PlayerOwner, victim, kind, row, col, SabotageDays[(int)kind]);
        _sabotage.Add(act);
        if (StartNews[(int)kind] >= 0)
        {
            Publish(StartNews[(int)kind], EventKind.Sabotage, subject, new MapPoint(row, col));
        }

        if (kind == SabotageKind.Bomb && building is not null)
        {
            RemoveBuilding(building.Info, row, col);
            _opponentSurvey = null;
            MapChanged?.Invoke();
        }
        else if (kind == SabotageKind.Road)
        {
            RipUpRoad(row, col);
        }

        return SabotageResult.Done;
    }

    /// <summary>Is the building under a map cell soaped (seg21:0EC8 with kind 5)?</summary>
    private bool Soaped(int row, int col) =>
        BuildingAt(row, col) is { } building && _sabotage.Any(a => a.Kind == SabotageKind.SoftSoap && !a.Crashed && BuildingAt(a.Row, a.Col) == building);

    /// <summary>seg21:0E17: the soap of this building has done its work.</summary>
    private void SoapCrashed(int row, int col)
    {
        var building = BuildingAt(row, col);
        var index = _sabotage.FindIndex(a => a.Kind == SabotageKind.SoftSoap && !a.Crashed && BuildingAt(a.Row, a.Col) == building);
        if (index >= 0)
        {
            _sabotage[index] = _sabotage[index] with { Crashed = true };
        }
    }

    private void RunSabotage()
    {
        for (var i = _sabotage.Count - 1; i >= 0; i--)
        {
            var act = _sabotage[i];
            var days = act.DaysLeft;
            var length = SabotageDays[(int)act.Kind];
            switch (act.Kind)
            {
                case SabotageKind.Piranhas or SabotageKind.StinkBomb or SabotageKind.Rats:
                    if (days == length || days == 0)
                    {
                        Location.Influence(act.Row, act.Col, Tuning.SabotageLocation, remove: days == 0, radius: 1);
                    }

                    break;
                case SabotageKind.Shark:
                    if (days == length - 1)
                    {
                        Publish(4, EventKind.Sabotage, -1, new MapPoint(act.Row, act.Col));
                        AddShark(act.Row, act.Col);
                    }
                    else if (days == length - 2 || days == 0)
                    {
                        Location.Influence(act.Row, act.Col, Tuning.SabotageLocation, remove: days == 0, radius: Tuning.SharkRadius);
                        if (days == 0)
                        {
                            RemoveSharks(act.Row, act.Col);
                        }
                    }

                    break;
                case SabotageKind.Bomb:
                    if (days == length - 1)
                    {
                        Publish(23, EventKind.Sabotage, -1, new MapPoint(act.Row, act.Col));
                    }

                    break;
                case SabotageKind.SoftSoap:
                    if (act.Crashed)
                    {
                        Publish(66, EventKind.Sabotage, -1, new MapPoint(act.Row, act.Col));
                        days = 0;
                    }

                    break;
                case SabotageKind.Delay:
                    var site = _constructions.FindIndex(c => c.Row == act.Row && c.Col == act.Col);
                    if (days == length && site >= 0)
                    {
                        var work = _constructions[site];
                        _constructions[site] = work with { DaysLeft = work.DaysLeft + (Rules.Get(work.Type)?.BuildDays ?? 0) };
                    }

                    break;
                case SabotageKind.Slander:
                    if (days == length)
                    {
                        ChangeReputation(act.Victim, -Tuning.SabotageCaughtPenalty);
                    }

                    break;
            }

            if (days <= 0)
            {
                _sabotage.RemoveAt(i);
            }
            else
            {
                _sabotage[i] = act with { DaysLeft = days - 1 };
            }
        }
    }
}
