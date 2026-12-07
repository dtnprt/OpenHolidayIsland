using System.Text;

namespace OpenHolidayIsland.Core.Sync;

/// <summary>
/// Sync of the saves with a server (not original): pairing of the device, runs in the background, status and conflicts for
/// the interface. Everything is called from the game's thread; <see cref="Poll"/> collects finished work there.
/// </summary>
public sealed class SaveSync
{
    private readonly ISaveSyncBackend _backend;
    private readonly string _stateDirectory;
    private readonly Dictionary<string, SyncChoice> _choices = [];
    private Task<SyncOutcome>? _run;
    private Task<SyncAccount?>? _pairing;
    private CancellationTokenSource? _pairingCancel;
    private bool _again;

    public SaveSync(ISaveSyncBackend backend, string folder, string stateDirectory)
    {
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateDirectory);
        _backend = backend;
        Folder = folder;
        _stateDirectory = stateDirectory;
        Account = LoadAccount();
    }

    /// <summary>The folder that is synchronised (only saves, nothing else).</summary>
    public string Folder { get; }

    private string CredentialsFile => Path.Combine(_stateDirectory, "credentials");

    /// <summary>The account of this device, or null when it is not paired.</summary>
    public SyncAccount? Account { get; private set; }

    /// <summary>The running pairing: its code is shown to the player.</summary>
    public SyncPairing? Pairing { get; private set; }

    public bool Busy => _run is not null;

    /// <summary>One line for the interface.</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>The last run failed (the status says why).</summary>
    public bool Failed { get; private set; }

    /// <summary>Saves changed on this and another device; they wait for a choice.</summary>
    public IReadOnlyList<string> Conflicts { get; private set; } = [];

    public DateTime? LastSync { get; private set; }

    /// <summary>Called on the game's thread after a run brought files from the server.</summary>
    public event Action? FilesChanged;

    /// <summary>Starts pairing with <paramref name="server"/>; the code appears in <see cref="Pairing"/>.</summary>
    public void Pair(string server, string deviceName)
    {
        server = server.Trim();
        if (_pairing is not null || server.Length == 0)
        {
            return;
        }

        if (!server.Contains("://", StringComparison.Ordinal))
        {
            server = "https://" + server;
        }

        _pairingCancel = new CancellationTokenSource();
        var cancel = _pairingCancel.Token;
        Status = "Kopple …";
        Failed = false;
        _pairing = Task.Run(async () =>
        {
            var pairing = await _backend.PairStartAsync(server, deviceName, cancel).ConfigureAwait(false);
            Pairing = pairing;
            while (DateTime.UtcNow < pairing.Expires)
            {
                await Task.Delay(pairing.Interval, cancel).ConfigureAwait(false);
                if (await _backend.PairPollAsync(pairing, cancel).ConfigureAwait(false) is { } account)
                {
                    return account;
                }
            }

            throw new SaveSyncException("Code abgelaufen");
        }, cancel);
    }

    public void CancelPairing()
    {
        _pairingCancel?.Cancel();
    }

    /// <summary>Forgets the account of this device (the saves stay on both sides).</summary>
    public void Disconnect()
    {
        CancelPairing();
        Account = null;
        Conflicts = [];
        Status = "Getrennt";
        Failed = false;
        try
        {
            File.Delete(CredentialsFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"Zugang nicht gelöscht: {ex.Message}";
        }
    }

    /// <summary>Decides a conflict; it is carried out on the next run.</summary>
    public void Choose(string key, SyncChoice choice)
    {
        _choices[key] = choice;
        Conflicts = Conflicts.Where(c => c != key).ToList();
    }

    /// <summary>A run in the background; while one runs, one more follows it.</summary>
    public void Request()
    {
        if (Account is not { } account)
        {
            return;
        }

        if (_run is not null)
        {
            _again = true;
            return;
        }

        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(_stateDirectory);
        var choices = new Dictionary<string, SyncChoice>(_choices);
        _choices.Clear();
        Status = "Gleiche ab …";
        _run = Task.Run(() => _backend.SyncAsync(account, Folder, _stateDirectory, key => choices.GetValueOrDefault(key), CancellationToken.None));
    }

    /// <summary>Waits for the running work, at most <paramref name="limit"/> (when the game ends).</summary>
    public void Finish(TimeSpan limit)
    {
        try
        {
            _run?.Wait(limit);
        }
        catch (AggregateException)
        {
        }

        Poll();
    }

    /// <summary>Takes over finished work; true when something changed for the interface.</summary>
    public bool Poll()
    {
        var changed = false;
        if (_pairing is { IsCompleted: true } pairing)
        {
            _pairing = null;
            Pairing = null;
            _pairingCancel?.Dispose();
            _pairingCancel = null;
            changed = true;
            if (pairing.IsCompletedSuccessfully && pairing.Result is { } account)
            {
                SaveAccount(account);
                Account = account;
                Status = "Gekoppelt";
                Failed = false;
                Request();
            }
            else
            {
                Failed = !pairing.IsCanceled;
                Status = pairing.IsCanceled ? string.Empty : $"Koppeln fehlgeschlagen: {Reason(pairing.Exception)}";
            }
        }

        if (_run is { IsCompleted: true } run)
        {
            _run = null;
            changed = true;
            if (run.IsCompletedSuccessfully && run.Result.Error is null)
            {
                var outcome = run.Result;
                LastSync = DateTime.Now;
                Conflicts = outcome.Conflicts;
                Failed = outcome.Failed > 0;
                Status = Describe(outcome);
                if (outcome.Downloaded > 0 || outcome.Deleted > 0)
                {
                    FilesChanged?.Invoke();
                }
            }
            else
            {
                Failed = true;
                Status = $"Abgleich fehlgeschlagen: {(run.IsCompletedSuccessfully ? run.Result.Error : Reason(run.Exception))}";
            }

            if (_again)
            {
                _again = false;
                Request();
            }
        }

        return changed;
    }

    private static string Describe(SyncOutcome outcome)
    {
        var parts = new List<string>();
        if (outcome.Uploaded > 0)
        {
            parts.Add($"{outcome.Uploaded} hochgeladen");
        }

        if (outcome.Downloaded > 0)
        {
            parts.Add($"{outcome.Downloaded} geholt");
        }

        if (outcome.Deleted > 0)
        {
            parts.Add($"{outcome.Deleted} gelöscht");
        }

        if (outcome.Conflicts.Count > 0)
        {
            parts.Add($"{outcome.Conflicts.Count} Konflikt{(outcome.Conflicts.Count == 1 ? string.Empty : "e")}");
        }

        if (outcome.Failed > 0)
        {
            parts.Add($"{outcome.Failed} fehlgeschlagen");
        }

        return parts.Count == 0 ? "Abgeglichen" : "Abgeglichen: " + string.Join(", ", parts);
    }

    private static string Reason(AggregateException? error) => error?.InnerException switch
    {
        SaveSyncException sync => sync.Message,
        HttpRequestException => "Server nicht erreichbar",
        TaskCanceledException => "Zeitüberschreitung",
        { } other => other.Message,
        null => "unbekannt",
    };

    // Same file as the Campsite library writes (key=value), readable only for the user.
    private void SaveAccount(SyncAccount account)
    {
        Directory.CreateDirectory(_stateDirectory);
        var text = $"server={account.Server}\nuser={account.User}\ntoken={account.Token}\n";
        var temporary = CredentialsFile + ".tmp";
        File.WriteAllText(temporary, string.Empty);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.WriteAllText(temporary, text, new UTF8Encoding(false));
        File.Move(temporary, CredentialsFile, overwrite: true);
    }

    private SyncAccount? LoadAccount()
    {
        try
        {
            if (!File.Exists(CredentialsFile))
            {
                return null;
            }

            var values = File.ReadAllLines(CredentialsFile)
                .Select(l => l.Split('=', 2))
                .Where(p => p.Length == 2)
                .ToDictionary(p => p[0].Trim(), p => p[1].Trim());
            return values.TryGetValue("server", out var server) && values.TryGetValue("user", out var user) && values.TryGetValue("token", out var token)
                ? new SyncAccount(server, user, token)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status = $"Zugang nicht lesbar: {ex.Message}";
            return null;
        }
    }
}
