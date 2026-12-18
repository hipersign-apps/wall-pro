// Hipersign cloud portal: support chat (Claude) and the update-request list. 18 Dec 2026 (update notes, points 6–8).
//
// * Engineers (portal staff) ask the support chat about the product and a customer, and use it as a translator: a
//   customer's message in any language (pasted from WhatsApp, e-mail…) comes back with a reply in the customer's
//   language plus the question and the reply in English.
// * Customers ask the same assistant from their own console (the "Help" button). Their controller sends its signed
//   licence key, which the portal checks with Hipersign's public keys, so only licensed controllers are answered.
// * Anything the assistant cannot solve, and anything an engineer raises, goes to the update-request list. An owner
//   approves, plans, rejects or releases requests; releasing marks them solved in a version.
//
// The assistant is Claude through Anthropic's API. The API key is typed by an owner on the portal (Support →
// Settings), kept encrypted like the payment keys, and never leaves the server. ANTHROPIC_API points elsewhere for tests.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

public class SupportSettings
{
    public string? AnthropicKey { get; set; }          // encrypted
    public string Model { get; set; } = "claude-sonnet-5-5";
    public bool ClientChat { get; set; } = true;       // customers' consoles may ask
    public int PerHour { get; set; } = 30; public int PerDay { get; set; } = 100; public int PerMonth { get; set; } = 500;
}
public class SupportRequest
{
    public string Id { get; set; } = ""; public string Kind { get; set; } = "issue";   // issue, feature, update
    public string Customer { get; set; } = ""; public string Product { get; set; } = "Sign Pro"; public string Version { get; set; } = "";
    public string Text { get; set; } = ""; public string Chat { get; set; } = "";       // the conversation that led to it (customers' chats)
    public string Source { get; set; } = "";   // "client chat", "engineer: Name", …
    public string Status { get; set; } = "new";  // new, approved, planned, released, rejected
    public string Target { get; set; } = "";   // the version that solves it
    public string Created { get; set; } = ""; public string Updated { get; set; } = ""; public string By { get; set; } = ""; public string Note { get; set; } = "";
}

public class Support
{
    readonly string _dir; readonly Billing _seal; readonly object _gate = new();
    public SupportSettings Set { get; private set; }
    public List<SupportRequest> Requests { get; private set; }
    readonly Dictionary<string, List<DateTime>> _use = new();
    static readonly JsonSerializerOptions Jo = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(90) };
    static string Api => Environment.GetEnvironmentVariable("ANTHROPIC_API") is { Length: > 0 } v ? v.TrimEnd('/') : "https://api.anthropic.com";
    readonly List<(string title, string text, string file)> _kb = new();

    public Support(string dir, Billing seal, string knowledgeDir)
    {
        _dir = dir; _seal = seal;
        Set = Load<SupportSettings>("support.json"); Requests = Load<List<SupportRequest>>("requests.json");
        // Knowledge: customer-safe guides shipped with the portal, cut into sections by "## " headings.
        if (Directory.Exists(knowledgeDir))
            foreach (var f in Directory.GetFiles(knowledgeDir, "*.md").OrderBy(x => x))
            {
                string title = Path.GetFileNameWithoutExtension(f); var sb = new StringBuilder();
                foreach (var line in File.ReadAllLines(f))
                {
                    if (line.StartsWith("## ")) { if (sb.Length > 0) _kb.Add((title, sb.ToString(), Path.GetFileName(f))); title = line[3..].Trim(); sb.Clear(); }
                    sb.AppendLine(line);
                }
                if (sb.Length > 0) _kb.Add((title, sb.ToString(), Path.GetFileName(f)));
            }
    }
    T Load<T>(string f) where T : new() { var p = Path.Combine(_dir, f); try { return File.Exists(p) ? JsonSerializer.Deserialize<T>(File.ReadAllText(p), Jo) ?? new T() : new T(); } catch { return new T(); } }
    void Save<T>(string f, T v) { lock (_gate) { var p = Path.Combine(_dir, f); File.WriteAllText(p + ".tmp", JsonSerializer.Serialize(v, Jo)); File.Move(p + ".tmp", p, true); } }
    public void SaveSettings() => Save("support.json", Set);
    public void SaveRequests() => Save("requests.json", Requests);
    public bool On => _seal.Open(Set.AnthropicKey) is { Length: > 0 };
    public void SetKey(string? k) { Set.AnthropicKey = string.IsNullOrEmpty(k) ? null : _seal.Seal(k); SaveSettings(); }
    public int KnowledgeSections => _kb.Count;

    /// <summary>The few guide sections that share the most words with the question.</summary>
    public string Knowledge(string q, int max = 6)
    {
        var words = Regex.Matches(q.ToLowerInvariant(), @"[\p{L}\p{N}]{3,}").Select(m => m.Value).Where(w => !Stop.Contains(w)).Distinct().ToList();
        if (words.Count == 0) return "";
        var best = _kb.Select(s => (s, score: words.Sum(w => Regex.Matches(s.text.ToLowerInvariant(), Regex.Escape(w)).Count + (s.title.ToLowerInvariant().Contains(w) ? 4 : 0))))
            .Where(x => x.score > 0).OrderByDescending(x => x.score).Take(max).Select(x => x.s);
        return string.Join("\n\n", best.Select(s => $"<guide file=\"{s.file}\" section=\"{s.title}\">\n{s.text.Trim()}\n</guide>"));
    }
    static readonly HashSet<string> Stop = new() { "the", "and", "for", "how", "can", "what", "with", "this", "that", "from", "are", "you", "not", "but", "have", "our", "your", "when", "why", "does", "into", "there", "they", "was", "will", "all", "any" };

    /// <summary>Per customer limits (per hour, day, month); false when one is reached.</summary>
    public bool Allow(string who)
    {
        lock (_gate)
        {
            var now = DateTime.UtcNow; if (!_use.TryGetValue(who, out var l)) _use[who] = l = new();
            l.RemoveAll(t => now - t > TimeSpan.FromDays(31));
            if (l.Count(t => now - t < TimeSpan.FromHours(1)) >= Set.PerHour || l.Count(t => now - t < TimeSpan.FromDays(1)) >= Set.PerDay || l.Count >= Set.PerMonth) return false;
            l.Add(now); return true;
        }
    }

    const string Rules = """
You are the support assistant of Hipersign, which makes the Hipersign Pro Suite: Wall Pro (video wall controller), Sign Pro
(digital signage, on site or in Sign Pro Cloud), Meet Pro (wireless presentation in meeting rooms) and Book Pro (room booking).
Rules:
- Say you are an AI assistant if asked or when it matters. Be brief, friendly and practical: numbered steps for how-tos.
- Answer from the guide sections given and from what the customer says. If the guides do not cover it, say so plainly and
  offer to pass it to the Hipersign team. Never invent menus, buttons, prices or features.
- Never ask for or repeat passwords, licence keys, payment details or PINs.
- You guide only: you cannot change anything on the customer's system.
- When the problem needs the Hipersign team (a fault you cannot solve, a missing feature, a request for an update), end
  your answer with one line exactly like: [[REQUEST:issue|feature|update: one-sentence summary in English]]
""";

    async Task<string> Ask(string system, List<(string role, string text)> msgs, int maxTokens = 900)
    {
        var key = _seal.Open(Set.AnthropicKey) ?? throw new InvalidOperationException("The support assistant is not set up: an owner adds the Anthropic API key on the Support page.");
        var req = new HttpRequestMessage(HttpMethod.Post, Api + "/v1/messages");
        req.Headers.Add("x-api-key", key); req.Headers.Add("anthropic-version", "2023-06-01");
        var body = new JsonObject
        {
            ["model"] = Set.Model, ["max_tokens"] = maxTokens, ["system"] = system,
            ["messages"] = new JsonArray(msgs.Select(m => (JsonNode)new JsonObject { ["role"] = m.role, ["content"] = m.text }).ToArray())
        };
        req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        HttpResponseMessage r; JsonNode? j;
        try { r = await Http.SendAsync(req); j = JsonNode.Parse(await r.Content.ReadAsStringAsync()); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { throw new InvalidOperationException("The assistant could not be reached (" + e.GetType().Name.Replace("Exception", "") + "). Try again in a minute."); }
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException("The assistant did not answer: " + (j?["error"]?["message"]?.GetValue<string>() ?? ((int)r.StatusCode).ToString()));
        return string.Join("", (j?["content"]?.AsArray() ?? new JsonArray()).Where(c => c?["type"]?.GetValue<string>() == "text").Select(c => c!["text"]!.GetValue<string>())).Trim();
    }
    static List<(string role, string text)> Clean(JsonElement msgs, int maxMsgs = 30, int maxLen = 2000)
    {
        var l = new List<(string, string)>();
        if (msgs.ValueKind != JsonValueKind.Array) return l;
        foreach (var m in msgs.EnumerateArray().TakeLast(maxMsgs))
        {
            var role = m.TryGetProperty("role", out var r) && r.GetString() == "assistant" ? "assistant" : "user";
            var t = m.TryGetProperty("text", out var x) ? x.GetString() ?? "" : ""; t = t.Length > maxLen ? t[..maxLen] : t;
            if (t.Trim().Length > 0) l.Add((role, t));
        }
        while (l.Count > 0 && l[0].Item1 != "user") l.RemoveAt(0);
        return l;
    }
    /// <summary>Takes a [[REQUEST:kind: summary]] line out of an answer.</summary>
    public static (string text, string? kind, string? summary) Split(string a)
    {
        var m = Regex.Match(a, @"\[\[REQUEST:\s*(issue|feature|update)\s*:\s*(.+?)\]\]\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return m.Success ? (a[..m.Index].TrimEnd(), m.Groups[1].Value.ToLowerInvariant(), m.Groups[2].Value.Trim()) : (a, null, null);
    }

    /// <summary>A customer's question from their console (any language in, the same language out).</summary>
    public async Task<(string reply, SupportRequest? req)> Client(string customer, string version, JsonElement msgs)
    {
        var l = Clean(msgs); if (l.Count == 0 || l[^1].role != "user") throw new ArgumentException("Type your question.");
        var sys = Rules + $"\nThe customer is \"{customer}\" (controller version {version}). Answer in the language of the customer's last message.\n\n" + Knowledge(string.Join(" ", l.Where(x => x.role == "user").TakeLast(3).Select(x => x.text)));
        var (text, kind, sum) = Split(await Ask(sys, l));
        SupportRequest? req = null;
        if (kind != null) req = Add(new SupportRequest { Kind = kind, Customer = customer, Version = version, Text = sum!, Source = "client chat", Chat = string.Join("\n", l.Select(x => (x.role == "user" ? "Customer: " : "Assistant: ") + x.text)) + "\nAssistant: " + text }, "client chat");
        return (text, req);
    }

    /// <summary>An engineer's question (English), with what the portal knows about the customer.</summary>
    public async Task<(string reply, string? kind, string? summary)> Engineer(string context, JsonElement msgs)
    {
        var l = Clean(msgs); if (l.Count == 0 || l[^1].role != "user") throw new ArgumentException("Type your question.");
        var sys = Rules + "\nYou are talking to a Hipersign support engineer, not to a customer: be technical and direct, in English. " +
            "Suggest a [[REQUEST:…]] line only if the engineer's case needs a software change.\n" + (context.Length > 0 ? "\nAbout the customer:\n" + context + "\n" : "") + "\n" + Knowledge(string.Join(" ", l.Where(x => x.role == "user").TakeLast(3).Select(x => x.text)));
        var (text, kind, sum) = Split(await Ask(sys, l, 1200)); return (text, kind, sum);
    }

    /// <summary>Translator: a customer's message in any language → the reply in that language, plus both in English.</summary>
    public async Task<JsonObject> Translate(string context, string message, string? draft)
    {
        if (message.Trim().Length == 0) throw new ArgumentException("Paste the customer's message.");
        if (message.Length > 4000) message = message[..4000];
        var sys = Rules + """

You help a Hipersign support engineer answer a customer who wrote in another language. Reply ONLY with one JSON object:
{"language": "<the customer's language, in English>", "question_en": "<the customer's message in English>",
 "reply": "<the answer to send, in the customer's language>", "reply_en": "<the same answer in English>",
 "request": null or {"kind": "issue|feature|update", "summary": "<one sentence in English>"}}
If the engineer gave a draft answer, translate and polish that draft instead of writing your own.
""" + (context.Length > 0 ? "\nAbout the customer:\n" + context + "\n" : "") + "\n" + Knowledge(message);
        var user = "Customer's message:\n" + message + (string.IsNullOrWhiteSpace(draft) ? "" : "\n\nEngineer's draft answer (English):\n" + draft);
        var a = await Ask(sys, new() { ("user", user) }, 1600);
        var m = Regex.Match(a, @"\{[\s\S]*\}"); JsonObject? o = null;
        try { o = m.Success ? JsonNode.Parse(m.Value) as JsonObject : null; } catch { }
        if (o == null || o["reply"] == null) throw new InvalidOperationException("The assistant's answer could not be read; try again.");
        return o;
    }

    public SupportRequest Add(SupportRequest r, string by)
    {
        r.Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(5)).ToLowerInvariant(); r.Created = r.Updated = DateTime.UtcNow.ToString("o"); r.By = by;
        r.Text = r.Text.Length > 2000 ? r.Text[..2000] : r.Text; r.Chat = r.Chat.Length > 20000 ? r.Chat[^20000..] : r.Chat;
        lock (_gate) { Requests.Add(r); if (Requests.Count > 5000) Requests.RemoveAt(0); } SaveRequests(); return r;
    }

    // ---------- licence keys (the same check as the controllers make) ----------
    static readonly string[] Pubs = { "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEbumdbFWVDwYj3qY1u//BIDRKojx2uebkhNlxQ7XIByo17P6aqz5fTNQ5BYUv3EZETqFw3lyTnfv+nRxp/B9Vnw==",
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAElRXJ58O4RkQR1L63HVUTLTrP19FFoVMdJvfiYxvX2Mp3kcKfyXOhkCdmgh+MP/NzW6gZVCS1UhBtIpddxBGgSQ==" };
    /// <summary>For tests only: SUPPORT_TEST_PUBKEY adds a public key.</summary>
    static IEnumerable<string> Keys => Environment.GetEnvironmentVariable("SUPPORT_TEST_PUBKEY") is { Length: > 0 } t ? Pubs.Append(t) : Pubs;
    static byte[] B64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=')); }
    /// <summary>A licence key's id and customer when it is signed by Hipersign and made for that machine.</summary>
    public static (string id, string customer)? Licensed(string? key, string? machine)
    {
        var parts = (key ?? "").Trim().Replace("\r", "").Replace("\n", "").Replace(" ", "").Split('.');
        if (parts.Length != 3 || parts[0] != "HWP1") return null;
        try
        {
            var json = B64(parts[1]); var sig = B64(parts[2]);
            if (!Keys.Any(p => { using var ec = ECDsa.Create(); ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(p), out _); return ec.VerifyData(json, sig, HashAlgorithmName.SHA256); })) return null;
            var r = JsonNode.Parse(json)!; var m = r["machine"]?.GetValue<string>() ?? "";
            if (m != "*" && !string.Equals(m, machine, StringComparison.OrdinalIgnoreCase)) return null;
            return (r["id"]?.GetValue<string>() ?? "", r["customer"]?.GetValue<string>() ?? "");
        }
        catch { return null; }
    }
}
