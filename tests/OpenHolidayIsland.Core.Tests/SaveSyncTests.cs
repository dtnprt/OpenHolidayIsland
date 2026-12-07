using OpenHolidayIsland.Core.Sync;

namespace OpenHolidayIsland.Core.Tests;

public sealed class SaveSyncTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ohi-sync-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    internal static void Settle(SaveSync sync)
    {
        for (var i = 0; i < 500 && (sync.Busy || sync.Pairing is not null || sync.Status == "Kopple …"); i++)
        {
            Thread.Sleep(5);
            sync.Poll();
        }

        sync.Finish(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Pairing_stores_the_account_and_syncs_at_once()
    {
        var backend = new FakeSyncBackend();
        var folder = Path.Combine(_root, "games");
        var state = Path.Combine(_root, "campsite");
        var sync = new SaveSync(backend, folder, state);
        Assert.Null(sync.Account);
        sync.Request(); // not paired: nothing happens
        Assert.False(sync.Busy);

        var changed = 0;
        sync.FilesChanged += () => changed++;
        sync.Pair("saves.example.org", "Test");
        Settle(sync);
        Assert.Equal(new SyncAccount("https://saves.example.org", "anna", "geheim"), sync.Account);
        Assert.Equal(1, backend.Runs);
        Assert.Equal(1, changed);
        Assert.True(File.Exists(Path.Combine(folder, "Vom Server.ohsave")));
        Assert.StartsWith("Abgeglichen", sync.Status, StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(state, "credentials")));
        }

        // a new start knows the device; after disconnecting it does not
        Assert.Equal(sync.Account, new SaveSync(backend, folder, state).Account);
        sync.Disconnect();
        Assert.Null(new SaveSync(backend, folder, state).Account);
    }

    [Fact]
    public void Conflicts_wait_for_a_choice_and_failures_are_shown()
    {
        var backend = new FakeSyncBackend();
        var sync = new SaveSync(backend, Path.Combine(_root, "games"), Path.Combine(_root, "campsite"));
        sync.Pair("http://localhost:8080", "Test");
        backend.Conflicting.Add("Insel.ohsave");
        Settle(sync);
        Assert.Equal(["Insel.ohsave"], sync.Conflicts);
        Assert.Contains("1 Konflikt", sync.Status, StringComparison.Ordinal);

        sync.Choose("Insel.ohsave", SyncChoice.KeepServer);
        Assert.Empty(sync.Conflicts);
        sync.Request();
        Settle(sync);
        Assert.Equal(SyncChoice.KeepServer, backend.Decided["Insel.ohsave"]);
        Assert.Empty(sync.Conflicts);

        backend.Error = "Server nicht erreichbar";
        sync.Request();
        sync.Request(); // runs again after the first one
        Settle(sync);
        Settle(sync);
        Assert.True(sync.Failed);
        Assert.Contains("Server nicht erreichbar", sync.Status, StringComparison.Ordinal);
        Assert.Equal(4, backend.Runs);
    }

    [Theory]
    [InlineData("http://localhost:8080/", true)]
    [InlineData("http://127.0.0.1/", true)]
    [InlineData("http://saves.example.org/", false)]
    [InlineData("https://saves.example.org/", false)]
    public void Plain_http_only_to_this_computer(string server, bool allowed) =>
        Assert.Equal(allowed, CampsiteBackend.AllowsHttp(server));

    [Fact]
    public void The_remote_folder_is_a_valid_campsite_prefix()
    {
        Assert.Matches("^[a-z0-9._-]+(/[a-z0-9._-]+)*$", CampsiteBackend.RemotePrefix);
        Assert.StartsWith("engines/", CampsiteBackend.RemotePrefix, StringComparison.Ordinal);
    }
}

internal sealed class FakeSyncBackend : ISaveSyncBackend
{
    public int Polls { get; set; }

    public int ConfirmAfter { get; set; } = 2;

    public List<string> Conflicting { get; } = [];

    public Dictionary<string, SyncChoice> Decided { get; } = [];

    public int Runs { get; private set; }

    public string? Error { get; set; }

    public Task<SyncPairing> PairStartAsync(string server, string deviceName, CancellationToken cancel) =>
        Task.FromResult(new SyncPairing(server, "K7QM-4XPD", server + "/pair", TimeSpan.FromMilliseconds(1), DateTime.UtcNow.AddMinutes(1), new object()));

    public Task<SyncAccount?> PairPollAsync(SyncPairing pairing, CancellationToken cancel) =>
        Task.FromResult(++Polls >= ConfirmAfter ? new SyncAccount(pairing.Server, "anna", "geheim") : null);

    public Task<SyncOutcome> SyncAsync(SyncAccount account, string folder, string stateDirectory, Func<string, SyncChoice> conflict, CancellationToken cancel)
    {
        Runs++;
        var open = new List<string>();
        foreach (var key in Conflicting)
        {
            var choice = conflict(key);
            if (choice == SyncChoice.Skip)
            {
                open.Add(key);
            }
            else
            {
                Decided[key] = choice;
            }
        }

        Conflicting.RemoveAll(Decided.ContainsKey);
        File.WriteAllText(Path.Combine(folder, "Vom Server.ohsave"), "x");
        return Task.FromResult(new SyncOutcome(1, 1, 0, open, 0, Error));
    }
}
