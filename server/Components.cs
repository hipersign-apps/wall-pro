using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WallPro;

/// <summary>
/// 22 Dec 2026 (Adipoly: "we need the support files like the runtime within the software, or a button to get them"):
/// the software this PC needs besides Wall Pro itself, what is installed, and an Install / Update / Repair button.
///
/// The list is "components" in support\versions.json (shipped in every signed update). For each one:
///  - detect: what is installed (a file's version, a registry value, a Windows service, a power setting);
///  - files: where its installer can come from, in this order:
///      1. the Wall Pro folder (redist\, in every update: the Microsoft C++ runtime);
///      2. a "Hipersign support files" pack (.wsf) loaded on the Support page: signed with Hipersign's update key like
///         an update, so a site without internet gets everything from a USB stick;
///      3. a download from the maker's own address, when the PC has internet (Download button);
///  - install: run by the Wall Pro helper service (it has the administrator rights), silently, and only a file it
///    trusts: in the Wall Pro folder, listed in a signed pack with the same SHA-256, with the SHA-256 the version list
///    pins, or signed (Authenticode) by the maker the version list names. Anything else is refused.
/// </summary>
public static class Components
{
    public record Item(string Id, string Name, string Need, string Why, string? Installed, string? Min, string Status, string Advice,
        string? Url, string? File, string? FileFrom, bool CanDownload, string? Fix, string Kind);

    static string S(JsonNode? n) => n?.ToString() ?? "";
    public static JsonArray Catalogue => VersionCheck.Catalogue["components"] as JsonArray ?? new JsonArray();
    public static JsonNode? Get(string id) => Catalogue.FirstOrDefault(c => S(c?["id"]) == id);
    public static string FilesDir(string dataDir) => Path.Combine(dataDir, "support", "files");
    // In the Wall Pro folder (administrators only), under folders every server's updater accepts: engine\redist (from the
    // updates) and node (the full installer's GStreamer runtime).
    public static string RedistDir => Path.Combine(Updates.AppDir, "engine", "redist");
    static string NodeDir => Path.Combine(Updates.AppDir, "node");

    // ---------- what is installed ----------
    static readonly Dictionary<string, (DateTime at, string? v)> Cache = new();
    static string Expand(string p) => Environment.ExpandEnvironmentVariables(p);
    static string? FileVer(string p) { try { return File.Exists(p) ? FileVersionInfo.GetVersionInfo(p).FileVersion?.Split(' ')[0] : null; } catch { return null; } }

    /// <summary>The installed version, "" when present without a version, null when not there.</summary>
    public static string? Detect(JsonNode c)
    {
        var fake = Environment.GetEnvironmentVariable("WALLPRO_COMPONENTS_FAKE");   // tests: {"id": "version" or null}
        if (!string.IsNullOrEmpty(fake)) try { var f = JsonNode.Parse(File.ReadAllText(fake)) as JsonObject; if (f != null && f.ContainsKey(S(c["id"]))) return f[S(c["id"])]?.ToString(); } catch { }
        if (!OperatingSystem.IsWindows()) return null;
        var d = c["detect"]; var kind = S(d?["kind"]);
        var key = S(c["id"]);
        lock (Cache) if (Cache.TryGetValue(key, out var hit) && DateTime.UtcNow - hit.at < TimeSpan.FromMinutes(2)) return hit.v;
        string? v = null;
        try
        {
            switch (kind)
            {
                case "file":
                    foreach (var p in (d!["paths"] as JsonArray ?? new JsonArray()).Select(x => Expand(S(x)))) { v = FileVer(p); if (v != null) break; }
                    break;
                case "reg":
                    foreach (var k in (d!["keys"] as JsonArray ?? new JsonArray()).Select(S))
                    {
                        var hive = k.StartsWith("HKCU\\") ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine;
                        using var rk = hive.OpenSubKey(k[(k.IndexOf('\\') + 1)..]);
                        var val = rk?.GetValue(S(d["value"]))?.ToString();
                        if (!string.IsNullOrEmpty(val) && val != "0.0.0.0") { v = val; break; }
                    }
                    break;
                case "service":
                    using (var sc = new System.ServiceProcess.ServiceController(S(d!["name"])))
                        v = sc.StartType == System.ServiceProcess.ServiceStartMode.Disabled ? "disabled" : sc.Status == System.ServiceProcess.ServiceControllerStatus.Running ? "running" : "stopped";
                    break;
                case "sleep":   // the minutes before the PC sleeps on mains power (0 = never)
                    var o = Run("powercfg.exe", "/query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE", 8000);
                    var m = Regex.Match(o, @"AC Power Setting Index:\s*0x([0-9a-fA-F]+)");
                    if (m.Success) v = (Convert.ToInt64(m.Groups[1].Value, 16) / 60).ToString();
                    break;
                case "appx":
                    var ps = $"(Get-AppxPackage -AllUsers -Name '{S(d!["name"]).Replace("'", "")}' | Select-Object -First 1).Version";
                    var a = Run("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps)), 15000).Trim();
                    v = a.Length > 0 ? a : null;
                    break;
            }
        }
        catch { }
        lock (Cache) Cache[key] = (DateTime.UtcNow, v);
        return v;
    }
    public static void Forget() { lock (Cache) Cache.Clear(); }

    static string Run(string exe, string args, int ms)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            var t = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(ms)) { try { p.Kill(true); } catch { } return ""; }
            return t.Result;
        }
        catch { return ""; }
    }

    // ---------- where an installer can come from ----------
    /// <summary>The newest file for a component, and where it is from ("Wall Pro", "support files 1.0", "download").</summary>
    public static (string? path, string? from) FindFile(JsonNode c, string dataDir)
    {
        var pats = (c["files"] as JsonArray ?? new JsonArray()).Select(x => new Regex("^" + Regex.Escape(S(x)).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase)).ToList();
        if (pats.Count == 0) return (null, null);
        IEnumerable<(string, string)> Look(string dir, string from) =>
            Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => pats.Any(p => p.IsMatch(Path.GetFileName(f)))).Select(f => (f, from)) : Enumerable.Empty<(string, string)>();
        var found = Look(RedistDir, "Wall Pro").Concat(Look(NodeDir, "Wall Pro")).ToList();
        var fd = FilesDir(dataDir);
        if (Directory.Exists(fd))
            foreach (var sub in Directory.GetDirectories(fd).OrderByDescending(x => x))
                found.AddRange(Look(sub, Path.GetFileName(sub) == "downloads" ? "download" : "support files " + Path.GetFileName(sub)));
        var best = found.OrderByDescending(f => FileVer(f.Item1) is string v ? v : "").ThenBy(f => f.Item2 == "Wall Pro" ? 0 : 1).FirstOrDefault();
        return best.Item1 == null ? (null, null) : best;
    }

    public static List<Item> List(string dataDir)
    {
        var res = new List<Item>();
        foreach (var c in Catalogue.Where(c => c != null))
        {
            var id = S(c!["id"]); var kind = S(c["kind"]) is { Length: > 0 } k ? k : "software";
            var inst = Detect(c); var min = S(c["min"]) is { Length: > 0 } mm ? mm : null;
            var (file, from) = FindFile(c, dataDir);
            var need = S(c["need"]);
            string status, advice;
            if (kind == "setting")
            {
                var good = S(c["good"]);
                var ok = inst != null && (good == "0" ? inst == "0" : Regex.IsMatch(inst, good, RegexOptions.IgnoreCase));
                status = inst == null ? "info" : ok ? "ok" : need == "required" ? "fail" : "warn";
                advice = inst == null ? "Could not be read." : ok ? S(c["okText"]) : S(c["fixText"]);
            }
            else if (inst == null)
            {
                status = need == "required" ? "fail" : need == "recommended" ? "warn" : "info";
                advice = (need == "optional" ? "Not installed (only needed " + S(c["for"]) + "). " : "Not installed. ") + (file != null ? "Press Install." : S(c["download"]).Length > 0 ? "Load the Hipersign support files, or press Download when this PC has internet." : "Get it from the maker's site.");
            }
            else if (min != null && inst.Length > 0 && VersionCheck.Compare(inst, min) < 0)
            {
                status = need == "required" ? "fail" : "warn";
                advice = $"Version {inst} is older than {min}. " + (file != null ? "Press Update." : "Load the Hipersign support files, or press Download when this PC has internet.");
            }
            else { status = "ok"; advice = "Installed" + (inst.Length > 0 ? " (" + inst + ")" : "") + "."; }
            res.Add(new(id, S(c["name"]), need, S(c["why"]), inst, min, status, advice, S(c["url"]) is { Length: > 0 } u ? u : null,
                file != null ? Path.GetFileName(file) : null, from, S(c["download"]).Length > 0, S(c["fix"]) is { Length: > 0 } fx ? fx : null, kind));
        }
        return res;
    }

    // ---------- trust: the helper runs only these ----------
    static string Sha(string path) { using var f = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant(); }

    /// <summary>Null when the file may be run for this component; otherwise why not.</summary>
    public static string? Trusted(JsonNode c, string path, string dataDir)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full)) return "The file is not there.";
        foreach (var own in new[] { RedistDir, NodeDir })
            if (full.StartsWith(Path.GetFullPath(own) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;   // the Wall Pro folder: administrators only, from the signed update or installer
        var files = Path.GetFullPath(FilesDir(dataDir)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(files, StringComparison.OrdinalIgnoreCase)) return "The file is outside the Wall Pro folders.";
        var sha = Sha(full);
        if ((c["sha256"] as JsonArray ?? new JsonArray()).Select(S).Any(h => h.Equals(sha, StringComparison.OrdinalIgnoreCase)) || S(c["sha256"]).Equals(sha, StringComparison.OrdinalIgnoreCase)) return null;
        // a signed support-files pack in the same folder
        var dir = Path.GetDirectoryName(full)!;
        for (var d = dir; d != null && d.Length >= files.Length - 1; d = Path.GetDirectoryName(d))
        {
            var mf = Path.Combine(d, "manifest.json"); var sg = Path.Combine(d, "manifest.sig");
            if (File.Exists(mf) && File.Exists(sg))
            {
                var mb = File.ReadAllBytes(mf);
                if (!Updates.Verify(mb, File.ReadAllText(sg))) return "The support files' signature is not valid.";
                var man = JsonSerializer.Deserialize<Updates.Manifest>(mb, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var rel = Path.GetRelativePath(d, full).Replace('\\', '/');
                if (man?.Files.Any(f => f.Path == rel && f.Sha256.Equals(sha, StringComparison.OrdinalIgnoreCase)) == true) return null;
                return "The file does not match the signed support files.";
            }
        }
        // signed by the maker (Authenticode), for downloads
        var signers = (c["signers"] as JsonArray ?? new JsonArray()).Select(S).Where(x => x.Length > 0).ToList();
        if (signers.Count > 0 && OperatingSystem.IsWindows())
        {
            var ps = $"$s = Get-AuthenticodeSignature -LiteralPath '{full.Replace("'", "''")}'; \"$($s.Status)|$($s.SignerCertificate.Subject)\"";
            var o = Run("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(ps)), 30000).Trim();
            var parts = o.Split('|', 2);
            if (parts.Length == 2 && parts[0] == "Valid" && signers.Any(x => parts[1].Contains("O=" + x, StringComparison.OrdinalIgnoreCase) || parts[1].Contains("CN=" + x, StringComparison.OrdinalIgnoreCase))) return null;
            return $"The file is not signed by {string.Join(" or ", signers)} ({(parts.Length == 2 ? parts[0] : "no signature")}).";
        }
        return "Wall Pro cannot check this file. Use the Hipersign support files.";
    }

    // ---------- install (in the helper service) ----------
    public record Job(string Id, string Name, string State, string Message, DateTime At);
    static readonly Dictionary<string, Job> Jobs = new();
    public static JsonNode JobsNode() { lock (Jobs) return JsonSerializer.SerializeToNode(Jobs.Values.ToList(), Json.Opts)!; }

    /// <summary>Starts installing (helper service). Returns at once; the job shows the result.</summary>
    public static JsonNode Start(string id, string dataDir)
    {
        var c = Get(id); if (c == null) return new JsonObject { ["error"] = "Unknown component." };
        lock (Jobs) if (Jobs.TryGetValue(id, out var j) && j.State == "running") return new JsonObject { ["error"] = "It is already being installed." };
        string? fixCmd = S(c["fix"]) is { Length: > 0 } fx ? fx : null;
        string? file = null;
        if (fixCmd == null)
        {
            file = FindFile(c, dataDir).path;
            if (file == null) return new JsonObject { ["error"] = "No installer for it on this PC. Load the Hipersign support files, or press Download." };
            if (Trusted(c, file, dataDir) is string why) return new JsonObject { ["error"] = "Not installed: " + why };
        }
        var name = S(c["name"]);
        lock (Jobs) Jobs[id] = new(id, name, "running", fixCmd != null ? "Changing the setting…" : $"Installing {Path.GetFileName(file)}…", DateTime.UtcNow);
        _ = Task.Run(() =>
        {
            string state = "done", msg;
            try
            {
                if (fixCmd != null) msg = Fix(fixCmd);
                else
                {
                    var args = S(c["args"]);
                    var isMsi = file!.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
                    var exe = isMsi ? Path.Combine(Environment.SystemDirectory, "msiexec.exe") : file;
                    var a = isMsi ? $"/i \"{file}\" /qn /norestart {args}".Trim() : args;
                    using var p = Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false, CreateNoWindow = true })!;
                    if (!p.WaitForExit(30 * 60 * 1000)) { try { p.Kill(true); } catch { } throw new Exception("it did not finish in 30 minutes"); }
                    var code = p.ExitCode;
                    // 3010 / 1641: done, Windows wants a restart; 1638 / 0x638: a newer version is already installed
                    msg = code switch { 0 => "Installed.", 3010 or 1641 => "Installed. Restart Windows to finish.", 1638 => "A newer version was already installed.", 1602 => "Cancelled.", _ => $"The installer ended with code {code}." };
                    if (code is not (0 or 3010 or 1641 or 1638)) state = "failed";
                }
            }
            catch (Exception e) { state = "failed"; msg = "Not installed: " + e.Message; }
            lock (Jobs) Jobs[id] = new(id, name, state, msg, DateTime.UtcNow);
            Forget();
            SupportLog.Init(dataDir); SupportLog.Write("SUPPORT", state == "done" ? "INFO" : "WARN", $"{name}: {msg}");
        });
        return new JsonObject { ["ok"] = true, ["message"] = "Started." };
    }

    /// <summary>The Windows settings the version list may fix (fixed commands only).</summary>
    static string Fix(string what)
    {
        string R(string exe, string args) { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })!; p.WaitForExit(30000); return p.ExitCode.ToString(); }
        var sys = Environment.SystemDirectory;
        switch (what)
        {
            case "time":
                R(Path.Combine(sys, "sc.exe"), "config w32time start= auto"); R(Path.Combine(sys, "net.exe"), "start w32time");
                R(Path.Combine(sys, "w32tm.exe"), "/resync /nowait");
                return "Windows Time is on and starts with Windows.";
            case "nosleep":
                var pc = Path.Combine(sys, "powercfg.exe");
                R(pc, "/change standby-timeout-ac 0"); R(pc, "/change hibernate-timeout-ac 0"); R(pc, "/change monitor-timeout-ac 0"); R(pc, "/hibernate off");
                return "The PC no longer sleeps, hibernates or turns the screens off on mains power.";
            default: throw new Exception("unknown setting");
        }
    }

    // ---------- the support-files pack (.wsf) ----------
    /// <summary>Checks and unpacks a "Hipersign support files" pack into support\files\&lt;version&gt;, keeping its signed
    /// manifest there (the helper checks it again before it runs anything).</summary>
    public static string? LoadPack(string zipPath, string dataDir, out string? version, out int count)
    {
        version = null; count = 0;
        try
        {
            using var z = ZipFile.OpenRead(zipPath);
            var me = z.GetEntry("manifest.json"); var se = z.GetEntry("manifest.sig");
            if (me == null) return "This is not a Hipersign support-files pack (no manifest).";
            byte[] mb; using (var ms = new MemoryStream()) { using var s = me.Open(); s.CopyTo(ms); mb = ms.ToArray(); }
            string? sig = null; if (se != null) { using var r = new StreamReader(se.Open()); sig = r.ReadToEnd(); }
            if (!Updates.Verify(mb, sig)) return se == null ? "The pack is not signed by Hipersign." : "The pack's signature is not valid: it was changed or was not made by Hipersign.";
            var man = JsonSerializer.Deserialize<Updates.Manifest>(mb, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (man == null || man.Product != "Hipersign Support Files" || man.Files.Count == 0) return "The pack's manifest is not complete.";
            if (man.Files.Any(f => string.IsNullOrWhiteSpace(f.Path) || f.Path.Contains('\\') || f.Path.Contains(':') || f.Path.StartsWith('/') || f.Path.Split('/').Any(x => x is "" or "." or "..")))
                return "The pack names a file outside its folder.";
            var ver = Regex.Replace(man.Version ?? "0", "[^0-9A-Za-z._-]", "");
            var root = Path.Combine(FilesDir(dataDir), ver); var stage = root + ".new";
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            Directory.CreateDirectory(stage);
            foreach (var f in man.Files)
            {
                var e = z.GetEntry("files/" + f.Path) ?? throw new Exception($"the pack is missing {f.Path}");
                var dst = Path.Combine(stage, f.Path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                using (var i = e.Open()) using (var o = File.Create(dst)) i.CopyTo(o);
                if (Sha(dst) != f.Sha256.ToLowerInvariant()) throw new Exception($"{f.Path} in the pack is damaged");
            }
            File.WriteAllBytes(Path.Combine(stage, "manifest.json"), mb); File.WriteAllText(Path.Combine(stage, "manifest.sig"), sig!);
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.Move(stage, root);
            version = man.Version; count = man.Files.Count;
            Forget();
            return null;
        }
        catch (InvalidDataException) { return "The file is not a support-files pack (not a zip)."; }
        catch (Exception e) { return "The support files could not be loaded: " + e.Message; }
    }

    // ---------- download (when the PC has internet) ----------
    public static async Task<string> Download(string id, string dataDir, IHttpClientFactory? f, CancellationToken ct)
    {
        var c = Get(id) ?? throw new Exception("Unknown component.");
        var url = S(c["download"]); if (url.Length == 0) throw new Exception("This one has no download: get it from the maker's site.");
        var name = S(c["downloadName"]) is { Length: > 0 } dn ? dn : Path.GetFileName(new Uri(url).LocalPath);
        var dir = Path.Combine(FilesDir(dataDir), "downloads"); Directory.CreateDirectory(dir);
        var dst = Path.Combine(dir, name); var tmp = dst + ".part";
        using var http = f?.CreateClient("components") ?? new HttpClient();
        http.Timeout = TimeSpan.FromMinutes(30);
        using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            await using var o = File.Create(tmp); await resp.Content.CopyToAsync(o, ct);
        }
        File.Move(tmp, dst, true);
        Forget();
        if (Trusted(c, dst, dataDir) is string why) { try { File.Delete(dst); } catch { } throw new Exception("Downloaded, but not kept: " + why); }
        return $"Downloaded {name} ({new FileInfo(dst).Length / 1048576} MB). Press Install.";
    }
}
