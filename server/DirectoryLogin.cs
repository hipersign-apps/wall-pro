using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;

namespace WallPro;

/// <summary>
/// 0.8: sign-in with Active Directory (or another LDAP directory). The person's own name and password are checked by
/// the directory; Wall Pro then reads their groups (nested groups too in Active Directory) and maps them to a role and
/// to the sources and layouts set for those groups on the Users page.
///
/// Active Directory needs no service account: "anna" becomes anna@corp.local (or CORP\anna) and her own sign-in is
/// used to read her groups. Other directories (OpenLDAP, FreeIPA…) need a service account to find the person first.
/// </summary>
public class DirectoryLogin
{
    readonly Store _store;
    public DirectoryLogin(Store store) => _store = store;

    public record Result(bool Ok, bool Unreachable, string Error, string Account, string DisplayName, List<string> Groups);
    static Result Fail(string e, bool unreachable = false) => new(false, unreachable, e, "", "", new());

    public static bool GroupMatches(string wanted, string groupDn)
    {
        wanted = (wanted ?? "").Trim(); if (wanted.Length == 0) return false;
        if (string.Equals(wanted, groupDn, StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(wanted, Cn(groupDn), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>First part of a distinguished name: "CN=VideoWall Operators,OU=Groups,DC=corp" → "VideoWall Operators".</summary>
    public static string Cn(string dn)
    {
        var first = dn.Split(',')[0];
        var eq = first.IndexOf('=');
        return eq > 0 ? first[(eq + 1)..].Trim() : dn.Trim();
    }

    /// <summary>RFC 4515 escaping for a value inside a search filter.</summary>
    public static string Esc(string v)
    {
        var sb = new StringBuilder();
        foreach (var ch in v)
            sb.Append(ch switch { '\\' => "\\5c", '*' => "\\2a", '(' => "\\28", ')' => "\\29", '\0' => "\\00", _ => ch.ToString() });
        return sb.ToString();
    }

    LdapConnection Connect()
    {
        var s = _store.Settings;
        var id = new LdapDirectoryIdentifier(s.DirServer.Trim(), s.DirPort > 0 ? s.DirPort : (s.DirSsl ? 636 : 389));
        var c = new LdapConnection(id) { AuthType = AuthType.Basic, Timeout = TimeSpan.FromSeconds(10) };
        c.SessionOptions.ProtocolVersion = 3;
        c.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
        if (s.DirSsl) c.SessionOptions.SecureSocketLayer = true;
        return c;
    }

    /// <summary>The short name as the directory expects it: anna → anna@corp.local or CORP\anna.</summary>
    string BindName(string login)
    {
        var d = _store.Settings.DirDomain.Trim();
        if (login.Contains('@') || login.Contains('\\') || login.Contains('=') || d.Length == 0) return login;
        return d.Contains('.') ? $"{login}@{d}" : $"{d}\\{login}";
    }

    static string Short(string login) => login.Contains('\\') ? login[(login.IndexOf('\\') + 1)..] : login.Contains('@') ? login[..login.IndexOf('@')] : login;

    string BaseDn()
    {
        var s = _store.Settings;
        if (s.DirBaseDn.Trim().Length > 0) return s.DirBaseDn.Trim();
        var d = s.DirDomain.Trim();
        return d.Contains('.') ? string.Join(",", d.Split('.').Select(p => "DC=" + p)) : "";
    }

    public Result SignIn(string login, string password)
    {
        var s = _store.Settings;
        if (!s.DirOn || s.DirServer.Trim().Length == 0) return Fail("Directory sign-in is not set up.");
        if (string.IsNullOrEmpty(password)) return Fail("Enter your password.");   // an empty password would be an anonymous bind
        login = login.Trim();
        if (login.Length == 0 || login.Length > 200) return Fail("Enter your user name.");
        var baseDn = BaseDn();
        if (baseDn.Length == 0) return Fail("Set the domain or the search base on the Users page.");
        var shortName = Short(login);
        var who = $"(|(sAMAccountName={Esc(shortName)})(userPrincipalName={Esc(login.Contains('@') ? login : BindName(login))})(uid={Esc(shortName)})(mail={Esc(login)}))";
        try
        {
            using var c = Connect();
            string userDn; SearchResultEntry? entry;
            var bindUser = s.DirBindUser.Trim();
            if (bindUser.Length > 0)
            {
                // Find the person with the service account, then check their own password.
                c.Bind(new NetworkCredential(BindName(bindUser), Secrets.Unprotect(s.DirBindSecret) ?? ""));
                entry = Find(c, baseDn, $"(&(|(objectClass=person)(objectClass=user)(objectClass=inetOrgPerson)){who})");
                if (entry == null) return Fail("Wrong user name or password.");
                userDn = entry.DistinguishedName;
                using var mine = Connect();
                try { mine.Bind(new NetworkCredential(userDn, password)); }
                catch (LdapException e) when (e.ErrorCode == 49) { return Fail("Wrong user name or password."); }
            }
            else
            {
                try { c.Bind(new NetworkCredential(BindName(login), password)); }
                catch (LdapException e) when (e.ErrorCode == 49) { return Fail("Wrong user name or password."); }
                entry = Find(c, baseDn, $"(&(|(objectClass=person)(objectClass=user)){who})");
                if (entry == null) return Fail("Signed in, but the account was not found under the search base.");
                userDn = entry.DistinguishedName;
            }
            var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in Values(entry, "memberOf")) groups.Add(g);
            // Nested groups (Active Directory) and group lists kept on the group (OpenLDAP groupOfNames / posixGroup).
            Search(c, baseDn, $"(member:1.2.840.113556.1.4.1941:={Esc(userDn)})", groups);
            Search(c, baseDn, $"(|(&(objectClass=groupOfNames)(member={Esc(userDn)}))(&(objectClass=groupOfUniqueNames)(uniqueMember={Esc(userDn)}))(&(objectClass=posixGroup)(memberUid={Esc(shortName)})))", groups);
            var account = First(entry, "sAMAccountName") ?? First(entry, "uid") ?? shortName;
            var display = First(entry, "displayName") ?? First(entry, "cn") ?? account;
            return new Result(true, false, "", account, display, groups.ToList());
        }
        catch (LdapException e) when (e.ErrorCode == 81 || e.ErrorCode == 91 || e.ErrorCode == 85)
        { return Fail($"The directory server {s.DirServer} cannot be reached.", true); }
        catch (LdapException e) when (e.ErrorCode == 49)
        { return Fail(bindUser(s) ? "The service account on the Users page was refused by the directory." : "Wrong user name or password."); }
        catch (Exception e) { return Fail("Directory error: " + e.Message, true); }
    }

    static bool bindUser(Settings s) => s.DirBindUser.Trim().Length > 0;

    static SearchResultEntry? Find(LdapConnection c, string baseDn, string filter)
    {
        var r = (SearchResponse)c.SendRequest(new SearchRequest(baseDn, filter, SearchScope.Subtree, "distinguishedName", "sAMAccountName", "uid", "displayName", "cn", "memberOf", "userPrincipalName", "mail") { SizeLimit = 2 });
        return r.Entries.Count == 1 ? r.Entries[0] : null;
    }

    static void Search(LdapConnection c, string baseDn, string filter, HashSet<string> into)
    {
        try
        {
            var r = (SearchResponse)c.SendRequest(new SearchRequest(baseDn, filter, SearchScope.Subtree, "cn") { SizeLimit = 500 });
            foreach (SearchResultEntry e in r.Entries) into.Add(e.DistinguishedName);
        }
        catch (DirectoryOperationException) { }   // a directory that does not know the rule or the class: skip
    }

    static IEnumerable<string> Values(SearchResultEntry e, string attr)
    {
        if (!e.Attributes.Contains(attr)) yield break;
        foreach (var v in e.Attributes[attr].GetValues(typeof(string))) if (v is string s) yield return s;
    }
    static string? First(SearchResultEntry e, string attr) => Values(e, attr).FirstOrDefault() is { Length: > 0 } v ? v : null;
}
