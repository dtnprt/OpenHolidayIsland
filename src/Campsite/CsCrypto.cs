using System.Security.Cryptography;
using System.Text;

namespace Campsite;

/// <summary>File format "CSE2" and key wrapping, see SPEC.md section 6. Uses only the .NET base class library.</summary>
internal static class CsCrypto
{
    const int Chunk = 65536, Hdr = 22, Tag = 16;
    public const int IterDefault = 600000, IterMin = 10000, IterMax = 5000000;
    static readonly byte[] FileKeyLabel = Encoding.ASCII.GetBytes("campsite file key v2");

    static byte[] FileKey(byte[] master, ReadOnlySpan<byte> fileNonce)
    {
        var msg = new byte[FileKeyLabel.Length + 16];
        FileKeyLabel.CopyTo(msg, 0);
        fileNonce.CopyTo(msg.AsSpan(FileKeyLabel.Length));
        return HMACSHA256.HashData(master, msg);
    }

    static byte[] MakeAd(string path)
    {
        var p = Encoding.UTF8.GetBytes(path);
        var ad = new byte[6 + p.Length];
        "CSE2"u8.CopyTo(ad);
        ad[4] = 16;
        p.CopyTo(ad, 6);
        return ad;
    }

    static void MakeNonce(Span<byte> n, ulong idx)
    {
        n.Clear();
        for (int k = 0; k < 8; k++) n[4 + k] = (byte)(idx >> (8 * (7 - k)));
    }

    static int ReadFull(Stream s, byte[] buf, int count)
    {
        int got = 0;
        while (got < count)
        {
            int n = s.Read(buf, got, count - got);
            if (n == 0) break;
            got += n;
        }
        return got;
    }

    public static void EncryptFile(byte[] master, string aadPath, string input, string output)
    {
        var ad = MakeAd(aadPath);
        var fileNonce = RandomNumberGenerator.GetBytes(16);
        var fk = FileKey(master, fileNonce);
        try
        {
            using var inp = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var outp = new FileStream(output, FileMode.Create, FileAccess.Write, FileShare.None);
            var hdr = new byte[Hdr];
            "CSE2"u8.CopyTo(hdr);
            hdr[4] = 16;
            fileNonce.CopyTo(hdr, 6);
            outp.Write(hdr);
            using var gcm = new AesGcm(fk, Tag);
            var a = new byte[Chunk]; var b = new byte[Chunk];
            var ct = new byte[Chunk]; var tag = new byte[Tag]; var nonce = new byte[12];
            int an = ReadFull(inp, a, Chunk);
            for (ulong idx = 0; ; idx++)
            {
                int bn = ReadFull(inp, b, Chunk); // lookahead: is 'a' the last chunk?
                bool final = bn == 0;
                ad[5] = final ? (byte)1 : (byte)0;
                MakeNonce(nonce, idx);
                gcm.Encrypt(nonce, a.AsSpan(0, an), ct.AsSpan(0, an), tag, ad);
                outp.Write(ct, 0, an);
                outp.Write(tag);
                if (final) break;
                (a, b) = (b, a); an = bn;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            TryDelete(output);
            throw new CampsiteException(CsStatus.ErrIo, e.Message, e);
        }
        finally { CryptographicOperations.ZeroMemory(fk); }
    }

    public static void DecryptFile(byte[] master, string aadPath, string input, string output)
    {
        var ad = MakeAd(aadPath);
        byte[]? fk = null;
        try
        {
            using var inp = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.Read);
            var hdr = new byte[Hdr];
            if (ReadFull(inp, hdr, Hdr) != Hdr || !hdr.AsSpan(0, 4).SequenceEqual("CSE2"u8) || hdr[4] != 16 || hdr[5] != 0)
                throw new CampsiteException(CsStatus.ErrCrypto, "bad header");
            fk = FileKey(master, hdr.AsSpan(6, 16));
            using var gcm = new AesGcm(fk, Tag);
            using var outp = new FileStream(output, FileMode.Create, FileAccess.Write, FileShare.None);
            var buf = new byte[Chunk + Tag]; var pt = new byte[Chunk]; var nonce = new byte[12];
            for (ulong idx = 0; ; idx++)
            {
                int rd = ReadFull(inp, buf, buf.Length);
                if (rd < Tag) throw new CampsiteException(CsStatus.ErrCrypto, "truncated");
                bool final = rd < buf.Length || inp.Position == inp.Length;
                ad[5] = final ? (byte)1 : (byte)0;
                MakeNonce(nonce, idx);
                int n = rd - Tag;
                try { gcm.Decrypt(nonce, buf.AsSpan(0, n), buf.AsSpan(n, Tag), pt.AsSpan(0, n), ad); }
                catch (CryptographicException) { throw new CampsiteException(CsStatus.ErrCrypto, "authentication failed"); }
                outp.Write(pt, 0, n);
                if (final) break;
            }
        }
        catch (CampsiteException) { TryDelete(output); throw; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            TryDelete(output);
            throw new CampsiteException(CsStatus.ErrIo, e.Message, e);
        }
        finally { if (fk is not null) CryptographicOperations.ZeroMemory(fk); }
    }

    static void TryDelete(string p) { try { File.Delete(p); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    static string KeyHeader(int iter, string saltHex) =>
        $"campsite-key=2\nkdf=pbkdf2-sha256\niter={iter}\nsalt={saltHex}\n";

    static byte[] Derive(string pass, byte[] salt, int iter) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pass), salt, iter, HashAlgorithmName.SHA256, 32);

    public static string WrapKey(byte[] master, string pass, int iter)
    {
        if (string.IsNullOrEmpty(pass) || iter < IterMin || iter > IterMax) throw new CampsiteException(CsStatus.ErrArg);
        var salt = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var wk = Derive(pass, salt, iter);
        var hdr = KeyHeader(iter, Util.Hex(salt));
        var ct = new byte[32]; var tag = new byte[16];
        using (var gcm = new AesGcm(wk, Tag)) gcm.Encrypt(nonce, master, ct, tag, Encoding.ASCII.GetBytes(hdr));
        CryptographicOperations.ZeroMemory(wk);
        return $"{hdr}nonce={Util.Hex(nonce)}\nct={Util.Hex(ct)}\ntag={Util.Hex(tag)}\n";
    }

    public static byte[] UnwrapKey(string text, string pass)
    {
        if (string.IsNullOrEmpty(pass)) throw new CampsiteException(CsStatus.ErrArg);
        var d = Util.ParseKv(text);
        if (!d.TryGetValue("campsite-key", out var v) || v != "2" ||
            !d.TryGetValue("kdf", out var kdf) || kdf != "pbkdf2-sha256" ||
            !d.TryGetValue("iter", out var its) || !int.TryParse(its, out var iter) || iter < IterMin || iter > IterMax ||
            !d.TryGetValue("salt", out var sh) || !d.TryGetValue("nonce", out var nh) ||
            !d.TryGetValue("ct", out var ch) || !d.TryGetValue("tag", out var th))
            throw new CampsiteException(CsStatus.ErrKey);
        var salt = new byte[16]; var nonce = new byte[12]; var ct = new byte[32]; var tag = new byte[16];
        if (!Util.TryUnhex(sh, salt) || !Util.TryUnhex(nh, nonce) || !Util.TryUnhex(ch, ct) || !Util.TryUnhex(th, tag))
            throw new CampsiteException(CsStatus.ErrKey);
        var wk = Derive(pass, salt, iter);
        var master = new byte[32];
        try
        {
            using var gcm = new AesGcm(wk, Tag);
            gcm.Decrypt(nonce, ct, tag, master, Encoding.ASCII.GetBytes(KeyHeader(iter, Util.Hex(salt))));
            return master;
        }
        catch (CryptographicException) { throw new CampsiteException(CsStatus.ErrKey); }
        finally { CryptographicOperations.ZeroMemory(wk); }
    }
}
