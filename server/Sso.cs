using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml;

namespace WallPro;

/// <summary>
/// 18 Dec 2026 (Sign Pro R3, competitor plan row 10): single sign-on for the console (on site and on Sign Pro Cloud).
/// <list type="bullet">
/// <item>OpenID Connect: Microsoft Entra ID, Google Workspace or any OpenID provider. Authorization code with PKCE; the
/// ID token's signature (the provider's published keys), issuer, audience, expiry and nonce are checked.</item>
/// <item>SAML 2.0: any SAML provider (Entra, Okta, ADFS, Google…). The response or assertion must be signed with the
/// provider's certificate; the signed element must be the assertion that is read (no XML wrapping), and audience,
/// recipient, time window and the request it answers are checked.</item>
/// </list>
/// People come in with the provider's groups, matched to the console's access groups (the same list as Active
/// Directory), or with the default role for an allowed e-mail domain. They get an account of kind "sso" (no password
/// here; two-step sign-in is the provider's job).
/// </summary>
public class Sso
{
    readonly Store _store;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    record Pending(string Nonce, string Verifier, string Kind, DateTime At);
    readonly ConcurrentDictionary<string, Pending> _pending = new();
    (string issuer, string auth, string token, string jwks, DateTime at)? _disc;
    (JsonArray keys, DateTime at)? _jwks;
    public Sso(Store store) { _store = store; }
    Settings S => _store.Settings;
    public bool On => S.SsoOn && (S.SsoKind == "saml" ? S.SsoSamlUrl.Length > 0 && S.SsoSamlCert.Length > 0 : S.SsoIssuer.Length > 0 && S.SsoClientId.Length > 0);
    public string Button => S.SsoName.Length > 0 ? S.SsoName : S.SsoPreset switch { "entra" => "Sign in with Microsoft", "google" => "Sign in with Google", _ => "Sign in with your company account" };
    void Clean() { foreach (var (k, p) in _pending) if (DateTime.UtcNow - p.At > TimeSpan.FromMinutes(10)) _pending.TryRemove(k, out _); }
    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    static byte[] FromB64Url(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=')); }
    public static string Origin(HttpContext c) => $"{(c.Request.IsHttps || ServerRole.Cloud ? "https" : "http")}://{c.Request.Host}";

    // ---------- OpenID Connect ----------
    async Task<(string issuer, string auth, string token, string jwks)> Discover()
    {
        if (_disc is { } d && DateTime.UtcNow - d.at < TimeSpan.FromHours(1) && d.issuer.Length > 0) return (d.issuer, d.auth, d.token, d.jwks);
        var j = JsonNode.Parse(await Http.GetStringAsync(S.SsoIssuer.TrimEnd('/') + "/.well-known/openid-configuration"))!;
        var r = (j["issuer"]!.GetValue<string>(), j["authorization_endpoint"]!.GetValue<string>(), j["token_endpoint"]!.GetValue<string>(), j["jwks_uri"]!.GetValue<string>());
        _disc = (r.Item1, r.Item2, r.Item3, r.Item4, DateTime.UtcNow); return r;
    }
    public async Task<string> Start(HttpContext c)
    {
        Clean();
        var state = B64Url(RandomNumberGenerator.GetBytes(24)); var nonce = B64Url(RandomNumberGenerator.GetBytes(24)); var verifier = B64Url(RandomNumberGenerator.GetBytes(32));
        if (S.SsoKind == "saml")
        {
            var id = "_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            _pending[state] = new Pending(id, "", "saml", DateTime.UtcNow);
            var req = $"""<samlp:AuthnRequest xmlns:samlp="urn:oasis:names:tc:SAML:2.0:protocol" xmlns:saml="urn:oasis:names:tc:SAML:2.0:assertion" ID="{id}" Version="2.0" IssueInstant="{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}" Destination="{System.Security.SecurityElement.Escape(S.SsoSamlUrl)}" AssertionConsumerServiceURL="{Origin(c)}/auth/saml/acs" ProtocolBinding="urn:oasis:names:tc:SAML:2.0:bindings:HTTP-POST"><saml:Issuer>{Origin(c)}/auth/saml/metadata</saml:Issuer><samlp:NameIDPolicy Format="urn:oasis:names:tc:SAML:1.1:nameid-format:emailAddress" AllowCreate="true"/></samlp:AuthnRequest>""";
            using var ms = new MemoryStream(); using (var df = new DeflateStream(ms, CompressionLevel.Optimal, true)) df.Write(Encoding.UTF8.GetBytes(req));
            return S.SsoSamlUrl + (S.SsoSamlUrl.Contains('?') ? "&" : "?") + "SAMLRequest=" + Uri.EscapeDataString(Convert.ToBase64String(ms.ToArray())) + "&RelayState=" + Uri.EscapeDataString(state);
        }
        var (_, auth, _, _) = await Discover();
        _pending[state] = new Pending(nonce, verifier, "oidc", DateTime.UtcNow);
        var challenge = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var scope = "openid email profile" + (S.SsoPreset == "entra" ? "" : "");
        return auth + (auth.Contains('?') ? "&" : "?") + $"response_type=code&client_id={Uri.EscapeDataString(S.SsoClientId)}&redirect_uri={Uri.EscapeDataString(Origin(c) + "/auth/sso/callback")}" +
            $"&scope={Uri.EscapeDataString(scope)}&state={state}&nonce={nonce}&code_challenge={challenge}&code_challenge_method=S256" + (S.SsoPreset == "google" && S.SsoDomains.Split(',', ';').FirstOrDefault(x => x.Trim().Length > 0) is { } hd ? "&hd=" + Uri.EscapeDataString(hd.Trim()) : "") + "&prompt=select_account";
    }
    public record Person(string Login, string Name, string Email, List<string> Groups);
    public async Task<(Person? p, string? err)> Callback(HttpContext c, string? code, string? state, string? error)
    {
        if (error != null) return (null, "The sign-in was cancelled or refused by the provider (" + error + ").");
        if (state == null || !_pending.TryRemove(state, out var pe) || pe.Kind != "oidc" || DateTime.UtcNow - pe.At > TimeSpan.FromMinutes(10)) return (null, "This sign-in has expired. Try again.");
        var (issuer, _, tokenUrl, jwksUrl) = await Discover();
        var form = new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = code ?? "", ["redirect_uri"] = Origin(c) + "/auth/sso/callback", ["client_id"] = S.SsoClientId, ["code_verifier"] = pe.Verifier };
        if (Secrets.Unprotect(S.SsoClientSecret) is { Length: > 0 } sec) form["client_secret"] = sec;
        var r = await Http.PostAsync(tokenUrl, new FormUrlEncodedContent(form)); var tj = JsonNode.Parse(await r.Content.ReadAsStringAsync());
        if (!r.IsSuccessStatusCode || tj?["id_token"] == null) return (null, "The provider did not give a sign-in token (" + (tj?["error_description"]?.GetValue<string>() ?? tj?["error"]?.GetValue<string>() ?? ((int)r.StatusCode).ToString()) + ").");
        var claims = await Verify(tj["id_token"]!.GetValue<string>(), issuer, jwksUrl, pe.Nonce);
        if (claims == null) return (null, "The sign-in token could not be checked.");
        string Str(string n) => claims[n] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        var email = Str("email"); if (email.Length == 0) email = Str("preferred_username"); if (email.Length == 0) email = Str("upn");
        if (S.SsoPreset == "google" && claims["email_verified"] is JsonValue ev && ev.TryGetValue<bool>(out var ok) && !ok) return (null, "Your Google e-mail address is not verified.");
        var groups = new List<string>();
        if (claims[S.SsoGroupsClaim.Length > 0 ? S.SsoGroupsClaim : "groups"] is JsonArray ga) groups.AddRange(ga.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0));
        if (claims["roles"] is JsonArray ra) groups.AddRange(ra.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0));
        if (Str("hd") is { Length: > 0 } hd2) groups.Add("domain:" + hd2);
        return (new Person(email.Length > 0 ? email : Str("sub"), Str("name").Length > 0 ? Str("name") : email, email, groups), null);
    }
    async Task<JsonObject?> Verify(string jwt, string issuer, string jwksUrl, string nonce)
    {
        var parts = jwt.Split('.'); if (parts.Length != 3) return null;
        var head = JsonNode.Parse(FromB64Url(parts[0]))!; var body = JsonNode.Parse(FromB64Url(parts[1])) as JsonObject; if (body == null) return null;
        var alg = head["alg"]?.GetValue<string>(); var kid = head["kid"]?.GetValue<string>();
        if (alg is not ("RS256" or "ES256")) return null;
        async Task<JsonNode?> Key(bool fresh)
        {
            if (fresh || _jwks is not { } k || DateTime.UtcNow - k.at > TimeSpan.FromHours(6)) _jwks = ((JsonNode.Parse(await Http.GetStringAsync(jwksUrl))!["keys"] as JsonArray)!, DateTime.UtcNow);
            return _jwks!.Value.keys.FirstOrDefault(x => kid == null || x?["kid"]?.GetValue<string>() == kid);
        }
        var key = await Key(false) ?? await Key(true); if (key == null) return null;
        var data = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]); var sig = FromB64Url(parts[2]); bool good;
        if (alg == "RS256") { using var rsa = RSA.Create(new RSAParameters { Modulus = FromB64Url(key["n"]!.GetValue<string>()), Exponent = FromB64Url(key["e"]!.GetValue<string>()) }); good = rsa.VerifyData(data, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); }
        else { using var ec = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = FromB64Url(key["x"]!.GetValue<string>()), Y = FromB64Url(key["y"]!.GetValue<string>()) } }); good = ec.VerifyData(data, sig, HashAlgorithmName.SHA256); }
        if (!good) return null;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (body["iss"]?.GetValue<string>() != issuer) return null;
        var aud = body["aud"]; var audOk = aud is JsonArray aa ? aa.Any(x => x?.GetValue<string>() == S.SsoClientId) : aud?.GetValue<string>() == S.SsoClientId; if (!audOk) return null;
        if ((body["exp"]?.GetValue<long>() ?? 0) < now - 60 || (body["nbf"]?.GetValue<long>() ?? 0) > now + 60) return null;
        if (body["nonce"]?.GetValue<string>() != nonce) return null;
        return body;
    }

    // ---------- SAML 2.0 ----------
    public (Person? p, string? err) Acs(HttpContext c, string? samlResponse, string? relay)
    {
        if (S.SsoKind != "saml") return (null, "SAML sign-in is not set up.");
        if (relay == null || !_pending.TryRemove(relay, out var pe) || pe.Kind != "saml" || DateTime.UtcNow - pe.At > TimeSpan.FromMinutes(10)) return (null, "This sign-in has expired. Try again.");
        XmlDocument doc;
        try { doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null }; using var sr = new StringReader(Encoding.UTF8.GetString(Convert.FromBase64String(samlResponse ?? ""))); using var xr = XmlReader.Create(sr, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }); doc.Load(xr); }
        catch { return (null, "The provider's answer could not be read."); }
        var ns = new XmlNamespaceManager(doc.NameTable); ns.AddNamespace("p", "urn:oasis:names:tc:SAML:2.0:protocol"); ns.AddNamespace("a", "urn:oasis:names:tc:SAML:2.0:assertion"); ns.AddNamespace("ds", SignedXml.XmlDsigNamespaceUrl);
        var resp = doc.DocumentElement; if (resp == null || resp.LocalName != "Response" || resp.NamespaceURI != "urn:oasis:names:tc:SAML:2.0:protocol") return (null, "The provider's answer is not a SAML response.");
        if (resp.SelectSingleNode("p:Status/p:StatusCode/@Value", ns)?.Value != "urn:oasis:names:tc:SAML:2.0:status:Success") return (null, "The provider refused the sign-in.");
        var assertions = resp.SelectNodes("a:Assertion", ns)!; if (assertions.Count != 1) return (null, "The provider's answer must hold exactly one assertion.");
        var asn = (XmlElement)assertions[0]!;
        X509Certificate2 cert; try { cert = new X509Certificate2(Convert.FromBase64String(S.SsoSamlCert.Replace("-----BEGIN CERTIFICATE-----", "").Replace("-----END CERTIFICATE-----", "").Replace("\n", "").Replace("\r", "").Trim())); } catch { return (null, "The provider's certificate in the settings is not valid."); }
        // The signature must cover the whole Response or exactly this Assertion (by its ID).
        bool Signed(XmlElement el)
        {
            var sigEl = el.SelectSingleNode("ds:Signature", ns) as XmlElement; if (sigEl == null) return false;
            var id = el.GetAttribute("ID"); if (id.Length == 0) return false;
            var sx = new IdSignedXml(el.OwnerDocument, "ID"); sx.LoadXml(sigEl);
            if (sx.SignedInfo == null || sx.SignedInfo.References.Count != 1 || ((Reference)sx.SignedInfo.References[0]!).Uri != "#" + id) return false;
            if (sx.SignatureMethod is not ("http://www.w3.org/2001/04/xmldsig-more#rsa-sha256" or "http://www.w3.org/2001/04/xmldsig-more#rsa-sha512" or "http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha256")) return false;
            try { return sx.CheckSignature(cert, true); } catch { return false; }
        }
        if (!Signed(resp) && !Signed(asn)) return (null, "The provider's answer is not signed with the certificate in the settings.");
        var now = DateTime.UtcNow; var skew = TimeSpan.FromMinutes(3);
        var iss = asn.SelectSingleNode("a:Issuer", ns)?.InnerText.Trim() ?? "";
        if (S.SsoSamlIssuer.Length > 0 && iss != S.SsoSamlIssuer) return (null, "The answer comes from another provider than the one set up.");
        var cond = asn.SelectSingleNode("a:Conditions", ns) as XmlElement;
        if (cond != null)
        {
            if (DateTime.TryParse(cond.GetAttribute("NotBefore"), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var nb) && now + skew < nb) return (null, "The sign-in is not valid yet (check the PC's clock).");
            if (DateTime.TryParse(cond.GetAttribute("NotOnOrAfter"), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var na) && now - skew >= na) return (null, "The sign-in has expired. Try again.");
            var auds = cond.SelectNodes("a:AudienceRestriction/a:Audience", ns)!.Cast<XmlNode>().Select(x => x.InnerText.Trim()).ToList();
            if (auds.Count > 0 && !auds.Contains(Origin(c) + "/auth/saml/metadata")) return (null, "The answer is meant for another application (check the Entity ID at the provider).");
        }
        var sc = asn.SelectSingleNode("a:Subject/a:SubjectConfirmation/a:SubjectConfirmationData", ns) as XmlElement;
        if (sc == null) return (null, "The answer has no subject confirmation.");
        if (sc.GetAttribute("Recipient") is { Length: > 0 } rec && rec != Origin(c) + "/auth/saml/acs") return (null, "The answer is meant for another address.");
        if (sc.GetAttribute("InResponseTo") != pe.Nonce) return (null, "The answer is not for this sign-in.");
        if (DateTime.TryParse(sc.GetAttribute("NotOnOrAfter"), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var sna) && now - skew >= sna) return (null, "The sign-in has expired. Try again.");
        var nameId = asn.SelectSingleNode("a:Subject/a:NameID", ns)?.InnerText.Trim() ?? "";
        var attrs = asn.SelectNodes("a:AttributeStatement/a:Attribute", ns)!.Cast<XmlElement>().ToDictionary(a => a.GetAttribute("Name"), a => a.SelectNodes("a:AttributeValue", ns)!.Cast<XmlNode>().Select(v => v.InnerText.Trim()).ToList(), StringComparer.OrdinalIgnoreCase);
        string First(params string[] n) => n.Select(k => attrs.TryGetValue(k, out var v) ? v.FirstOrDefault() : null).FirstOrDefault(v => !string.IsNullOrEmpty(v)) ?? "";
        var email = First("email", "mail", "emailaddress", "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress", "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/upn"); if (email.Length == 0 && nameId.Contains('@')) email = nameId;
        var name = First("displayname", "name", "http://schemas.microsoft.com/identity/claims/displayname", "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"); if (name.Length == 0) name = email.Length > 0 ? email : nameId;
        var gk = new[] { S.SsoGroupsClaim, "groups", "memberOf", "http://schemas.microsoft.com/ws/2008/06/identity/claims/groups", "http://schemas.microsoft.com/ws/2008/06/identity/claims/role" };
        var groups = gk.Where(k => k.Length > 0 && attrs.ContainsKey(k)).SelectMany(k => attrs[k]).Distinct().ToList();
        return (new Person(email.Length > 0 ? email : nameId, name, email, groups), null);
    }
    /// <summary>SignedXml that finds elements by the SAML "ID" attribute.</summary>
    class IdSignedXml : SignedXml
    {
        readonly string _attr;
        public IdSignedXml(XmlDocument d, string attr) : base(d) { _attr = attr; }
        public override XmlElement? GetIdElement(XmlDocument? document, string idValue)
        {
            var found = document?.SelectNodes($"//*[@{_attr}='{idValue.Replace("'", "")}']");
            return found is { Count: 1 } ? (XmlElement)found[0]! : null;   // two elements with the same ID = wrapping attempt
        }
    }
    public string Metadata(HttpContext c) => $"""<?xml version="1.0"?><md:EntityDescriptor xmlns:md="urn:oasis:names:tc:SAML:2.0:metadata" entityID="{Origin(c)}/auth/saml/metadata"><md:SPSSODescriptor AuthnRequestsSigned="false" WantAssertionsSigned="true" protocolSupportEnumeration="urn:oasis:names:tc:SAML:2.0:protocol"><md:NameIDFormat>urn:oasis:names:tc:SAML:1.1:nameid-format:emailAddress</md:NameIDFormat><md:AssertionConsumerService Binding="urn:oasis:names:tc:SAML:2.0:bindings:HTTP-POST" Location="{Origin(c)}/auth/saml/acs" index="0" isDefault="true"/></md:SPSSODescriptor></md:EntityDescriptor>""";

    /// <summary>The console account for a person from the provider: groups first, else the default role for an allowed
    /// e-mail domain; nobody else.</summary>
    public (User? u, string? err) Account(Person p)
    {
        var domains = S.SsoDomains.Split(',', ';', ' ').Select(x => x.Trim().TrimStart('@').ToLowerInvariant()).Where(x => x.Length > 0).ToList();
        var dom = p.Email.Contains('@') ? p.Email[(p.Email.LastIndexOf('@') + 1)..].ToLowerInvariant() : "";
        if (domains.Count > 0 && !domains.Contains(dom)) return (null, $"Accounts from {(dom.Length > 0 ? dom : "that provider")} may not sign in here.");
        var groups = _store.Groups.Where(g => g.Directory.Length > 0 && p.Groups.Any(x => string.Equals(x, g.Directory, StringComparison.OrdinalIgnoreCase))).ToList();
        string role;
        if (groups.Count > 0) role = groups.OrderByDescending(g => Roles.Level(g.Role)).First().Role;
        else if (S.SsoDefaultRole.Length > 0 && domains.Count > 0) role = S.SsoDefaultRole;
        else return (null, "Your account is not in a group that may use this console. Ask your administrator.");
        var u = _store.Users.FirstOrDefault(x => x.Kind == "sso" && string.Equals(x.Username, p.Login, StringComparison.OrdinalIgnoreCase));
        if (u is { On: false }) return (null, "This account is switched off here.");
        if (_store.Users.Any(x => x.Kind != "sso" && string.Equals(x.Username, p.Login, StringComparison.OrdinalIgnoreCase))) return (null, "A local account has the same name; ask your administrator.");
        u ??= new User { Id = Store.NewId("u"), Username = p.Login, Kind = "sso", On = true };
        u.Name = p.Name.Length > 0 ? p.Name : p.Login; u.Email = p.Email; u.Role = role;
        u.Group = groups.Count > 0 ? string.Join(", ", groups.Select(g => g.Name)) : "(e-mail domain)";
        u.Sources = groups.Count == 0 || groups.Any(g => g.Sources == null) ? null : groups.SelectMany(g => g.Sources!).Distinct().ToList();
        u.Layouts = groups.Count == 0 || groups.Any(g => g.Layouts == null) ? null : groups.SelectMany(g => g.Layouts!).Distinct().ToList();
        u.Walls = groups.Count == 0 || groups.Any(g => g.Walls == null) ? null : groups.SelectMany(g => g.Walls!).Distinct().ToList();
        u.NoRecord = groups.Count > 0 && groups.All(g => g.NoRecord);
        u.Hash = ""; u.MustChange = false; _store.SaveUser(u);
        return (u, null);
    }
}
