namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// Chances and sizes of the rules that the debug menu can change while a game runs (not saved). The defaults
/// are the values the game plays with; where the original has them, see ANALYSE.md.
/// </summary>
public sealed class SimulationTuning
{
    /// <summary>
    /// Steps shared by all computer players per day; 0 keeps the rhythm of the original (about 3.4 a day, see
    /// <c>GameState.OpponentStepsOn</c>).
    /// </summary>
    public int OpponentStepsPerDay { get; set; }

    public int OpponentIslandArea { get; set; } = 200;

    public int OpponentRoadSegment { get; set; } = 5;

    public int OpponentLodgingLocation { get; set; } = 180;

    public int AuctionCallPause { get; set; } = 10;

    public int AuctionCallChance { get; set; } = 20;

    public int AuctionBidChance { get; set; } = 30;

    public int SabotageFailurePercent { get; set; } = 30;

    public int SabotageCaughtPenalty { get; set; } = 50;

    public int SabotageLocation { get; set; } = 60;

    public int SharkRadius { get; set; } = 10;

    public int ContestLocation { get; set; } = 160;

    public int QuakeHits { get; set; } = 100;

    public int OilLocation { get; set; } = 50;

    public int OilRadius { get; set; } = 30;

    public int WonderUsePercent { get; set; } = 80;
}
