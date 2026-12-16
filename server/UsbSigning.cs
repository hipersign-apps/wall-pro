using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// 16 Dec 2026 (Sign Pro R1, competitor plan row 4): USB sticks are signed, so a stranger's stick cannot change the
/// screens. Each controller has its own signing key (made on first use, kept in its data folder, never leaving it). A
/// stick carries manifest.json (every file with its SHA-256, and the controller's public key) and manifest.sig (an
/// ECDSA P-256 signature of manifest.json). Players that were ever paired with this controller get its public key in the
/// bundle and then take only sticks signed with it; a box that never was online trusts the first signed stick it sees.
/// </summary>
public static class UsbSigning
{
    static ECDsa? _key;
    static readonly object Lock = new();
    public static ECDsa Key(string dataDir)
    {
        lock (Lock)
        {
            if (_key != null) return _key;
            var path = Path.Combine(dataDir, "usb-signing.pem");
            var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            if (File.Exists(path)) k.ImportFromPem(File.ReadAllText(path));
            else
            {
                File.WriteAllText(path, k.ExportECPrivateKeyPem());
                try { if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            }
            return _key = k;
        }
    }
    /// <summary>The public key players keep (SubjectPublicKeyInfo, base64).</summary>
    public static string PublicKey(string dataDir) => Convert.ToBase64String(Key(dataDir).ExportSubjectPublicKeyInfo());

    /// <summary>manifest.json and manifest.sig for the files of a stick (path inside the folder → SHA-256 hex).</summary>
    public static (byte[] manifest, string sig) Sign(string dataDir, string version, IDictionary<string, string> files)
    {
        var m = JsonSerializer.SerializeToUtf8Bytes(new { kind = "hipersign-signage-usb", v = version, key = PublicKey(dataDir), files = files.OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Value) });
        var sig = Key(dataDir).SignData(m, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return (m, Convert.ToBase64String(sig));
    }
    public static string Sha256(Stream s) => Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    public static string Sha256(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();

    /// <summary>Checks a stick's folder the way the players do (used by the tests): signed by the given key (or any key
    /// when null), every file listed with the right hash and nothing extra. Returns null when good, else the reason.</summary>
    public static string? Verify(string dir, string? pinnedKey)
    {
        var mp = Path.Combine(dir, "manifest.json"); var sp = Path.Combine(dir, "manifest.sig");
        if (!File.Exists(mp) || !File.Exists(sp)) return "not signed";
        var m = File.ReadAllBytes(mp);
        using var doc = JsonDocument.Parse(m);
        var key = doc.RootElement.GetProperty("key").GetString() ?? "";
        if (pinnedKey != null && key != pinnedKey) return "signed by another controller";
        using var pub = ECDsa.Create(); pub.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        if (!pub.VerifyData(m, Convert.FromBase64String(File.ReadAllText(sp).Trim()), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)) return "bad signature";
        var files = doc.RootElement.GetProperty("files").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString());
        var have = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).Where(f => f is not ("manifest.json" or "manifest.sig")).ToList();
        if (have.Count != files.Count || have.Any(f => !files.ContainsKey(f))) return "files added or missing";
        foreach (var f in have) { using var fs = File.OpenRead(Path.Combine(dir, f)); if (Sha256(fs) != files[f]) return "changed file: " + f; }
        return null;
    }
}
