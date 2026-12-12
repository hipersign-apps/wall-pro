using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace WallPro;

/// <summary>
/// 1.4 white-label. A partner's branding package (.hwb, made by Hipersign with tools/make-brand.py) is a zip with
/// brand.json, an optional logo.png and brand.sig: Hipersign's signature over brand.json, which also carries the logo's
/// SHA-256, so neither can be changed. It is used only while the licence on this PC names the same brand (or during the
/// trial), so a package alone does not rebrand anyone else's controller.
/// </summary>
public class Brand
{
    public record Info(string Id, string Product, string Company, string? Accent, string? SupportEmail, string? SupportPhone, string? SupportUrl,
        string? About, Dictionary<string, string> Apps, string? LogoSha);

    readonly Store _store; readonly Licence _lic;
    Info? _info; byte[]? _logo; string? _error;
    string PathOf => System.IO.Path.Combine(_store.DataDir, "brand.hwb");

    public Brand(Store store, Licence lic)
    {
        _store = store; _lic = lic;
        try { if (File.Exists(PathOf)) Load(File.ReadAllBytes(PathOf), out _); } catch { }
        Licence.Product = () => Active?.Product ?? "Hipersign Pro Suite";
    }

    /// <summary>The package's brand while the licence allows it; otherwise null (Hipersign's own look).</summary>
    public Info? Active
    {
        get
        {
            if (_info == null) return null;
            var st = _lic.Current();
            var key = _store.Settings.LicenceKey is { Length: > 0 } t ? Licence.Parse(t, out _) : null;
            if (key == null) return st.State == "trial" ? _info : null;       // a partner can show its trial copies in its own name
            return string.Equals(key.Brand, _info.Id, StringComparison.OrdinalIgnoreCase) ? _info : null;
        }
    }
    public Info? Installed => _info;
    public byte[]? Logo => Active != null ? _logo : null;
    public string? Why
    {
        get
        {
            if (_info == null) return null;
            if (Active != null) return null;
            var key = _store.Settings.LicenceKey is { Length: > 0 } t ? Licence.Parse(t, out _) : null;
            return key == null ? "The trial has ended: add the partner's licence to use this branding."
                : $"The licence on this PC is not for the brand \"{_info.Id}\" (it is for {(key.Brand is { } b ? $"\"{b}\"" : "Hipersign")}).";
        }
    }

    bool Load(byte[] zip, out string error)
    {
        error = "";
        try
        {
            using var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            byte[] Read(string n) { var e = z.GetEntry(n) ?? throw new InvalidDataException($"{n} is missing."); using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
            var json = Read("brand.json"); var sig = Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(Read("brand.sig")).Trim());
            if (!Licence.SignedByHipersign(json, sig)) { error = "This branding package was not made by Hipersign (or it was changed)."; return false; }
            var r = JsonDocument.Parse(json).RootElement;
            string? S(string n) => r.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } x ? x : null;
            var apps = new Dictionary<string, string>();
            if (r.TryGetProperty("apps", out var ap) && ap.ValueKind == JsonValueKind.Object)
                foreach (var p in ap.EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.String) apps[p.Name] = p.Value.GetString()!;
            var info = new Info(S("id") ?? throw new InvalidDataException("The package has no brand id."), S("product") ?? "Wall Pro", S("company") ?? S("product") ?? "",
                S("accent"), S("supportEmail"), S("supportPhone"), S("supportUrl"), S("about"), apps, S("logoSha256"));
            byte[]? logo = null;
            if (info.LogoSha != null)
            {
                logo = Read("logo.png");
                if (!string.Equals(Convert.ToHexString(SHA256.HashData(logo)), info.LogoSha, StringComparison.OrdinalIgnoreCase)) { error = "The logo in the package was changed."; return false; }
            }
            if (info.Accent != null && !System.Text.RegularExpressions.Regex.IsMatch(info.Accent, "^#[0-9a-fA-F]{6}$")) info = info with { Accent = null };
            _info = info; _logo = logo; return true;
        }
        catch (Exception e) when (e is InvalidDataException or FormatException or JsonException) { error = "This is not a Wall Pro branding package: " + e.Message; return false; }
    }

    public string? Install(byte[] zip)
    {
        if (!Load(zip, out var err)) return err;
        File.WriteAllBytes(PathOf, zip); _lic.Invalidate();
        return null;
    }
    public void Remove() { _info = null; _logo = null; try { File.Delete(PathOf); } catch { } _lic.Invalidate(); }
}
