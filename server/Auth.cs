using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace WallPro;

/// <summary>Password hashing, sign-in (local or Active Directory), two-step codes, sessions and API keys.</summary>
public class Auth
{
    public const string Cookie = "wp_session";
    const int Iter = 120_000;
    readonly Store _store;
    readonly DirectoryLogin _dir;
    readonly ConcurrentDictionary<string, Session> _sessions = new();
    readonly ConcurrentDictionary<string, (int fails, DateTime until)> _lock = new();
    // Password was right, code still to come: ticket -> user, valid 5 minutes, 5 tries.
    readonly ConcurrentDictionary<string, (string userId, DateTime exp, int tries)> _tickets = new();
    // Authenticator setup not yet confirmed: user -> secret.
    readonly ConcurrentDictionary<string, string> _pendingTotp = new();
    // Last code step used per user, so a code cannot be used twice.
    readonly ConcurrentDictionary<string, long> _lastStep = new();

    record Session(string UserId, DateTime Exp, bool Needs2fa, DateTime Active);
    // 1.4: sessions carried over a planned restart (update or rollback), keyed by a hash of the token so the file is useless if copied.
    readonly ConcurrentDictionary<string, Session> _carried = new();
    static string TokenHash(string t) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(t)));

    /// <summary>1.4: before a planned restart, keep who is signed in, so the console does not ask everyone to sign in again.</summary>
    public void SaveForRestart(string path)
    {
        try
        {
            var list = _sessions.Where(kv => kv.Value.Exp > DateTime.UtcNow)
                .Select(kv => new { h = TokenHash(kv.Key), u = kv.Value.UserId, e = kv.Value.Exp, n = kv.Value.Needs2fa }).ToList();
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new { at = DateTime.UtcNow, list }));
        }
        catch { }
    }
    /// <summary>1.4: after a planned restart, take the saved sessions back (only if saved in the last 15 minutes); the file is removed.</summary>
    public void LoadAfterRestart(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            var j = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            File.Delete(path);
            if (DateTime.UtcNow - (DateTime)j["at"]! > TimeSpan.FromMinutes(15)) return;
            foreach (var x in j["list"]!.AsArray())
                _carried[(string)x!["h"]!] = new Session((string)x["u"]!, (DateTime)x["e"]!, (bool)x["n"]!, DateTime.UtcNow);
        }
        catch { try { File.Delete(path); } catch { } }
    }

    /// <summary>1.1: what is wrong with a new password under the current rules, or null.</summary>
    public static string? PasswordProblem(string pw, Settings st, string? username = null)
    {
        int min = Math.Clamp(st.PwMinLen, 8, 64);
        if (pw.Length < min) return $"Use at least {min} characters.";
        if (st.PwMix && !(pw.Any(char.IsUpper) && pw.Any(char.IsLower) && pw.Any(char.IsDigit))) return "Use capital and small letters and at least one number.";
        if (st.PwSymbol && pw.All(char.IsLetterOrDigit)) return "Use at least one symbol, such as ! # or %.";
        // With stricter rules switched on, the sign-in name may not be part of the password either.
        bool strict = st.PwMix || st.PwSymbol || st.PwMinLen > 8;
        if (strict && username is { Length: > 2 } && pw.Contains(username, StringComparison.OrdinalIgnoreCase)) return "The password must not contain the sign-in name.";
        return null;
    }
    /// <summary>1.1: sign-in names locked after too many wrong passwords, and unlocking one early.</summary>
    public IEnumerable<(string name, DateTime until)> Locked() => _lock.Where(kv => kv.Value.until > DateTime.UtcNow).Select(kv => (kv.Key, kv.Value.until)).ToList();
    public void Unlock(string name) => _lock.TryRemove(name.Trim().ToLowerInvariant(), out _);
    /// <summary>1.1: the person is using the console (a change, or a ping from the page while they move the mouse or type).</summary>
    public void Touch(HttpContext ctx) { var t = Token(ctx); if (t != null && _sessions.TryGetValue(t, out var s)) _sessions[t] = s with { Active = DateTime.UtcNow }; }

    public Auth(Store store, DirectoryLogin dir) { _store = store; _dir = dir; }

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var h = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iter, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iter}${Convert.ToBase64String(salt)}${Convert.ToBase64String(h)}";
    }

    public static bool Verify(string password, string stored)
    {
        var p = (stored ?? "").Split('$');
        if (p.Length != 4 || p[0] != "pbkdf2") return false;
        var salt = Convert.FromBase64String(p[2]); var want = Convert.FromBase64String(p[3]);
        var got = Rfc2898DeriveBytes.Pbkdf2(password, salt, int.Parse(p[1]), HashAlgorithmName.SHA256, want.Length);
        return CryptographicOperations.FixedTimeEquals(got, want);
    }

    public record LoginResult(string? Token, User? User, string? Error, string? Ticket = null, bool Setup2fa = false);

    /// <summary>
    /// Step 1 of sign-in. Local accounts are checked here; anyone else is checked against Active Directory when it is
    /// switched on. People with two-step sign-in get a ticket and must send their code next (<see cref="LoginCode"/>).
    /// Five wrong attempts lock the name for 5 minutes.
    /// </summary>
    public LoginResult Login(string username, string password, string ip)
    {
        username = username.Trim();
        var key = username.ToLowerInvariant();
        if (_lock.TryGetValue(key, out var l) && l.until > DateTime.UtcNow)
            return new(null, null, "Too many attempts. Try again in a few minutes.");
        var local = _store.Users.FirstOrDefault(x => x.Kind is not ("directory" or "sso") && string.Equals(x.Username, username, StringComparison.OrdinalIgnoreCase));
        User? u = null; string? err = null;
        if (local != null) { if (local.On && local.Kind != "support" && local.Hash.Length > 0 && Verify(password, local.Hash)) u = local; }
        else if (_store.Settings.DirOn && password.Length > 0)
        {
            var r = _dir.SignIn(username, password);
            if (r.Ok) (u, err) = DirectoryUser(username, r);
            else if (r.Unreachable) err = "The directory server cannot be reached. Ask your administrator, or sign in with a local account.";
        }
        if (u == null)
        {
            var f = _lock.TryGetValue(key, out var o) ? o.fails + 1 : 1;
            var st = _store.Settings; int maxF = Math.Clamp(st.LockFails, 3, 20), mins = Math.Clamp(st.LockMinutes, 1, 1440);
            _lock[key] = f >= maxF ? (0, DateTime.UtcNow.AddMinutes(mins)) : (f, DateTime.MinValue);
            if (f >= maxF) _store.Log(new Actor("", "unknown", ""), "User", $"Sign-in name \"{username}\" locked for {mins} minutes after {maxF} wrong passwords (last from {ip})", "Denied");
            _store.Log(new Actor("", "unknown", ""), "User", $"Failed sign-in for \"{username}\" from {ip}{(err != null ? ": " + err : "")}", "Denied");
            return new(null, null, err ?? "Wrong user name or password.");
        }
        _lock.TryRemove(key, out _);
        if (u.TotpOn && !string.IsNullOrEmpty(u.Totp))
        {
            var t = Store.NewKey(); _tickets[t] = (u.Id, DateTime.UtcNow.AddMinutes(5), 0);
            return new(null, u, null, t);
        }
        return Start(u, ip, _store.Settings.Require2fa);
    }

    /// <summary>Step 2: the 6-digit code from the authenticator app.</summary>
    public LoginResult LoginCode(string ticket, string code, string ip)
    {
        if (!_tickets.TryGetValue(ticket ?? "", out var t) || t.exp < DateTime.UtcNow) { _tickets.TryRemove(ticket ?? "", out _); return new(null, null, "That took too long. Sign in again."); }
        var u = _store.Users.FirstOrDefault(x => x.Id == t.userId && x.On);
        if (u == null) return new(null, null, "Sign in again.");
        if (!CheckCode(u, code))
        {
            if (t.tries + 1 >= 5) { _tickets.TryRemove(ticket!, out _); _store.Log(new Actor(u.Id, u.Name, u.Role), "User", $"Five wrong sign-in codes from {ip}", "Denied"); return new(null, null, "Too many wrong codes. Sign in again."); }
            _tickets[ticket!] = (t.userId, t.exp, t.tries + 1);
            return new(null, null, "That code is not right. Use the newest code in the app.", ticket);
        }
        _tickets.TryRemove(ticket!, out _);
        return Start(u, ip, false);
    }

    LoginResult Start(User u, string ip, bool needs2fa)
    {
        var token = Store.NewKey();
        _sessions[token] = new Session(u.Id, DateTime.UtcNow.AddHours(Math.Clamp(_store.Settings.SessionHours, 1, 168)), needs2fa && !u.TotpOn, DateTime.UtcNow);
        u.Last = DateTime.UtcNow.ToString("o");
        // 1.1 maximum password age: an old password must be changed now (accounts from before 1.1 start counting today).
        if (u.Kind is not ("directory" or "sso")) { u.PwChanged ??= DateTime.UtcNow; if (_store.Settings.PwMaxDays > 0 && DateTime.UtcNow - u.PwChanged > TimeSpan.FromDays(_store.Settings.PwMaxDays)) u.MustChange = true; }
        _store.SaveUser(u);
        _store.Log(new Actor(u.Id, u.Name, u.Role), "User", $"Signed in from {ip}{(u.Kind == "directory" ? " (directory)" : "")}{(u.TotpOn ? " with a code" : "")}");
        return new(token, u, null, null, needs2fa && !u.TotpOn);
    }

    /// <summary>18 Dec 2026 (R3): a person who signed in at the company's single sign-on provider.</summary>
    public LoginResult StartSso(User u, string ip, string how) { var r = Start(u, ip, false); _store.Log(new Actor(u.Id, u.Name, u.Role), "User", $"Signed in with {how}"); return r; }

    /// <summary>16 Dec 2026 (Sign Pro Cloud): Hipersign support opens a customer's console from the Hipersign portal. One
    /// account named "Hipersign support" (kind "support", no password that works) is used, so the customer sees it under
    /// Users and in the event log; each visit is logged with the person's name.</summary>
    public string StartSupport(string who, string ip)
    {
        var u = _store.Users.FirstOrDefault(x => x.Kind == "support");
        if (u == null)
        {
            u = new User { Id = Store.NewId("u"), Name = "Hipersign support", Username = "hipersign-support", Role = Roles.Admin, Kind = "support",
                Hash = "", On = true, MustChange = false, PwChanged = DateTime.UtcNow };
        }
        u.On = true; u.MustChange = false;
        var token = Store.NewKey();
        _sessions[token] = new Session(u.Id, DateTime.UtcNow.AddHours(4), false, DateTime.UtcNow);
        u.Last = DateTime.UtcNow.ToString("o"); _store.SaveUser(u);
        _store.Log(new Actor(u.Id, u.Name, u.Role), "User", $"Hipersign support ({who}) opened this console from the Hipersign portal ({ip})");
        return token;
    }

    /// <summary>Directory people get a Wall Pro account (no password here) that follows their directory groups at every sign-in.</summary>
    (User?, string?) DirectoryUser(string login, DirectoryLogin.Result r)
    {
        var groups = _store.Groups.Where(g => r.Groups.Any(x => DirectoryLogin.GroupMatches(g.Directory, x))).ToList();
        var userName = r.Account.Length > 0 ? r.Account : login;
        var u = _store.Users.FirstOrDefault(x => x.Kind == "directory" && string.Equals(x.Username, userName, StringComparison.OrdinalIgnoreCase));
        if (u is { On: false }) return (null, "This account is switched off in Wall Pro.");
        if (groups.Count == 0) return (null, "Your directory account is not in any group that may use the video wall.");
        u ??= new User { Id = Store.NewId("u"), Username = userName, Kind = "directory", On = true };
        u.Name = r.DisplayName.Length > 0 ? r.DisplayName : userName;
        u.Role = groups.OrderByDescending(g => Roles.Level(g.Role)).First().Role;
        u.Group = string.Join(", ", groups.Select(g => g.Name));
        u.Sources = groups.Any(g => g.Sources == null) ? null : groups.SelectMany(g => g.Sources!).Distinct().ToList();
        u.Layouts = groups.Any(g => g.Layouts == null) ? null : groups.SelectMany(g => g.Layouts!).Distinct().ToList();
        u.Walls = groups.Any(g => g.Walls == null) ? null : groups.SelectMany(g => g.Walls!).Distinct().ToList();
        u.NoRecord = groups.All(g => g.NoRecord);
        u.Hash = ""; u.MustChange = false;
        _store.SaveUser(u);
        return (u, null);
    }

    public void Logout(string token) => _sessions.TryRemove(token, out _);
    public void EndSessionsFor(string userId) { foreach (var kv in _sessions.Where(kv => kv.Value.UserId == userId).ToList()) _sessions.TryRemove(kv.Key, out _); }

    // ---------- two-step sign-in (TOTP, RFC 6238: 6 digits, 30 seconds, like Google or Microsoft Authenticator) ----------

    public (string secret, string uri) StartTotp(User u)
    {
        var secret = Base32(RandomNumberGenerator.GetBytes(20));
        _pendingTotp[u.Id] = secret;
        var issuer = "Hipersign Wall Pro";
        var uri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(u.Username)}?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits=6&period=30";
        return (secret, uri);
    }

    /// <summary>Switches two-step sign-in on once the first code from the app is right; the current session no longer needs setup.</summary>
    public bool ConfirmTotp(User u, string code, string? token)
    {
        if (!_pendingTotp.TryGetValue(u.Id, out var secret) || !Totp.Check(secret, code, out var step)) return false;
        _pendingTotp.TryRemove(u.Id, out _);
        u.Totp = Secrets.Protect(secret); u.TotpOn = true; _store.SaveUser(u);
        _lastStep[u.Id] = step;
        if (token != null && _sessions.TryGetValue(token, out var s)) _sessions[token] = s with { Needs2fa = false };
        return true;
    }

    public bool CheckCode(User u, string code)
    {
        var secret = Secrets.Unprotect(u.Totp);
        if (string.IsNullOrEmpty(secret) || !Totp.Check(secret, code, out var step)) return false;
        if (_lastStep.TryGetValue(u.Id, out var last) && step <= last) return false;   // already used
        _lastStep[u.Id] = step;
        return true;
    }

    public void ClearTotp(User u) { u.Totp = null; u.TotpOn = false; _store.SaveUser(u); _pendingTotp.TryRemove(u.Id, out _); }

    static string Base32(byte[] b)
    {
        const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var sb = new System.Text.StringBuilder(); int buf = 0, bits = 0;
        foreach (var x in b) { buf = (buf << 8) | x; bits += 8; while (bits >= 5) { sb.Append(A[(buf >> (bits - 5)) & 31]); bits -= 5; } }
        if (bits > 0) sb.Append(A[(buf << (5 - bits)) & 31]);
        return sb.ToString();
    }

    public static string? Token(HttpContext ctx)
    {
        string? token = ctx.Request.Cookies[Cookie];
        var authz = ctx.Request.Headers.Authorization.ToString();
        if (token == null && authz.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) token = authz[7..].Trim();
        return token;
    }

    /// <summary>Who is calling: a signed-in user (cookie or bearer token) or a control system with the API key.</summary>
    public Actor? Resolve(HttpContext ctx)
    {
        if (TunnelAgent.Resolve(ctx) is Actor tunnelled) return tunnelled;   // 1.4: the central console's remote console
        var token = Token(ctx);
        if (token != null && !_carried.IsEmpty && _carried.TryRemove(TokenHash(token), out var carried)) _sessions[token] = carried;
        if (token != null && _sessions.TryGetValue(token, out var s))
        {
            int idle = Math.Clamp(_store.Settings.IdleMinutes, 0, 1440);
            if (s.Exp < DateTime.UtcNow || (idle > 0 && DateTime.UtcNow - s.Active > TimeSpan.FromMinutes(idle))) { _sessions.TryRemove(token, out _); return null; }
            var u = _store.Users.FirstOrDefault(x => x.Id == s.UserId && x.On);
            if (u != null)
            {
                _sessions[token] = s with { Exp = DateTime.UtcNow.AddHours(Math.Clamp(_store.Settings.SessionHours, 1, 168)) };
                return new Actor(u.Id, u.Name, u.Role)
                {
                    Srcs = u.Sources == null ? null : new HashSet<string>(u.Sources),
                    Lays = u.Layouts == null ? null : new HashSet<string>(u.Layouts),
                    WallIds = u.Walls == null ? null : new HashSet<string>(u.Walls),
                    NoRecord = u.NoRecord,
                    Needs2fa = s.Needs2fa && !u.TotpOn
                };
            }
        }
        // 0.9: a paired touch panel acts as an operator limited to the room: its camera, the main wall, no layouts.
        var pk = ctx.Request.Headers["X-Panel-Key"].ToString();
        if (!string.IsNullOrEmpty(pk))
        {
            var h = Panels.Hash(pk);
            var p = _store.Panels.FirstOrDefault(x => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(x.KeyHash), System.Text.Encoding.ASCII.GetBytes(h)));
            if (p == null) return null;
            if (p.LastSeen == null || DateTime.UtcNow - p.LastSeen > TimeSpan.FromMinutes(5))
            { p.LastSeen = DateTime.UtcNow; p.Ip = ctx.Connection.RemoteIpAddress?.MapToIPv4().ToString(); _store.SavePanel(p); }
            // 1.9: a RoomBook door panel of another room may only use its own room's booking (view level: no walls, sources or room control).
            if (!string.IsNullOrEmpty(p.Space))
                return new Actor("panel:" + p.Id, "Door panel " + p.Name, "Door panel")
                { Srcs = new HashSet<string>(), Lays = new HashSet<string>(), WallIds = new HashSet<string>(), IsPanel = true };
            var cam = _store.Settings.RoomCamera;
            return new Actor("panel:" + p.Id, "Touch panel " + p.Name, Roles.Operator)
            {
                Srcs = cam == null ? new HashSet<string>() : new HashSet<string> { cam },
                Lays = new HashSet<string>(), WallIds = new HashSet<string> { "main" }, IsPanel = true
            };
        }
        var key = ctx.Request.Headers["X-Api-Key"].ToString();
        // 1.8: AI agents (MCP) send the API key as a bearer token.
        if (string.IsNullOrEmpty(key) && token != null && !ctx.Request.Cookies.ContainsKey(Cookie)) key = token;
        if (!string.IsNullOrEmpty(key) && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(key), System.Text.Encoding.UTF8.GetBytes(_store.Settings.ApiKey)))
            return new Actor("api", "API client", Roles.Api);
        return null;
    }
}

/// <summary>RFC 6238 time-based codes (HMAC-SHA1, 30 s, 6 digits), accepting one step either side for clock drift.</summary>
public static class Totp
{
    public static bool Check(string base32, string code, out long usedStep)
    {
        usedStep = 0;
        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        if (code.Length != 6) return false;
        var key = FromBase32(base32);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        for (long st = now - 1; st <= now + 1; st++)
            if (CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(Code(key, st)), System.Text.Encoding.ASCII.GetBytes(code))) { usedStep = st; return true; }
        return false;
    }

    public static string Code(byte[] key, long step)
    {
        var msg = BitConverter.GetBytes(step); if (BitConverter.IsLittleEndian) Array.Reverse(msg);
        var h = HMACSHA1.HashData(key, msg);
        int o = h[^1] & 0xf;
        int bin = ((h[o] & 0x7f) << 24) | (h[o + 1] << 16) | (h[o + 2] << 8) | h[o + 3];
        return (bin % 1_000_000).ToString("D6");
    }

    public static byte[] FromBase32(string s)
    {
        const string A = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var outp = new List<byte>(); int buf = 0, bits = 0;
        foreach (var ch in s.ToUpperInvariant().Where(c => c != '=' && c != ' '))
        {
            var v = A.IndexOf(ch); if (v < 0) continue;
            buf = (buf << 5) | v; bits += 5;
            if (bits >= 8) { outp.Add((byte)((buf >> (bits - 8)) & 0xff)); bits -= 8; }
        }
        return outp.ToArray();
    }
}
