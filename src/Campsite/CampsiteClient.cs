using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Campsite;

/// <summary>Connection to a Campsite server: sync, device pairing, encryption keys. Thread-compatible (one operation at a time).</summary>
public sealed partial class CampsiteClient : IDisposable
{
    internal const string Version = "0.2";
    internal const string KeyRemotePath = ".campsite/key";

    readonly CampsiteConfig cfg;
    readonly HttpClient http;
    readonly string serverUrl, davUrl;
    byte[]? master;

    public CampsiteClient(CampsiteConfig config)
    {
        cfg = config ?? throw new ArgumentNullException(nameof(config));
        var u = cfg.ServerUrl ?? "";
        bool https = u.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!https && !(cfg.AllowHttp && u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            throw new CampsiteException(CsStatus.ErrArg, "server URL must start with https://");
        if (!u.EndsWith('/')) u += "/";
        if (u.EndsWith("/dav/", StringComparison.Ordinal)) u = u[..^4];
        serverUrl = u;
        davUrl = u + "dav/";

        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = true };
        if (cfg.InsecureSkipVerify)
            handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        else if (cfg.CaBundlePath is not null)
        {
            var extra = new X509Certificate2Collection();
            extra.ImportFromPemFile(cfg.CaBundlePath);
            handler.ServerCertificateCustomValidationCallback = (_, cert, _, errors) =>
            {
                if (cert is null) return false;
                using var chain = new X509Chain();
                chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.CustomTrustStore.AddRange(extra);
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                return (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0 && chain.Build(cert);
            };
        }
        http = new HttpClient(handler, true) { Timeout = cfg.RequestTimeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("libcampsite-dotnet/" + Version);
        http.DefaultRequestHeaders.ExpectContinue = false;
        if (cfg.User is not null && cfg.Token is not null)
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes(cfg.User + ":" + cfg.Token)));
        LoadLocalKey();
    }

    public void Dispose()
    {
        http.Dispose();
        Forget(false);
    }

    // ---------- HTTP ----------

    internal static CsStatus FromHttp(int s) => s switch
    {
        401 or 403 => CsStatus.ErrAuth,
        507 => CsStatus.ErrQuota,
        413 => CsStatus.ErrTooLarge,
        >= 200 and < 300 => CsStatus.Ok,
        _ => CsStatus.ErrServer,
    };

    internal string DavUrl(string key) =>
        davUrl + string.Join('/', key.Split('/').Select(Uri.EscapeDataString));

    internal readonly record struct Resp(int Status, byte[] Body);

    /// <summary>Sends a request. A response body goes into <paramref name="sink"/> if given, else is returned (max. 8 MiB).</summary>
    internal async Task<Resp> SendAsync(string method, string url, HttpContent? content = null, bool ifNoneMatchAny = false,
        Stream? sink = null, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(new HttpMethod(method), url) { Content = content };
        if (ifNoneMatchAny) req.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        try
        {
            using var rsp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            var status = (int)rsp.StatusCode;
            if (sink is not null)
            {
                await rsp.Content.CopyToAsync(sink, ct).ConfigureAwait(false);
                return new Resp(status, Array.Empty<byte>());
            }
            using var ms = new MemoryStream();
            await using var s = await rsp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var buf = new byte[8192];
            int n;
            while ((n = await s.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                if (ms.Length + n > 8 * 1024 * 1024) throw new CampsiteException(CsStatus.ErrProto, "response too large");
                ms.Write(buf, 0, n);
            }
            return new Resp(status, ms.ToArray());
        }
        catch (HttpRequestException e) when (IsTls(e)) { throw new CampsiteException(CsStatus.ErrTls, e.Message, e); }
        catch (HttpRequestException e) { throw new CampsiteException(CsStatus.ErrNet, $"{method} {url}: {e.Message}", e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested) { throw new CampsiteException(CsStatus.ErrNet, "timeout", e); }
        catch (IOException e) { throw new CampsiteException(CsStatus.ErrNet, e.Message, e); }
    }

    static bool IsTls(Exception e)
    {
        for (var x = e; x is not null; x = x.InnerException!)
            if (x is AuthenticationException) return true;
        return false;
    }

    async Task<CsStatus> MkcolAsync(string key, CancellationToken ct)
    {
        var r = await SendAsync("MKCOL", DavUrl(key), ct: ct).ConfigureAwait(false);
        if (r.Status is >= 200 and < 300 or 405) return CsStatus.Ok;
        var st = FromHttp(r.Status);
        return st == CsStatus.Ok ? CsStatus.ErrServer : st;
    }

    // ---------- local key ----------

    string? MasterKeyPath => cfg.StateDir is null ? null : Path.Combine(cfg.StateDir, "master.key");

    void LoadLocalKey()
    {
        var p = MasterKeyPath;
        if (p is null || !File.Exists(p)) return;
        try
        {
            var d = Util.ParseKv(File.ReadAllText(p));
            var k = new byte[32];
            if (d.TryGetValue("key", out var h) && Util.TryUnhex(h, k)) master = k;
        }
        catch (IOException) { }
    }

    void SaveLocalKey()
    {
        var p = MasterKeyPath ?? throw new CampsiteException(CsStatus.ErrArg, "StateDir required");
        try { Util.WriteAtomic(p, Encoding.ASCII.GetBytes($"key={Util.Hex(master!)}\n"), privateFile: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { throw new CampsiteException(CsStatus.ErrIo, e.Message, e); }
    }

    void Forget(bool deleteFile)
    {
        if (master is not null) CryptographicOperations.ZeroMemory(master);
        master = null;
        var p = MasterKeyPath;
        if (deleteFile && p is not null) try { File.Delete(p); } catch (IOException) { }
    }

    // ---------- encryption API ----------

    /// <summary>True if the key is loaded on this device (sync of encrypted directories possible).</summary>
    public bool EncryptionReady => master is not null;

    /// <summary>Remove the key from this device (e.g. on logout). Does not touch the server.</summary>
    public void ForgetEncryptionKey() => Forget(true);

    public async Task<bool> RemoteKeyExistsAsync(CancellationToken ct = default) =>
        await FetchKeyFileAsync(ct).ConfigureAwait(false) is not null;

    async Task<string?> FetchKeyFileAsync(CancellationToken ct)
    {
        var r = await SendAsync("GET", DavUrl(KeyRemotePath), ct: ct).ConfigureAwait(false);
        if (r.Status == 404) return null;
        var st = FromHttp(r.Status);
        if (st != CsStatus.Ok) throw new CampsiteException(st, $"GET {KeyRemotePath} -> HTTP {r.Status}");
        return Encoding.UTF8.GetString(r.Body);
    }

    async Task PutKeyFileAsync(string text, bool onlyNew, CancellationToken ct)
    {
        var st = await MkcolAsync(".campsite", ct).ConfigureAwait(false);
        if (st != CsStatus.Ok) throw new CampsiteException(st);
        var r = await SendAsync("PUT", DavUrl(KeyRemotePath), new StringContent(text, new UTF8Encoding(false), "text/plain"),
            ifNoneMatchAny: onlyNew, ct: ct).ConfigureAwait(false);
        if (r.Status == 412) throw new CampsiteException(CsStatus.ErrKeyExists);
        var s2 = FromHttp(r.Status);
        if (s2 != CsStatus.Ok) throw new CampsiteException(s2, $"PUT {KeyRemotePath} -> HTTP {r.Status}");
    }

    /// <summary>First device: create a master key, wrap it with the passphrase, upload it. Takes ~1 s (more on handhelds): do not call on the UI thread.</summary>
    public async Task SetupEncryptionAsync(string passphrase, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(passphrase) || cfg.StateDir is null) throw new CampsiteException(CsStatus.ErrArg);
        var key = RandomNumberGenerator.GetBytes(32);
        var text = await Task.Run(() => CsCrypto.WrapKey(key, passphrase, CsCrypto.IterDefault), ct).ConfigureAwait(false);
        await PutKeyFileAsync(text, true, ct).ConfigureAwait(false);
        master = key;
        SaveLocalKey();
    }

    /// <summary>Further devices: download the key file, unwrap with the passphrase, store locally (mode 0600).</summary>
    public async Task UnlockEncryptionAsync(string passphrase, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(passphrase) || cfg.StateDir is null) throw new CampsiteException(CsStatus.ErrArg);
        var text = await FetchKeyFileAsync(ct).ConfigureAwait(false)
            ?? throw new CampsiteException(CsStatus.ErrKey, "no key file on the server - run setup first");
        master = await Task.Run(() => CsCrypto.UnwrapKey(text, passphrase), ct).ConfigureAwait(false);
        SaveLocalKey();
    }

    /// <summary>Re-wrap the same master key with a new passphrase; no file is re-encrypted.</summary>
    public async Task ChangePassphraseAsync(string oldPassphrase, string newPassphrase, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(newPassphrase)) throw new CampsiteException(CsStatus.ErrArg);
        var text = await FetchKeyFileAsync(ct).ConfigureAwait(false) ?? throw new CampsiteException(CsStatus.ErrKey);
        var key = await Task.Run(() => CsCrypto.UnwrapKey(text, oldPassphrase), ct).ConfigureAwait(false);
        try
        {
            var wrapped = await Task.Run(() => CsCrypto.WrapKey(key, newPassphrase, CsCrypto.IterDefault), ct).ConfigureAwait(false);
            await PutKeyFileAsync(wrapped, false, ct).ConfigureAwait(false); // the old version stays in the server history
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
}
