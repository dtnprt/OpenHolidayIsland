using System.Diagnostics;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Fast forward to the next event (not original): days pass as fast as the computer allows, until a news item
/// comes, a window opens, the game ends or a year has passed.
/// </summary>
public sealed partial class GameUi
{
    // Milliseconds of each frame spent on days, so that the screen stays alive.
    private const double FastForwardBudget = 12;

    private int _fastForwardNews;
    private DateOnly _fastForwardEnd;
    private Simulation.GoalStatus _fastForwardGoal;

    /// <summary>Days pass at full speed until something happens.</summary>
    public bool FastForwarding { get; private set; }

    /// <summary>Starts fast forward to the next event, or stops it.</summary>
    public void FastForward()
    {
        if (State is null || FastForwarding)
        {
            FastForwarding = false;
            Invalidate();
            return;
        }

        if (Paused)
        {
            SetPaused(false);
        }

        _fastForwardNews = News.Count;
        _fastForwardEnd = State.Date.AddYears(1);
        _fastForwardGoal = State.GoalStatus;
        FastForwarding = true;
        ShowMessage("Vorspulen bis zum nächsten Ereignis …");
    }

    private void RunFastForward()
    {
        var clock = Stopwatch.StartNew();
        while (FastForwarding && clock.Elapsed.TotalMilliseconds < FastForwardBudget)
        {
            StepDay();
            if (State is null || News.Count != _fastForwardNews || _unseen.Count > 0 || _windows.Any(w => w.Modal) ||
                State.GoalStatus != _fastForwardGoal || State.Date >= _fastForwardEnd)
            {
                FastForwarding = false;
                Message = string.Empty;
            }
        }

        Invalidate();
    }
}
