namespace OpenHolidayIsland.Core.Simulation;

/// <summary>What a computer player is about at the moment (DS:70CA).</summary>
public enum OpponentStrategy
{
    Build,
    Manage,
    Wait,
    Maintain,
}

/// <summary>The step of the building routine (DS:70C6).</summary>
public enum OpponentStep
{
    FindFirstIsland,
    ChooseNeed,
    ChooseType,
    FindRoad,
    FindSite,
    Build,
    PlanRoad,
    LayRoad,
    MoveIsland,

    /// <summary>Levels the chosen site one corner step at a time (10A8:173B), then tries to build again.</summary>
    Level,
}

/// <summary>What an island is short of; the order is that of the rows in <c>COMPBAU.DAT</c> (DS:70CE).</summary>
public enum OpponentNeed
{
    Transport,
    Energy,
    Water,
    Waste,
    Nature,
    Attraction,
    Shop,
    Sport,
    Gastronomy,
    Rental,
    Lodging,
}

public sealed record MapPoint(int Row, int Col);

/// <summary>An end of a road from which a computer player may build on in a direction (0..3).</summary>
public sealed record RoadEnd(int Row, int Col, int Direction);

/// <summary>Accounts and working memory of one computer player; saved with the game.</summary>
public sealed class Opponent
{
    /// <summary>Owner layer value, 2..8.</summary>
    public int Owner { get; set; }

    public long Money { get; set; }

    public long Loan { get; set; }

    /// <summary>Out of business: the worth fell below the maximum debt.</summary>
    public bool Bankrupt { get; set; }

    /// <summary>The last loan was refused.</summary>
    public bool CreditExhausted { get; set; }

    public OpponentStrategy Strategy { get; set; } = OpponentStrategy.Manage;

    public OpponentStep Step { get; set; } = OpponentStep.FindFirstIsland;

    public OpponentNeed Need { get; set; }

    public int Type { get; set; }

    /// <summary>Where the player is working: the last building site or the end of the last road.</summary>
    public MapPoint Position { get; set; } = new(125, 125);

    /// <summary>The road cell next to which a site is looked for.</summary>
    public MapPoint Anchor { get; set; } = new(125, 125);

    public MapPoint RoadStart { get; set; } = new(125, 125);

    public int Direction { get; set; }

    /// <summary>On a new island: the first building needs no road.</summary>
    public bool NewSettlement { get; set; }

    /// <summary>The first road of a new settlement still has to be laid.</summary>
    public bool FirstRoad { get; set; }

    public int RoadTries { get; set; }

    /// <summary>Attempts to build at the chosen site; the second failure gives the site up.</summary>
    public int BuildTries { get; set; }

    /// <summary>The height the site is being levelled to, once chosen.</summary>
    public int? LevelHeight { get; set; }

    public int PlanTries { get; set; }

    public int IslandTries { get; set; }

    public int Waited { get; set; }

    public int MaintenanceTurns { get; set; }

    /// <summary>Starting points around the first building of a settlement.</summary>
    public List<RoadEnd> SettlementEnds { get; set; } = [];

    public List<RoadEnd> RoadEnds { get; set; } = [];
}

/// <summary>Figures of a computer player for display.</summary>
public sealed record OpponentSummary(int Owner, long Money, long Loan, long TotalWorth, int Buildings, int Beds, bool Bankrupt);
