using OpenHolidayIsland.Core.Platform;
using OpenHolidayIsland.Core.Updates;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>Search for a newer version and its installation (not in the original); see <see cref="UpdateChecker"/>.</summary>
public sealed partial class GameUi
{
    private static readonly HttpClient UpdateHttp = new() { Timeout = TimeSpan.FromMinutes(10) };
    private Task<ReleaseInfo?>? _updateCheck;
    private Task<string>? _updateDownload;
    private bool _updateAsked;

    public static string CurrentVersion => AppPaths.Version;

    /// <summary>A newer version that was found, or null.</summary>
    public ReleaseInfo? AvailableUpdate { get; private set; }

    /// <summary>One line for the options: what the search or installation is doing.</summary>
    public string UpdateStatus { get; private set; } = string.Empty;

    /// <summary>The folder with the checked new version, ready to be put in place; set when the game should restart.</summary>
    public string? StagedUpdate { get; private set; }

    /// <summary>Starts the search once (not with --no-update-check, not when switched off in the options).</summary>
    public void StartUpdateCheck(bool disabledByCommandLine)
    {
        if (_updateAsked || disabledByCommandLine || !Settings.CheckUpdates || UpdateVersion.TryParse(CurrentVersion) is not { } current)
        {
            return;
        }

        _updateAsked = true;
        var checker = new UpdateChecker(UpdateHttp);
        _updateCheck = checker.CheckAsync(current, Settings.UpdatePrereleases || current.IsPrerelease, UpdateChecker.CurrentPlatform);
    }

    /// <summary>Downloads, checks and unpacks the found version; when done <see cref="StagedUpdate"/> is set and the host restarts.</summary>
    public void InstallUpdate()
    {
        if (AvailableUpdate is not { } release || _updateDownload is not null)
        {
            return;
        }

        UpdateStatus = "Lade …";
        var folder = Path.Combine(SaveDirectory, "update");
        _updateDownload = Task.Run(async () =>
        {
            var file = await UpdatePackage.DownloadAsync(UpdateHttp, release, folder).ConfigureAwait(false);
            return UpdatePackage.Extract(file, Path.Combine(folder, "staged"));
        });
        Invalidate();
    }

    private void PollUpdates()
    {
        if (_updateCheck is { IsCompleted: true } check)
        {
            _updateCheck = null;
            AvailableUpdate = check.IsCompletedSuccessfully ? check.Result : null;
            UpdateStatus = AvailableUpdate is { } found ? $"Neu: {found.Version}" : string.Empty;
            Invalidate();
        }

        if (_updateDownload is { IsCompleted: true } download)
        {
            _updateDownload = null;
            if (download.IsCompletedSuccessfully)
            {
                StagedUpdate = download.Result;
                UpdateStatus = "Fertig, Neustart …";
                Quit();
            }
            else
            {
                UpdateStatus = "Fehlgeschlagen";
            }

            Invalidate();
        }
    }
}
