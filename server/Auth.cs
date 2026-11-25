using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace WallPro;

/// <summary>Password hashing, sign-in sessions and API keys.</summary>
public class Auth
{
    public const string Cookie = "wp_session";
    const int Iter = 120_000;
    readonly Store _store;
    readonly ConcurrentDictionary<string, (string userId, DateTime exp)> _sessions = new();
    readonly ConcurrentDictionary<string, (int fails, DateTime until)> _lock = new();

    public Auth(Store store) => _store = store;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var h = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iter, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iter}${Convert.ToBase64String(salt)}${Convert.ToBase64String(h)}";
    }

    public static bool Verify(string password, string stored)
    {
        var p = stored.Split('$');
        if (p.Length != 4 || p[0] != "pbkdf2") return false;
        var salt = Convert.FromBase64String(p[2]); var want = Convert.FromBase64String(p[3]);
        var got = Rfc2898DeriveBytes.Pbkdf2(password, salt, int.Parse(p[1]), HashAlgorithmName.SHA256, want.Length);
        return CryptographicOperations.FixedTimeEquals(got, want);
    }

    /// <summary>Returns a session token, or null. Five wrong passwords lock the name for 5 minutes.</summary>
    public (string? token, User? user, string? error) Login(string username, string password, string ip)
    {
        var key = username.ToLowerInvariant();
        if (_lock.TryGetValue(key, out var l) && l.until > DateTime.UtcNow)
            return (null, null, "Too many attempts. Try again in a few minutes.");
        var u = _store.Users.FirstOrDefault(x => x.On && string.Equals(x.Username, username, StringComparison.OrdinalIgnoreCase));
        if (u == null || !Verify(password, u.Hash))
        {
            var f = _lock.TryGetValue(key, out var o) ? o.fails + 1 : 1;
            _lock[key] = (f, f >= 5 ? DateTime.UtcNow.AddMinutes(5) : DateTime.MinValue);
            _store.Log(new Actor("", "unknown", ""), "User", $"Failed sign-in for \"{username}\" from {ip}", "Denied");
            return (null, null, "Wrong user name or password.");
        }
        _lock.TryRemove(key, out _);
        var token = Store.NewKey();
        _sessions[token] = (u.Id, DateTime.UtcNow.AddHours(12));
        u.Last = DateTime.UtcNow.ToString("o"); _store.SaveUser(u);
        _store.Log(new Actor(u.Id, u.Name, u.Role), "User", $"Signed in from {ip}");
        return (token, u, null);
    }

    public void Logout(string token) => _sessions.TryRemove(token, out _);
    public void EndSessionsFor(string userId) { foreach (var kv in _sessions.Where(kv => kv.Value.userId == userId).ToList()) _sessions.TryRemove(kv.Key, out _); }

    /// <summary>Who is calling: a signed-in user (cookie or bearer token) or a control system with the API key.</summary>
    public Actor? Resolve(HttpContext ctx)
    {
        string? token = ctx.Request.Cookies[Cookie];
        var authz = ctx.Request.Headers.Authorization.ToString();
        if (token == null && authz.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) token = authz[7..].Trim();
        if (token != null && _sessions.TryGetValue(token, out var s))
        {
            if (s.exp < DateTime.UtcNow) { _sessions.TryRemove(token, out _); return null; }
            var u = _store.Users.FirstOrDefault(x => x.Id == s.userId && x.On);
            if (u != null) { _sessions[token] = (s.userId, DateTime.UtcNow.AddHours(12)); return new Actor(u.Id, u.Name, u.Role); }
        }
        var key = ctx.Request.Headers["X-Api-Key"].ToString();
        if (!string.IsNullOrEmpty(key) && CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(key), System.Text.Encoding.UTF8.GetBytes(_store.Settings.ApiKey)))
            return new Actor("api", "API client", Roles.Api);
        return null;
    }
}
