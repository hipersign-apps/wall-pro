// Hipersign Wall Engine: entry point, window handling and the main loop.
//   WallEngine.exe [--server 127.0.0.1:5251] [--mode auto|span|window]
#include "engine.h"
#include <windowsx.h>
#include <shellapi.h>
#include <shlobj.h>
#include <timeapi.h>
#include <cstdio>
#include <fstream>
#include <dbghelp.h>
#include <psapi.h>
#include <intrin.h>
#include <exception>
#include <condition_variable>

namespace {
Renderer g_r;
// 0.9: the room's touch screen draws on the wall: touches go to the server, which turns them into strokes.
static Link* g_link = nullptr;
static const Scene* g_scene = nullptr;
static void inkInput(const char* ev, UINT32 id, POINT screen) {
    if (!g_link || !g_scene || !g_r.ink.input) return;
    float x = 0, y = 0;
    const bool inside = g_r.screenToWall(*g_scene, screen, x, y);
    if (!inside && std::string(ev) == "down") return;
    g_link->send({{"type", "inkinput"}, {"ev", ev}, {"id", id}, {"x", std::clamp(x, 0.f, 1.f)}, {"y", std::clamp(y, 0.f, 1.f)}});
}
HWND g_hwnd = nullptr;
bool g_resize = false, g_quit = false, g_displayChanged = false;
std::vector<std::pair<HWND, RECT>> g_cover;   // 1 Jan 2027: every window of the full wall and the place it must fill (keepCovered)
std::vector<HWND> g_extra;   // 0.8: one window per extra graphics card in span mode
HINSTANCE g_inst = nullptr;
std::string g_mode;     // what the window currently is: span or window
std::string g_forced;   // --mode from the command line
std::ofstream g_log;
std::mutex g_logMu;

// Preview window only: F11 or a double-click fills the monitor the window is on, with no title bar; F11, Esc or a
// double-click again brings the window back. (Span mode is always borderless across every monitor.)
bool g_full = false;
RECT g_saved{};
std::string dataDir();
// Remembered across restarts (an update or a crash restarts the engine): a preview window that was full screen
// comes back full screen.
static std::string fullFile() { return dataDir() + "\\engine-fullscreen.txt"; }
static bool savedFull() { std::ifstream f(fullFile()); std::string v; f >> v; return v == "1"; }
static void saveFull(bool on) { std::ofstream f(fullFile(), std::ios::trunc); f << (on ? "1" : "0"); }
void toggleFull(bool on) {
    if (g_mode != "window" || on == g_full) return;
    g_full = on;
    saveFull(on);
    if (on) {
        GetWindowRect(g_hwnd, &g_saved);
        MONITORINFO mi{sizeof mi}; GetMonitorInfoW(MonitorFromWindow(g_hwnd, MONITOR_DEFAULTTONEAREST), &mi);
        SetWindowLongPtrW(g_hwnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);
        SetWindowPos(g_hwnd, HWND_TOP, mi.rcMonitor.left, mi.rcMonitor.top, mi.rcMonitor.right - mi.rcMonitor.left, mi.rcMonitor.bottom - mi.rcMonitor.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    } else {
        SetWindowLongPtrW(g_hwnd, GWL_STYLE, WS_OVERLAPPEDWINDOW | WS_VISIBLE);
        SetWindowPos(g_hwnd, HWND_NOTOPMOST, g_saved.left, g_saved.top, g_saved.right - g_saved.left, g_saved.bottom - g_saved.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    }
    g_resize = true;
}

LRESULT CALLBACK WndProc(HWND h, UINT m, WPARAM w, LPARAM l) {
    switch (m) {
    case WM_SIZE: if (h == g_hwnd) g_resize = true; return 0;
    case WM_DISPLAYCHANGE: g_displayChanged = true; return 0;
    case WM_SETCURSOR: if ((g_mode == "span" || g_full) && LOWORD(l) == HTCLIENT) { SetCursor(nullptr); return TRUE; } break;
    // 1 Jan 2027: the full wall is never minimised, and Windows does not resize it for a screen with another scaling.
    case WM_SYSCOMMAND: if (g_mode == "span" && ((w & 0xFFF0) == SC_MINIMIZE || (w & 0xFFF0) == SC_MAXIMIZE || (w & 0xFFF0) == SC_MOVE || (w & 0xFFF0) == SC_SIZE)) return 0; break;
    case WM_DPICHANGED: if (g_mode == "span" || g_full) return 0; break;
    case WM_KEYDOWN:
        if (w == VK_F11) { toggleFull(!g_full); return 0; }
        if (w == VK_ESCAPE && g_full) { toggleFull(false); return 0; }
        break;
    case WM_LBUTTONDBLCLK: if (g_r.ink.input) return 0; toggleFull(!g_full); return 0;
    case WM_POINTERDOWN: case WM_POINTERUPDATE: case WM_POINTERUP:
        if (g_r.ink.input) {
            const UINT32 id = GET_POINTERID_WPARAM(w);
            POINTER_INFO pi{};
            if (GetPointerInfo(id, &pi) && pi.pointerType != PT_MOUSE) {
                if (m == WM_POINTERUPDATE && !(pi.pointerFlags & POINTER_FLAG_INCONTACT)) return 0;
                inkInput(m == WM_POINTERDOWN ? "down" : m == WM_POINTERUP ? "up" : "move", id + 1, pi.ptPixelLocation);
                return 0;
            }
        }
        break;
    case WM_LBUTTONDOWN: case WM_MOUSEMOVE: case WM_LBUTTONUP:
        if (g_r.ink.input && (m != WM_MOUSEMOVE || (w & MK_LBUTTON))) {
            POINT p{GET_X_LPARAM(l), GET_Y_LPARAM(l)}; ClientToScreen(h, &p);
            if (m == WM_LBUTTONDOWN) SetCapture(h); else if (m == WM_LBUTTONUP) ReleaseCapture();
            inkInput(m == WM_LBUTTONDOWN ? "down" : m == WM_LBUTTONUP ? "up" : "move", 0, p);
            return 0;
        }
        break;
    case WM_CLOSE: g_quit = true; return 0;
    // 31 Dec 2026: only the main window ends the engine. With two graphics cards each other card has a window of its own,
    // closed when the output mode changes or a monitor comes or goes; that used to stop the engine, over and over.
    case WM_DESTROY: if (h == g_hwnd) PostQuitMessage(0); return 0;
    case WM_ERASEBKGND: return 1;
    }
    return DefWindowProcW(h, m, w, l);
}

// Monitors grouped by the graphics card that drives them (cards with no monitors are left out).
std::vector<OutputGroup> outputGroups() {
    std::vector<OutputGroup> gs;
    Com<IDXGIFactory1> fac;
    if (FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(fac.put())))) return gs;
    Com<IDXGIAdapter1> ad;
    for (UINT i = 0; fac->EnumAdapters1(i, ad.put()) != DXGI_ERROR_NOT_FOUND; ++i) {
        DXGI_ADAPTER_DESC1 d{}; ad->GetDesc1(&d);
        if (d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) continue;
        OutputGroup g; g.luid = d.AdapterLuid; g.adapter = narrow(d.Description);
        Com<IDXGIOutput> o;
        for (UINT j = 0; ad->EnumOutputs(j, o.put()) != DXGI_ERROR_NOT_FOUND; ++j) {
            DXGI_OUTPUT_DESC od{}; o->GetDesc(&od);
            if (!od.AttachedToDesktop) continue;
            RECT r = od.DesktopCoordinates;
            if (g.monitors == 0) g.rect = r; else UnionRect(&g.rect, &g.rect, &r);
            ++g.monitors;
        }
        if (g.monitors > 0) gs.push_back(g);
    }
    return gs;
}

bool sameLuid(const LUID& a, const LUID& b) { return a.LowPart == b.LowPart && a.HighPart == b.HighPart; }

// 0.8 hardware check: every graphics card with its memory and the monitors it drives.
json adaptersJson() {
    json a = json::array();
    Com<IDXGIFactory1> fac;
    if (FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(fac.put())))) return a;
    Com<IDXGIAdapter1> ad;
    for (UINT i = 0; fac->EnumAdapters1(i, ad.put()) != DXGI_ERROR_NOT_FOUND; ++i) {
        DXGI_ADAPTER_DESC1 d{}; ad->GetDesc1(&d);
        int outs = 0; Com<IDXGIOutput> o;
        for (UINT j = 0; ad->EnumOutputs(j, o.put()) != DXGI_ERROR_NOT_FOUND; ++j) { DXGI_OUTPUT_DESC od{}; o->GetDesc(&od); if (od.AttachedToDesktop) ++outs; }
        LARGE_INTEGER ver{}; const bool hasVer = SUCCEEDED(ad->CheckInterfaceSupport(__uuidof(IDXGIDevice), &ver));
        char vs[48] = ""; if (hasVer) snprintf(vs, sizeof vs, "%u.%u.%u.%u", HIWORD(ver.HighPart), LOWORD(ver.HighPart), HIWORD(ver.LowPart), LOWORD(ver.LowPart));
        a.push_back({{"name", narrow(d.Description)}, {"vendor", d.VendorId}, {"vramMb", unsigned(d.DedicatedVideoMemory / 1048576)},
                     {"software", (d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0}, {"outputs", outs}, {"driver", vs}});
    }
    return a;
}

void destroyExtraWindows() {
    if (g_extra.empty()) return;
    g_r.setSurfaces(RECT{}, RECT{}, {});
    for (HWND h : g_extra) DestroyWindow(h);
    g_extra.clear();
}

// Span over every monitor. With monitors on more than one graphics card, each card gets a window over its own
// monitors and draws them itself, instead of Windows copying the picture between cards every frame.
// WALLPRO_ONE_SURFACE=1 turns this off; WALLPRO_SPLIT_TEST=1 splits one card's desktop in two (for testing).
void spanWindows() {
    destroyExtraWindows();
    g_cover.clear();
    RECT wall{GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN), 0, 0};
    wall.right = wall.left + GetSystemMetrics(SM_CXVIRTUALSCREEN); wall.bottom = wall.top + GetSystemMetrics(SM_CYVIRTUALSCREEN);
    std::vector<RECT> mons;
    EnumDisplayMonitors(nullptr, nullptr, [](HMONITOR, HDC, LPRECT r, LPARAM p) -> BOOL { reinterpret_cast<std::vector<RECT>*>(p)->push_back(*r); return TRUE; }, reinterpret_cast<LPARAM>(&mons));
    // For testing on one monitor: pretend monitors, "x,y,w,h;x,y,w,h".
    char mt[400] = "";
    if (const DWORD n = GetEnvironmentVariableA("WALLPRO_MONITORS_TEST", mt, sizeof mt); n > 0 && n < sizeof mt) {
        mons.clear();
        for (const char* p = mt; p && *p;) { int x, y, w, h; if (sscanf(p, "%d,%d,%d,%d", &x, &y, &w, &h) == 4) mons.push_back(RECT{x, y, x + w, y + h}); p = strchr(p, ';'); if (p) ++p; }
    }
    g_r.setMonitors(mons);
    auto groups = outputGroups();
    char env[8] = "";
    const bool one = GetEnvironmentVariableA("WALLPRO_ONE_SURFACE", env, sizeof env) && env[0] == '1';
    if (GetEnvironmentVariableA("WALLPRO_SPLIT_TEST", env, sizeof env) && env[0] == '1' && groups.size() == 1) {
        OutputGroup right = groups[0];
        const LONG mid = (wall.left + wall.right) / 2;
        groups[0].rect = RECT{wall.left, wall.top, mid, wall.bottom};
        right.rect = RECT{mid, wall.top, wall.right, wall.bottom};
        groups.push_back(right);
    }
    SetWindowLongPtrW(g_hwnd, GWL_STYLE, WS_POPUP | WS_VISIBLE);
    if (one || groups.size() < 2) {
        g_r.setSurfaces(wall, wall, {});
        SetWindowPos(g_hwnd, HWND_TOPMOST, wall.left, wall.top, wall.right - wall.left, wall.bottom - wall.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        g_cover.emplace_back(g_hwnd, wall);
        return;
    }
    // The primary window takes the monitors of the card the renderer runs on.
    size_t pi = 0;
    for (size_t i = 0; i < groups.size(); ++i) if (sameLuid(groups[i].luid, g_r.adapterLuid())) { pi = i; break; }
    const RECT pr = groups[pi].rect;
    SetWindowPos(g_hwnd, HWND_TOPMOST, pr.left, pr.top, pr.right - pr.left, pr.bottom - pr.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    g_cover.emplace_back(g_hwnd, pr);
    std::vector<std::pair<HWND, OutputGroup>> extras;
    for (size_t i = 0; i < groups.size(); ++i) {
        if (i == pi) continue;
        const RECT r = groups[i].rect;
        HWND h = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST, L"HipersignWallEngine", L"Hipersign Wall Engine", WS_POPUP | WS_VISIBLE,
                                 r.left, r.top, r.right - r.left, r.bottom - r.top, nullptr, nullptr, g_inst, nullptr);
        if (!h) continue;
        g_extra.push_back(h);
        g_cover.emplace_back(h, r);
        extras.emplace_back(h, groups[i]);
    }
    logLine("Graphics: " + g_r.setSurfaces(wall, pr, extras));
}

// 1 Jan 2027 (first six-screen controller: after the preview the entire wall was sometimes covered only partly, until the
// engine was restarted): a preview window that had been minimised stayed minimised. Once a second every window of the full
// wall must be shown, not minimised, in its place, and every graphics card must draw; anything else is put right at once.
static std::string windowState(HWND h, const RECT& r) {
    if (IsIconic(h)) return "minimised";
    if (!IsWindowVisible(h)) return "hidden";
    RECT now{}; GetWindowRect(h, &now);
    if (!EqualRect(&now, &r)) return "at " + std::to_string(now.left) + "," + std::to_string(now.top) + " " + std::to_string(now.right - now.left) + "x" + std::to_string(now.bottom - now.top);
    return "";
}
static int g_builds = 0;   // tries to make the windows again that did not help; back to 0 when the wall is right or is changed
bool keepCovered() {       // true when something had to be put right
    static double nextBuild = 0;
    if (g_builds >= 5 && nowSeconds() < nextBuild) return false;   // it cannot be put right here: do not disturb the picture over and over
    bool fixed = false, bad = g_cover.empty();
    for (auto& [h, r] : g_cover) {
        const std::string was = windowState(h, r);
        if (was.empty()) continue;
        if (IsIconic(h) || IsZoomed(h)) ShowWindow(h, SW_SHOWNORMAL);
        SetWindowPos(h, HWND_TOPMOST, r.left, r.top, r.right - r.left, r.bottom - r.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOACTIVATE);
        const std::string now = windowState(h, r);
        logLine("The wall's window over " + std::to_string(r.left) + "," + std::to_string(r.top) + " " + std::to_string(r.right - r.left) + "x" + std::to_string(r.bottom - r.top) + " was " + was + (now.empty() ? ": put back" : ": still " + now));
        fixed = true; bad = bad || !now.empty();
    }
    if (g_r.surfaces().size() < g_cover.size()) bad = true;   // a graphics card without a picture
    const double t = nowSeconds();
    if (!bad) { g_builds = 0; return fixed; }
    if (t >= nextBuild) {   // not right this way: make the windows again, at most every 3 s, less often when it does not help
        nextBuild = ++g_builds >= 5 ? t + 600 : t + 3;
        logLine("The full wall is not complete: making its windows again"); spanWindows(); fixed = true;
    }
    return fixed;
}

// After a restart (update, crash) the engine is started by a background process, and Windows then opens its window
// behind the others or minimised (seen 3 Dec 2026). Restore it and raise it to the top of the stack: switching it to
// topmost and back is allowed even when Windows will not let a background process take the keyboard focus.
static bool g_startedWindow = false;
static void bringToFront() {
    if (IsIconic(g_hwnd)) ShowWindow(g_hwnd, SW_RESTORE);
    SetWindowPos(g_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
    SetWindowPos(g_hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
    SetForegroundWindow(g_hwnd);
}

// span: one borderless window over every monitor (the real wall). window: a normal preview window.
void applyMode(const Scene& sc) {
    std::string want = !g_forced.empty() ? g_forced : sc.mode;
    if (want != "span" && want != "window") {
        int monitors = GetSystemMetrics(SM_CMONITORS), cells = sc.cols * sc.rows;
        want = (monitors > 1 && monitors >= cells) ? "span" : "window";
    }
    if (want == g_mode) return;
    g_full = false; g_builds = 0;
    g_mode = want;
    if (IsIconic(g_hwnd) || IsZoomed(g_hwnd)) ShowWindow(g_hwnd, SW_SHOWNORMAL);   // 1 Jan 2027: minimised or maximised first goes back to a normal window
    if (want == "span") {
        g_r.setSpan(true);
        spanWindows();
    } else {
        g_r.setSpan(false);
        destroyExtraWindows(); g_cover.clear();
        RECT wa; SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
        int w = std::min(1280, int(wa.right - wa.left) - 80), h = w * 9 / 16 + 40;
        SetWindowLongPtrW(g_hwnd, GWL_STYLE, WS_OVERLAPPEDWINDOW | WS_VISIBLE);
        SetWindowPos(g_hwnd, HWND_NOTOPMOST, wa.left + 40, wa.top + 40, w, h, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
    }
    g_resize = true;
    logLine("Display mode: " + want);
    if (want == "window" && !g_startedWindow) {
        g_startedWindow = true;
        if (savedFull()) toggleFull(true);
        bringToFront();
    }
}

bool g_node = false;   // 1.5: --node, the player of a display node (its own instance and data folder)
std::string dataDir() {
    wchar_t* p = nullptr; std::wstring d;
    if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_ProgramData, 0, nullptr, &p))) { d = p; CoTaskMemFree(p); }
    d += g_node ? L"\\Hipersign\\DisplayNode" : L"\\Hipersign\\WallPro";
    SHCreateDirectoryExW(nullptr, d.c_str(), nullptr);
    return narrow(d);
}

// 1.0 EDID page: the monitor (or LED processor) each output reports, from Windows' display configuration.
static json monitorNames() {
    json m = json::object();
    UINT32 np = 0, nm = 0;
    if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, &np, &nm) != ERROR_SUCCESS) return m;
    std::vector<DISPLAYCONFIG_PATH_INFO> paths(np); std::vector<DISPLAYCONFIG_MODE_INFO> modes(nm);
    if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, &np, paths.data(), &nm, modes.data(), nullptr) != ERROR_SUCCESS) return m;
    for (UINT32 i = 0; i < np; ++i) {
        DISPLAYCONFIG_SOURCE_DEVICE_NAME src{}; src.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME; src.header.size = sizeof src;
        src.header.adapterId = paths[i].sourceInfo.adapterId; src.header.id = paths[i].sourceInfo.id;
        DISPLAYCONFIG_TARGET_DEVICE_NAME tgt{}; tgt.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME; tgt.header.size = sizeof tgt;
        tgt.header.adapterId = paths[i].targetInfo.adapterId; tgt.header.id = paths[i].targetInfo.id;
        if (DisplayConfigGetDeviceInfo(&src.header) != ERROR_SUCCESS || DisplayConfigGetDeviceInfo(&tgt.header) != ERROR_SUCCESS) continue;
        const UINT16 mf = tgt.edidManufactureId, mfs = UINT16((mf >> 8) | (mf << 8));   // stored byte-swapped
        char code[4] = {char('A' - 1 + ((mfs >> 10) & 31)), char('A' - 1 + ((mfs >> 5) & 31)), char('A' - 1 + (mfs & 31)), 0};
        m[narrow(src.viewGdiDeviceName)] = {{"monitor", narrow(tgt.monitorFriendlyDeviceName)}, {"mfr", tgt.flags.edidIdsValid ? code : ""},
                                            {"product", tgt.flags.edidIdsValid ? int(tgt.edidProductCodeId) : -1}, {"tech", int(tgt.outputTechnology)}};
    }
    return m;
}

json outputs() {
    json a = json::array();
    EnumDisplayMonitors(nullptr, nullptr, [](HMONITOR m, HDC, LPRECT, LPARAM p) -> BOOL {
        MONITORINFOEXW mi{}; mi.cbSize = sizeof mi; GetMonitorInfoW(m, &mi);
        reinterpret_cast<json*>(p)->push_back({{"name", narrow(mi.szDevice)}, {"x", mi.rcMonitor.left}, {"y", mi.rcMonitor.top},
            {"w", mi.rcMonitor.right - mi.rcMonitor.left}, {"h", mi.rcMonitor.bottom - mi.rcMonitor.top}, {"primary", (mi.dwFlags & MONITORINFOF_PRIMARY) != 0}});
        return TRUE;
    }, reinterpret_cast<LPARAM>(&a));
    static json names; static ULONGLONG at = 0;   // cheap, but not needed every status tick
    if (GetTickCount64() - at > 10000 || names.is_null()) { names = monitorNames(); at = GetTickCount64(); }
    for (auto& o : a) if (auto it = names.find(o["name"].get<std::string>()); it != names.end()) { o["monitor"] = (*it)["monitor"]; o["mfr"] = (*it)["mfr"]; o["product"] = (*it)["product"]; }
    // Testing several walls on a one-screen machine: WALLPRO_SPLIT_TEST=1 reports its left and right halves as two outputs.
    char env[8] = "";
    if (a.size() == 1 && GetEnvironmentVariableA("WALLPRO_SPLIT_TEST", env, sizeof env) && env[0] == '1') {
        json m = a[0]; const int w = m["w"].get<int>() / 2;
        json l = m, r = m;
        l["name"] = m["name"].get<std::string>() + "-L"; l["w"] = w;
        r["name"] = m["name"].get<std::string>() + "-R"; r["x"] = m["x"].get<int>() + w; r["w"] = m["w"].get<int>() - w; r["primary"] = false;
        a = json::array({l, r});
    }
    return a;
}

void dpiAware() {
    using Fn = BOOL(WINAPI*)(HANDLE);
    if (auto f = reinterpret_cast<Fn>(GetProcAddress(GetModuleHandleW(L"user32.dll"), "SetProcessDpiAwarenessContext")))
        if (f(reinterpret_cast<HANDLE>(-4))) return;  // per-monitor v2
    SetProcessDPIAware();
}
}  // namespace

std::wstring widen(const std::string& s) {
    if (s.empty()) return {};
    int n = MultiByteToWideChar(CP_UTF8, 0, s.data(), int(s.size()), nullptr, 0);
    std::wstring w(size_t(n), L'\0'); MultiByteToWideChar(CP_UTF8, 0, s.data(), int(s.size()), &w[0], n);
    return w;
}
std::string narrow(const std::wstring& w) {
    if (w.empty()) return {};
    int n = WideCharToMultiByte(CP_UTF8, 0, w.data(), int(w.size()), nullptr, 0, nullptr, nullptr);
    std::string s(size_t(n), '\0'); WideCharToMultiByte(CP_UTF8, 0, w.data(), int(w.size()), &s[0], n, nullptr, nullptr);
    return s;
}
// 22 Dec 2026: the last log lines, kept in fixed buffers so the crash recorder can write them without allocating.
static char g_ring[32][240]; static volatile long g_ringN = 0;
void logLine(const std::string& s) {
    std::lock_guard<std::mutex> g(g_logMu);
    SYSTEMTIME t; GetLocalTime(&t);
    char ts[32]; snprintf(ts, sizeof ts, "%04d-%02d-%02d %02d:%02d:%02d ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    if (g_log.is_open()) { g_log << ts << s << "\n"; g_log.flush(); }
    snprintf(g_ring[g_ringN % 32], sizeof g_ring[0], "%s%s", ts, s.c_str()); InterlockedIncrement(&g_ringN);
    OutputDebugStringA((s + "\n").c_str());
}

// ---- 22 Dec 2026 (V-Server crash): the crash recorder ----
// On the V-Server the engine crashed hundreds of times and the reason could only be read in Event Viewer, with
// administrator rights. Now a crash writes crash\engine-crash.json (the error code, the DLL it happened in and the
// last log lines) and a small memory dump next to it, in the controller's data folder. The control server reads the
// file when the engine stops and puts the reason in the event log and the diagnose file. Five dumps are kept.
static wchar_t g_crashDir[MAX_PATH] = L"";
static void jsonEsc(char* out, size_t cap, const char* in) {
    size_t o = 0;
    for (; *in && o + 7 < cap; ++in) {
        unsigned char c = (unsigned char)*in;
        if (c == '"' || c == '\\') { out[o++] = '\\'; out[o++] = char(c); }
        else if (c < 0x20) { o += size_t(snprintf(out + o, cap - o, "\\u%04x", c)); }
        else out[o++] = char(c);
    }
    out[o] = 0;
}
static void writeCrash(DWORD code, void* addr, EXCEPTION_POINTERS* ep, const char* what) {
    if (!g_crashDir[0]) return;
    // The module (DLL) the faulting address belongs to, and the offset inside it.
    char mod[MAX_PATH] = "unknown"; uintptr_t off = 0;
    HMODULE hm = nullptr;
    if (addr && GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)addr, &hm) && hm) {
        wchar_t wm[MAX_PATH]; DWORD n = GetModuleFileNameW(hm, wm, MAX_PATH);
        if (n) { const wchar_t* b = wcsrchr(wm, L'\\'); WideCharToMultiByte(CP_UTF8, 0, b ? b + 1 : wm, -1, mod, MAX_PATH, nullptr, nullptr); }
        off = uintptr_t(addr) - uintptr_t(hm);
    }
    SYSTEMTIME t; GetLocalTime(&t);
    wchar_t stamp[32]; swprintf(stamp, 32, L"%04d%02d%02d-%02d%02d%02d", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    // The memory dump (threads and stacks, no whole memory: small enough to send to support).
    if (ep) {
        wchar_t dp[MAX_PATH]; swprintf(dp, MAX_PATH, L"%ls\\engine-%ls.dmp", g_crashDir, stamp);
        HANDLE f = CreateFileW(dp, GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (f != INVALID_HANDLE_VALUE) {
            MINIDUMP_EXCEPTION_INFORMATION mi{}; mi.ThreadId = GetCurrentThreadId(); mi.ExceptionPointers = ep; mi.ClientPointers = FALSE;
            MiniDumpWriteDump(GetCurrentProcess(), GetCurrentProcessId(), f, MINIDUMP_TYPE(MiniDumpWithThreadInfo | MiniDumpWithIndirectlyReferencedMemory), &mi, nullptr, nullptr);
            CloseHandle(f);
        }
    }
    static char buf[16384]; size_t o = 0;
    char esc[512];
    o += size_t(snprintf(buf + o, sizeof buf - o, "{\"time\":\"%04d-%02d-%02d %02d:%02d:%02d\",\"version\":\"%s\",\"code\":\"0x%08lX\",\"module\":\"",
        t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, WALL_ENGINE_VERSION, (unsigned long)code));
    jsonEsc(esc, sizeof esc, mod); o += size_t(snprintf(buf + o, sizeof buf - o, "%s\",\"offset\":\"0x%llX\",\"what\":\"", esc, (unsigned long long)off));
    jsonEsc(esc, sizeof esc, what ? what : ""); o += size_t(snprintf(buf + o, sizeof buf - o, "%s\",\"last\":[", esc));
    long n = g_ringN; long from = n > 20 ? n - 20 : 0;
    for (long i = from; i < n && o + 600 < sizeof buf; ++i) { jsonEsc(esc, sizeof esc, g_ring[i % 32]); o += size_t(snprintf(buf + o, sizeof buf - o, "%s\"%s\"", i > from ? "," : "", esc)); }
    o += size_t(snprintf(buf + o, sizeof buf - o, "]}\n"));
    wchar_t jp[MAX_PATH]; swprintf(jp, MAX_PATH, L"%ls\\engine-crash.json", g_crashDir);
    HANDLE f = CreateFileW(jp, GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (f != INVALID_HANDLE_VALUE) { DWORD w = 0; WriteFile(f, buf, DWORD(o), &w, nullptr); CloseHandle(f); }
}
static LONG WINAPI onCrash(EXCEPTION_POINTERS* ep) {
    static volatile long once = 0;
    if (InterlockedExchange(&once, 1) == 0)
        writeCrash(ep && ep->ExceptionRecord ? ep->ExceptionRecord->ExceptionCode : 0, ep && ep->ExceptionRecord ? ep->ExceptionRecord->ExceptionAddress : nullptr, ep, "");
    return EXCEPTION_CONTINUE_SEARCH;   // Windows still ends the process (and the server starts it again)
}
static void onTerminate() {
    // An exception nobody caught (std::terminate): MSVC then aborts with 0xC0000409. Record what it was first.
    char what[300] = "std::terminate";
    try { if (auto e = std::current_exception()) std::rethrow_exception(e); }
    catch (const std::exception& e) { snprintf(what, sizeof what, "uncaught exception: %s", e.what()); }
    catch (...) { snprintf(what, sizeof what, "uncaught exception"); }
    writeCrash(0xC0000409, _ReturnAddress(), nullptr, what);
    abort();
}
static void installCrashRecorder() {
    std::wstring d; { std::string a = dataDir() + "\\crash"; int n = MultiByteToWideChar(CP_UTF8, 0, a.c_str(), -1, nullptr, 0); d.resize(size_t(n)); MultiByteToWideChar(CP_UTF8, 0, a.c_str(), -1, &d[0], n); d.resize(wcslen(d.c_str())); }
    SHCreateDirectoryExW(nullptr, d.c_str(), nullptr);
    wcsncpy_s(g_crashDir, d.c_str(), _TRUNCATE);
    // Keep the five newest dumps.
    std::vector<std::wstring> dumps; WIN32_FIND_DATAW fd; HANDLE h = FindFirstFileW((d + L"\\engine-*.dmp").c_str(), &fd);
    if (h != INVALID_HANDLE_VALUE) { do dumps.push_back(fd.cFileName); while (FindNextFileW(h, &fd)); FindClose(h); }
    std::sort(dumps.begin(), dumps.end());
    for (size_t i = 0; i + 5 < dumps.size(); ++i) DeleteFileW((d + L"\\" + dumps[i]).c_str());
    SetUnhandledExceptionFilter(onCrash);
    std::set_terminate(onTerminate);
}

// 28 Dec 2026 (camera load test): the engine's own processor use (% of the whole PC), memory, its slowest loop of the
// last second, and pictures taken and data loaded onto the graphics cards per second.
static json perfJson(double now, double loopMax) {
    static double lastT = 0, lastCpu = 0; static uint64_t lastPics = 0, lastBytes = 0; static int cores = 0;
    if (!cores) { SYSTEM_INFO si{}; GetSystemInfo(&si); cores = std::max(1, int(si.dwNumberOfProcessors)); }
    FILETIME c, e, k, u; double cpu = 0;
    if (GetProcessTimes(GetCurrentProcess(), &c, &e, &k, &u)) {
        auto t = [](FILETIME f) { return double((uint64_t(f.dwHighDateTime) << 32) | f.dwLowDateTime) / 1e7; };
        cpu = t(k) + t(u);
    }
    PROCESS_MEMORY_COUNTERS pm{}; pm.cb = sizeof pm; GetProcessMemoryInfo(GetCurrentProcess(), &pm, sizeof pm);
    // the longest loop of the last 5 to 10 minutes: the server writes a line every 5 minutes and would miss a stop in between
    static double worst[2] = {0, 0}, worstAt = 0;
    if (now - worstAt > 300) { worst[1] = worst[0]; worst[0] = 0; worstAt = now; }
    worst[0] = std::max(worst[0], loopMax);
    json j = {{"loopWorstMs", int(std::max(worst[0], worst[1]) * 1000)}, {"cores", cores}, {"memMB", int(pm.WorkingSetSize >> 20)}, {"loopMaxMs", int(loopMax * 1000)}};
    const uint64_t pics = g_r.picsTaken(), bytes = g_r.bytesUp();
    if (lastT > 0 && now > lastT) {
        const double dt = now - lastT;
        j["cpu"] = std::round((cpu - lastCpu) / dt / cores * 1000) / 10;
        j["pics"] = std::round((pics - lastPics) / dt * 10) / 10;
        j["uploadMBs"] = std::round((bytes - lastBytes) / dt / 1048576.0 * 10) / 10;
        static uint64_t lastMade = 0; int open = 0; uint64_t made = 0; captureFigures(open, made);
        j["capOpen"] = open; j["capMade"] = made >= lastMade ? std::round((made - lastMade) / dt) : 0; lastMade = made;
        double load = 0, draw = 0, present = 0, other = 0; g_r.timings(load, draw, present, other);   // 1 Jan 2027: where a frame's time goes
        j["loadMs"] = std::round(load * 10) / 10; j["drawMs"] = std::round(draw * 10) / 10; j["waitMs"] = std::round(present * 10) / 10; j["waitOtherMs"] = std::round(other * 10) / 10;
    }
    lastT = now; lastCpu = cpu; lastPics = pics; lastBytes = bytes;
    return j;
}

// 2 Jan 2027: looking for capture cards, sound devices and open windows takes long with 14 capture channels, and it was done
// on the drawing thread every 30 s: the wall stood still meanwhile. It has a thread of its own now.
struct DeviceLook {
    struct Found { std::vector<std::string> video, wins; std::vector<std::pair<std::string, std::string>> in, out; };
    std::mutex mu; std::condition_variable cv; bool wanted = false, have = false; Found found;
    DeviceLook() {
        std::thread([this] {
            CoInitializeEx(nullptr, COINIT_MULTITHREADED);
            for (;;) {
                { std::unique_lock<std::mutex> g(mu); cv.wait(g, [&] { return wanted; }); wanted = false; }
                Found f;
                try { const double t = nowSeconds(); f.video = listCaptureDevices(); f.in = listAudioDevices(true); f.out = listAudioDevices(false); f.wins = listWindowTitles();
                      static bool told = false; if (const double ms = (nowSeconds() - t) * 1000; !told && ms > 100) { told = true; logLine("Looking for capture cards and sound devices takes " + std::to_string(int(ms)) + " ms (beside the drawing)"); } } catch (...) { continue; }
                std::lock_guard<std::mutex> g(mu); found = std::move(f); have = true;
            }
        }).detach();
    }
    void want() { { std::lock_guard<std::mutex> g(mu); wanted = true; } cv.notify_one(); }
    bool take(Found& f) { std::lock_guard<std::mutex> g(mu); if (!have) return false; have = false; f = std::move(found); return true; }
};

std::string engineDataDir() { return dataDir(); }   // for render.cpp

int WINAPI WinMain(HINSTANCE inst, HINSTANCE, LPSTR, int) {
    std::string host = "127.0.0.1"; int port = 5251;
    int argc = 0; LPWSTR* argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    for (int i = 1; i < argc; ++i) {
        std::string a = narrow(argv[i]);
        if (a == "--version") { MessageBoxW(nullptr, L"Hipersign Wall Engine " WALL_ENGINE_VERSION, L"Wall Engine", MB_OK); return 0; }
        if (a == "--server" && i + 1 < argc) { std::string v = narrow(argv[++i]); auto c = v.rfind(':'); host = v.substr(0, c); if (c != std::string::npos) port = atoi(v.c_str() + c + 1); }
        if (a == "--mode" && i + 1 < argc) g_forced = narrow(argv[++i]);
        if (a == "--node") g_node = true;
    }
    LocalFree(argv);

    // One engine per machine.
    HANDLE single = CreateMutexW(nullptr, TRUE, g_node ? L"Global\\HipersignWallNodePlayer" : L"Global\\HipersignWallEngine");
    if (GetLastError() == ERROR_ALREADY_EXISTS) return 2;

    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    dpiAware();
    WSADATA wsa; WSAStartup(MAKEWORD(2, 2), &wsa);
    g_log.open(dataDir() + "\\engine.log", std::ios::app);
    logLine("Wall Engine " WALL_ENGINE_VERSION " starting");
    installCrashRecorder();
    timeBeginPeriod(1);

    g_inst = inst;
    WNDCLASSEXW wc{}; wc.cbSize = sizeof wc; wc.lpfnWndProc = WndProc; wc.hInstance = inst; wc.lpszClassName = L"HipersignWallEngine"; wc.style = CS_DBLCLKS;
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW); wc.hIcon = LoadIconW(inst, MAKEINTRESOURCEW(1));
    wc.hbrBackground = static_cast<HBRUSH>(GetStockObject(BLACK_BRUSH));
    RegisterClassExW(&wc);
    g_hwnd = CreateWindowExW(0, wc.lpszClassName, L"Hipersign Wall Engine", WS_OVERLAPPEDWINDOW, CW_USEDEFAULT, CW_USEDEFAULT, 1280, 760, nullptr, nullptr, inst, nullptr);
    if (!g_hwnd || !g_r.init(g_hwnd)) { logLine("Could not start the renderer"); MessageBoxW(nullptr, L"The wall engine could not start Direct3D 11.", L"Hipersign Wall Engine", MB_ICONERROR); return 1; }
    logLine("GPU: " + g_r.adapterName() + "; " + gstStatus());

    // Until the server sends a layout, show the display numbers so installers can check wiring.
    Scene scene;
    { WinDef w; w.id = "boot"; w.w = scene.width(); w.h = scene.height(); w.src.id = "boot"; w.src.type = "pattern"; w.src.uri = "ident";
      w.caption = "Waiting for the control server"; scene.windows.push_back(w); }
    applyMode(scene);
    ShowWindow(g_hwnd, SW_SHOW);
    // The first ShowWindow can be overridden by how the engine was started (hidden or minimised): show it again.
    if (IsIconic(g_hwnd) || !IsWindowVisible(g_hwnd)) ShowWindow(g_hwnd, g_mode == "window" ? SW_SHOWNORMAL : SW_SHOW);
    if (g_mode == "window") bringToFront();

    std::atomic<bool> needHello{false};
    Link link(host, port);
    g_link = &link; g_scene = &scene;
    link.onConnect = [&] { needHello = true; };
    link.start();

    // 1.3 recording: each one draws its wall, region or source off-screen at its own frame rate and encodes it.
    struct Rec { std::string id; Renderer::RecTarget t; UINT32 w = 0, h = 0; int fps = 25; double next = 0, started = 0;
                 std::unique_ptr<VideoWriter> wr; std::string error; bool done = false; uint64_t skipped = 0; };
    std::map<std::string, Rec> recs;
    // Closing a recording waits for the encoder to empty its queue and write the MP4 index (seconds under load), so it
    // runs on its own thread; the wall keeps drawing. rec-end goes to the server when the file is closed.
    struct Closing { std::string id, error; std::unique_ptr<VideoWriter> wr; std::thread th; std::shared_ptr<std::atomic<bool>> done; };
    std::vector<Closing> closing;
    std::mutex exportsMu; std::vector<json> exportsDone;   // finished exports, sent from the main loop
    struct Pics {   // finished pictures for the console, made on another thread and sent from the main loop
        std::mutex mu; std::vector<json> q;
        void add(json j, const std::vector<uint8_t>& jpg) { j["jpeg"] = base64(jpg); std::lock_guard<std::mutex> g(mu); q.push_back(std::move(j)); }
    };
    auto picsDone = std::make_shared<Pics>();
    struct Opening { Rec rec; std::unique_ptr<VideoWriter> wr; std::string error; std::atomic<bool> done{false}; std::thread th; };
    std::map<std::string, std::shared_ptr<Opening>> opening;   // recordings whose writer is being opened
    auto closeRec = [&](Rec& r, const std::string& error) {
        Closing c{r.id, error, std::move(r.wr), {}, std::make_shared<std::atomic<bool>>(false)};
        VideoWriter* w = c.wr.get(); auto done = c.done;
        c.th = std::thread([w, done] { w->finish(); done->store(true); });
        closing.push_back(std::move(c));
    };
    auto recJson = [&]() {
        json a = json::array();
        for (auto& [id, r] : recs) if (id.rfind("node:", 0) != 0) a.push_back({{"id", id}, {"frames", r.wr ? r.wr->frames() : 0}, {"encoder", r.wr ? r.wr->encoder() : ""},
                                                {"error", r.error}, {"secs", int(nowSeconds() - r.started)}, {"w", r.w}, {"h", r.h}, {"skipped", r.skipped}});
        return a;
    };
    auto closingJson = [&]() { json a = json::array(); for (auto& c : closing) if (c.id.rfind("node:", 0) != 0) a.push_back(c.id); return a; };
    // 1.5 display nodes: each one is a "recording" of its part of a wall that goes out over SRT instead of to a file.
    // The server sends the whole list ("nodes"); a node whose settings change is restarted; a failed one is retried.
    std::map<std::string, json> nodeWant;        // id -> settings, as last sent by the server
    std::map<std::string, std::string> nodeSig;  // id -> settings of the stream running or opening now
    std::map<std::string, double> nodeRetry;     // id -> when to try again after a failure
    std::map<std::string, std::string> nodeErr;  // id -> last error
    auto isNode = [](const std::string& id) { return id.rfind("node:", 0) == 0; };
    auto syncNodes = [&]() {
        const double t = nowSeconds();
        for (auto it = recs.begin(); it != recs.end();) {
            if (!isNode(it->first)) { ++it; continue; }
            auto w = nodeWant.find(it->first.substr(5));
            if (w == nodeWant.end() || w->second.dump() != nodeSig[it->first]) { closeRec(it->second, ""); nodeSig.erase(it->first); it = recs.erase(it); }
            else ++it;
        }
        for (auto& [id, m] : nodeWant) {
            const std::string rid = "node:" + id;
            if (recs.count(rid) || opening.count(rid)) continue;
            if (auto r = nodeRetry.find(rid); r != nodeRetry.end() && t < r->second) continue;
            Rec r; r.id = rid; r.t.key = rid; r.t.kind = "wall"; r.t.wallId = m.value("wall", std::string());
            r.t.rx = m.value("x", 0.f); r.t.ry = m.value("y", 0.f); r.t.rw = m.value("w", 1.f); r.t.rh = m.value("h", 1.f);
            r.w = UINT32(std::clamp(m.value("width", 1920), 160, 3840)) & ~1u;
            r.h = UINT32(std::clamp(m.value("height", 1080), 90, 2160)) & ~1u;
            r.fps = std::clamp(m.value("fps", 30), 5, 60);
            nodeSig[rid] = m.dump();
            auto op = std::make_shared<Opening>();
            op->rec = std::move(r);
            const int kbps = m.value("kbps", 12000), port = m.value("port", 0), lat = m.value("latency", 120);
            const std::string pass = m.value("pass", std::string());
            op->th = std::thread([op, kbps, port, lat, pass] {
                std::string e;
                op->wr = makeNodeStream(int(op->rec.w), int(op->rec.h), op->rec.fps, kbps, port, pass, lat, e);
                op->error = e; op->done = true;
            });
            opening.emplace(rid, op);
        }
    };
    auto nodesJson = [&]() {
        json a = json::array();
        for (auto& [id, m] : nodeWant) {
            const std::string rid = "node:" + id;
            auto r = recs.find(rid);
            a.push_back({{"id", id}, {"live", r != recs.end()}, {"frames", r != recs.end() ? r->second.wr->frames() : 0},
                         {"encoder", r != recs.end() ? r->second.wr->encoder() : ""}, {"skipped", r != recs.end() ? r->second.skipped : 0},
                         {"error", nodeErr.count(rid) ? nodeErr[rid] : ""}});
        }
        return a;
    };
    double lastNodeSync = 0;
    double lastStatus = 0, lastDevices = 0, fps = 0, fpsT = nowSeconds(), loopMax = 0;
    int frames = 0;
    std::vector<std::string> devices;
    static DeviceLook& deviceLook = *new DeviceLook();   // lives as long as the engine
    double tOrders = 0;   // how long the orders from the server took in this loop
    MSG msg;
    while (!g_quit) {
        while (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE)) {
            if (msg.message == WM_QUIT) g_quit = true;
            TranslateMessage(&msg); DispatchMessageW(&msg);
        }
        if (g_quit) break;

        const double ordersAt = nowSeconds();
        for (json& m : link.drain()) {
            std::string type = m.value("type", "");
            if (type == "scene") {
                Scene next = parseScene(m);
                // A new layout cross-fades from the old one; the old sources stop when the fade ends.
                if (next.transitionMs > 0 && next.layout != scene.layout && !scene.layout.empty()) g_r.beginFade(scene, next.transitionMs);
                else g_r.dropSourcesNotIn(next);
                scene = std::move(next);
                applyMode(scene);
                logLine("Layout: " + scene.layout + " (" + std::to_string(scene.windows.size()) + " windows)");
            } else if (type == "pointer") {          // 1.4: an operator's mouse pointer on the wall
                const std::string id = m.value("id", std::string());
                auto& ps = g_r.pointers;
                auto it = std::find_if(ps.begin(), ps.end(), [&](const Renderer::WallPointer& p) { return p.id == id; });
                if (m.value("hide", false)) { if (it != ps.end()) ps.erase(it); }
                else {
                    if (it == ps.end()) { ps.push_back({}); it = ps.end() - 1; it->id = id; }
                    it->wall = m.value("wall", std::string("main")); it->name = m.value("name", std::string());
                    it->x = float(m.value("x", 0.0)); it->y = float(m.value("y", 0.0));
                    it->color = hexColor(m.value("color", std::string("#3e63dd"))); it->at = nowSeconds();
                }
            } else if (type == "framing") {                // 1.7: auto framing of the room camera
                const std::string src = m.value("src", std::string());
                if (m.value("off", false) || !m.contains("crop")) g_r.framing.erase(src);
                else if (m["crop"].is_array() && m["crop"].size() == 4) {
                    auto& f = g_r.framing[src];
                    const bool fresh = f.at == 0;
                    for (int i = 0; i < 4; ++i) { f.target[i] = std::clamp(m["crop"][i].get<double>(), 0.0, 60.0); if (fresh) f.cur[i] = 0; }
                    if (fresh) f.at = nowSeconds();
                }
            } else if (type == "captions") {               // 1.6: live captions from the meeting-room AI
                auto& c = g_r.captions;
                c.lines.clear();
                if (!m.value("hide", false) && m.contains("lines") && m["lines"].is_array())
                    for (const json& l : m["lines"]) if (l.is_string() && c.lines.size() < 4) { std::string t = l.get<std::string>(); if (t.size() > 600) t.resize(600); c.lines.push_back(widen(t)); }
                c.wall = m.value("wall", std::string("main")); c.top = m.value("pos", std::string()) == "top";
                c.size = float(m.value("size", 5.0)) / 100.f; c.at = nowSeconds();
            } else if (type == "ink") {                    // 0.9: the whole drawing (page change, undo, clear, board)
                Ink ink;
                ink.board = m.value("board", false); ink.input = m.value("input", false);
                ink.bg = hexColor(m.value("bg", std::string("#ffffff")));
                if (m.contains("strokes") && m["strokes"].is_array()) for (const json& s : m["strokes"]) ink.strokes.push_back(parseStroke(s));
                g_r.ink = std::move(ink);
            } else if (type == "inkadd" && m.contains("stroke")) {
                g_r.ink.strokes.push_back(parseStroke(m["stroke"]));
            } else if (type == "inkpts") {                 // more points for a stroke being drawn (or a shape's new end)
                const std::string id = m.value("id", std::string());
                for (auto it = g_r.ink.strokes.rbegin(); it != g_r.ink.strokes.rend(); ++it)
                    if (it->id == id) {
                        InkStroke more = parseStroke(json{{"p", m.value("p", json::array())}});
                        if (m.value("replace", false)) it->pts = std::move(more.pts);
                        else it->pts.insert(it->pts.end(), more.pts.begin(), more.pts.end());
                        if (m.contains("text")) it->text = widen(m.value("text", std::string()));
                        break;
                    }
            } else if (type == "inkdel" && m.contains("ids")) {
                for (const json& id : m["ids"]) if (id.is_string()) {
                    const std::string s = id.get<std::string>();
                    g_r.ink.strokes.erase(std::remove_if(g_r.ink.strokes.begin(), g_r.ink.strokes.end(), [&](const InkStroke& k) { return k.id == s; }), g_r.ink.strokes.end());
                }
            } else if (type == "snapshot") {
                g_r.noInk = m.value("noink", false); g_r.png = m.value("png", false);
                json j = {{"type", "snapshot"}, {"wall", m.value("wall", std::string())}, {"noink", g_r.noInk}, {"png", g_r.png}};
                g_r.snapshotWall(scene, m.value("wall", std::string()), m.value("width", 960), [j, picsDone](std::vector<uint8_t> jpg) { picsDone->add(j, jpg); });
                g_r.noInk = false; g_r.png = false;
            } else if (type == "input" && m.contains("src")) {
                g_r.input(parseSourceDef(m["src"], scene.audioOut), m.value("events", json::array()));
            } else if (type == "srcsnap" && m.contains("src")) {
                json info; g_r.png = m.value("png", false);
                const std::string id = m.value("id", ""); const bool png = g_r.png;
                g_r.sourceSnapshot(scene, parseSourceDef(m["src"], scene.audioOut), m.value("width", 960), info, [id, png, picsDone](const json& i) {
                    json j = i; j["type"] = "srcsnap"; j["id"] = id; j["png"] = png;
                    return [j, picsDone](std::vector<uint8_t> jpg) { picsDone->add(j, jpg); };
                });
                g_r.png = false;
            } else if (type == "rec-start") {
                Rec r; r.id = m.value("id", std::string()); r.t.key = "rec:" + r.id;
                r.t.kind = m.value("kind", std::string("wall"));
                r.t.wallId = m.value("wall", std::string());
                if (m.contains("src") && m["src"].is_object()) r.t.src = parseSourceDef(m["src"], scene.audioOut);
                r.t.rx = m.value("x", 0.f); r.t.ry = m.value("y", 0.f); r.t.rw = m.value("w", 1.f); r.t.rh = m.value("h", 1.f);
                r.w = UINT32(std::clamp(m.value("width", 1920), 160, 7680)) & ~1u;
                r.h = UINT32(std::clamp(m.value("height", 1080), 90, 4320)) & ~1u;
                r.fps = std::clamp(m.value("fps", 25), 1, 60);
                std::string err;
                (void)err;
                if (auto have = recs.find(r.id); have != recs.end())   // the server restarted: this one is still running
                    link.send({{"type", "rec"}, {"id", r.id}, {"ok", true}, {"error", ""}, {"encoder", have->second.wr->encoder()}, {"sound", have->second.wr->sound()}});
                else if (!r.id.empty() && !opening.count(r.id)) {
                    // Opening a writer can take seconds (the first time each encoder is tried; opening the sound device),
                    // so it happens on its own thread and the wall keeps drawing; the main loop picks the result up.
                    auto op = std::make_shared<Opening>();
                    op->rec = std::move(r);
                    const std::wstring pat = widen(m.value("pattern", std::string()));
                    const int seg = m.value("seg", 600), kbps = m.value("kbps", 8000);
                    const bool snd = m.value("sound", false); const std::string dev = m.value("soundDevice", std::string());
                    op->th = std::thread([op, pat, seg, kbps, snd, dev] {
                        std::string e;
                        op->wr = makeVideoWriter(pat, int(op->rec.w), int(op->rec.h), op->rec.fps, seg, kbps, e, snd, dev);
                        op->error = e;
                        op->done = true;
                    });
                    opening.emplace(op->rec.id, op);
                }
            } else if (type == "nodes") {           // 1.5: the display nodes this controller streams to
                nodeWant.clear(); nodeRetry.clear();
                if (m.contains("list") && m["list"].is_array())
                    for (auto& n : m["list"]) if (n.is_object() && n.value("port", 0) > 0) nodeWant[n.value("id", std::string())] = n;
                syncNodes();
            } else if (type == "rec-export") {
                // 1.3 step 3: join (and cut) a recording into one MP4 on another thread; the answer comes back below.
                const std::string job = m.value("job", std::string());
                exportRecording(m.value("glob", std::string()), m.value("out", std::string()), m.value("start", 0.0), m.value("end", 0.0), m.value("sound", false),
                                [job, &exportsMu, &exportsDone](const json& r) { json x = r; x["type"] = "rec-exported"; x["job"] = job; std::lock_guard<std::mutex> g(exportsMu); exportsDone.push_back(x); });
            } else if (type == "rec-stop") {
                auto it = recs.find(m.value("id", std::string()));
                if (it != recs.end()) {
                    closeRec(it->second, it->second.error);
                    recs.erase(it);
                }
            } else if (type == "quit") {
                logLine("Quit requested by the control server");
                g_quit = true;
            }
        }

        double now = nowSeconds();
        tOrders = now - ordersAt;
        if (needHello.exchange(false)) {
            link.send({{"type", "hello"}, {"version", WALL_ENGINE_VERSION}, {"gpu", g_r.adapterName()}, {"gstreamer", gstStatus()},
                       {"adapters", adaptersJson()}, {"elements", gstElements()}, {"rdp", GetFileAttributesW(L"WallRdp.exe") != INVALID_FILE_ATTRIBUTES}});
            lastDevices = 0; devices.clear(); devices.push_back("\x01");  // force a fresh device list
        }
        if (link.connected() && now - lastDevices > 30) {
            lastDevices = now;
            deviceLook.want();
        }
        if (DeviceLook::Found f; link.connected() && deviceLook.take(f)) {
            auto d = f.video; auto& ain = f.in; auto& aout = f.out; auto& wins = f.wins;
            for (auto& t : wins) d.push_back("win:" + t);
            for (auto& x : ain) d.push_back("in:" + x.first);
            for (auto& x : aout) d.push_back("out:" + x.first);
            if (d != devices) {
                devices = d;
                json list = json::array(), ji = json::array(), jo = json::array();
                for (auto& n : f.video) list.push_back({{"name", n}});
                for (auto& x : ain) ji.push_back({{"id", x.first}, {"name", x.second}});
                for (auto& x : aout) jo.push_back({{"id", x.first}, {"name", x.second}});
                link.send({{"type", "devices"}, {"list", list}, {"audioIn", ji}, {"audioOut", jo}, {"windows", wins}});
            }
        }
        if (g_displayChanged) {   // monitors plugged in or out: rebuild the windows for the new arrangement
            g_displayChanged = false; g_builds = 0;
            if (g_mode == "span") { spanWindows(); g_resize = true; logLine("Displays changed"); }
        }
        {
            static double at = 0;
            if (g_mode == "span" && now - at >= 1.0) { at = now; if (keepCovered()) g_resize = true; }
        }
        if (g_resize) { g_resize = false; g_r.resize(); }
        g_r.pumpSnaps();
        { std::vector<json> ps; { std::lock_guard<std::mutex> g(picsDone->mu); ps.swap(picsDone->q); } for (auto& x : ps) link.send(x); }
        if (IsIconic(g_hwnd)) {   // a minimised preview: nothing to draw, but the console must know (it showed the last figures for ever)
            if (link.connected() && now - lastStatus >= 1.0) {
                lastStatus = now;
                link.send({{"type", "status"}, {"fps", 0}, {"mode", g_mode}, {"minimised", true}, {"gpu", g_r.adapterName()}, {"video", gstAvailable()}, {"web", webStatus()}, {"layout", scene.layout},
                           {"outputs", outputs()}, {"sources", g_r.sourceStates()}, {"surfaces", g_r.surfaces()}, {"recordings", recJson()}, {"closing", closingJson()}, {"nodes", nodesJson()}});
            }
            Sleep(50); continue;
        }
        if (!g_r.frame(scene, link.connected(), fps)) {
            logLine("Graphics device lost; restarting so the supervisor brings us back");
            break;
        }
        if (now - lastNodeSync >= 1.0) { lastNodeSync = now; syncNodes(); }
        for (auto it = recs.begin(); it != recs.end();) {
            Rec& r = it->second;
            if (now >= r.next) {
                r.next += 1.0 / r.fps;
                if (r.next < now) {   // fell behind: skip frames rather than pile up
                    r.skipped += uint64_t((now - r.next) * r.fps) + 1;
                    r.next = now + 1.0 / r.fps;
                }
                bool pushed = true;
                g_r.recordFrame(scene, r.t, r.w, r.h, [&](const uint8_t* px, UINT32 pitch) { pushed = r.wr->push(px, int(pitch)); });
                if (!pushed) {
                    r.error = r.wr->error();
                    if (isNode(r.id)) { nodeErr[r.id] = r.error; nodeRetry[r.id] = now + 10; nodeSig.erase(r.id); logLine("Display node stream failed: " + r.error); }
                    closeRec(r, r.error.empty() ? "The encoder stopped." : r.error);
                    it = recs.erase(it);
                    continue;
                }
            }
            ++it;
        }
        for (auto it = opening.begin(); it != opening.end();) {
            auto op = it->second;
            if (!op->done) { ++it; continue; }
            op->th.join();
            Rec r = std::move(op->rec);
            r.wr = std::move(op->wr);
            r.started = r.next = nowSeconds();
            if (isNode(r.id)) {
                const auto w = nodeWant.find(r.id.substr(5));
                if (!r.wr) { nodeErr[r.id] = op->error; nodeRetry[r.id] = nowSeconds() + 10; nodeSig.erase(r.id); logLine("Display node stream could not start: " + op->error); }
                else if (w == nodeWant.end() || w->second.dump() != nodeSig[r.id]) closeRec(r, "");   // changed or removed meanwhile
                else { nodeErr.erase(r.id); recs.emplace(r.id, std::move(r)); }
                it = opening.erase(it);
                continue;
            }
            link.send({{"type", "rec"}, {"id", r.id}, {"ok", r.wr != nullptr}, {"error", op->error}, {"encoder", r.wr ? r.wr->encoder() : ""}, {"sound", r.wr && r.wr->sound()}});
            if (r.wr) recs.emplace(r.id, std::move(r));
            it = opening.erase(it);
        }
        {
            std::vector<json> ex;
            { std::lock_guard<std::mutex> g(exportsMu); ex.swap(exportsDone); }
            for (auto& x : ex) link.send(x);
        }
        for (auto it = closing.begin(); it != closing.end();) {
            if (!it->done->load()) { ++it; continue; }
            it->th.join();
            if (!isNode(it->id)) link.send({{"type", "rec-end"}, {"id", it->id}, {"frames", it->wr->frames()}, {"error", it->error}});
            it = closing.erase(it);
        }
        // A loop that took over a second means the wall, input and pictures all waited: say so in the log.
        {
            static double lastLoop = 0;
            const double end = nowSeconds();
            static double told = -10; static int more = 0;
            if (lastLoop > 0 && end - lastLoop > 0.3) {   // 2 Jan 2027: from 0.3 s (was 1 s), with what took the time; at most one line in 10 s
                if (end - told > 10 || end - lastLoop > 1.0) { logLine("Slow engine loop: " + std::to_string(int((end - lastLoop) * 1000)) + " ms (orders from the console " + std::to_string(int(tOrders * 1000)) + " ms)" + (more ? ", and " + std::to_string(more) + " shorter ones before it" : "")); told = end; more = 0; }
                else ++more;
            }
            lastLoop = end;
        }
        ++frames;
        {   // 28 Dec 2026 (load test): the longest loop of the last second
            static double prevEnd = 0; const double t = nowSeconds();
            if (prevEnd > 0) loopMax = std::max(loopMax, t - prevEnd);
            prevEnd = t;
        }
        if (now - fpsT >= 1.0) { fps = frames / (now - fpsT); frames = 0; fpsT = now; }
        if (link.connected() && now - lastStatus >= 1.0) {
            lastStatus = now;
            char f[16]; snprintf(f, sizeof f, "%.1f", fps);
            link.send({{"type", "status"}, {"fps", std::atof(f)}, {"mode", g_mode}, {"gpu", g_r.adapterName()},
                       {"video", gstAvailable()}, {"web", webStatus()}, {"layout", scene.layout}, {"outputs", outputs()}, {"sources", g_r.sourceStates()},
                       {"surfaces", g_r.surfaces()}, {"recordings", recJson()}, {"closing", closingJson()}, {"nodes", nodesJson()}, {"perf", perfJson(now, loopMax)}});
            loopMax = 0;
        }
    }
    for (auto& [id, r] : recs) closeRec(r, "");   // close the last pieces so they play
    recs.clear();
    for (auto& c : closing) if (c.th.joinable()) c.th.join();
    for (auto& [id, op] : opening) if (op->th.joinable()) op->th.join();
    closing.clear();
    g_r.stopLoading();
    logLine("Wall Engine stopping");
    timeEndPeriod(1);
    DestroyWindow(g_hwnd);
    ReleaseMutex(single);
    return 0;
}
