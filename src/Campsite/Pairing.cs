using System.Text;

namespace Campsite;

public sealed partial class CampsiteClient
{
    static async Task<Resp> PostFormAsync(CampsiteClient c, string rel, string body, CancellationToken ct) =>
        await c.SendAsync("POST", c.serverUrl + rel,
            new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded"), ct: ct).ConfigureAwait(false);

    /// <summary>Start pairing: show <see cref="Pairing.Code"/> (and/or <see cref="Pairing.Url"/> as QR code) to the user, then poll.</summary>
    public static async Task<Pairing> PairStartAsync(CampsiteConfig cfg, string deviceName, CancellationToken ct = default)
    {
        using var c = new CampsiteClient(new CampsiteConfig
        {
            ServerUrl = cfg.ServerUrl, AllowHttp = cfg.AllowHttp, CaBundlePath = cfg.CaBundlePath,
            InsecureSkipVerify = cfg.InsecureSkipVerify, RequestTimeout = cfg.RequestTimeout,
        });
        var r = await PostFormAsync(c, "api/pair", "name=" + Uri.EscapeDataString(deviceName ?? ""), ct).ConfigureAwait(false);
        if (r.Status != 200) throw new CampsiteException(CsStatus.ErrServer, "HTTP " + r.Status);
        var d = Util.ParseKv(Encoding.UTF8.GetString(r.Body));
        if (!d.TryGetValue("code", out var code) || !d.TryGetValue("secret", out var secret))
            throw new CampsiteException(CsStatus.ErrProto);
        int.TryParse(d.GetValueOrDefault("expires_in"), out var exp);
        int.TryParse(d.GetValueOrDefault("interval"), out var iv);
        return new Pairing
        {
            Code = code, Secret = secret, Url = d.GetValueOrDefault("url") ?? "",
            ExpiresIn = exp > 0 ? exp : 600, Interval = iv >= 1 ? iv : 3,
        };
    }

    /// <summary>One poll. Returns null while the user has not confirmed yet; throws ErrPairExpired when the code is gone.</summary>
    public static async Task<(string User, string Token)?> PairPollAsync(CampsiteConfig cfg, Pairing p, CancellationToken ct = default)
    {
        using var c = new CampsiteClient(new CampsiteConfig
        {
            ServerUrl = cfg.ServerUrl, AllowHttp = cfg.AllowHttp, CaBundlePath = cfg.CaBundlePath,
            InsecureSkipVerify = cfg.InsecureSkipVerify, RequestTimeout = cfg.RequestTimeout,
        });
        var r = await PostFormAsync(c, "api/pair/poll", "secret=" + Uri.EscapeDataString(p.Secret), ct).ConfigureAwait(false);
        if (r.Status == 202) return null;
        if (r.Status is 404 or 410) throw new CampsiteException(CsStatus.ErrPairExpired);
        if (r.Status != 200)
        {
            var st = FromHttp(r.Status);
            throw new CampsiteException(st == CsStatus.Ok ? CsStatus.ErrServer : st);
        }
        var d = Util.ParseKv(Encoding.UTF8.GetString(r.Body));
        if (!d.TryGetValue("user", out var u) || !d.TryGetValue("token", out var t)) throw new CampsiteException(CsStatus.ErrProto);
        return (u, t);
    }

    /// <summary>Convenience: poll until confirmed, expired or cancelled.</summary>
    public static async Task<(string User, string Token)> PairWaitAsync(CampsiteConfig cfg, Pairing p, CancellationToken ct = default)
    {
        var until = DateTime.UtcNow.AddSeconds(p.ExpiresIn + 5);
        while (DateTime.UtcNow < until)
        {
            await Task.Delay(TimeSpan.FromSeconds(p.Interval), ct).ConfigureAwait(false);
            if (await PairPollAsync(cfg, p, ct).ConfigureAwait(false) is { } r) return r;
        }
        throw new CampsiteException(CsStatus.ErrPairExpired);
    }
}

/// <summary>Credentials file (key=value, mode 0600), same format as the C library.</summary>
public static class Credentials
{
    public static void Save(string path, string serverUrl, string user, string token) =>
        Util.WriteAtomic(path, new UTF8Encoding(false).GetBytes($"server={serverUrl}\nuser={user}\ntoken={token}\n"), privateFile: true);

    public static (string ServerUrl, string User, string Token) Load(string path)
    {
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new CampsiteException(CsStatus.ErrIo, e.Message, e); }
        var d = Util.ParseKv(text);
        if (!d.TryGetValue("server", out var s) || !d.TryGetValue("user", out var u) || !d.TryGetValue("token", out var t))
            throw new CampsiteException(CsStatus.ErrProto);
        return (s, u, t);
    }
}
