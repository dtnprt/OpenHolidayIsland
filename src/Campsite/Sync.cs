using System.Net.Http.Headers;
using System.Text;

namespace Campsite;

public sealed partial class CampsiteClient
{
    sealed class Ctx
    {
        public required SyncDir[] Dirs;
        public SyncOptions? Opt;
        public required SyncResult Res;
        public readonly HashSet<string> Created = new(StringComparer.Ordinal);
        public required CancellationToken Ct;
    }

    static int DirOf(Ctx x, string key)
    {
        for (int i = 0; i < x.Dirs.Length; i++)
        {
            var p = x.Dirs[i].RemotePrefix;
            if (key.Length > p.Length && key.StartsWith(p, StringComparison.Ordinal) && key[p.Length] == '/') return i;
        }
        return -1;
    }

    static string? LocalPath(Ctx x, string key)
    {
        int d = DirOf(x, key);
        if (d < 0) return null;
        var rel = key[(x.Dirs[d].RemotePrefix.Length + 1)..];
        return Path.Combine(x.Dirs[d].LocalDir, rel.Replace('/', Path.DirectorySeparatorChar));
    }

    static bool Fatal(CsStatus s) => s is CsStatus.ErrNet or CsStatus.ErrTls or CsStatus.ErrAuth or CsStatus.ErrNoMem;

    static void Scan(string root, string rel, string prefix, Manifest loc)
    {
        var dir = rel.Length == 0 ? root : Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
        string[] entries;
        try { entries = Directory.GetFileSystemEntries(dir); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {   // a missing directory aborts: otherwise "everything deleted" would be synchronized
            throw new CampsiteException(CsStatus.ErrIo, $"cannot read directory {dir}", e);
        }
        foreach (var full in entries)
        {
            var nm = Path.GetFileName(full);
            if (nm.Contains('\\') || nm.EndsWith(".tmp", StringComparison.Ordinal) ||
                nm.EndsWith(".rafetching", StringComparison.Ordinal) || nm == ".DS_Store") continue;
            var relChild = rel.Length == 0 ? nm : rel + "/" + nm;
            if (Directory.Exists(full)) Scan(root, relChild, prefix, loc);
            else if (File.Exists(full))
            {
                try { loc.Set(prefix + "/" + relChild, Util.Md5File(full)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                { throw new CampsiteException(CsStatus.ErrIo, $"cannot read {full}", e); }
            }
        }
    }

    string BackupDir => cfg.BackupDir ?? Path.Combine(cfg.StateDir!, "cloud_backups");

    void BackupFile(string key, string path)
    {
        var bp = Path.Combine(BackupDir, (key + DateTime.Now.ToString("-yyMMdd-HHmmss")).Replace('/', Path.DirectorySeparatorChar));
        try
        {
            Util.MkdirParent(bp);
            File.Move(path, bp, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { throw new CampsiteException(CsStatus.ErrIo, $"cannot back up {path}", e); }
    }

    async Task EnsureParentsAsync(Ctx x, string key)
    {
        int i = 0;
        while ((i = key.IndexOf('/', i)) >= 0)
        {
            var d = key[..i++];
            if (x.Created.Contains(d)) continue;
            var st = await MkcolAsync(d, x.Ct).ConfigureAwait(false);
            if (st != CsStatus.Ok) throw new CampsiteException(st, $"MKCOL {d}");
            x.Created.Add(d);
        }
    }

    async Task UploadAsync(Ctx x, string key, string file)
    {
        await EnsureParentsAsync(x, key).ConfigureAwait(false);
        try
        {
            await using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var content = new StreamContent(fs);
            content.Headers.ContentLength = fs.Length;
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            var r = await SendAsync("PUT", DavUrl(key), content, ct: x.Ct).ConfigureAwait(false);
            var st = FromHttp(r.Status);
            if (st != CsStatus.Ok) throw new CampsiteException(st, $"PUT {key} -> HTTP {r.Status}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { throw new CampsiteException(CsStatus.ErrIo, $"cannot open {file}", e); }
    }

    /// <summary>Downloads key to tmp and verifies the MD5 (= hash in manifest.server).</summary>
    async Task FetchToAsync(Ctx x, string key, string tmp, string want)
    {
        try
        {
            Util.MkdirParent(tmp);
            Resp r;
            await using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                r = await SendAsync("GET", DavUrl(key), sink: fs, ct: x.Ct).ConfigureAwait(false);
            var st = FromHttp(r.Status);
            if (st == CsStatus.Ok && r.Status != 200) st = CsStatus.ErrServer;
            if (st != CsStatus.Ok) throw new CampsiteException(st, $"GET {key} -> HTTP {r.Status}");
            if (!string.Equals(Util.Md5File(tmp), want, StringComparison.Ordinal))
                throw new CampsiteException(CsStatus.ErrProto, $"hash mismatch after download of {key}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { SafeDelete(tmp); throw new CampsiteException(CsStatus.ErrIo, e.Message, e); }
        catch { SafeDelete(tmp); throw; }
    }

    static void SafeDelete(string p) { try { File.Delete(p); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    void Install(string key, string tmp, string path)
    {
        try
        {
            if (File.Exists(path)) BackupFile(key, path);
            Util.MkdirParent(path);
            File.Move(tmp, path, overwrite: true);
        }
        catch (CampsiteException) { SafeDelete(tmp); throw; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { SafeDelete(tmp); throw new CampsiteException(CsStatus.ErrIo, $"cannot move into place: {path}", e); }
    }

    string StateTmp(string name) => Path.Combine(cfg.StateDir!, "tmp", name);

    /// <returns>MD5 of the plaintext (encrypted dirs only, else null).</returns>
    async Task<string?> DownloadAsync(Ctx x, string key, string path, string want, bool enc)
    {
        var tmp = path + ".tmp"; // *.tmp is ignored when scanning
        if (!enc)
        {
            await FetchToAsync(x, key, tmp, want).ConfigureAwait(false);
            Install(key, tmp, path);
            return null;
        }
        var ctmp = StateTmp("download.cse");
        string plain;
        try
        {
            await FetchToAsync(x, key, ctmp, want).ConfigureAwait(false);
            Util.MkdirParent(path);
            CsCrypto.DecryptFile(master!, key, ctmp, tmp);
            plain = Util.Md5File(tmp);
        }
        catch (IOException e) { SafeDelete(tmp); throw new CampsiteException(CsStatus.ErrIo, e.Message, e); }
        catch { SafeDelete(tmp); throw; }
        finally { SafeDelete(ctmp); }
        Install(key, tmp, path);
        return plain;
    }

    /// <returns>MD5 of the stored (cipher)text for encrypted dirs, else null.</returns>
    async Task<string?> PutAsync(Ctx x, string key, string path, bool enc)
    {
        if (!enc) { await UploadAsync(x, key, path).ConfigureAwait(false); return null; }
        var ctmp = StateTmp("upload.cse");
        try
        {
            Util.MkdirParent(ctmp);
            CsCrypto.EncryptFile(master!, key, path, ctmp);
            var h = Util.Md5File(ctmp);
            await UploadAsync(x, key, ctmp).ConfigureAwait(false);
            return h;
        }
        catch (IOException e) { throw new CampsiteException(CsStatus.ErrIo, e.Message, e); }
        finally { SafeDelete(ctmp); }
    }

    async Task DeleteRemoteAsync(Ctx x, string key)
    {
        var r = await SendAsync("DELETE", DavUrl(key), ct: x.Ct).ConfigureAwait(false);
        if (r.Status == 404) return;
        var st = FromHttp(r.Status);
        if (st != CsStatus.Ok) throw new CampsiteException(st, $"DELETE {key} -> HTTP {r.Status}");
    }

    void Prog(Ctx x, string key, string action) => x.Opt?.OnProgress?.Invoke(key, action);

    /// <summary>
    /// Three-way sync (RetroArch cloud sync compatible, see SPEC.md). Never throws for sync problems: the outcome is in
    /// <see cref="SyncResult.Status"/> (Ok, Conflicts, Partial, or a negative error when aborted).
    /// File and hash work is synchronous inside the task; run it off the UI thread (it is async, so awaiting is enough).
    /// </summary>
    public async Task<SyncResult> SyncAsync(IReadOnlyList<SyncDir> dirs, SyncOptions? options = null, CancellationToken ct = default)
    {
        var res = new SyncResult();
        try { await SyncCoreAsync(dirs, options, res, ct).ConfigureAwait(false); }
        catch (CampsiteException e) { res.Status = e.Status; res.Error = e.Message; }
        return res;
    }

    async Task SyncCoreAsync(IReadOnlyList<SyncDir> dirs, SyncOptions? opt, SyncResult res, CancellationToken ct)
    {
        if (dirs is null || dirs.Count == 0 || cfg.StateDir is null || cfg.User is null || cfg.Token is null)
            throw new CampsiteException(CsStatus.ErrArg, "dirs, StateDir, User and Token are required");
        foreach (var d in dirs)
            if (string.IsNullOrEmpty(d.LocalDir) || !Util.ValidPrefix(d.RemotePrefix))
                throw new CampsiteException(CsStatus.ErrArg, $"invalid SyncDir '{d.RemotePrefix}'");
        if (dirs.Any(d => d.Encrypt) && master is null)
            throw new CampsiteException(CsStatus.ErrNoKey, "encrypted directory but no key loaded");

        var x = new Ctx { Dirs = dirs.ToArray(), Opt = opt, Res = res, Ct = ct };

        // 1. reachable / logged in?
        var o = await SendAsync("OPTIONS", davUrl, ct: ct).ConfigureAwait(false);
        var ost = FromHttp(o.Status);
        if (ost != CsStatus.Ok) throw new CampsiteException(ost, $"OPTIONS -> HTTP {o.Status}");

        // 2. manifest.local (state of the last sync). Missing or damaged -> empty (leads to conflicts, not data loss).
        var mfPath = Path.Combine(cfg.StateDir, "manifest.local");
        Manifest bm = new();
        try { if (File.Exists(mfPath)) bm = Manifest.Parse(File.ReadAllBytes(mfPath)); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { bm = new Manifest(); }

        // 3. manifest.server
        var srv = new Manifest();
        var g = await SendAsync("GET", DavUrl("manifest.server"), ct: ct).ConfigureAwait(false);
        if (g.Status == 200)
        {
            if (g.Body.Length > 0)
                try { srv = Manifest.Parse(g.Body); }
                catch (System.Text.Json.JsonException) { throw new CampsiteException(CsStatus.ErrProto, "invalid manifest.server"); }
        }
        else if (g.Status != 404)
        {
            var s = FromHttp(g.Status);
            throw new CampsiteException(s == CsStatus.Ok ? CsStatus.ErrServer : s, $"GET manifest.server -> HTTP {g.Status}");
        }
        foreach (var e in srv.Entries.Values) e.Plain = null; // "plain" belongs only in manifest.local
        var srvSer = srv.Serialize();

        // 4. local files
        var loc = new Manifest();
        foreach (var d in x.Dirs) Scan(d.LocalDir, "", d.RemotePrefix, loc);

        // 5. keys
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in new[] { loc, bm, srv })
            foreach (var k in m.Entries.Keys) if (DirOf(x, k) >= 0) keys.Add(k);
        var nb = bm.Clone();
        var ns = srv.Clone();

        // 6. per file. Plain: L vs B vs S. Encrypted: L = plaintext hash, Bp = plaintext hash at the last sync,
        //    S and B are hashes of the stored ciphertext.
        CsStatus abort = CsStatus.Ok;
        foreach (var key in keys)
        {
            if (abort != CsStatus.Ok) break;
            ct.ThrowIfCancellationRequested();
            bool enc = x.Dirs[DirOf(x, key)].Encrypt;
            string? L = loc.Hash(key), B = bm.Hash(key), S = srv.Hash(key);
            string? Bp = enc ? bm.Plain(key) : B;

            if (!enc && L == S) { nb.Set(key, L); res.Unchanged++; continue; }
            if (enc && L is null && S is null) { nb.Set(key, null); res.Unchanged++; continue; }
            bool lc = L != Bp, sc = S != B;
            if (!lc && !sc) { res.Unchanged++; continue; }
            bool localWins;
            if (lc && !sc) localWins = true;
            else if (!lc && sc) localWins = false;
            else
            {
                Prog(x, key, "conflict");
                var rsl = opt?.OnConflict?.Invoke(key) ?? Resolution.Skip;
                if (rsl == Resolution.KeepLocal) localWins = true;
                else if (rsl == Resolution.KeepServer) localWins = false;
                else { res.Conflicts++; continue; }
            }
            var path = LocalPath(x, key)!;
            if (opt?.DryRun == true)
            {
                Prog(x, key, localWins ? (L is not null ? "upload" : "delete-remote") : (S is not null ? "download" : "delete-local"));
                continue;
            }
            try
            {
                if (localWins && L is not null)
                {
                    Prog(x, key, "upload");
                    var cipher = await PutAsync(x, key, path, enc).ConfigureAwait(false);
                    var sh = enc ? cipher! : L;
                    ns.Set(key, sh);
                    nb.Set(key, sh, enc ? L : null);
                    res.Uploaded++;
                }
                else if (localWins)
                {
                    Prog(x, key, "delete-remote");
                    await DeleteRemoteAsync(x, key).ConfigureAwait(false);
                    ns.Set(key, null); nb.Set(key, null); res.DeletedRemote++;
                }
                else if (S is not null)
                {
                    Prog(x, key, "download");
                    var plain = await DownloadAsync(x, key, path, S, enc).ConfigureAwait(false);
                    nb.Set(key, S, plain);
                    res.Downloaded++;
                }
                else
                {
                    Prog(x, key, "delete-local");
                    if (File.Exists(path)) BackupFile(key, path);
                    nb.Set(key, null); res.DeletedLocal++;
                }
            }
            catch (CampsiteException e)
            {
                Prog(x, key, "error");
                res.Errors++;
                res.Error = e.Message;
                if (res.FirstError == CsStatus.Ok) res.FirstError = e.Status;
                if (Fatal(e.Status)) abort = e.Status;
            }
        }

        // 7. server manifest first, then local (only then an abort has no consequences, see SPEC)
        if (opt?.DryRun != true)
        {
            var nsSer = ns.Serialize();
            if (!nsSer.AsSpan().SequenceEqual(srvSer))
            {
                try
                {
                    var r = await SendAsync("PUT", DavUrl("manifest.server"), new ByteArrayContent(nsSer), ct: ct).ConfigureAwait(false);
                    var st = FromHttp(r.Status);
                    if (st != CsStatus.Ok) throw new CampsiteException(st, $"PUT manifest.server -> HTTP {r.Status}");
                }
                catch (CampsiteException e) { if (abort == CsStatus.Ok) abort = e.Status; res.Error = e.Message; res.Status = abort; return; }
            }
            try { Util.WriteAtomic(mfPath, nb.Serialize()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { throw new CampsiteException(CsStatus.ErrIo, $"cannot write {mfPath}", e); }
        }

        res.Status = abort != CsStatus.Ok ? abort
            : res.Errors > 0 ? CsStatus.Partial
            : res.Conflicts > 0 ? CsStatus.Conflicts : CsStatus.Ok;
    }
}
