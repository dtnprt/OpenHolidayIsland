using System.Text;
using System.Text.Json;

namespace Campsite;

/// <summary>manifest.server / manifest.local: JSON array of {"path","hash"[,"plain"]}; hash = MD5 hex of the stored bytes.</summary>
internal sealed class Manifest
{
    public sealed class Entry
    {
        public string Hash = "";
        public string? Plain; // only in manifest.local, for encrypted files
    }

    public readonly Dictionary<string, Entry> Entries = new(StringComparer.Ordinal);

    public string? Hash(string path) => Entries.TryGetValue(path, out var e) ? e.Hash : null;
    public string? Plain(string path) => Entries.TryGetValue(path, out var e) ? e.Plain : null;

    public void Set(string path, string? hash, string? plain = null)
    {
        if (hash is null) Entries.Remove(path);
        else Entries[path] = new Entry { Hash = hash, Plain = plain };
    }

    public Manifest Clone()
    {
        var m = new Manifest();
        foreach (var (k, v) in Entries) m.Entries[k] = new Entry { Hash = v.Hash, Plain = v.Plain };
        return m;
    }

    static bool IsHash(string? s) => s is { Length: 32 } && s.All(Uri.IsHexDigit);

    /// <summary>Entries without path or valid hash are dropped (like RetroArch). Throws JsonException on invalid JSON.</summary>
    public static Manifest Parse(ReadOnlySpan<byte> json)
    {
        var m = new Manifest();
        using var doc = JsonDocument.Parse(json.ToArray());
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new JsonException("not an array");
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            if (el.ValueKind != JsonValueKind.Object) throw new JsonException("not an object");
            string? path = null, hash = null, plain = null;
            foreach (var p in el.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.String) continue;
                switch (p.Name)
                {
                    case "path": path = p.Value.GetString(); break;
                    case "hash": hash = p.Value.GetString(); break;
                    case "plain": plain = p.Value.GetString(); break;
                }
            }
            if (path is null || !IsHash(hash)) continue;
            m.Entries[path] = new Entry
            {
                Hash = hash!.ToLowerInvariant(),
                Plain = IsHash(plain) ? plain!.ToLowerInvariant() : null,
            };
        }
        return m;
    }

    /// <summary>Same layout as the server and the C library: 2-space indent, sorted by UTF-8 bytes of the path.</summary>
    public byte[] Serialize()
    {
        var sb = new StringBuilder();
        var keys = Entries.Keys.ToList();
        keys.Sort(Util.Utf8Comparer.Instance);
        if (keys.Count == 0) return Encoding.UTF8.GetBytes("[]\n");
        sb.Append("[\n");
        for (int i = 0; i < keys.Count; i++)
        {
            var e = Entries[keys[i]];
            sb.Append("  {\n    \"path\": \"").Append(Escape(keys[i])).Append("\",\n    \"hash\": \"").Append(e.Hash);
            if (e.Plain is not null) sb.Append("\",\n    \"plain\": \"").Append(e.Plain);
            sb.Append(i + 1 < keys.Count ? "\"\n  },\n" : "\"\n  }\n");
        }
        sb.Append("]\n");
        return new UTF8Encoding(false).GetBytes(sb.ToString());
    }

    static string Escape(string s)
    {
        var sb = new StringBuilder(s.Length + 8);
        foreach (var c in s)
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
