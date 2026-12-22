using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.4 updates and recovery.
///
/// An update package (.wpu, made by tools/make-update.py) is a zip with manifest.json (version and the SHA-256 of
/// every file, by its path under the Wall Pro folder), manifest.sig (Hipersign's ECDSA P-256 signature of
/// manifest.json) and files/&lt;path&gt;. Only the helper service installs one, and only after it has checked the
/// signature and every file itself: the server may be compromised, the helper does not trust it.
///
/// Installing moves each replaced file into updates\backup-…\ (a running program can be renamed, not overwritten),
/// writes the new one, and records the undo list. The keeper (a small PowerShell script beside the server, see Keeper)
/// starts the new server; the new server tells the helper it is healthy. If it does not within HealthSec, the helper
/// puts the old files back: an automatic rollback. A manual rollback does the same from the console.
///
/// The status file updates\status.json is written by the helper only (the Wall Pro folder is not writable by users)
/// and read by the server and the keeper.
/// </summary>
public static class Updates
{
    /// <summary>Hipersign's public update key (the private key is never in the repository or on a customer PC).</summary>
    const string ProductionKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEQrtzTr/zgHd90Qc1dovYfmIBJtCbt6i+WhxbS+uR239uiNTZtkAtgTWI3ojZlJhycVelPBvCT19p8DqxRiBlfQ==";

    /// <summary>The Wall Pro folder (server\ is in it). WALLPRO_APP_DIR overrides it for tests.</summary>
    public static string AppDir => Environment.GetEnvironmentVariable("WALLPRO_APP_DIR") is { Length: > 0 } d ? d : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    public static string UpdDir => Path.Combine(AppDir, "updates");
    public static string StatusPath => Path.Combine(UpdDir, "status.json");
    /// <summary>Seconds the new version has to report itself healthy before it is rolled back.</summary>
    public static int HealthSec => int.TryParse(Environment.GetEnvironmentVariable("WALLPRO_UPDATE_HEALTH_SEC"), out var s) && s > 5 ? s : 180;

    static readonly string[] Tops = { "server", "engine", "console", "airplay", "android", "connect", "operator", "node" };
    static readonly string[] Singles = { "THIRD-PARTY-NOTICES.md" };

    public class FileEntry { public string Path { get; set; } = ""; public string Sha256 { get; set; } = ""; public long Size { get; set; } }
    public class Manifest
    {
        public string Product { get; set; } = "";
        public string Version { get; set; } = "";
        public string? Built { get; set; }
        /// <summary>15 Dec 2026: a security update installs even without a support plan.</summary>
        public bool Security { get; set; }
        public List<FileEntry> Files { get; set; } = new();
    }

    public class Status
    {
        /// <summary>idle, applying, started, done, rollingback, rolledback, failed.</summary>
        public string State { get; set; } = "idle";
        public string? From { get; set; }
        public string? To { get; set; }
        public string? Message { get; set; }
        public DateTime? Deadline { get; set; }
        public DateTime Updated { get; set; }
        public string? Backup { get; set; }
        public bool Manual { get; set; }
    }

    static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true };

    // ---------- signature and package ----------

    static IEnumerable<string> Keys()
    {
        yield return ProductionKey;
        // Extra key for test builds (CI). The helper is a service: only an administrator can set its environment.
        if (Environment.GetEnvironmentVariable("WALLPRO_UPDATE_PUBKEY") is { Length: > 0 } k) yield return k;
    }

    public static bool Verify(byte[] data, string? sigB64)
    {
        if (string.IsNullOrWhiteSpace(sigB64)) return false;
        byte[] sig;
        try { sig = Convert.FromBase64String(sigB64.Trim()); } catch { return false; }
        foreach (var k in Keys())
        {
            try
            {
                using var ec = ECDsa.Create();
                ec.ImportSubjectPublicKeyInfo(Convert.FromBase64String(k), out _);
                if (ec.VerifyData(data, sig, HashAlgorithmName.SHA256)) return true;
            }
            catch { }
        }
        return false;
    }

    static bool SafePath(string p)
    {
        if (string.IsNullOrWhiteSpace(p) || p.Contains('\\') || p.StartsWith('/') || p.Contains(':') || p.Split('/').Any(x => x is "" or "." or "..")) return false;
        return Singles.Contains(p) || Tops.Contains(p.Split('/')[0]);
    }

    /// <summary>Opens a package and checks its signature and paths (not yet the files: see Install).</summary>
    public static Manifest? Open(string wpu, out string? error)
    {
        error = null;
        try
        {
            using var z = ZipFile.OpenRead(wpu);
            var me = z.GetEntry("manifest.json"); var se = z.GetEntry("manifest.sig");
            if (me == null) { error = "This is not a Wall Pro update package (no manifest)."; return null; }
            byte[] mb; using (var ms = new MemoryStream()) { using var s = me.Open(); s.CopyTo(ms); mb = ms.ToArray(); }
            string? sig = null; if (se != null) { using var r = new StreamReader(se.Open()); sig = r.ReadToEnd(); }
            if (!Verify(mb, sig)) { error = se == null ? "The package is not signed by Hipersign." : "The package signature is not valid: it was changed or was not made by Hipersign."; return null; }
            var m = JsonSerializer.Deserialize<Manifest>(mb, Opts);
            if (m == null || m.Product != "Hipersign Wall Pro" || string.IsNullOrWhiteSpace(m.Version) || m.Files.Count == 0) { error = "The package manifest is not complete."; return null; }
            var bad = m.Files.FirstOrDefault(f => !SafePath(f.Path) || f.Sha256.Length != 64);
            if (bad != null) { error = $"The package names a file outside Wall Pro's folders: {bad.Path}"; return null; }
            if (!m.Files.Any(f => f.Path == "server/WallPro.Server.dll")) { error = "The package does not contain the control server."; return null; }
            foreach (var f in m.Files) if (z.GetEntry("files/" + f.Path) == null) { error = $"The package is missing {f.Path}."; return null; }
            return m;
        }
        catch (InvalidDataException) { error = "The file is not a Wall Pro update package (not a zip)."; return null; }
        catch (Exception e) { error = "The package cannot be read: " + e.Message; return null; }
    }

    public static Manifest? Installed()
    {
        try { var p = Path.Combine(AppDir, "manifest.json"); return File.Exists(p) ? JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(p), Opts) : null; }
        catch { return null; }
    }
    public static bool InstalledSigned()
    {
        try { return Verify(File.ReadAllBytes(Path.Combine(AppDir, "manifest.json")), File.ReadAllText(Path.Combine(AppDir, "manifest.sig"))); }
        catch { return false; }
    }

    static string Sha(string path) { using var f = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant(); }

    /// <summary>Integrity check: every file of the installed manifest, as it is on disk now.</summary>
    public static object CheckInstall()
    {
        var m = Installed();
        if (m == null) return new { ok = false, version = (string?)null, signed = false, files = 0, problems = new[] { new { path = "manifest.json", problem = "No install manifest: this copy was not installed from a Wall Pro installer or update." } } };
        var problems = new List<object>();
        foreach (var f in m.Files)
        {
            var p = Path.Combine(AppDir, f.Path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(p)) { problems.Add(new { path = f.Path, problem = "missing" }); continue; }
            try { if (Sha(p) != f.Sha256) problems.Add(new { path = f.Path, problem = "changed" }); }
            catch (Exception e) { problems.Add(new { path = f.Path, problem = "cannot be read: " + e.Message }); }
        }
        return new { ok = problems.Count == 0, version = m.Version, signed = InstalledSigned(), files = m.Files.Count, problems };
    }

    // ---------- status ----------

    public static Status ReadStatus()
    {
        try { return File.Exists(StatusPath) ? JsonSerializer.Deserialize<Status>(File.ReadAllText(StatusPath), Opts) ?? new() : new(); }
        catch { return new(); }
    }
    static void WriteStatus(Status s)
    {
        s.Updated = DateTime.UtcNow;
        Directory.CreateDirectory(UpdDir);
        var tmp = StatusPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(s, Opts));
        File.Move(tmp, StatusPath, true);
    }

    public static List<object> Backups()
    {
        try
        {
            return new DirectoryInfo(UpdDir).Exists
                ? new DirectoryInfo(UpdDir).GetDirectories("backup-*").OrderByDescending(d => d.Name).Select(d =>
                {
                    var u = ReadUndo(d.FullName);
                    return (object)new { name = d.Name, from = u?.From, to = u?.To, at = d.CreationTimeUtc };
                }).ToList()
                : new();
        }
        catch { return new(); }
    }

    class Undo { public string? From { get; set; } public string? To { get; set; } public List<string> Replaced { get; set; } = new(); public List<string> Added { get; set; } = new(); }
    static Undo? ReadUndo(string dir) { try { return JsonSerializer.Deserialize<Undo>(File.ReadAllText(Path.Combine(dir, "undo.json")), Opts); } catch { return null; } }

    // ---------- helper side: install, health, rollback ----------

    static readonly object Gate = new();
    static void Log(string s) => HelperLog?.Invoke(s);
    public static Action<string>? HelperLog;
    /// <summary>The helper restarts itself (service mode) after its own files were replaced.</summary>
    public static Action? RestartHelper;

    /// <summary>Helper: starts installing a package. Answers at once; the work runs on its own thread.</summary>
    public static JsonObject BeginApply(string package)
    {
        lock (Gate)
        {
            var st = ReadStatus();
            if (st.State is "applying" or "started" or "rollingback") return new JsonObject { ["error"] = "An update is already being installed." };
            if (!File.Exists(package)) return new JsonObject { ["error"] = "The package file is not there." };
            Directory.CreateDirectory(UpdDir);
            var own = Path.Combine(UpdDir, "incoming.wpu");
            File.Copy(package, own, true);   // check the helper's own copy: the original stays writable by users
            var m = Open(own, out var err);
            if (m == null) { File.Delete(own); return new JsonObject { ["error"] = err }; }
            var from = Installed()?.Version ?? typeof(Updates).Assembly.GetName().Version?.ToString(3) ?? "?";
            WriteStatus(new Status { State = "applying", From = from, To = m.Version, Message = "Installing" });
            Log($"Update {from} → {m.Version}: package checked, installing");
            _ = Task.Run(() => Apply(own, m, from));
            return new JsonObject { ["ok"] = true, ["from"] = from, ["to"] = m.Version };
        }
    }

    static void Apply(string own, Manifest m, string from)
    {
        var backup = Path.Combine(UpdDir, $"backup-{DateTime.UtcNow:yyyyMMddHHmmss}-{Clean(from)}");
        var undo = new Undo { From = from, To = m.Version };
        try
        {
            StopWall(waitForServerSec: 60);
            Directory.CreateDirectory(backup);
            using (var z = ZipFile.OpenRead(own))   // closed before the package is deleted (Windows keeps open files)
            foreach (var f in m.Files.Append(new FileEntry { Path = "manifest.json" }).Append(new FileEntry { Path = "manifest.sig" }))
            {
                var dest = Path.Combine(AppDir, f.Path.Replace('/', Path.DirectorySeparatorChar));
                ZipArchiveEntry? e = f.Path is "manifest.json" or "manifest.sig" ? z.GetEntry(f.Path) : z.GetEntry("files/" + f.Path);
                if (e == null) continue;   // an unsigned test manifest has no .sig
                if (f.Sha256.Length == 64 && File.Exists(dest) && Sha(dest) == f.Sha256) continue;   // unchanged
                if (File.Exists(dest))
                {
                    var b = Path.Combine(backup, f.Path.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(b)!);
                    File.Move(dest, b);   // works for a running program too (rename, not overwrite)
                    undo.Replaced.Add(f.Path);
                }
                else undo.Added.Add(f.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                e.ExtractToFile(dest, true);
                if (f.Sha256.Length == 64 && Sha(dest) != f.Sha256) throw new Exception($"{f.Path} does not match the signed manifest after copying.");
                File.WriteAllText(Path.Combine(backup, "undo.json"), JsonSerializer.Serialize(undo, Opts));   // kept current, so a crash can be undone
            }
            File.WriteAllText(Path.Combine(backup, "undo.json"), JsonSerializer.Serialize(undo, Opts));
            try { File.Delete(own); } catch (Exception ex) { Log("Could not remove the installed package: " + ex.Message); }
            WriteStatus(new Status { State = "started", From = from, To = m.Version, Backup = Path.GetFileName(backup), Deadline = DateTime.UtcNow.AddSeconds(HealthSec),
                                     Message = $"{undo.Replaced.Count + undo.Added.Count} files installed; waiting for the new version to start" });
            Log($"Update {from} → {m.Version}: {undo.Replaced.Count} files replaced, {undo.Added.Count} added; waiting {HealthSec} s for it to report healthy");
            if (undo.Replaced.Concat(undo.Added).Any(p => p.StartsWith("server/"))) RestartHelper?.Invoke();
            Watch();
        }
        catch (Exception ex)
        {
            Log($"Update {from} → {m.Version} failed while installing: {ex.Message}; putting the old files back");
            File.WriteAllText(Path.Combine(backup, "undo.json"), JsonSerializer.Serialize(undo, Opts));
            WriteStatus(new Status { State = "rollingback", From = from, To = m.Version, Backup = Path.GetFileName(backup), Message = ex.Message });
            RollbackFrom(backup, "The update could not be installed: " + ex.Message, manual: false);
        }
    }

    static int _watching;
    /// <summary>Helper: waits for the new version's "healthy" message; at the deadline it rolls back. Also resumed when the
    /// helper starts (it may have restarted itself in the middle).</summary>
    public static void Watch()
    {
        if (Interlocked.Exchange(ref _watching, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    var st = ReadStatus();
                    if (st.State != "started" || st.Deadline == null) return;
                    if (DateTime.UtcNow >= st.Deadline)
                    {
                        // 4 Dec 2026: never undo a version that is plainly running (the server and the wall engine have been up
                        // for a while); its report may simply not have reached the helper.
                        if (RunningWell(out var why))
                        {
                            Log($"Update to {st.To}: no healthy report reached the helper, but {why}; keeping it");
                            Healthy(st.To);
                            return;
                        }
                        Log($"Update to {st.To}: no healthy report within {HealthSec} s; rolling back to {st.From}");
                        lock (Gate)
                        {
                            st = ReadStatus();
                            if (st.State != "started") return;
                            st.State = "rollingback"; WriteStatus(st);
                        }
                        RollbackFrom(Path.Combine(UpdDir, st.Backup ?? ""), $"Version {st.To} did not start properly within {HealthSec / 60.0:0.#} minutes, so version {st.From} was put back.", manual: false);
                        return;
                    }
                    await Task.Delay(2000);
                }
            }
            finally { Interlocked.Exchange(ref _watching, 0); }
        });
    }

    /// <summary>Helper: is the installed version plainly running? A control server (not the helper) up for over a minute
    /// and, if the wall engine is installed, a wall engine up for over 30 seconds. Windows only; tests use the report.</summary>
    static bool RunningWell(out string why)
    {
        why = "";
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var now = DateTime.Now;
            var server = Servers(Environment.ProcessId).Select(p => { try { return (DateTime?)p.StartTime; } catch { return null; } }).Where(t => t != null).Min();
            if (server == null || now - server < TimeSpan.FromSeconds(60)) return false;
            var hasEngine = File.Exists(Path.Combine(AppDir, "engine", "WallEngine.exe"));
            var engine = Process.GetProcessesByName("WallEngine").Select(p => { try { return (DateTime?)p.StartTime; } catch { return null; } }).Where(t => t != null).Min();
            if (hasEngine && (engine == null || now - engine < TimeSpan.FromSeconds(30))) return false;
            why = $"the control server has run since {server:HH:mm:ss}" + (hasEngine ? $" and the wall engine since {engine:HH:mm:ss}" : "");
            return true;
        }
        catch { return false; }
    }

    /// <summary>Helper: the new version reports itself healthy.</summary>
    public static JsonObject Healthy(string? version)
    {
        lock (Gate)
        {
            var st = ReadStatus();
            if (st.State != "started") return new JsonObject { ["ok"] = true, ["state"] = st.State };
            if (version != st.To) return new JsonObject { ["error"] = $"Version {version} is running, not {st.To}." };
            st.State = "done"; st.Deadline = null; st.Message = $"Version {st.To} is running";
            WriteStatus(st);
            Log($"Update {st.From} → {st.To}: the new version is healthy");
            // Keep the two newest backups for manual rollback.
            foreach (var d in new DirectoryInfo(UpdDir).GetDirectories("backup-*").OrderByDescending(d => d.Name).Skip(2)) { try { d.Delete(true); } catch { } }
            return new JsonObject { ["ok"] = true, ["state"] = "done" };
        }
    }

    /// <summary>Helper: manual rollback to the version before the last update.</summary>
    public static JsonObject BeginRollback()
    {
        lock (Gate)
        {
            var st = ReadStatus();
            if (st.State is "applying" or "rollingback") return new JsonObject { ["error"] = "An update is being installed or undone." };
            var dir = new DirectoryInfo(UpdDir).Exists ? new DirectoryInfo(UpdDir).GetDirectories("backup-*").OrderByDescending(d => d.Name).FirstOrDefault() : null;
            var undo = dir == null ? null : ReadUndo(dir.FullName);
            if (dir == null || undo == null) return new JsonObject { ["error"] = "There is no earlier version to go back to." };
            WriteStatus(new Status { State = "rollingback", From = undo.To, To = undo.From, Backup = dir.Name, Manual = true, Message = "Going back" });
            Log($"Going back from {undo.To} to {undo.From} (asked from the console)");
            _ = Task.Run(() => RollbackFrom(dir.FullName, $"Went back from version {undo.To} to {undo.From}, as asked.", manual: true));
            return new JsonObject { ["ok"] = true, ["to"] = undo.From };
        }
    }

    static void RollbackFrom(string backup, string message, bool manual)
    {
        var undo = ReadUndo(backup);
        var st = ReadStatus();
        try
        {
            if (undo == null) throw new Exception("the undo list is missing");
            StopWall(waitForServerSec: manual ? 60 : 5);
            var trash = Path.Combine(UpdDir, $"trash-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
            void ToTrash(string rel)
            {
                var p = Path.Combine(AppDir, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(p)) return;
                var t = Path.Combine(trash, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(t)!);
                File.Move(p, t);
            }
            foreach (var a in undo.Added) ToTrash(a);
            foreach (var r in undo.Replaced)
            {
                ToTrash(r);
                var dest = Path.Combine(AppDir, r.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Move(Path.Combine(backup, r.Replace('/', Path.DirectorySeparatorChar)), dest);
            }
            Directory.Delete(backup, true);
            WriteStatus(new Status { State = "rolledback", From = undo.To, To = undo.From, Manual = manual, Message = message });
            Log($"Rolled back to {undo.From}");
            if (undo.Replaced.Concat(undo.Added).Any(p => p.StartsWith("server/"))) RestartHelper?.Invoke();
        }
        catch (Exception e)
        {
            WriteStatus(new Status { State = "failed", From = st.From, To = st.To, Message = "Putting the old version back failed: " + e.Message + ". Reinstall Wall Pro with the installer; your settings are kept." });
            Log("Rollback failed: " + e.Message);
        }
    }

    /// <summary>Helper start: delete files left from earlier updates and resume a health wait.</summary>
    public static void OnHelperStart()
    {
        try { foreach (var d in new DirectoryInfo(UpdDir).GetDirectories("trash-*")) { try { d.Delete(true); } catch { } } } catch { }
        var st = ReadStatus();
        if (st.State == "started")
        {
            // The helper was not running when the deadline passed (seen 3 Dec 2026: started an hour later, it undid a version
            // that had run fine all along). Give the running version a fresh wait to report itself before judging it.
            if (st.Deadline == null || DateTime.UtcNow >= st.Deadline)
            {
                st.Deadline = DateTime.UtcNow.AddSeconds(Math.Max(60, HealthSec));
                WriteStatus(st);
                Log($"Update to {st.To}: the wait had ended while the helper was not running; waiting {Math.Max(60, HealthSec)} s again for the running version to report");
            }
            Watch();
        }
        if (st.State == "applying")   // the helper stopped in the middle of copying: undo what was done
        {
            var dir = st.Backup != null ? Path.Combine(UpdDir, st.Backup) : new DirectoryInfo(UpdDir).GetDirectories("backup-*").OrderByDescending(d => d.Name).FirstOrDefault()?.FullName;
            if (dir != null && ReadUndo(dir) != null) RollbackFrom(dir, "The update was interrupted, so the old version was put back.", manual: false);
        }
    }

    /// <summary>Waits for the control server to exit (it does, after handing over), then ends the wall's programs.</summary>
    static void StopWall(int waitForServerSec)
    {
        if (!OperatingSystem.IsWindows()) { StopForTests(waitForServerSec); return; }
        var me = Environment.ProcessId;
        var until = DateTime.UtcNow.AddSeconds(waitForServerSec);
        while (DateTime.UtcNow < until && Servers(me).Any()) Thread.Sleep(500);
        foreach (var p in Servers(me).Concat(Process.GetProcessesByName("WallEngine")).Concat(Process.GetProcessesByName("WallRdp")).Concat(Process.GetProcessesByName("uxplay")))
            try { p.Kill(true); p.WaitForExit(10000); } catch { }
    }
    /// <summary>Every WallPro.Server process except this one (the helper is the only one that keeps running).</summary>
    static IEnumerable<Process> Servers(int me) => Process.GetProcessesByName("WallPro.Server").Where(p => p.Id != me);
    /// <summary>Linux tests: the server's process id is in updates/server.pid.</summary>
    static void StopForTests(int waitSec)
    {
        var pidFile = Path.Combine(UpdDir, "server.pid");
        if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile), out var pid)) return;
        var until = DateTime.UtcNow.AddSeconds(waitSec);
        while (DateTime.UtcNow < until) { try { Process.GetProcessById(pid); Thread.Sleep(300); } catch { return; } }
        try { Process.GetProcessById(pid).Kill(true); } catch { }
    }

    static string Clean(string v) => new(v.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-').ToArray());
}

/// <summary>
/// 1.4: the keeper, a PowerShell script started by the server at logon (Windows only). It waits for the server to exit;
/// unless it was asked to stop, it starts it again: after an update (once the helper has finished), or after a crash.
/// After 3 quick crashes in a row (each under 2 minutes) it starts the server in recovery mode (--recovery: console only,
/// no wall engine, schedules or alarms) so someone can go back a version or restore a backup.
/// </summary>
public static class Keeper
{
    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hipersign", "WallPro");
    public static string StopFile => Path.Combine(DataDir, "keeper.stop");
    public static string NormalFile => Path.Combine(DataDir, "keeper.normal");
    /// <summary>22 Dec 2026: written by a server that left because another one already runs: its keeper stops too.</summary>
    public static string AnotherFile => Path.Combine(DataDir, "keeper.another");

    const string Script = @"param([string]$Exe, [int]$ServerPid, [string]$Status, [string]$Stop, [string]$Normal)
# Hipersign Wall Pro keeper: starts the control server again after an update or a crash.
$ErrorActionPreference = 'SilentlyContinue'
$crashes = 0
$log = Join-Path (Split-Path $Stop) 'keeper.log'
function Say($t) {
  Add-Content -Path $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $t)
  # 22 Dec 2026: the same line in the support log, which goes on while the server is down
  try { $sl = Join-Path (Split-Path $Stop) ('logs\support-' + (Get-Date -Format 'yyyy-MM-dd') + '.log'); Add-Content -Path $sl -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz') + ' WARN  KEEPER   ' + $t) } catch {}
}
# 22 Dec 2026: one keeper per PC. A second keeper would start a second server beside the first.
$one = New-Object System.Threading.Mutex($false, 'Global\HipersignWallProKeeper')
$mine = $false; try { $mine = $one.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $mine = $true }
if (-not $mine) { Say ""Another keeper is already watching; this one ($PID) stops""; exit }
$another = Join-Path (Split-Path $Stop) 'keeper.another'
Say ""Keeper watching the control server ($ServerPid)""
while ($true) {
  $p = Get-Process -Id $ServerPid
  $since = if ($p) { $p.StartTime } else { Get-Date }
  if ($p) { $p.WaitForExit() }
  if (Test-Path $Stop) { Remove-Item $Stop; Say 'Asked to stop'; exit }
  # Only the server this keeper started counts (a copy started by hand that left must not stop the keeper).
  if (Test-Path $another) { $who = (Get-Content $another -Raw).Trim(); Remove-Item $another; if ($who -eq ""$ServerPid"") { Say 'Another control server is already running: not starting a second one'; exit } }
  if (-not (Test-Path $Exe)) { Say 'Wall Pro was removed'; exit }
  $update = $false
  for ($i = 0; $i -lt 900; $i++) {
    $s = $null; try { $s = Get-Content $Status -Raw | ConvertFrom-Json } catch {}
    if (-not $s -or $s.state -notin 'applying', 'rollingback') { break }
    $update = $true; Start-Sleep -Seconds 1
  }
  if ($s -and $s.state -in 'started', 'rolledback') { $update = $true }
  if (Test-Path $Normal) { Remove-Item $Normal; $crashes = 0; $update = $true }
  $life = ((Get-Date) - $since).TotalSeconds
  if ($update) { $crashes = 0 } elseif ($life -lt 120) { $crashes++ } else { $crashes = 1 }
  $a = @()
  if ($crashes -ge 3) { $a = @('--recovery') }
  # 22 Dec 2026: on the third quick crash, a diagnose file is made by itself (System → Support shows it; 3 are kept)
  if ($crashes -eq 3) {
    $pack = Join-Path (Split-Path $Exe) 'support\support-pack.ps1'; $out = Join-Path (Split-Path $Stop) 'support\packs'
    if (Test-Path $pack) {
      Say 'Making a diagnose file after 3 quick crashes'
      Start-Process powershell.exe -WindowStyle Hidden -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $pack, '-OutDir', $out, '-Quiet')
      Get-ChildItem $out -Filter 'hipersign-supportpack-*.zip' | Sort-Object Name -Descending | Select-Object -Skip 3 | Remove-Item -Force
    }
  }
  if ($crashes -ge 6) { Start-Sleep -Seconds 60 } else { Start-Sleep -Seconds 2 }
  $env:WALLPRO_KEEPER = '1'
  if ($a.Count) { $np = Start-Process -FilePath $Exe -WorkingDirectory (Split-Path $Exe) -ArgumentList $a -PassThru } else { $np = Start-Process -FilePath $Exe -WorkingDirectory (Split-Path $Exe) -PassThru }
  if (-not $np) { Say 'Could not start the control server'; Start-Sleep -Seconds 30; continue }
  $ServerPid = $np.Id
  Say (""Started the control server ($ServerPid)"" + $(if ($update) { ' after an update' } elseif ($a.Count) { "" in recovery mode after $crashes quick exits"" } else { "" after it stopped ($crashes)"" }))
}
";

    /// <summary>Server start (Windows, not under the keeper already): writes and starts the keeper.</summary>
    public static void StartIfNeeded()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("WALLPRO_KEEPER") == "1" || Environment.GetEnvironmentVariable("WALLPRO_NO_KEEPER") == "1") return;
        try
        {
            Directory.CreateDirectory(DataDir);
            var ps1 = Path.Combine(DataDir, "keeper.ps1");
            File.WriteAllText(ps1, Script, Encoding.UTF8);
            try { File.Delete(StopFile); } catch { }
            var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "WallPro.Server.exe");
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{ps1}\" -Exe \"{exe}\" -ServerPid {Environment.ProcessId} -Status \"{Updates.StatusPath}\" -Stop \"{StopFile}\" -Normal \"{NormalFile}\"",
            };
            Process.Start(psi);
        }
        catch { }
    }

    /// <summary>The server is closing on purpose (not for an update): the keeper must not start it again.</summary>
    public static void AskToStop() { try { Directory.CreateDirectory(DataDir); File.WriteAllText(StopFile, "stop"); } catch { } }
    /// <summary>Leave recovery mode: the next start is a normal one.</summary>
    public static void NextStartNormal() { try { Directory.CreateDirectory(DataDir); File.WriteAllText(NormalFile, "normal"); } catch { } }
}
