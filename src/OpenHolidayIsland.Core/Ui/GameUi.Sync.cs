using OpenHolidayIsland.Core.Sync;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Saves live in their own folder and can be kept in step with a Campsite server (not original): at the start, after
/// saving, after the auto-save and when the game ends, always in the background.
/// </summary>
public sealed partial class GameUi
{
    /// <summary>Our saves (and nothing else, so that only they are synchronised).</summary>
    public string GamesDirectory => Path.Combine(SaveDirectory, "games");

    /// <summary>Sync of the saves with a server.</summary>
    public SaveSync Sync { get; private set; } = null!;

    private void StartSync(ISaveSyncBackend? backend)
    {
        MoveSavesIntoFolder();
        Sync = new SaveSync(backend ?? new CampsiteBackend(), GamesDirectory, Path.Combine(SaveDirectory, "campsite"));
        Sync.FilesChanged += () =>
        {
            _summaries.Clear();
            Invalidate();
        };
        SyncNow(automatic: true);
    }

    /// <summary>A run in the background, if the device is paired (and, when <paramref name="automatic"/>, wanted).</summary>
    public void SyncNow(bool automatic = false)
    {
        if (!automatic || Settings.SyncAutomatic)
        {
            Sync.Request();
            Invalidate();
        }
    }

    /// <summary>The name of this device on the server.</summary>
    public static string DeviceName => $"OpenHolidayIsland ({Environment.MachineName})";

    private void PollSync()
    {
        if (Sync.Poll())
        {
            Invalidate();
        }
    }

    // Saves of earlier versions lay next to the settings; they move into their folder once.
    private void MoveSavesIntoFolder()
    {
        if (!Directory.Exists(SaveDirectory))
        {
            return;
        }

        try
        {
            foreach (var file in Directory.GetFiles(SaveDirectory, "*.ohsave"))
            {
                Directory.CreateDirectory(GamesDirectory);
                var target = Path.Combine(GamesDirectory, Path.GetFileName(file));
                if (!File.Exists(target))
                {
                    File.Move(file, target);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = $"Spielstände nicht verschoben: {ex.Message}";
        }
    }

    // A save is written beside its place and then renamed, so that the sync never sees half a file (.tmp is left out).
    private static void WriteSafely(string path, Action<Stream> write)
    {
        var temporary = path + ".tmp";
        using (var stream = File.Create(temporary))
        {
            write(stream);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
