using System.Net;
using Campsite;

namespace OpenHolidayIsland.Core.Sync;

/// <summary>The save sync over a Campsite server (library in <c>src/Campsite</c>).</summary>
public sealed class CampsiteBackend : ISaveSyncBackend
{
    /// <summary>Remote folder of our saves; never change it, or the saves of all devices are gone from view.</summary>
    public const string RemotePrefix = "engines/openholidayisland/saves";

    public async Task<SyncPairing> PairStartAsync(string server, string deviceName, CancellationToken cancel)
    {
        var pairing = await Wrap(() => CampsiteClient.PairStartAsync(Config(server), deviceName, cancel)).ConfigureAwait(false);
        return new SyncPairing(server, pairing.Code, pairing.Url, TimeSpan.FromSeconds(pairing.Interval), DateTime.UtcNow.AddSeconds(pairing.ExpiresIn), pairing);
    }

    public async Task<SyncAccount?> PairPollAsync(SyncPairing pairing, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(pairing);
        var result = await Wrap(() => CampsiteClient.PairPollAsync(Config(pairing.Server), (Pairing)pairing.Handle, cancel)).ConfigureAwait(false);
        return result is { } done ? new SyncAccount(pairing.Server, done.User, done.Token) : null;
    }

    public async Task<SyncOutcome> SyncAsync(SyncAccount account, string folder, string stateDirectory, Func<string, SyncChoice> conflict, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(account);
        var config = Config(account.Server);
        config.User = account.User;
        config.Token = account.Token;
        config.StateDir = stateDirectory;
        var conflicts = new List<string>();
        CampsiteClient client;
        try
        {
            client = new CampsiteClient(config);
        }
        catch (CampsiteException ex)
        {
            return new SyncOutcome(0, 0, 0, [], 0, Describe(ex.Status, ex.Message));
        }

        using var owned = client;
        var options = new SyncOptions
        {
            OnConflict = key =>
            {
                var choice = conflict(key);
                if (choice == SyncChoice.Skip)
                {
                    lock (conflicts)
                    {
                        conflicts.Add(key);
                    }
                }

                return choice switch
                {
                    SyncChoice.KeepLocal => Resolution.KeepLocal,
                    SyncChoice.KeepServer => Resolution.KeepServer,
                    _ => Resolution.Skip,
                };
            },
        };
        var result = await client.SyncAsync([new SyncDir(folder, RemotePrefix)], options, cancel).ConfigureAwait(false);
        var error = result.Status < 0 ? Describe(result.Status, result.Error) : null;
        return new SyncOutcome(result.Uploaded, result.Downloaded, result.DeletedLocal + result.DeletedRemote, conflicts, result.Errors, error);
    }

    /// <summary>Plain http only to this computer (a test server); everything else needs https.</summary>
    public static bool AllowsHttp(string server) =>
        Uri.TryCreate(server, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp &&
        (uri.IsLoopback || (IPAddress.TryParse(uri.Host, out var ip) && IPAddress.IsLoopback(ip)));

    private static CampsiteConfig Config(string server) => new() { ServerUrl = server, AllowHttp = AllowsHttp(server) };

    private static async Task<T> Wrap<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (CampsiteException ex)
        {
            throw new SaveSyncException(Describe(ex.Status, ex.Message), ex);
        }
    }

    private static string Describe(CsStatus status, string? detail) => status switch
    {
        CsStatus.ErrNet => "Server nicht erreichbar",
        CsStatus.ErrTls => "Sichere Verbindung fehlgeschlagen",
        CsStatus.ErrAuth => "Zugang ungültig, bitte neu koppeln",
        CsStatus.ErrQuota => "Speicherplatz auf dem Server voll",
        CsStatus.ErrPairExpired => "Code abgelaufen",
        CsStatus.ErrArg when detail?.Contains("http", StringComparison.OrdinalIgnoreCase) == true => "Server braucht https://",
        _ => $"{status.Describe()}{(string.IsNullOrEmpty(detail) ? string.Empty : $" ({detail})")}",
    };
}

/// <summary>A failed request to the sync server, with a message for the player.</summary>
public sealed class SaveSyncException : Exception
{
    public SaveSyncException()
    {
    }

    public SaveSyncException(string message)
        : base(message)
    {
    }

    public SaveSyncException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
