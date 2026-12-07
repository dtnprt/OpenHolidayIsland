namespace Campsite;

/// <summary>Result codes; identical meaning to <c>cs_status</c> in the C library.</summary>
public enum CsStatus
{
    Ok = 0,
    /// <summary>Finished, but conflicts were skipped.</summary>
    Conflicts = 1,
    /// <summary>Finished, but some files failed.</summary>
    Partial = 2,
    ErrArg = -1,
    ErrNet = -2,
    ErrTls = -3,
    /// <summary>Token invalid or revoked (HTTP 401/403).</summary>
    ErrAuth = -4,
    ErrQuota = -5,
    ErrTooLarge = -6,
    ErrServer = -7,
    ErrProto = -8,
    ErrIo = -9,
    ErrNoMem = -10,
    ErrPairExpired = -11,
    /// <summary>Encrypted directory but no key on this device (call SetupEncryptionAsync / UnlockEncryptionAsync).</summary>
    ErrNoKey = -12,
    /// <summary>Wrong passphrase or damaged key file.</summary>
    ErrKey = -13,
    /// <summary>File cannot be decrypted (tampered data or wrong key/path).</summary>
    ErrCrypto = -14,
    ErrKeyExists = -15,
}

public static class CsStatusExtensions
{
    /// <summary>Human-readable text; same wording as <c>cs_strerror</c>.</summary>
    public static string Describe(this CsStatus s) => s switch
    {
        CsStatus.Ok => "ok",
        CsStatus.Conflicts => "finished with conflicts",
        CsStatus.Partial => "finished, some files failed",
        CsStatus.ErrArg => "invalid argument",
        CsStatus.ErrNet => "network error",
        CsStatus.ErrTls => "TLS/certificate error",
        CsStatus.ErrAuth => "authentication failed (token invalid or revoked)",
        CsStatus.ErrQuota => "storage quota exceeded",
        CsStatus.ErrTooLarge => "file too large for server",
        CsStatus.ErrServer => "unexpected server response",
        CsStatus.ErrProto => "unreadable manifest or response",
        CsStatus.ErrIo => "local file error",
        CsStatus.ErrNoMem => "out of memory",
        CsStatus.ErrPairExpired => "pairing code expired or unknown",
        CsStatus.ErrNoKey => "encryption key not available (set up or unlock first)",
        CsStatus.ErrKey => "wrong passphrase or damaged key file",
        CsStatus.ErrCrypto => "cannot decrypt (tampered data or wrong key)",
        CsStatus.ErrKeyExists => "an encryption key already exists on the server",
        _ => "unknown error",
    };
}

/// <summary>Thrown for failures that abort an operation (everything except per-file sync errors).</summary>
public sealed class CampsiteException : Exception
{
    public CsStatus Status { get; }
    public CampsiteException(CsStatus status, string? detail = null, Exception? inner = null)
        : base(detail is null ? status.Describe() : $"{status.Describe()}: {detail}", inner) => Status = status;
}

public sealed class CampsiteConfig
{
    /// <summary>"https://host/" (optionally with a path prefix). "/dav/" is appended.</summary>
    public string ServerUrl { get; set; } = "";
    public string? User { get; set; }
    /// <summary>Device token ("cs_...").</summary>
    public string? Token { get; set; }
    /// <summary>Directory for manifest.local, master.key and temporary files (required for sync).</summary>
    public string? StateDir { get; set; }
    /// <summary>Backups of replaced/deleted local files; default StateDir/cloud_backups.</summary>
    public string? BackupDir { get; set; }
    /// <summary>PEM file with trusted CA certificates; null = system trust store.</summary>
    public string? CaBundlePath { get; set; }
    /// <summary>Do not validate the certificate. Emergency use only.</summary>
    public bool InsecureSkipVerify { get; set; }
    /// <summary>Allow plain http (local tests only).</summary>
    public bool AllowHttp { get; set; }
    /// <summary>Time limit per HTTP request (default 5 minutes).</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromMinutes(5);
}

public sealed class SyncDir
{
    public SyncDir(string localDir, string remotePrefix, bool encrypt = false)
    {
        LocalDir = localDir; RemotePrefix = remotePrefix; Encrypt = encrypt;
    }
    /// <summary>Local directory; all regular files below it are synchronized.</summary>
    public string LocalDir { get; }
    /// <summary>Stable remote prefix, e.g. "engines/mygame/ruins/saves" (no leading/trailing '/').</summary>
    public string RemotePrefix { get; }
    /// <summary>End-to-end encrypt file contents. Do not switch after the first sync. Not for RetroArch directories.</summary>
    public bool Encrypt { get; }
}

public enum Resolution { Skip = 0, KeepLocal = 1, KeepServer = 2 }

public sealed class SyncOptions
{
    /// <summary>Called per conflicting file (from the sync task). null = skip all conflicts.</summary>
    public Func<string, Resolution>? OnConflict { get; set; }
    /// <summary>action: upload, download, delete-local, delete-remote, conflict, error.</summary>
    public Action<string, string>? OnProgress { get; set; }
    public bool DryRun { get; set; }
}

public sealed class SyncResult
{
    /// <summary>Ok / Conflicts / Partial, or a negative error when the run was aborted.</summary>
    public CsStatus Status { get; internal set; }
    /// <summary>Detail text for the last error (also set for partial results).</summary>
    public string? Error { get; internal set; }
    public int Uploaded { get; internal set; }
    public int Downloaded { get; internal set; }
    public int DeletedLocal { get; internal set; }
    public int DeletedRemote { get; internal set; }
    public int Unchanged { get; internal set; }
    public int Conflicts { get; internal set; }
    public int Errors { get; internal set; }
    public CsStatus FirstError { get; internal set; }
}

public sealed class Pairing
{
    /// <summary>Show to the user, e.g. "K7QM-4XPD".</summary>
    public string Code { get; internal set; } = "";
    public string Secret { get; internal set; } = "";
    /// <summary>Page where the user confirms (usable as QR code).</summary>
    public string Url { get; internal set; } = "";
    public int ExpiresIn { get; internal set; }
    public int Interval { get; internal set; }
}
