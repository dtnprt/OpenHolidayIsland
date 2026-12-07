namespace OpenHolidayIsland.Core.Sync;

/// <summary>A server account of this device (from pairing).</summary>
public sealed record SyncAccount(string Server, string User, string Token);

/// <summary>A running pairing: the user enters <see cref="Code"/> on <see cref="Url"/>.</summary>
public sealed record SyncPairing(string Server, string Code, string Url, TimeSpan Interval, DateTime Expires, object Handle);

/// <summary>What one run did; <see cref="Error"/> is set when it failed as a whole.</summary>
public sealed record SyncOutcome(int Uploaded, int Downloaded, int Deleted, IReadOnlyList<string> Conflicts, int Failed, string? Error);

/// <summary>What to do with a save changed on two devices since the last run.</summary>
public enum SyncChoice
{
    /// <summary>Leave both, ask again next time.</summary>
    Skip,

    /// <summary>The one of this device wins.</summary>
    KeepLocal,

    /// <summary>The one of the server wins.</summary>
    KeepServer,
}

/// <summary>The server side of the save sync; <see cref="CampsiteBackend"/> in the game, a fake in the tests.</summary>
public interface ISaveSyncBackend
{
    Task<SyncPairing> PairStartAsync(string server, string deviceName, CancellationToken cancel);

    /// <summary>One poll: null while the user has not confirmed yet.</summary>
    Task<SyncAccount?> PairPollAsync(SyncPairing pairing, CancellationToken cancel);

    /// <summary>Synchronises <paramref name="folder"/> with the server; <paramref name="conflict"/> decides per file.</summary>
    Task<SyncOutcome> SyncAsync(SyncAccount account, string folder, string stateDirectory, Func<string, SyncChoice> conflict, CancellationToken cancel);
}
