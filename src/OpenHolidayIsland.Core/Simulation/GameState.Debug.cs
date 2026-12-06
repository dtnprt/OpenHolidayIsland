namespace OpenHolidayIsland.Core.Simulation;

/// <summary>What the debug menu changes in a running game (not in the original; nothing of it is saved).</summary>
public sealed partial class GameState
{
    public SimulationTuning Tuning { get; } = new();

    /// <summary>Opens the auction of the wonder announced by the given news group (see <c>AuctionGoods</c>).</summary>
    public bool DebugOpenAuction(int group)
    {
        if (!AuctionGoods.TryGetValue(group, out var goods))
        {
            return false;
        }

        OpenBuildingAuction(group, EventKind.Contest, goods.Type, goods.Result, 5_000_000L * Economy.CurrencyFactor);
        return true;
    }

    internal void DebugSetMoney(long value) => Money = value;

    internal void DebugSetLoan(long value) => Loan = Math.Max(0, value);

    internal void DebugSetMaxDebt(long value) => MaxDebt = Math.Max(0, value);

    internal void DebugSetReputation(int value) => Reputation = Math.Clamp(value, 0, 100);

    internal void DebugSetOpponent(int owner, long? money = null, long? loan = null)
    {
        if (OpponentOf(owner) is { } o)
        {
            o.Money = money ?? o.Money;
            o.Loan = Math.Max(0, loan ?? o.Loan);
        }
    }
}
