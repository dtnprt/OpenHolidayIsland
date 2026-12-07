using OpenHolidayIsland.Core.World;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// The catastrophes (1010:324E, 10A0:074D..0DDC): a storm flood takes everything on low ground, an earthquake hits
/// a hundred random cells, an oil slick spoils the location around a stretch of coast for a while. An insured
/// player gets half the price of each building lost, for the oil a hundredth of the value of all his buildings,
/// when the all-clear comes.
/// <para><b>Not original</b>: the oil itself is not drawn.</para>
/// </summary>
public sealed partial class GameState
{
    private const int FloodNews = 43;
    private const int QuakeNews = 6;
    private const int OilNews = 5;
    private const int CoastSearches = 100_000;

    // Palms and people are not damaged (set DS:1358).
    private const int HolidayMakerType = 36;

    private void Strike(EventDefinition e, int index)
    {
        var damage = 0L;
        var oil = new MapPoint(0, 0);
        var coast = e.MessageBefore == OilNews ? FindCoast() : null;
        Publish(e.MessageBefore, e.Kind, -1, coast);
        switch (e.MessageBefore)
        {
            case FloodNews:
                for (var r = FirstCell + 1; r <= LastCell; r++)
                {
                    for (var c = FirstCell + 1; c <= LastCell; c++)
                    {
                        if (LowestCorner(r, c) < 2)
                        {
                            damage += Wreck(r, c);
                        }
                    }
                }

                MapChanged?.Invoke();
                break;
            case QuakeNews:
                for (var i = 0; i < Tuning.QuakeHits; i++)
                {
                    damage += Wreck(FirstCell + _random.Next(LastCell - FirstCell + 1), FirstCell + _random.Next(LastCell - FirstCell + 1));
                }

                MapChanged?.Invoke();
                break;
            case OilNews:
                if (coast is not null)
                {
                    oil = coast;
                    Location.Influence(oil.Row, oil.Col, Tuning.OilLocation, radius: Tuning.OilRadius);
                    damage = OwnBuildingValue() / 100;
                    AddOilSlicks(oil.Row, oil.Col);
                }

                break;
        }

        _schedule.Add(new ScheduledEvent(Today + Math.Max(1, e.Duration), index, 1)
        {
            Cost = Insured ? damage : 0,
            Row = oil.Row,
            Col = oil.Col,
        });
    }

    /// <summary>The all-clear: the insurance pays and the oil is gone.</summary>
    private void Recover(EventDefinition e, ScheduledEvent due)
    {
        Publish(e.Message, e.Kind, -1, e.MessageBefore == OilNews && due.Row > 0 ? new MapPoint(due.Row, due.Col) : null);
        if (e.MessageBefore == OilNews && due.Row > 0)
        {
            Location.Influence(due.Row, due.Col, Tuning.OilLocation, remove: true, radius: Tuning.OilRadius);
            RemoveOilSlicks();
        }

        if (due.Cost > 0)
        {
            Book(LedgerItem.Misc, due.Cost);
        }
    }

    private int LowestCorner(int row, int col)
    {
        var heights = _session.RuntimeGrids[HeightLayer];
        return Math.Min(
            Math.Min(heights.GetValue(row, col), heights.GetValue(row - 1, col)),
            Math.Min(heights.GetValue(row, col - 1), heights.GetValue(row - 1, col - 1)));
    }

    /// <summary>Destroys what stands on a cell. Returns the insured value of a building of the player's.</summary>
    private long Wreck(int row, int col)
    {
        int type = _session.RuntimeGrids[BuildingLayer].GetValue(row, col);
        if (type is NoBuilding or GameRules.PalmType or HolidayMakerType || Rules.Get(type) is not { } info)
        {
            return 0;
        }

        if (type == GameRules.ConstructionSiteType)
        {
            var site = _constructions.FindIndex(c => Covers(c, row, col));
            if (site < 0)
            {
                return 0;
            }

            var lost = _constructions[site];
            var mine = _session.RuntimeGrids[OwnerLayer].GetValue(row, col) == PlayerOwner;
            ClearSite(lost);
            _constructions.RemoveAt(site);
            return mine ? (Rules.Get(lost.Type)?.Price ?? 0) / 2 : 0;
        }

        if (BuildingAt(row, col) is not { } building)
        {
            return 0; // scenery such as bridges stays
        }

        RemoveBuilding(info, building.Row, building.Col);
        return building.Owner == PlayerOwner ? info.Price / 2 : 0;
    }

    private bool Covers(Construction site, int row, int col) =>
        Rules.Get(site.Type) is { } info &&
        row >= site.Row && row < site.Row + info.Rows && col >= site.Col && col < site.Col + info.Cols;

    /// <summary>A flat cell of sea with land two cells away.</summary>
    private MapPoint? FindCoast()
    {
        var ground = _session.RuntimeGrids[GroundLayer];
        for (var i = 0; i < CoastSearches; i++)
        {
            var row = FirstCell + 2 + _random.Next(LastCell - FirstCell - 3);
            var col = FirstCell + 2 + _random.Next(LastCell - FirstCell - 3);
            if (IsOpenSea(row, col) &&
                (ground.GetValue(row, col + 2) == 0 || ground.GetValue(row, col - 2) == 0 ||
                 ground.GetValue(row + 2, col) == 0 || ground.GetValue(row - 2, col) == 0))
            {
                return new MapPoint(row, col);
            }
        }

        return null;
    }

    private bool IsOpenSea(int row, int col) =>
        _session.RuntimeGrids[GroundLayer].GetValue(row, col) == SeaGround &&
        _session.RuntimeGrids[ShapeLayer].GetValue(row, col) == FlatShape;
}
