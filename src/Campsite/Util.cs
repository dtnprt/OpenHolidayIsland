using System.Security.Cryptography;
using System.Text;

namespace Campsite;

internal static class Util
{
    public static string Hex(ReadOnlySpan<byte> b) => Convert.ToHexString(b).ToLowerInvariant();

    public static bool TryUnhex(string s, Span<byte> dst)
    {
        if (s.Length != dst.Length * 2) return false;
        try { return Convert.FromHexString(s).AsSpan().TryCopyTo(dst); }
        catch (FormatException) { return false; }
    }

    public static string Md5File(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536);
        return Hex(MD5.HashData(fs));
    }

    /// <summary>Orders strings by their UTF-8 bytes (same as the C library and the server).</summary>
    public sealed class Utf8Comparer : IComparer<string>
    {
        public static readonly Utf8Comparer Instance = new();
        public int Compare(string? a, string? b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a is null) return -1;
            if (b is null) return 1;
            return Encoding.UTF8.GetBytes(a).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(b));
        }
    }

    public static Dictionary<string, string> ParseKv(string text)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n'))
        {
            var l = line.TrimEnd('\r');
            int i = l.IndexOf('=');
            if (i > 0) d[l[..i]] = l[(i + 1)..];
        }
        return d;
    }

    public static void MkdirParent(string file)
    {
        var dir = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
    }

    public static void WriteAtomic(string path, byte[] data, bool privateFile = false)
    {
        MkdirParent(path);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            if (privateFile && !OperatingSystem.IsWindows())
                File.SetUnixFileMode(tmp, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            fs.Write(data);
        }
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Remote keys must be safe relative paths (no "..", no leading/trailing '/', no '\').</summary>
    public static bool ValidPrefix(string p)
    {
        if (string.IsNullOrEmpty(p) || p.StartsWith('/') || p.EndsWith('/') || p.Contains('\\')) return false;
        foreach (var c in p.Split('/'))
            if (c.Length == 0 || c == "." || c == "..") return false;
        return true;
    }
}
