// "This PC" application windows (Teams, Zoom, PowerPoint…), captured with PrintWindow(PW_RENDERFULLCONTENT).
// It reads the window's own content from the desktop compositor, so it keeps working while the wall covers the
// window, and it needs no graphics capture support (works on any Windows 10/11 or Server). Minimised windows
// have no content to read.
#include "engine.h"
#include <chrono>
#include <cwctype>

#ifndef PW_RENDERFULLCONTENT
#define PW_RENDERFULLCONTENT 0x00000002
#endif

HWND findWindowByTitle(const std::string& part) {
    struct Ctx { std::wstring want; HWND found = nullptr; } c;
    c.want = widen(part);
    for (auto& ch : c.want) ch = wchar_t(towlower(ch));
    if (c.want.empty()) return nullptr;
    EnumWindows([](HWND h, LPARAM lp) -> BOOL {
        auto* c = reinterpret_cast<Ctx*>(lp);
        if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER)) return TRUE;
        wchar_t cls[64]; GetClassNameW(h, cls, 64);
        if (wcsncmp(cls, L"HipersignWall", 13) == 0) return TRUE;  // never capture the wall itself
        wchar_t t[512]; int n = GetWindowTextW(h, t, 512);
        if (n <= 0) return TRUE;
        std::wstring title(t, size_t(n));
        for (auto& ch : title) ch = wchar_t(towlower(ch));
        if (title.find(c->want) != std::wstring::npos) { c->found = h; return FALSE; }
        return TRUE;
    }, reinterpret_cast<LPARAM>(&c));
    return c.found;
}

namespace {

class WindowGrabSource : public LiveSource {
public:
    explicit WindowGrabSource(SourceDef d) : def_(std::move(d)) { th_ = std::thread([this] { run(); }); }
    ~WindowGrabSource() override { stop_ = true; if (th_.joinable()) th_.join(); }
    bool latest(Frame& out, uint64_t have) override { return fs_.get(out, have); }
    std::string state() const override { return fs_.state(); }
    std::string detail() const override { return fs_.detail(); }

private:
    void run() {
        const std::string title = def_.uri.size() > 7 ? def_.uri.substr(7) : std::string();
        fs_.set("connecting", "Looking for the window");
        HWND hwnd = nullptr;
        HDC mem = CreateCompatibleDC(nullptr);
        HBITMAP dib = nullptr; void* bits = nullptr; int bw = 0, bh = 0;
        double nextFind = 0;
        std::vector<uint8_t> px;
        while (!stop_) {
            auto t0 = std::chrono::steady_clock::now();
            const double now = nowSeconds();
            if (!hwnd || !IsWindow(hwnd)) {
                if (now >= nextFind) {
                    hwnd = findWindowByTitle(title);
                    nextFind = now + 2;
                    if (!hwnd) fs_.set("nosignal", "No open window with \"" + title + "\" in its title");
                }
                if (!hwnd) { std::this_thread::sleep_for(std::chrono::milliseconds(200)); continue; }
            }
            if (IsIconic(hwnd)) { fs_.set("nosignal", "The window is minimised"); std::this_thread::sleep_for(std::chrono::milliseconds(300)); continue; }
            RECT rc{}; GetClientRect(hwnd, &rc);
            const int w = std::max(0, int(rc.right - rc.left)) & ~1, h = std::max(0, int(rc.bottom - rc.top)) & ~1;
            if (w < 16 || h < 16 || w > 7680 || h > 4320) { std::this_thread::sleep_for(std::chrono::milliseconds(300)); continue; }
            if (w != bw || h != bh) {
                if (dib) DeleteObject(dib);
                BITMAPINFO bi{}; bi.bmiHeader.biSize = sizeof bi.bmiHeader; bi.bmiHeader.biWidth = w; bi.bmiHeader.biHeight = -h;  // top-down
                bi.bmiHeader.biPlanes = 1; bi.bmiHeader.biBitCount = 32; bi.bmiHeader.biCompression = BI_RGB;
                dib = CreateDIBSection(mem, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
                if (!dib) { fs_.set("error", "Out of memory for the window picture"); std::this_thread::sleep_for(std::chrono::seconds(1)); continue; }
                SelectObject(mem, dib); bw = w; bh = h;
            }
            if (PrintWindow(hwnd, mem, PW_CLIENTONLY | PW_RENDERFULLCONTENT)) {
                GdiFlush();
                fs_.put(static_cast<const uint8_t*>(bits), w, h, w * 4);
                wchar_t t[256]; int n = GetWindowTextW(hwnd, t, 256);
                fs_.set("playing", (n > 0 ? narrow(std::wstring(t, size_t(n))).substr(0, 60) + " \xC2\xB7 " : std::string()) + std::to_string(w) + "\xC3\x97" + std::to_string(h));
            } else {
                hwnd = nullptr;  // the window went away; look for it again
            }
            // About 15 pictures a second: plenty for meetings and slides, light on the CPU.
            auto spent = std::chrono::steady_clock::now() - t0;
            if (spent < std::chrono::milliseconds(66)) std::this_thread::sleep_for(std::chrono::milliseconds(66) - spent);
        }
        if (dib) DeleteObject(dib);
        DeleteDC(mem);
    }

    SourceDef def_;
    std::thread th_;
    std::atomic<bool> stop_{false};
    FrameStore fs_;
};

}  // namespace

std::unique_ptr<LiveSource> makeWindowGrabSource(const SourceDef& d) { return std::make_unique<WindowGrabSource>(d); }
