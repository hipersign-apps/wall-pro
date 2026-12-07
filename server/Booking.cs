using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>0.9: one meeting on the room's calendar (times in UTC).</summary>
public record Meeting(string Id, string Title, string Organizer, DateTime Start, DateTime End, bool Private, string? OrganizerEmail = null, string? JoinUrl = null)
{
    /// <summary>1.8: the Teams, Zoom, Meet or Webex link in a meeting's text (its location, description or body).</summary>
    public static string? FindJoin(params string?[] texts)
    {
        foreach (var t in texts)
        {
            if (string.IsNullOrEmpty(t)) continue;
            var m = System.Text.RegularExpressions.Regex.Match(t, @"https://(teams\.microsoft\.com/(l/meetup-join|meet)/|teams\.live\.com/meet/|([a-z0-9-]+\.)?zoom\.us/(j|my|w)/|meet\.google\.com/[a-z]|([a-z0-9-]+\.)?webex\.com/(meet|join|[a-z0-9-]+/j\.php))[^\s""'<>\\]*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return System.Net.WebUtility.HtmlDecode(m.Value).TrimEnd('.', ',', ')', ';');
        }
        return null;
    }
    public string? Platform => JoinUrl == null ? null : JoinUrl.Contains("teams.") ? "Teams" : JoinUrl.Contains("zoom.us") ? "Zoom" : JoinUrl.Contains("meet.google") ? "Google Meet" : JoinUrl.Contains("webex") ? "Webex" : "Online meeting";
}

/// <summary>0.9: a booking kept by Wall Pro itself (calendar source "local").</summary>
public class LocalBooking
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Organizer { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    /// <summary>1.9: the space it belongs to; empty = this controller's meeting room.</summary>
    public string Space { get; set; } = "";
}

public class CalendarException : Exception { public CalendarException(string m) : base(m) { } }

/// <summary>1.9: where one room's calendar lives and its booking rules (this controller's room, or a RoomBook space).</summary>
public class CalConfig
{
    public string Source = "none", MsTenant = "", MsClient = "", Mailbox = "", GoogleId = "", GoogleUser = "";
    public string? MsSecret, GoogleKey, IcsUrl;
    public bool ShowTitles = true, AllowBook = true, AutoStart, AutoEnd;
    public int CheckInMin;

    public static CalConfig Room(Settings s) => new()
    {
        Source = s.CalSource, MsTenant = s.CalMsTenant, MsClient = s.CalMsClient, MsSecret = s.CalMsSecret, Mailbox = s.CalMailbox,
        GoogleKey = s.CalGoogleKey, GoogleId = s.CalGoogleId, GoogleUser = s.CalGoogleUser, IcsUrl = s.CalIcsUrl,
        ShowTitles = s.CalShowTitles, AllowBook = s.CalAllowBook, CheckInMin = s.CalCheckInMin, AutoStart = s.CalAutoStart, AutoEnd = s.CalAutoEnd
    };

    /// <summary>A RoomBook space: its own mailbox or calendar, the shared accounts (or this room's when those are empty).</summary>
    public static CalConfig Of(Space sp, Settings s)
    {
        var ms = !string.IsNullOrEmpty(s.BookMsClient);
        var g = !string.IsNullOrEmpty(s.BookGoogleKey);
        return new()
        {
            Source = sp.Source, Mailbox = sp.Mailbox, GoogleId = sp.GoogleId, IcsUrl = sp.IcsUrl,
            MsTenant = ms ? s.BookMsTenant : s.CalMsTenant, MsClient = ms ? s.BookMsClient : s.CalMsClient, MsSecret = ms ? s.BookMsSecret : s.CalMsSecret,
            GoogleKey = g ? s.BookGoogleKey : s.CalGoogleKey, GoogleUser = g ? s.BookGoogleUser : s.CalGoogleUser,
            ShowTitles = sp.ShowTitles, AllowBook = sp.AllowBook, CheckInMin = sp.CheckInMin
        };
    }
}

/// <summary>
/// 0.9 room booking. Reads the room's calendar from Microsoft 365 (Graph, app-only), Google Calendar (service account),
/// a published calendar link (ICS, read-only) or Wall Pro's own calendar; books, extends, ends early and releases
/// meetings nobody turned up to; gets the room ready when a meeting starts and tidies it when the last one ends.
/// </summary>
public class Booking
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    // Overridable for tests (tools/calendar-mock.py).
    static string MsLogin => Environment.GetEnvironmentVariable("WALLPRO_MSLOGIN_URL") ?? "https://login.microsoftonline.com";
    static string Graph => Environment.GetEnvironmentVariable("WALLPRO_GRAPH_URL") ?? "https://graph.microsoft.com";
    static string GoogleApi => Environment.GetEnvironmentVariable("WALLPRO_GOOGLE_URL") ?? "https://www.googleapis.com";

    readonly Store _store;
    readonly IServiceProvider _sp;
    readonly object _lock = new();
    List<Meeting> _meetings = new();
    DateTime _fetched = DateTime.MinValue;
    string? _error;
    string? _token; DateTime _tokenExp; string _tokenFor = "";
    readonly HashSet<string> _checkedIn = new(), _started = new(), _ended = new(), _released = new();
    string? _lastSig;
    // Only meetings that start after check-in was switched on (or after Wall Pro started) can be released for a no-show.
    DateTime _checkInSince = DateTime.UtcNow; int _checkInWas = -1;
    // 1.9: which room this is ("" = this controller's meeting room, else a RoomBook space id), its name in the log and where its settings come from.
    readonly string _space; readonly Func<string> _name; readonly Func<CalConfig> _cfg;
    public Booking(Store store, IServiceProvider sp) : this(store, sp, "", () => "", () => CalConfig.Room(store.Settings)) { }
    public Booking(Store store, IServiceProvider sp, string space, Func<string> name, Func<CalConfig> cfg) { _store = store; _sp = sp; _space = space; _name = name; _cfg = cfg; }

    CalConfig S => _cfg();
    bool IsRoom => _space == "";
    string Cat => IsRoom ? "Room" : "Booking";
    string Who => IsRoom ? "" : _name() + ": ";
    void Changed() => _store.Touch(IsRoom ? "room" : "spaces");
    public string SpaceId => _space;
    public string Source => S.Source;
    public bool On => S.Source != "none";
    public bool Writable => S.Source is "local" or "ms365" or "google";
    public string? Error => _error;
    public DateTime Fetched => _fetched;

    public List<Meeting> Meetings { get { lock (_lock) return _meetings.Where(m => !_released.Contains(m.Id)).ToList(); } }
    public Meeting? Current(DateTime now) => Meetings.FirstOrDefault(m => m.Start <= now && m.End > now);
    public Meeting? Next(DateTime now) => Meetings.Where(m => m.Start > now).OrderBy(m => m.Start).FirstOrDefault();
    public bool CheckedIn(string id) { lock (_lock) return _checkedIn.Contains(id); }
    /// <summary>The current meeting will be released unless someone checks in.</summary>
    public bool NeedsCheckIn(DateTime now) => Current(now) is Meeting cur && S.CheckInMin > 0 && !CheckedIn(cur.Id) && cur.Start >= _checkInSince.AddMinutes(-1) && Writable;

    static (DateTime from, DateTime to) Window()
    {
        var today = DateTime.Now.Date;
        return (today.ToUniversalTime().AddHours(-1), today.AddDays(2).ToUniversalTime());
    }

    /// <summary>The calendar settings changed: forget meetings and sign-ins from the old ones.</summary>
    public void Reset() { lock (_lock) { _meetings = new(); _error = null; _token = null; _lastSig = null; } }

    // ---------- reading ----------
    public async Task Refresh()
    {
        if (!On) { lock (_lock) { _meetings = new(); _error = null; } return; }
        var (from, to) = Window();
        try
        {
            var list = S.Source switch
            {
                "local" => _store.Bookings.Where(b => b.Space == _space && b.End > from && b.Start < to).Select(b => new Meeting(b.Id, b.Title, b.Organizer, b.Start, b.End, false)).ToList(),
                "ms365" => await MsList(from, to),
                "google" => await GList(from, to),
                "ics" => await IcsList(from, to),
                _ => new List<Meeting>()
            };
            list = list.Where(m => m.End > m.Start).OrderBy(m => m.Start).ToList();
            var sig = string.Join("|", list.Select(m => $"{m.Id}{m.Start:o}{m.End:o}{m.Title}"));
            lock (_lock) { _meetings = list; _error = null; _fetched = DateTime.UtcNow; }
            if (sig != _lastSig) { _lastSig = sig; Changed(); }
        }
        catch (Exception e)
        {
            var msg = e is CalendarException ? e.Message : e is TaskCanceledException ? "The calendar service did not answer in time." : e.Message;
            if (msg != _error) _store.Log(Actor.System, Cat, Who + (IsRoom ? "Room calendar: " : "calendar: ") + msg);
            lock (_lock) _error = msg;
        }
    }

    // ---------- changing ----------
    public async Task<Meeting> BookNow(int minutes, string? title, Actor who)
    {
        if (!Writable) throw new CalendarException(S.Source == "ics" ? "This room's calendar is a published link, which is read-only. Book in Outlook or Google Calendar." : "Room booking is off.");
        if (!S.AllowBook) throw new CalendarException("Booking from the room is switched off.");
        await Refresh();
        var now = DateTime.UtcNow; now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        var end = now.AddMinutes(Math.Clamp(minutes, 5, 240));
        if (Current(DateTime.UtcNow) != null) throw new CalendarException("The room is booked right now.");
        var nx = Next(now);
        if (nx != null && nx.Start < end) throw new CalendarException($"The room is free only until {nx.Start.ToLocalTime():HH:mm}.");
        var t = string.IsNullOrWhiteSpace(title) ? "Booked in the room" : title.Trim();
        string id;
        switch (S.Source)
        {
            case "local":
                var b = new LocalBooking { Id = Store.NewId("bk"), Title = t, Organizer = who.Name, Start = now, End = end, Space = _space };
                _store.SaveBooking(b); id = b.Id; break;
            case "ms365":
                var ev = await Ms(HttpMethod.Post, $"/v1.0/users/{Uri.EscapeDataString(S.Mailbox)}/events", new JsonObject
                {
                    ["subject"] = t, ["showAs"] = "busy",
                    ["start"] = new JsonObject { ["dateTime"] = now.ToString("yyyy-MM-ddTHH:mm:ss"), ["timeZone"] = "UTC" },
                    ["end"] = new JsonObject { ["dateTime"] = end.ToString("yyyy-MM-ddTHH:mm:ss"), ["timeZone"] = "UTC" }
                });
                id = (string?)ev?["id"] ?? ""; break;
            default:
                var ge = await G(HttpMethod.Post, $"/calendar/v3/calendars/{Uri.EscapeDataString(S.GoogleId)}/events", new JsonObject
                { ["summary"] = t, ["start"] = new JsonObject { ["dateTime"] = now.ToString("o") }, ["end"] = new JsonObject { ["dateTime"] = end.ToString("o") } });
                id = (string?)ge?["id"] ?? ""; break;
        }
        lock (_lock) _checkedIn.Add(id);
        _store.Log(who, Cat, $"{Who}Booked the room now until {end.ToLocalTime():HH:mm}");
        await Refresh();
        return Meetings.FirstOrDefault(m => m.Id == id) ?? new Meeting(id, t, who.Name, now, end, false);
    }

    public async Task Extend(int minutes, Actor who)
    {
        if (!Writable) throw new CalendarException("This room's calendar is read-only.");
        await Refresh();
        var now = DateTime.UtcNow;
        var cur = Current(now) ?? throw new CalendarException("There is no meeting to extend.");
        var end = cur.End.AddMinutes(Math.Clamp(minutes, 5, 120));
        var nx = Meetings.Where(m => m.Start >= cur.End && m.Id != cur.Id).OrderBy(m => m.Start).FirstOrDefault();
        if (nx != null && nx.Start < end) throw new CalendarException(nx.Start <= cur.End ? "The next meeting starts straight after this one." : $"The room is free only until {nx.Start.ToLocalTime():HH:mm}.");
        await SetEnd(cur, end);
        lock (_lock) _ended.Remove(cur.Id);
        _store.Log(who, Cat, $"{Who}Extended \"{Title(cur)}\" until {end.ToLocalTime():HH:mm}");
        await Refresh();
    }

    public async Task EndEarly(Actor who)
    {
        await Refresh();
        var now = DateTime.UtcNow;
        var cur = Current(now) ?? throw new CalendarException("There is no meeting to end.");
        if (Writable)
        {
            var end = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
            if (end <= cur.Start) await Release(cur); else await SetEnd(cur, end);
        }
        lock (_lock) { _released.Add(cur.Id); _ended.Add(cur.Id); }
        _store.Log(who, Cat, $"{Who}Ended \"{Title(cur)}\" early: the room is free");
        if (IsRoom) await _sp.GetRequiredService<Room>().EndMeeting(who);
        await Refresh();
    }

    public void CheckIn(Actor who)
    {
        var now = DateTime.UtcNow;
        var cur = Current(now) ?? Meetings.FirstOrDefault(m => m.Start > now && m.Start <= now.AddMinutes(10)) ?? throw new CalendarException("There is no meeting to check in to.");
        bool added; lock (_lock) added = _checkedIn.Add(cur.Id);
        if (added) _store.Log(who, Cat, $"{Who}Checked in to \"{Title(cur)}\"");
        Changed();
    }

    /// <summary>1.9: check in, reading the calendar again first if the meeting is newer than the last read.</summary>
    public async Task CheckInFresh(Actor who)
    {
        try { CheckIn(who); }
        catch (CalendarException) { await Refresh(); CheckIn(who); }
    }

    async Task SetEnd(Meeting m, DateTime end)
    {
        switch (S.Source)
        {
            case "local":
                var b = _store.Bookings.FirstOrDefault(x => x.Id == m.Id) ?? throw new CalendarException("The booking is gone.");
                b.End = end; _store.SaveBooking(b); break;
            case "ms365":
                await Ms(HttpMethod.Patch, $"/v1.0/users/{Uri.EscapeDataString(S.Mailbox)}/events/{Uri.EscapeDataString(m.Id)}",
                    new JsonObject { ["end"] = new JsonObject { ["dateTime"] = end.ToString("yyyy-MM-ddTHH:mm:ss"), ["timeZone"] = "UTC" } }); break;
            case "google":
                await G(HttpMethod.Patch, $"/calendar/v3/calendars/{Uri.EscapeDataString(S.GoogleId)}/events/{Uri.EscapeDataString(m.Id)}",
                    new JsonObject { ["end"] = new JsonObject { ["dateTime"] = end.ToString("o") } }); break;
        }
    }

    /// <summary>Gives the room back: deletes our own booking, or declines someone else's meeting for the room.</summary>
    async Task Release(Meeting m)
    {
        switch (S.Source)
        {
            case "local": _store.DeleteBooking(m.Id); break;
            case "ms365":
                var mb = Uri.EscapeDataString(S.Mailbox); var id = Uri.EscapeDataString(m.Id);
                if (string.Equals(m.OrganizerEmail, S.Mailbox, StringComparison.OrdinalIgnoreCase)) await Ms(HttpMethod.Delete, $"/v1.0/users/{mb}/events/{id}", null);
                else await Ms(HttpMethod.Post, $"/v1.0/users/{mb}/events/{id}/decline", new JsonObject { ["comment"] = "Nobody checked in, so the room was released.", ["sendResponse"] = true });
                break;
            case "google":
                await G(HttpMethod.Delete, $"/calendar/v3/calendars/{Uri.EscapeDataString(S.GoogleId)}/events/{Uri.EscapeDataString(m.Id)}", null); break;
        }
    }

    public string Title(Meeting m) => m.Private || !S.ShowTitles ? (string.IsNullOrEmpty(m.Organizer) ? "Booked" : m.Organizer) : m.Title;

    // ---------- the room follows the calendar (called every 15 s) ----------
    public async Task Tick()
    {
        if (!On) return;
        if (DateTime.UtcNow - _fetched > TimeSpan.FromSeconds(S.Source == "local" ? 15 : 60)) await Refresh();
        var now = DateTime.UtcNow; var room = IsRoom ? _sp.GetRequiredService<Room>() : null;
        if (_checkInWas != S.CheckInMin) { if (_checkInWas <= 0 && S.CheckInMin > 0) _checkInSince = now; _checkInWas = S.CheckInMin; }
        var cur = Current(now);
        // Someone presenting counts as being there.
        if (cur != null && room != null && room.InUse) lock (_lock) _checkedIn.Add(cur.Id);
        // Get the room ready two minutes before a meeting.
        var soon = Meetings.FirstOrDefault(m => m.Start <= now.AddMinutes(2) && m.End > now);
        if (soon != null && S.AutoStart && room != null)
        {
            bool first; lock (_lock) first = _started.Add(soon.Id);
            if (first) { _store.Log(Actor.System, Cat, $"Meeting \"{Title(soon)}\" starts at {soon.Start.ToLocalTime():HH:mm}: room ready"); room.MeetingStarting(); }
        }
        // Release a booking nobody checked in to.
        if (cur != null && S.CheckInMin > 0 && !CheckedIn(cur.Id) && now > cur.Start.AddMinutes(S.CheckInMin) && cur.Start >= _checkInSince.AddMinutes(-1) && Writable)
        {
            lock (_lock) _released.Add(cur.Id);
            try { await Release(cur); _store.Log(Actor.System, Cat, $"{Who}Nobody checked in to \"{Title(cur)}\" within {S.CheckInMin} minute{(S.CheckInMin == 1 ? "" : "s")}: room released"); }
            catch (Exception e) { _store.Log(Actor.System, Cat, $"{Who}Could not release \"{Title(cur)}\": {e.Message}"); }
            await Refresh();
        }
        // Tidy the room when the last meeting of a run ends.
        if (S.AutoEnd && room != null)
            foreach (var m in Meetings.Where(m => m.End <= now && m.End > now.AddMinutes(-10)).ToList())
            {
                bool first; lock (_lock) first = _started.Contains(m.Id) && _ended.Add(m.Id);
                if (!first) continue;
                if (Meetings.Any(x => x.Id != m.Id && x.Start < now.AddMinutes(5) && x.End > now)) continue;
                _store.Log(Actor.System, Cat, $"Meeting \"{Title(m)}\" ended: room reset");
                await room.EndMeeting(Actor.System);
            }
    }

    /// <summary>What the panels, the welcome screen and the console show.</summary>
    public object? View(bool full)
    {
        if (!On) return null;
        var now = DateTime.UtcNow;
        var cur = Current(now); var nx = Next(now);
        object M(Meeting m) => new { id = full ? m.Id : null, title = Title(m), organizer = S.ShowTitles && !m.Private ? m.Organizer : null, start = m.Start.ToString("o"), end = m.End.ToString("o"), checkedIn = CheckedIn(m.Id), join = m.Platform };
        var localToday = DateTime.Now.Date;
        return new
        {
            source = S.Source, writable = Writable, checkIn = S.CheckInMin > 0 && Writable, canBook = Writable && S.AllowBook, error = _error,
            now = cur == null ? null : M(cur), next = nx == null ? null : M(nx),
            freeUntil = cur == null ? nx?.Start.ToString("o") : null,
            today = Meetings.Where(m => m.Start.ToLocalTime().Date == localToday || (m.Start < now && m.End > now)).Select(M),
            checkInNeeded = NeedsCheckIn(now),
            checkInBy = cur != null && S.CheckInMin > 0 ? cur.Start.AddMinutes(S.CheckInMin).ToString("o") : null,
            endsSoon = cur != null && cur.End - now <= TimeSpan.FromMinutes(5)
        };
    }

    // ---------- Microsoft 365 (Graph, application permission Calendars.ReadWrite on the room mailbox) ----------
    async Task<string> MsToken()
    {
        var key = S.MsTenant + S.MsClient;
        if (_token != null && _tokenFor == key && DateTime.UtcNow < _tokenExp) return _token;
        if (string.IsNullOrEmpty(S.MsTenant) || string.IsNullOrEmpty(S.MsClient)) throw new CalendarException("Fill in the Microsoft 365 tenant and application (client) ID.");
        var secret = Secrets.Unprotect(S.MsSecret) ?? throw new CalendarException("The Microsoft 365 client secret is missing; type it again.");
        using var r = await Http.PostAsync($"{MsLogin}/{Uri.EscapeDataString(S.MsTenant)}/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["client_id"] = S.MsClient, ["client_secret"] = secret, ["scope"] = "https://graph.microsoft.com/.default", ["grant_type"] = "client_credentials" }));
        var j = JsonNode.Parse(await r.Content.ReadAsStringAsync());
        if (!r.IsSuccessStatusCode) throw new CalendarException("Microsoft 365 sign-in failed: " + ((string?)j?["error_description"] ?? (string?)j?["error"] ?? r.ReasonPhrase)?.Split('\n')[0].Split(" Trace ID")[0]);
        _token = (string?)j?["access_token"]; _tokenFor = key; _tokenExp = DateTime.UtcNow.AddSeconds(((int?)j?["expires_in"] ?? 3600) - 120);
        return _token!;
    }
    async Task<JsonNode?> Ms(HttpMethod m, string path, JsonNode? body, Dictionary<string, string>? headers = null)
    {
        using var req = new HttpRequestMessage(m, Graph + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await MsToken());
        req.Headers.TryAddWithoutValidation("Prefer", "outlook.timezone=\"UTC\"");
        if (headers != null) foreach (var h in headers) req.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (body != null) req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var r = await Http.SendAsync(req);
        var txt = await r.Content.ReadAsStringAsync();
        if (!r.IsSuccessStatusCode)
        {
            var err = JsonNode.Parse(string.IsNullOrEmpty(txt) ? "{}" : txt)?["error"];
            var code = (string?)err?["code"] ?? ((int)r.StatusCode).ToString();
            throw new CalendarException(code switch
            {
                "ErrorItemNotFound" or "ResourceNotFound" or "MailboxNotEnabledForRESTAPI" or "ErrorInvalidUser" => $"Microsoft 365 has no mailbox {S.Mailbox}. Use the room's email address.",
                "ErrorAccessDenied" or "Authorization_RequestDenied" or "403" => "Microsoft 365 refused access: give the app the application permission Calendars.ReadWrite and grant admin consent (an application access policy may also limit it to room mailboxes).",
                _ => "Microsoft 365: " + ((string?)err?["message"] ?? r.ReasonPhrase)
            });
        }
        return string.IsNullOrEmpty(txt) ? null : JsonNode.Parse(txt);
    }
    async Task<List<Meeting>> MsList(DateTime from, DateTime to)
    {
        if (string.IsNullOrWhiteSpace(S.Mailbox)) throw new CalendarException("Fill in the room's mailbox address.");
        var list = new List<Meeting>();
        string? url = $"/v1.0/users/{Uri.EscapeDataString(S.Mailbox)}/calendarView?startDateTime={from:yyyy-MM-ddTHH:mm:ssZ}&endDateTime={to:yyyy-MM-ddTHH:mm:ssZ}&$top=100&$orderby=start/dateTime&$select=id,subject,organizer,start,end,sensitivity,isCancelled,showAs,onlineMeeting,location,bodyPreview";
        for (int page = 0; url != null && page < 5; page++)
        {
            var j = await Ms(HttpMethod.Get, url, null);
            foreach (var e in j?["value"]?.AsArray() ?? new JsonArray())
            {
                if (e == null || ((bool?)e["isCancelled"] ?? false) || (string?)e["showAs"] == "free") continue;
                DateTime T(JsonNode? n) => DateTime.SpecifyKind(DateTime.Parse((string)n!["dateTime"]!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal), DateTimeKind.Utc);
                list.Add(new Meeting((string)e["id"]!, (string?)e["subject"] ?? "", (string?)e["organizer"]?["emailAddress"]?["name"] ?? "",
                    T(e["start"]), T(e["end"]), (string?)e["sensitivity"] is "private" or "confidential", (string?)e["organizer"]?["emailAddress"]?["address"],
                    Meeting.FindJoin((string?)e["onlineMeeting"]?["joinUrl"], (string?)e["location"]?["displayName"], (string?)e["bodyPreview"])));
            }
            var next = (string?)j?["@odata.nextLink"];
            url = next == null ? null : next.StartsWith(Graph) ? next[Graph.Length..] : null;
        }
        return list;
    }

    // ---------- Google Calendar (service account; share the room calendar with it, or use domain-wide delegation) ----------
    async Task<string> GToken()
    {
        var key = "g" + S.GoogleId;
        if (_token != null && _tokenFor == key && DateTime.UtcNow < _tokenExp) return _token;
        var json = Secrets.Unprotect(S.GoogleKey) ?? throw new CalendarException("Paste the Google service account key (JSON) again.");
        JsonNode k; try { k = JsonNode.Parse(json)!; } catch { throw new CalendarException("The Google key is not valid JSON. Paste the whole key file."); }
        var email = (string?)k["client_email"]; var pem = (string?)k["private_key"]; var aud = (string?)k["token_uri"] ?? "https://oauth2.googleapis.com/token";
        if (email == null || pem == null) throw new CalendarException("The Google key has no client_email or private_key: download a JSON key for a service account.");
        var tokenUrl = Environment.GetEnvironmentVariable("WALLPRO_GOOGLE_TOKEN_URL") ?? aud;
        string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var iat = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new JsonObject { ["iss"] = email, ["scope"] = "https://www.googleapis.com/auth/calendar", ["aud"] = aud, ["iat"] = iat, ["exp"] = iat + 3600 };
        if (!string.IsNullOrWhiteSpace(S.GoogleUser)) claims["sub"] = S.GoogleUser;
        var unsigned = B64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}")) + "." + B64(Encoding.UTF8.GetBytes(claims.ToJsonString()));
        using var rsa = RSA.Create(); rsa.ImportFromPem(pem);
        var jwt = unsigned + "." + B64(rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        using var r = await Http.PostAsync(tokenUrl, new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer", ["assertion"] = jwt }));
        var j = JsonNode.Parse(await r.Content.ReadAsStringAsync());
        if (!r.IsSuccessStatusCode) throw new CalendarException("Google sign-in failed: " + ((string?)j?["error_description"] ?? (string?)j?["error"] ?? r.ReasonPhrase));
        _token = (string?)j?["access_token"]; _tokenFor = key; _tokenExp = DateTime.UtcNow.AddSeconds(((int?)j?["expires_in"] ?? 3600) - 120);
        return _token!;
    }
    async Task<JsonNode?> G(HttpMethod m, string path, JsonNode? body)
    {
        if (string.IsNullOrWhiteSpace(S.GoogleId)) throw new CalendarException("Fill in the room's Google calendar ID.");
        using var req = new HttpRequestMessage(m, GoogleApi + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GToken());
        if (body != null) req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var r = await Http.SendAsync(req);
        var txt = await r.Content.ReadAsStringAsync();
        if (!r.IsSuccessStatusCode)
        {
            var msg = (string?)JsonNode.Parse(string.IsNullOrEmpty(txt) ? "{}" : txt)?["error"]?["message"];
            throw new CalendarException((int)r.StatusCode switch
            {
                404 => $"Google has no calendar {S.GoogleId} for this service account: share the room calendar with the service account's email (\"Make changes to events\").",
                403 => "Google refused access: share the room calendar with the service account with \"Make changes to events\".",
                _ => "Google Calendar: " + (msg ?? r.ReasonPhrase)
            });
        }
        return string.IsNullOrEmpty(txt) ? null : JsonNode.Parse(txt);
    }
    async Task<List<Meeting>> GList(DateTime from, DateTime to)
    {
        var j = await G(HttpMethod.Get, $"/calendar/v3/calendars/{Uri.EscapeDataString(S.GoogleId)}/events?timeMin={from:yyyy-MM-ddTHH:mm:ssZ}&timeMax={to:yyyy-MM-ddTHH:mm:ssZ}&singleEvents=true&orderBy=startTime&maxResults=250", null);
        var list = new List<Meeting>();
        foreach (var e in j?["items"]?.AsArray() ?? new JsonArray())
        {
            if (e == null || (string?)e["status"] == "cancelled" || e["start"]?["dateTime"] == null) continue;   // all-day events do not block a room
            if (e["attendees"] is JsonArray att && att.Any(a => ((bool?)a?["self"] ?? false) && (string?)a?["responseStatus"] == "declined")) continue;
            DateTime T(JsonNode? n) => DateTimeOffset.Parse((string)n!["dateTime"]!, CultureInfo.InvariantCulture).UtcDateTime;
            list.Add(new Meeting((string)e["id"]!, (string?)e["summary"] ?? "", (string?)e["organizer"]?["displayName"] ?? (string?)e["organizer"]?["email"] ?? "",
                T(e["start"]), T(e["end"]), (string?)e["visibility"] is "private" or "confidential", (string?)e["organizer"]?["email"],
                Meeting.FindJoin((string?)e["hangoutLink"], (string?)e["conferenceData"]?["entryPoints"]?[0]?["uri"], (string?)e["location"], (string?)e["description"])));
        }
        return list;
    }

    // ---------- published calendar link (ICS), read-only ----------
    async Task<List<Meeting>> IcsList(DateTime from, DateTime to)
    {
        var url = Secrets.Unprotect(S.IcsUrl) ?? "";
        if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[9..];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) throw new CalendarException("Paste the calendar's published ICS address (https://…/calendar.ics).");
        using var r = await Http.GetAsync(u);
        if (!r.IsSuccessStatusCode) throw new CalendarException($"The calendar link answered {(int)r.StatusCode} {r.ReasonPhrase}.");
        var text = await r.Content.ReadAsStringAsync();
        if (!text.Contains("BEGIN:VCALENDAR")) throw new CalendarException("That address is not a calendar (ICS) file.");
        return Ics.Parse(text, from, to);
    }
}

/// <summary>Minimal iCalendar reader: VEVENTs with times, UTC or TZID or floating, DAILY/WEEKLY recurrence, exceptions and moved occurrences.</summary>
public static class Ics
{
    public static List<Meeting> Parse(string text, DateTime from, DateTime to)
    {
        var lines = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            if ((raw.StartsWith(' ') || raw.StartsWith('\t')) && lines.Count > 0) lines[^1] += raw[1..]; else lines.Add(raw);
        var events = new List<Dictionary<string, List<(string p, string v)>>>();
        Dictionary<string, List<(string, string)>>? cur = null; int depth = 0;
        foreach (var l in lines)
        {
            if (l == "BEGIN:VEVENT") { cur = new(); depth = 0; continue; }
            if (cur == null) continue;
            if (l.StartsWith("BEGIN:")) { depth++; continue; }
            if (l.StartsWith("END:") && depth > 0) { depth--; continue; }
            if (l == "END:VEVENT") { events.Add(cur); cur = null; continue; }
            if (depth > 0) continue;
            var c = l.IndexOf(':'); if (c <= 0) continue;
            var head = l[..c]; var val = l[(c + 1)..]; var semi = head.IndexOf(';');
            var name = (semi < 0 ? head : head[..semi]).ToUpperInvariant(); var prm = semi < 0 ? "" : head[(semi + 1)..];
            if (!cur.TryGetValue(name, out var lst)) cur[name] = lst = new();
            lst.Add((prm, val));
        }
        string? One(Dictionary<string, List<(string p, string v)>> e, string k) => e.TryGetValue(k, out var l) ? l[0].v : null;
        string Unesc(string s) => s.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");
        var moved = events.Where(e => e.ContainsKey("RECURRENCE-ID")).ToList();
        var outp = new List<Meeting>();
        foreach (var e in events)
        {
            if (!e.ContainsKey("DTSTART") || (One(e, "STATUS") ?? "").Equals("CANCELLED", StringComparison.OrdinalIgnoreCase)) continue;
            if ((One(e, "TRANSP") ?? "").Equals("TRANSPARENT", StringComparison.OrdinalIgnoreCase)) continue;
            var (ds, allDay) = Time(e["DTSTART"][0]); if (allDay) continue;
            DateTime de;
            if (e.ContainsKey("DTEND")) de = Time(e["DTEND"][0]).t;
            else if (One(e, "DURATION") is string dur) de = ds + Duration(dur);
            else de = ds.AddHours(1);
            var len = de - ds; var uid = One(e, "UID") ?? Guid.NewGuid().ToString("N");
            var join = Meeting.FindJoin(One(e, "X-MICROSOFT-SKYPETEAMSMEETINGURL"), One(e, "X-GOOGLE-CONFERENCE"), Unesc(One(e, "LOCATION") ?? ""), Unesc(One(e, "DESCRIPTION") ?? ""), One(e, "URL"));
            var title = Unesc(One(e, "SUMMARY") ?? "");
            var org = e.TryGetValue("ORGANIZER", out var o) ? Cn(o[0].p) ?? o[0].v.Replace("mailto:", "", StringComparison.OrdinalIgnoreCase) : "";
            var priv = (One(e, "CLASS") ?? "").ToUpperInvariant() is "PRIVATE" or "CONFIDENTIAL";
            if (e.ContainsKey("RECURRENCE-ID"))
            {
                if (ds < to && de > from) outp.Add(new Meeting(uid + "@" + ds.ToString("yyyyMMddTHHmm"), title, org, ds, de, priv, null, join));
                continue;
            }
            var ex = new HashSet<DateTime>((e.TryGetValue("EXDATE", out var xl) ? xl : new()).SelectMany(x => x.v.Split(',').Select(v => Time((x.p, v)).t)));
            foreach (var m in moved.Where(m => One(m, "UID") == uid)) ex.Add(Time(m["RECURRENCE-ID"][0]).t);
            foreach (var st in Occurrences(ds, One(e, "RRULE"), from - len, to))
                if (!ex.Contains(st) && st < to && st + len > from) outp.Add(new Meeting(uid + "@" + st.ToString("yyyyMMddTHHmm"), title, org, st, st + len, priv, null, join));
        }
        return outp;
    }

    static string? Cn(string prm) { foreach (var p in prm.Split(';')) if (p.StartsWith("CN=", StringComparison.OrdinalIgnoreCase)) return p[3..].Trim('"'); return null; }

    static TimeSpan Duration(string d)
    {
        var m = System.Text.RegularExpressions.Regex.Match(d, @"P(?:(\d+)W)?(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?");
        int G(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0;
        return new TimeSpan(G(1) * 7 + G(2), G(3), G(4), G(5));
    }

    /// <summary>A DTSTART/DTEND-style value in UTC; all-day dates are flagged.</summary>
    static (DateTime t, bool allDay) Time((string p, string v) x)
    {
        var v = x.v.Trim();
        if (x.p.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) && !x.p.Contains("DATE-TIME", StringComparison.OrdinalIgnoreCase) || v.Length == 8)
            return (DateTime.SpecifyKind(DateTime.ParseExact(v[..8], "yyyyMMdd", CultureInfo.InvariantCulture), DateTimeKind.Utc), true);
        var utc = v.EndsWith('Z');
        var t = DateTime.ParseExact(v.TrimEnd('Z')[..15], "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
        if (utc) return (DateTime.SpecifyKind(t, DateTimeKind.Utc), false);
        string? tzid = null; foreach (var p in x.p.Split(';')) if (p.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase)) tzid = p[5..].Trim('"');
        TimeZoneInfo tz = TimeZoneInfo.Local;
        if (tzid != null) try { tz = TimeZoneInfo.FindSystemTimeZoneById(tzid); } catch { }
        return (TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(t, DateTimeKind.Unspecified), tz), false);
    }

    /// <summary>Start times of a DAILY or WEEKLY rule (INTERVAL, BYDAY, COUNT, UNTIL) up to <paramref name="to"/>. Other rules: the first occurrence only.</summary>
    static IEnumerable<DateTime> Occurrences(DateTime start, string? rrule, DateTime from, DateTime to)
    {
        if (rrule == null) { yield return start; yield break; }
        var r = rrule.Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0].ToUpperInvariant(), p => p[1]);
        var freq = r.GetValueOrDefault("FREQ", ""); var interval = int.TryParse(r.GetValueOrDefault("INTERVAL"), out var iv) && iv > 0 ? iv : 1;
        int? count = int.TryParse(r.GetValueOrDefault("COUNT"), out var cn) ? cn : null;
        DateTime? until = r.TryGetValue("UNTIL", out var un) ? Time(("", un)).t : null;
        if (until != null && un!.Length == 8) until = until.Value.AddDays(1);
        if (freq is not ("DAILY" or "WEEKLY")) { yield return start; yield break; }
        var days = r.TryGetValue("BYDAY", out var bd) ? bd.Split(',').Select(d => d[^2..] switch { "MO" => DayOfWeek.Monday, "TU" => DayOfWeek.Tuesday, "WE" => DayOfWeek.Wednesday, "TH" => DayOfWeek.Thursday, "FR" => DayOfWeek.Friday, "SA" => DayOfWeek.Saturday, _ => DayOfWeek.Sunday }).ToHashSet() : null;
        // Step in the event's local time so a weekly 09:00 meeting stays at 09:00 across daylight saving.
        var tz = TimeZoneInfo.Local; var localStart = TimeZoneInfo.ConvertTimeFromUtc(start, tz);
        int n = 0;
        for (var day = localStart.Date; n < 5000; day = day.AddDays(1))
        {
            var weeks = (int)((day - localStart.Date.AddDays(-(((int)localStart.DayOfWeek + 6) % 7))).TotalDays / 7);
            bool hit = freq == "DAILY" ? (day - localStart.Date).Days % interval == 0 && (days == null || days.Contains(day.DayOfWeek))
                : weeks % interval == 0 && (days == null ? day.DayOfWeek == localStart.DayOfWeek : days.Contains(day.DayOfWeek));
            if (!hit) continue;
            var st = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(day + localStart.TimeOfDay, DateTimeKind.Unspecified), tz);
            if (st < start) continue;
            if (until != null && st >= until) yield break;
            n++; if (count != null && n > count) yield break;
            if (st >= to) yield break;
            if (st >= from) yield return st;
        }
    }
}

/// <summary>Runs the calendar's checks every 15 seconds.</summary>
public class BookingTicker : BackgroundService
{
    readonly Booking _b;
    public BookingTicker(Booking b) => _b = b;
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(3000, ct).ContinueWith(_ => { });
        while (!ct.IsCancellationRequested)
        {
            try { await _b.Tick(); } catch { }
            await Task.Delay(15000, ct).ContinueWith(_ => { });
        }
    }
}
