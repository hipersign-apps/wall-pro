using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WallPro;

/// <summary>
/// 1.0 Wall Pro helper: the same program started as a Windows service ("WallPro.Server.exe --helper", LocalSystem),
/// for the few things that need administrator rights while the server itself runs in the signed-in user's session:
/// forcing (locking) EDIDs on NVIDIA professional outputs and writing EDIDs to Magewell capture inputs.
/// The server talks to it over the named pipe \\.\pipe\HipersignWallPro.Helper, one JSON request per line.
/// It only does these EDID operations and, since 1.4, installs signed Wall Pro updates (it checks Hipersign's signature
/// and every file itself) and rolls them back; nothing else can be run through it.
/// </summary>
public static class Helper
{
    public const string ServiceName = "HipersignWallProHelper";
    // Tests with several controllers on one machine give each its own helper (WALLPRO_HELPER_PIPE).
    public static readonly string PipeName = Environment.GetEnvironmentVariable("WALLPRO_HELPER_PIPE") is { Length: > 0 } pn ? pn : "HipersignWallPro.Helper";

    static bool ServiceMode;
    public static int Main(string[] args)
    {
        ServiceMode = !args.Contains("--console");
        if (args.Contains("--console")) { Run(CancellationToken.None).GetAwaiter().GetResult(); return 0; }   // also for tests on Linux
        if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("The helper service runs on Windows only."); return 1; }
        System.ServiceProcess.ServiceBase.Run(new Svc());
        return 0;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    sealed class Svc : System.ServiceProcess.ServiceBase
    {
        readonly CancellationTokenSource _cts = new();
        public Svc() { ServiceName = Helper.ServiceName; CanStop = true; }
        protected override void OnStart(string[] args) => _ = Task.Run(() => Helper.Run(_cts.Token));
        protected override void OnStop() => _cts.Cancel();
    }

    static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hipersign", "WallPro", "edid");
    static void Log(string s) { try { Directory.CreateDirectory(DataDir); File.AppendAllText(Path.Combine(DataDir, "helper.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}\r\n"); } catch { } }

    static async Task Run(CancellationToken ct)
    {
        Log("Helper started");
        // 1.4: install updates and roll them back (see Updates). After its own files were replaced the service exits with
        // an error so Windows starts it again (failure action "restart") on the new files; the health wait resumes.
        Updates.HelperLog = Log;
        // Windows' failure actions only restart a service a few times a day (3 Dec 2026: after several updates in one day the
        // helper stayed stopped), so a small separate process also starts it again a few seconds after it exits.
        Updates.RestartHelper = () => { if (ServiceMode) _ = Task.Run(async () => { await Task.Delay(1500); Log("Restarting the helper on its new files"); StartAgainLater(); Environment.Exit(1); }); };
        if (ServiceMode) FixServiceSetup();
        Updates.OnHelperStart();
        // Other PCs must reach the console and the share page: remove Windows' own block rules for Wall Pro programs.
        if (ServiceMode) Firewall.RepairInBackground(Log);
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                if (!OperatingSystem.IsWindows()) { pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous); goto made; }
                var sec = new PipeSecurity();
                sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize, AccessControlType.Allow));
                sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
                // Only programs on this PC: deny network logons.
                sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                pipe = NamedPipeServerStreamAcl.Create(PipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, sec);
                made:;
            }
            catch (Exception e) { Log("Pipe: " + e.Message); await Task.Delay(5000, ct).ContinueWith(_ => { }); continue; }
            try { await pipe.WaitForConnectionAsync(ct); } catch { pipe.Dispose(); break; }
            _ = Task.Run(async () =>
            {
                using (pipe)
                {
                    try
                    {
                        using var r = new StreamReader(pipe, leaveOpen: true); using var w = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
                        string? line;
                        while ((line = await r.ReadLineAsync()) != null)
                        {
                            JsonNode? res;
                            try { res = Handle(JsonNode.Parse(line)!.AsObject()); }
                            catch (Exception e) { res = new JsonObject { ["error"] = e.Message }; }
                            await w.WriteLineAsync(res!.ToJsonString());
                        }
                    }
                    catch (IOException) { } catch (Exception e) { Log("Connection: " + e.GetType().Name + ": " + e.Message); }
                }
            });
        }
    }

    /// <summary>Starts the service again in a few seconds, from a separate process (it outlives this one).</summary>
    static void StartAgainLater()
    {
        try
        {
            var sc = Path.Combine(Environment.SystemDirectory, "sc.exe");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                $"/c ping -n 6 127.0.0.1 >nul & \"{sc}\" start {ServiceName}") { UseShellExecute = false, CreateNoWindow = true });
        }
        catch (Exception e) { Log("Could not arrange the restart: " + e.Message); }
    }

    /// <summary>Each start (also after an update, when the installer did not run): restart on failure every time, not only
    /// twice a day; start automatically; and let signed-in users start it, so the control server can start it again if
    /// it was stopped (it only does the few things listed in Handle).</summary>
    static void FixServiceSetup()
    {
        void Sc(string args)
        {
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), args)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
                p.WaitForExit(15000);
                if (p.ExitCode != 0) Log($"sc {args.Split(' ')[0]}: exit {p.ExitCode}");
            }
            catch (Exception e) { Log("sc: " + e.Message); }
        }
        Sc($"failure {ServiceName} reset= 3600 actions= restart/5000/restart/5000/restart/10000");
        Sc($"config {ServiceName} start= auto");
        // Default service rights, plus RP (start) for interactive users (IU).
        Sc($"sdset {ServiceName} D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRRCWDWO;;;BA)(A;;CCLCSWRPLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)S:(AU;FA;CCDCLCSWRPWPDTLOCRRCWDWO;;;WD)");
    }

    static JsonNode Handle(JsonObject q)
    {
        var op = (string?)q["op"] ?? "";
        lock (Gate)
        {
            switch (op)
            {
                case "status": return new JsonObject { ["ok"] = true, ["nvidia"] = Nv.Available(out var why) , ["nvidiaWhy"] = why, ["magewell"] = Mw.Available(out var mwhy), ["magewellWhy"] = mwhy, ["version"] = typeof(Helper).Assembly.GetName().Version?.ToString() };
                case "outputs": return Nv.List();
                case "output.set":
                {
                    var id = (uint)(long)q["id"]!; var edid = q["edid"] is JsonNode n ? Convert.FromBase64String((string)n!) : null;
                    var r = Nv.Set(id, edid); Log($"NVIDIA display {id:X}: {(edid == null ? "EDID unlocked" : $"EDID forced ({edid.Length} bytes)")} → {r}");
                    return r == 0 ? new JsonObject { ["ok"] = true } : new JsonObject { ["error"] = Nv.Err(r) };
                }
                case "inputs": return Mw.List();
                case "input.set":
                {
                    var idx = (int)q["index"]!; var edid = Convert.FromBase64String((string)q["edid"]!);
                    var err = Mw.Set(idx, edid, DataDir); Log($"Magewell input {idx + 1}: EDID set ({edid.Length} bytes) → {err ?? "ok"}");
                    return err == null ? new JsonObject { ["ok"] = true } : new JsonObject { ["error"] = err };
                }
                case "input.restore":
                {
                    var idx = (int)q["index"]!; var f = Mw.SavedPath(idx, DataDir);
                    if (!File.Exists(f)) return new JsonObject { ["error"] = "No original EDID was saved for this input." };
                    var err = Mw.Set(idx, File.ReadAllBytes(f), DataDir, keepOriginal: true); Log($"Magewell input {idx + 1}: original EDID restored → {err ?? "ok"}");
                    return err == null ? new JsonObject { ["ok"] = true } : new JsonObject { ["error"] = err };
                }
                // 1.4 updates: the package is checked here again (signature and every file); the server is not trusted.
                // 22 Dec 2026: the software this PC needs (Components.cs): only a file the helper trusts, or a fixed setting
                case "component.install": return Components.Start((string?)q["id"] ?? "", Keeper.DataDir);
                case "component.jobs": return new JsonObject { ["jobs"] = Components.JobsNode() };
                case "update.apply": return Updates.BeginApply((string?)q["package"] ?? "");
                case "update.ok": return Updates.Healthy((string?)q["version"]);
                case "update.rollback": return Updates.BeginRollback();
                case "update.status": return JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(Updates.ReadStatus(), new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }))!;
                default: return new JsonObject { ["error"] = "Unknown request." };
            }
        }
    }
    static readonly object Gate = new();

    // ---------- NVIDIA (NvAPI, professional cards: RTX A/T series, Quadro) ----------
    static class Nv
    {
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr QI(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int InitFn();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int EnumGpusFn([Out] IntPtr[] h, out uint n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NameFn(IntPtr gpu, [Out] byte[] name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int AllIdsFn(IntPtr gpu, [In, Out] DisplayIds[]? ids, ref uint n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetEdidDataFn(uint displayId, ref EdidData p, ref int flag);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetEdidFn(IntPtr gpu, uint displayId, ref EdidV3 e);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetEdidFn(IntPtr gpu, uint displayId, ref EdidV3 e);

        [StructLayout(LayoutKind.Sequential)] struct DisplayIds { public uint version, connectorType, displayId, bits; }
        [StructLayout(LayoutKind.Sequential)] struct EdidData { public uint version; public IntPtr pEDID; public uint size; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] reserved; }
        [StructLayout(LayoutKind.Sequential)] struct EdidV3 { public uint version; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] data; public uint size, edidId, offset; }

        static bool _init; static string? _why;
        static T F<T>(uint id) where T : Delegate { var p = QI(id); if (p == IntPtr.Zero) throw new InvalidOperationException("This NVIDIA driver lacks a needed function."); return Marshal.GetDelegateForFunctionPointer<T>(p); }
        static uint Ver<T>(int v) where T : struct => (uint)Marshal.SizeOf<T>() | ((uint)v << 16);

        public static bool Available(out string? why)
        {
            if (_init) { why = null; return true; }
            try { var r = F<InitFn>(0x0150e828)(); if (r != 0) { why = _why = "No NVIDIA graphics driver is running (" + Err(r) + ")."; return false; } _init = true; why = null; return true; }
            catch (DllNotFoundException) { why = _why = "No NVIDIA graphics driver (nvapi64.dll) on this PC."; return false; }
            catch (Exception e) { why = _why = e.Message; return false; }
        }

        public static string Err(int r) => r switch
        {
            -104 => "This graphics card cannot lock EDIDs (NVIDIA allows it on professional cards: RTX A/T series and Quadro, not GeForce).",
            -137 => "Windows refused: administrator rights are needed.",
            -121 => "This output has no EDID.",
            -6 => "No NVIDIA card drives this output.",
            -5 => "Invalid argument.",
            _ => "NVIDIA error " + r,
        };

        public static JsonNode List()
        {
            if (!Available(out var why)) return new JsonObject { ["error"] = why };
            var gpus = new IntPtr[64]; F<EnumGpusFn>(0xe5ac921f)(gpus, out var ng);
            var arr = new JsonArray();
            for (int g = 0; g < ng; g++)
            {
                var nb = new byte[64]; F<NameFn>(0xceee8e9f)(gpus[g], nb);
                var gpuName = System.Text.Encoding.ASCII.GetString(nb).TrimEnd('\0');
                uint n = 0; var all = F<AllIdsFn>(0x785210a2);
                if (all(gpus[g], null, ref n) != 0 || n == 0) continue;
                var ids = new DisplayIds[n]; for (int i = 0; i < n; i++) ids[i].version = 0x30000 | (uint)Marshal.SizeOf<DisplayIds>();
                if (all(gpus[g], ids, ref n) != 0) continue;
                for (int i = 0; i < n; i++)
                {
                    var d = ids[i]; bool connected = ((d.bits >> 6) & 1) == 1, active = ((d.bits >> 2) & 1) == 1;
                    var (edid, flag) = Read(d.displayId);
                    arr.Add(new JsonObject
                    {
                        ["id"] = d.displayId, ["gpu"] = gpuName, ["gpuIndex"] = g, ["connector"] = Conn(d.connectorType), ["connected"] = connected, ["active"] = active,
                        ["physical"] = ((d.bits >> 17) & 1) == 1, ["forced"] = flag == 3, ["edid"] = edid == null ? null : Convert.ToBase64String(edid),
                    });
                }
            }
            return new JsonObject { ["ok"] = true, ["outputs"] = arr };
        }

        static string Conn(uint t) => t switch { 0 => "VGA", 1 => "Component", 2 => "S-Video", 3 => "HDMI", 4 => "DVI", 5 => "LVDS", 6 => "DisplayPort", 7 => "Composite", _ => "" };

        static (byte[]?, int) Read(uint displayId)
        {
            try
            {
                var get = F<GetEdidDataFn>(0x436ced76);
                var p = new EdidData { version = Ver<EdidData>(2), reserved = new uint[8] }; int flag = 0;     // NV_EDID_FLAG_DEFAULT: what the driver uses
                if (get(displayId, ref p, ref flag) != 0 || p.size == 0) return (null, 0);
                var buf = Marshal.AllocHGlobal((int)p.size);
                try { p.pEDID = buf; int f2 = 0; if (get(displayId, ref p, ref f2) != 0) return (null, 0); var b = new byte[p.size]; Marshal.Copy(buf, b, 0, b.Length); flag = f2; return (b, Forced(displayId) ? 3 : f2); }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { return (null, 0); }
        }
        // Ask for the "forced" EDID only: present = an EDID is locked on this output.
        static bool Forced(uint displayId)
        {
            try { var p = new EdidData { version = Ver<EdidData>(2), reserved = new uint[8] }; int flag = 3; return F<GetEdidDataFn>(0x436ced76)(displayId, ref p, ref flag) == 0 && p.size > 0; }
            catch { return false; }
        }

        /// <summary>Force an EDID (≤ 256 bytes) on a display; null removes the forced EDID.</summary>
        public static int Set(uint displayId, byte[]? edid)
        {
            if (!Available(out _)) return -6;
            if (edid != null && edid.Length > 256) edid = edid[..256];
            var e = new EdidV3 { version = Ver<EdidV3>(3), data = new byte[256], size = (uint)(edid?.Length ?? 0) };
            edid?.CopyTo(e.data, 0);
            return F<SetEdidFn>(0xe83d6456)(IntPtr.Zero, displayId, ref e);
        }
    }

    // ---------- Magewell capture cards (LibMWCapture.dll from Magewell's capture SDK) ----------
    static class Mw
    {
        const string Lib = "LibMWCapture.dll";
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWCaptureInitInstance();
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWRefreshDevice();
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWGetChannelCount();
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWGetChannelInfoByIndex(int index, byte[] info);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] static extern int MWGetDevicePath(int index, [Out] char[] path);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)] static extern IntPtr MWOpenChannelByPath(string path);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern void MWCloseChannel(IntPtr ch);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWGetEDID(IntPtr ch, [Out] byte[] data, ref uint size);
        [DllImport(Lib, CallingConvention = CallingConvention.StdCall)] static extern int MWSetEDID(IntPtr ch, byte[] data, uint size);

        static bool _init;
        static Mw()
        {   // Look next to the program, then in Magewell's SDK folders.
            NativeLibrary.SetDllImportResolver(typeof(Mw).Assembly, (name, asm, path) =>
            {
                if (name != Lib) return IntPtr.Zero;
                var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                foreach (var c in new[] { Path.Combine(AppContext.BaseDirectory, Lib), Path.Combine(AppContext.BaseDirectory, "..", "magewell", Lib),
                                          Path.Combine(pf, "Magewell", "MWCaptureSDK", "Bin", "x64", Lib), Path.Combine(pf, "Magewell", "Bin", "x64", Lib) })
                    if (File.Exists(c) && NativeLibrary.TryLoad(c, out var h)) return h;
                return NativeLibrary.TryLoad(Lib, out var h2) ? h2 : IntPtr.Zero;
            });
        }

        public static bool Available(out string? why)
        {
            if (_init) { why = null; return true; }
            try { if (MWCaptureInitInstance() == 0) { why = "Magewell's capture library did not start."; return false; } _init = true; why = null; return true; }
            catch (DllNotFoundException) { why = "Magewell's capture library (LibMWCapture.dll) is not on this PC. Install Magewell's capture SDK, or copy LibMWCapture.dll (x64) into the Wall Pro magewell folder."; return false; }
            catch (EntryPointNotFoundException e) { why = "This LibMWCapture.dll is not the expected version: " + e.Message; return false; }
            catch (Exception e) { why = e.Message; return false; }
        }

        static string Path_(int i) { var p = new char[256]; return MWGetDevicePath(i, p) == 0 ? new string(p).TrimEnd('\0') : ""; }
        public static string SavedPath(int i, string dir) => System.IO.Path.Combine(dir, $"magewell-input-{i + 1}-original.bin");

        // Product and family names are the first printable strings in the channel information.
        static (string family, string product) Names(int i)
        {
            var b = new byte[1024]; if (MWGetChannelInfoByIndex(i, b) != 0) return ("", "");
            var strs = new List<string>(); var cur = new System.Text.StringBuilder();
            for (int k = 0; k < b.Length; k++) { if (b[k] >= 0x20 && b[k] < 0x7F) cur.Append((char)b[k]); else { if (cur.Length >= 4) strs.Add(cur.ToString()); cur.Clear(); } }
            return (strs.ElementAtOrDefault(0) ?? "", strs.ElementAtOrDefault(1) ?? "");
        }

        public static JsonNode List()
        {
            if (!Available(out var why)) return new JsonObject { ["error"] = why };
            MWRefreshDevice();
            var arr = new JsonArray(); int n = MWGetChannelCount();
            for (int i = 0; i < n; i++)
            {
                var (fam, prod) = Names(i); var path = Path_(i); string? edid = null;
                var ch = MWOpenChannelByPath(path);
                if (ch != IntPtr.Zero) { try { var buf = new byte[512]; uint sz = (uint)buf.Length; if (MWGetEDID(ch, buf, ref sz) == 0 && sz > 0) edid = Convert.ToBase64String(buf[..(int)Math.Min(sz, 512)]); } finally { MWCloseChannel(ch); } }
                arr.Add(new JsonObject { ["index"] = i, ["family"] = fam, ["product"] = prod, ["path"] = path, ["edid"] = edid, ["saved"] = File.Exists(SavedPath(i, DataDir)) });
            }
            return new JsonObject { ["ok"] = true, ["inputs"] = arr };
        }

        public static string? Set(int i, byte[] edid, string dir, bool keepOriginal = false)
        {
            if (!Available(out var why)) return why;
            MWRefreshDevice();
            if (i < 0 || i >= MWGetChannelCount()) return "No such input.";
            var ch = MWOpenChannelByPath(Path_(i)); if (ch == IntPtr.Zero) return "The input could not be opened.";
            try
            {
                // Keep the card's own EDID the first time, so it can be put back.
                var f = SavedPath(i, dir);
                if (!keepOriginal && !File.Exists(f)) { var buf = new byte[512]; uint sz = (uint)buf.Length; if (MWGetEDID(ch, buf, ref sz) == 0 && sz > 0) { Directory.CreateDirectory(dir); File.WriteAllBytes(f, buf[..(int)Math.Min(sz, 512)]); } }
                var r = MWSetEDID(ch, edid, (uint)edid.Length);
                return r == 0 ? null : "The card refused the EDID (Magewell error " + r + ").";
            }
            finally { MWCloseChannel(ch); }
        }
    }
}

/// <summary>Server side: asks the helper service over its pipe.</summary>
public static class HelperClient
{
    /// <summary>Asks Windows to start the helper service (signed-in users may, since 4 Dec 2026). Null when it was asked.</summary>
    public static string? TryStartService()
    {
        if (!OperatingSystem.IsWindows()) return "The helper runs on Windows only.";
        try
        {
            using var sc = new System.ServiceProcess.ServiceController(Helper.ServiceName);
            if (sc.Status is System.ServiceProcess.ServiceControllerStatus.Running or System.ServiceProcess.ServiceControllerStatus.StartPending) return null;
            sc.Start();
            return null;
        }
        catch (InvalidOperationException e) when (e.InnerException is System.ComponentModel.Win32Exception { NativeErrorCode: 1060 }) { return "The helper service is not installed. Run the Wall Pro installer again (your settings are kept)."; }
        catch (Exception e) { return "Windows did not let Wall Pro start the helper (" + (e.InnerException?.Message ?? e.Message) + "). Open Services (services.msc), find \"Hipersign Wall Pro helper\" and press Start, or run the Wall Pro installer again."; }
    }

    public static async Task<JsonObject> Call(object request, int timeoutMs = 8000)
    {
        if (!OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("WALLPRO_HELPER_TEST") != "1") return new JsonObject { ["error"] = "EDID settings need Windows.", ["noHelper"] = true };
        try
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            using var p = new NamedPipeClientStream(".", Helper.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await p.ConnectAsync(Math.Min(2000, timeoutMs), cts.Token);
            // leaveOpen: disposing the reader must not close the pipe before the writer is disposed.
            using var w = new StreamWriter(p, leaveOpen: true) { AutoFlush = true }; using var r = new StreamReader(p, leaveOpen: true);
            await w.WriteLineAsync(JsonSerializer.Serialize(request));
            var line = await r.ReadLineAsync(cts.Token);
            return JsonNode.Parse(line ?? "{}")!.AsObject();
        }
        catch (TimeoutException) { return new JsonObject { ["error"] = "The Wall Pro helper service is not running. Reinstall Wall Pro, or start \"Hipersign Wall Pro helper\" in Windows Services.", ["noHelper"] = true }; }
        catch (OperationCanceledException) { return new JsonObject { ["error"] = "The Wall Pro helper did not answer in time.", ["noHelper"] = true }; }
        catch (Exception e) { return new JsonObject { ["error"] = "The Wall Pro helper cannot be reached: " + e.Message, ["noHelper"] = true }; }
    }
}
