using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Saving without being asked (not in the original): while the game runs, at the start of a month, quarter or
/// year, keeping the last few states; and when the game is left.
/// </summary>
public sealed partial class GameUi
{
    /// <summary>The save written when the game is left or given up.</summary>
    public const string ExitSave = "Autosave (Beenden)";

    /// <summary>The periodic saves; number 1 is the newest.</summary>
    public static string AutoSaveName(int number) => $"Autosave {number}";

    private void AutoSaveAfterDay(int monthBefore)
    {
        var month = State!.Date.Month;
        var due = month != monthBefore && Settings.AutoSave switch
        {
            AutoSaveInterval.Month => true,
            AutoSaveInterval.Quarter => month % 3 == 1,
            AutoSaveInterval.Year => month == 1,
            _ => false,
        };
        if (due)
        {
            WriteAutoSave(AutoSaveName(1), Math.Max(1, Settings.AutoSaveKeep));
        }
    }

    private void AutoSaveOnLeaving()
    {
        if (Settings.AutoSave != AutoSaveInterval.Off)
        {
            WriteAutoSave(ExitSave, 1);
        }
    }

    private void WriteAutoSave(string name, int keep)
    {
        // a lost game must not push the states before it out
        if (State is null || State.GoalStatus == GoalStatus.Lost)
        {
            return;
        }

        string FileOf(string save) => Path.Combine(GamesDirectory, save + ".ohsave");
        try
        {
            Directory.CreateDirectory(GamesDirectory);
            var fresh = FileOf(name) + ".tmp"; // complete before it replaces anything; the sync leaves .tmp out
            using (var stream = File.Create(fresh))
            {
                State.Save(stream, SavePreview());
            }

            for (var older = keep - 1; older >= 1; older--)
            {
                if (File.Exists(FileOf(AutoSaveName(older))))
                {
                    File.Move(FileOf(AutoSaveName(older)), FileOf(AutoSaveName(older + 1)), overwrite: true);
                }
            }

            File.Move(fresh, FileOf(name), overwrite: true);
            SyncNow(automatic: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowMessage($"Auto-Save fehlgeschlagen: {ex.Message}");
        }
    }
}
