using System.Security.Cryptography;
using System.Text;

namespace WallPro;

/// <summary>
/// VNC and RDP passwords are encrypted at rest with Windows DPAPI (machine scope), so a copied database
/// file is useless on another PC. On other systems (development only) they are kept as-is.
/// </summary>
public static class Secrets
{
    const string Prefix = "dpapi:";
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Hipersign Wall Pro secrets v1");

    public static string? Protect(string? plain)
    {
        if (string.IsNullOrEmpty(plain) || plain.StartsWith(Prefix) || !OperatingSystem.IsWindows()) return plain;
        var enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.LocalMachine);
        return Prefix + Convert.ToBase64String(enc);
    }

    public static string? Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix)) return stored;
        if (!OperatingSystem.IsWindows()) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), Entropy, DataProtectionScope.LocalMachine)); }
        catch { return null; }
    }
}
