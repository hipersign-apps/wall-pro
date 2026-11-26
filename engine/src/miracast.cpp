// Window capture with Windows.Graphics.Capture (WGC), and the Miracast source built on it.
//
// WGC reads a window's picture from the desktop compositor like PrintWindow, but it also gets video that apps
// draw straight to the GPU (media players, the Wireless Display app), at full frame rate. The window may be
// covered by the wall; it must not be minimised.
//
// Miracast: Windows can already be a Miracast receiver (the "Wireless Display" app, an optional Windows
// feature). Only packaged Store apps may play a Miracast stream themselves, so Wall Pro lets that app receive
// the phone and captures its window. The server starts the app (server/Miracast.cs); this source finds its
// window, keeps it restored and large, captures the app's content area (no title bar) and reports, from
// Windows' Miracast receiver status, whether a phone is connected and its name.
#include "engine.h"
#include <chrono>
#include <cwctype>

#ifdef _MSC_VER
#include <d3d11.h>
#include <dxgi.h>
#include <dwmapi.h>
#include <unknwn.h>   // before C++/WinRT: classic COM interfaces (IDXGIDevice, ID3D11Texture2D)
#include <algorithm>
#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Graphics.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <winrt/Windows.Media.Miracast.h>
#include <windows.graphics.capture.interop.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#pragma comment(lib, "windowsapp")
#pragma comment(lib, "dwmapi")

namespace {

namespace wgc = winrt::Windows::Graphics::Capture;
namespace wd3d = winrt::Windows::Graphics::DirectX::Direct3D11;
using winrt::Windows::Graphics::DirectX::DirectXPixelFormat;

// One window captured with WGC. All calls from one thread.
class WgcCapture {
public:
    ~WgcCapture() { stop(); }

    bool start(HWND hwnd, std::string& why) {
        stop();
        try {
            if (!wgc::GraphicsCaptureSession::IsSupported()) { why = "Windows graphics capture is not available on this PC"; return false; }
            UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
            HRESULT hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, nullptr, 0, D3D11_SDK_VERSION, dev_.put(), nullptr, ctx_.put());
            if (FAILED(hr)) hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, flags, nullptr, 0, D3D11_SDK_VERSION, dev_.put(), nullptr, ctx_.put());
            if (FAILED(hr)) { why = "No Direct3D device for window capture"; return false; }
            auto dxgi = dev_.as<IDXGIDevice>();
            winrt::com_ptr<::IInspectable> insp;
            winrt::check_hresult(CreateDirect3D11DeviceFromDXGIDevice(dxgi.get(), insp.put()));
            device_ = insp.as<wd3d::IDirect3DDevice>();
            auto interop = winrt::get_activation_factory<wgc::GraphicsCaptureItem, IGraphicsCaptureItemInterop>();
            wgc::GraphicsCaptureItem item{nullptr};
            winrt::check_hresult(interop->CreateForWindow(hwnd, winrt::guid_of<wgc::GraphicsCaptureItem>(), winrt::put_abi(item)));
            size_ = item.Size();
            pool_ = wgc::Direct3D11CaptureFramePool::CreateFreeThreaded(device_, DirectXPixelFormat::B8G8R8A8UIntNormalized, 2, size_);
            session_ = pool_.CreateCaptureSession(item);
            try { session_.IsCursorCaptureEnabled(false); } catch (...) {}
            try { session_.IsBorderRequired(false); } catch (...) {}   // Windows 11; the window is behind the wall anyway
            session_.StartCapture();
            hwnd_ = hwnd;
            return true;
        } catch (const winrt::hresult_error& e) {
            why = "Window capture failed: " + narrow(std::wstring(e.message().c_str()));
        } catch (...) {
            why = "Window capture failed";
        }
        stop();
        return false;
    }

    void stop() {
        try { if (session_) session_.Close(); } catch (...) {}
        try { if (pool_) pool_.Close(); } catch (...) {}
        session_ = nullptr; pool_ = nullptr; device_ = nullptr;
        staging_ = nullptr; ctx_ = nullptr; dev_ = nullptr;
        hwnd_ = nullptr; sw_ = sh_ = 0;
    }

    bool running() const { return session_ != nullptr; }

    // Newest picture, cropped to `crop` (in window-frame pixels; empty = whole frame). False if nothing new.
    bool grab(RECT crop, std::vector<uint8_t>& px, int& w, int& h) {
        if (!pool_) return false;
        wgc::Direct3D11CaptureFrame frame{nullptr};
        for (;;) {   // skip to the newest frame
            auto next = pool_.TryGetNextFrame();
            if (!next) break;
            frame = next;
        }
        if (!frame) return false;
        auto cs = frame.ContentSize();
        if (cs.Width != size_.Width || cs.Height != size_.Height) {
            size_ = cs;
            pool_.Recreate(device_, DirectXPixelFormat::B8G8R8A8UIntNormalized, 2, size_);
        }
        auto access = frame.Surface().as<::Windows::Graphics::DirectX::Direct3D11::IDirect3DDxgiInterfaceAccess>();
        winrt::com_ptr<ID3D11Texture2D> tex;
        if (FAILED(access->GetInterface(winrt::guid_of<ID3D11Texture2D>(), tex.put_void()))) return false;
        D3D11_TEXTURE2D_DESC td{}; tex->GetDesc(&td);
        LONG maxW = std::min<LONG>(LONG(td.Width), cs.Width), maxH = std::min<LONG>(LONG(td.Height), cs.Height);
        RECT r = crop;
        if (r.right <= r.left || r.bottom <= r.top) r = {0, 0, maxW, maxH};
        r.left = std::clamp<LONG>(r.left, 0, maxW); r.right = std::clamp<LONG>(r.right, 0, maxW);
        r.top = std::clamp<LONG>(r.top, 0, maxH); r.bottom = std::clamp<LONG>(r.bottom, 0, maxH);
        int cw = int(r.right - r.left) & ~1, ch = int(r.bottom - r.top) & ~1;
        if (cw < 16 || ch < 16) return false;
        if (!staging_ || cw != sw_ || ch != sh_) {
            D3D11_TEXTURE2D_DESC sd{};
            sd.Width = UINT(cw); sd.Height = UINT(ch); sd.MipLevels = 1; sd.ArraySize = 1; sd.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
            sd.SampleDesc.Count = 1; sd.Usage = D3D11_USAGE_STAGING; sd.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
            staging_ = nullptr;
            if (FAILED(dev_->CreateTexture2D(&sd, nullptr, staging_.put()))) return false;
            sw_ = cw; sh_ = ch;
        }
        D3D11_BOX box{UINT(r.left), UINT(r.top), 0, UINT(r.left + cw), UINT(r.top + ch), 1};
        ctx_->CopySubresourceRegion(staging_.get(), 0, 0, 0, 0, tex.get(), 0, &box);
        D3D11_MAPPED_SUBRESOURCE m{};
        if (FAILED(ctx_->Map(staging_.get(), 0, D3D11_MAP_READ, 0, &m))) return false;
        px.resize(size_t(cw) * ch * 4);
        for (int y = 0; y < ch; ++y) memcpy(px.data() + size_t(y) * cw * 4, static_cast<const uint8_t*>(m.pData) + size_t(y) * m.RowPitch, size_t(cw) * 4);
        ctx_->Unmap(staging_.get(), 0);
        w = cw; h = ch;
        return true;
    }

private:
    winrt::com_ptr<ID3D11Device> dev_;
    winrt::com_ptr<ID3D11DeviceContext> ctx_;
    winrt::com_ptr<ID3D11Texture2D> staging_;
    wd3d::IDirect3DDevice device_{nullptr};
    wgc::Direct3D11CaptureFramePool pool_{nullptr};
    wgc::GraphicsCaptureSession session_{nullptr};
    winrt::Windows::Graphics::SizeInt32 size_{};
    HWND hwnd_ = nullptr;
    int sw_ = 0, sh_ = 0;
};

// Where the window's own content sits inside the captured picture. WGC captures the visible frame
// (DWM extended frame bounds); `inner` is the part to keep (client area, or a Store app's content window).
RECT cropFor(HWND frameWnd, HWND inner) {
    RECT fb{};
    if (FAILED(DwmGetWindowAttribute(frameWnd, DWMWA_EXTENDED_FRAME_BOUNDS, &fb, sizeof fb))) GetWindowRect(frameWnd, &fb);
    RECT ir{};
    if (inner && inner != frameWnd) GetWindowRect(inner, &ir);
    else {
        RECT cr{}; GetClientRect(frameWnd, &cr);
        POINT p{0, 0}; ClientToScreen(frameWnd, &p);
        ir = {p.x, p.y, p.x + cr.right, p.y + cr.bottom};
    }
    return {ir.left - fb.left, ir.top - fb.top, ir.right - fb.left, ir.bottom - fb.top};
}

std::wstring lower(std::wstring s) { for (auto& c : s) c = wchar_t(towlower(c)); return s; }

// The Wireless Display app: a Store app hosted in an "ApplicationFrameWindow" whose title is the app's name
// (localised; the server passes the name Windows shows in the Start menu, then "Wireless Display" and "Connect").
HWND findStoreAppWindow(const std::vector<std::wstring>& titles, HWND& content) {
    struct Ctx { const std::vector<std::wstring>* titles; HWND found = nullptr; } c{&titles};
    EnumWindows([](HWND h, LPARAM lp) -> BOOL {
        auto* c = reinterpret_cast<Ctx*>(lp);
        wchar_t cls[64]; GetClassNameW(h, cls, 64);
        if (wcscmp(cls, L"ApplicationFrameWindow") != 0) return TRUE;
        wchar_t t[256]; int n = GetWindowTextW(h, t, 256);
        if (n <= 0) return TRUE;
        std::wstring title = lower(std::wstring(t, size_t(n)));
        for (auto& want : *c->titles) if (!want.empty() && title == want) { c->found = h; return FALSE; }
        return TRUE;
    }, reinterpret_cast<LPARAM>(&c));
    content = c.found ? FindWindowExW(c.found, nullptr, L"Windows.UI.Core.CoreWindow", nullptr) : nullptr;
    return c.found;
}

class MiracastSource : public LiveSource {
public:
    explicit MiracastSource(SourceDef d) : def_(std::move(d)) { th_ = std::thread([this] { run(); }); }
    ~MiracastSource() override { stop_ = true; if (th_.joinable()) th_.join(); }
    bool latest(Frame& out, uint64_t have) override { return fs_.get(out, have); }
    std::string state() const override { return fs_.state(); }
    std::string detail() const override { return fs_.detail(); }

private:
    void run() {
        try { winrt::init_apartment(winrt::apartment_type::multi_threaded); } catch (...) {}
        std::vector<std::wstring> titles;
        {
            std::wstring all = widen(def_.uri);   // "Name|Other name"
            size_t s = 0;
            while (s <= all.size()) { size_t e = all.find(L'|', s); if (e == std::wstring::npos) e = all.size(); titles.push_back(lower(all.substr(s, e - s))); s = e + 1; }
            titles.push_back(L"wireless display"); titles.push_back(L"connect");
        }
        winrt::Windows::Media::Miracast::MiracastReceiver receiver{nullptr};
        try { receiver = winrt::Windows::Media::Miracast::MiracastReceiver(); } catch (...) {}
        WgcCapture cap;
        HWND frameWnd = nullptr, content = nullptr;
        double nextFind = 0, nextStatus = 0, lastChange = 0, wgcFailedAt = -100;
        std::string rxState = "nosignal", rxDetail = "Waiting for the Wireless Display app";
        bool statusKnown = false;
        std::vector<uint8_t> px, prev;
        while (!stop_) {
            auto t0 = std::chrono::steady_clock::now();
            const double now = nowSeconds();
            if (!frameWnd || !IsWindow(frameWnd)) {
                cap.stop(); frameWnd = nullptr;
                if (now >= nextFind) {
                    nextFind = now + 2;
                    frameWnd = findStoreAppWindow(titles, content);
                    if (frameWnd) {
                        // Restored and as large as its screen, so the phone's picture is captured sharp.
                        if (IsIconic(frameWnd)) ShowWindow(frameWnd, SW_RESTORE);
                        ShowWindow(frameWnd, SW_SHOWMAXIMIZED);
                        std::string why;
                        if (now - wgcFailedAt > 30 && !cap.start(frameWnd, why)) { wgcFailedAt = now; logLine(def_.name + ": " + why + " (using PrintWindow)"); }
                    }
                }
            }
            if (frameWnd && IsIconic(frameWnd)) ShowWindow(frameWnd, SW_RESTORE);
            if (frameWnd && !content) content = FindWindowExW(frameWnd, nullptr, L"Windows.UI.Core.CoreWindow", nullptr);

            // Picture: WGC, or PrintWindow when WGC is not available.
            int w = 0, h = 0; bool got = false;
            if (frameWnd) {
                if (cap.running()) got = cap.grab(cropFor(frameWnd, content), px, w, h);
                else got = printWindow(frameWnd, content, px, w, h);
            }
            if (got) {
                fs_.put(px.data(), w, h, w * 4);
                if (prev.size() != px.size() || changed(prev, px)) lastChange = now;
                prev.swap(px);
            }

            // Is a phone connected? Windows' Miracast receiver says so (and who); if that is not available,
            // a picture that keeps changing means someone is projecting (the waiting screen is still).
            if (now >= nextStatus) {
                nextStatus = now + 1;
                statusKnown = receiverStatus(receiver, rxState, rxDetail);
            }
            if (!frameWnd) fs_.set("nosignal", rxState == "unsupported" ? rxDetail : "Waiting for the Wireless Display app");
            else if (statusKnown) fs_.set(rxState, rxDetail);
            else fs_.set(now - lastChange < 5 ? "playing" : "nosignal", now - lastChange < 5 ? "Projecting (Miracast)" : "Waiting for a phone or laptop (Miracast)");

            auto spent = std::chrono::steady_clock::now() - t0;   // about 30 pictures a second
            if (spent < std::chrono::milliseconds(33)) std::this_thread::sleep_for(std::chrono::milliseconds(33) - spent);
        }
        cap.stop();
    }

    static bool changed(const std::vector<uint8_t>& a, const std::vector<uint8_t>& b) {
        for (size_t i = 0; i < a.size(); i += 4 * 997) if (a[i] != b[i] || a[i + 1] != b[i + 1]) return true;
        return false;
    }

    // Fills state/detail from Windows' Miracast receiver. False if Windows cannot say.
    static bool receiverStatus(winrt::Windows::Media::Miracast::MiracastReceiver& rx, std::string& state, std::string& detail) {
        using namespace winrt::Windows::Media::Miracast;
        if (!rx) return false;
        try {
            auto st = rx.GetStatus();
            if (st.WiFiStatus() == MiracastReceiverWiFiStatus::MiracastNotSupported) {
                state = "unsupported"; detail = "This PC cannot receive Miracast: its Wi-Fi does not support Wi-Fi Direct (add a Wi-Fi card)"; return true;
            }
            std::string who;
            winrt::Windows::Foundation::DateTime latest{};
            for (auto const& t : st.KnownTransmitters()) {
                if (t.LastConnectionTime() >= latest) { latest = t.LastConnectionTime(); who = narrow(std::wstring(t.Name().c_str())); }
            }
            switch (st.ListeningStatus()) {
                case MiracastReceiverListeningStatus::Connected: state = "playing"; detail = "Connected: " + (who.empty() ? std::string("Miracast device") : who); return true;
                case MiracastReceiverListeningStatus::ConnectionPending: state = "playing"; detail = "Connecting: " + (who.empty() ? std::string("Miracast device") : who); return true;
                case MiracastReceiverListeningStatus::Listening: state = "nosignal"; detail = "Waiting for a phone or laptop (Miracast)"; return true;
                case MiracastReceiverListeningStatus::DisabledByPolicy: state = "unsupported"; detail = "Projecting to this PC is switched off by a Windows policy"; return true;
                case MiracastReceiverListeningStatus::TemporarilyDisabled: state = "nosignal"; detail = "Miracast is paused by Windows (Wi-Fi busy or off)"; return true;
                default: return false;   // NotListening: the app may still be starting; use the picture
            }
        } catch (...) { return false; }
    }

    static bool printWindow(HWND frameWnd, HWND content, std::vector<uint8_t>& px, int& w, int& h) {
        RECT fr{}; GetWindowRect(frameWnd, &fr);
        int fw = int(fr.right - fr.left), fh = int(fr.bottom - fr.top);
        if (fw < 16 || fh < 16) return false;
        HDC mem = CreateCompatibleDC(nullptr);
        BITMAPINFO bi{}; bi.bmiHeader.biSize = sizeof bi.bmiHeader; bi.bmiHeader.biWidth = fw; bi.bmiHeader.biHeight = -fh;
        bi.bmiHeader.biPlanes = 1; bi.bmiHeader.biBitCount = 32; bi.bmiHeader.biCompression = BI_RGB;
        void* bits = nullptr;
        HBITMAP dib = CreateDIBSection(mem, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
        bool ok = false;
        if (dib) {
            HGDIOBJ old = SelectObject(mem, dib);
            if (PrintWindow(frameWnd, mem, 0x00000002 /* PW_RENDERFULLCONTENT */)) {
                GdiFlush();
                RECT c{0, 0, fw, fh};
                if (content) { RECT ir{}; GetWindowRect(content, &ir); c = {ir.left - fr.left, ir.top - fr.top, ir.right - fr.left, ir.bottom - fr.top}; }
                c.left = std::clamp<LONG>(c.left, 0, fw); c.right = std::clamp<LONG>(c.right, 0, fw);
                c.top = std::clamp<LONG>(c.top, 0, fh); c.bottom = std::clamp<LONG>(c.bottom, 0, fh);
                w = int(c.right - c.left) & ~1; h = int(c.bottom - c.top) & ~1;
                if (w >= 16 && h >= 16) {
                    px.resize(size_t(w) * h * 4);
                    for (int y = 0; y < h; ++y) memcpy(px.data() + size_t(y) * w * 4, static_cast<uint8_t*>(bits) + (size_t(c.top + y) * fw + c.left) * 4, size_t(w) * 4);
                    ok = true;
                }
            }
            SelectObject(mem, old);
            DeleteObject(dib);
        }
        DeleteDC(mem);
        return ok;
    }

    SourceDef def_;
    std::thread th_;
    std::atomic<bool> stop_{false};
    FrameStore fs_;
};

// "This PC" window by title captured with WGC (address "wgc:<title>"): full frame rate, includes video that
// PrintWindow misses. Falls back to the PrintWindow source when WGC cannot start.
class WgcWindowSource : public LiveSource {
public:
    explicit WgcWindowSource(SourceDef d) : def_(std::move(d)) { th_ = std::thread([this] { run(); }); }
    ~WgcWindowSource() override { stop_ = true; if (th_.joinable()) th_.join(); }
    bool latest(Frame& out, uint64_t have) override { return fs_.get(out, have); }
    std::string state() const override { return fs_.state(); }
    std::string detail() const override { return fs_.detail(); }

private:
    void run() {
        try { winrt::init_apartment(winrt::apartment_type::multi_threaded); } catch (...) {}
        const std::string title = def_.uri.size() > 4 ? def_.uri.substr(4) : std::string();
        WgcCapture cap;
        HWND hwnd = nullptr;
        double nextFind = 0;
        std::vector<uint8_t> px;
        fs_.set("connecting", "Looking for the window");
        while (!stop_) {
            const double now = nowSeconds();
            if (!hwnd || !IsWindow(hwnd)) {
                cap.stop(); hwnd = nullptr;
                if (now >= nextFind) {
                    nextFind = now + 2;
                    hwnd = findWindowByTitle(title);
                    if (!hwnd) fs_.set("nosignal", "No open window with \"" + title + "\" in its title");
                    else { std::string why; if (!cap.start(hwnd, why)) { fs_.set("error", why); hwnd = nullptr; nextFind = now + 10; } }
                }
                if (!hwnd) { std::this_thread::sleep_for(std::chrono::milliseconds(200)); continue; }
            }
            if (IsIconic(hwnd)) { fs_.set("nosignal", "The window is minimised"); std::this_thread::sleep_for(std::chrono::milliseconds(300)); continue; }
            int w = 0, h = 0;
            if (cap.grab(cropFor(hwnd, nullptr), px, w, h)) {
                fs_.put(px.data(), w, h, w * 4);
                fs_.set("playing", "Window capture (WGC) \xC2\xB7 " + std::to_string(w) + "\xC3\x97" + std::to_string(h));
            }
            std::this_thread::sleep_for(std::chrono::milliseconds(16));
        }
        cap.stop();
    }

    SourceDef def_;
    std::thread th_;
    std::atomic<bool> stop_{false};
    FrameStore fs_;
};

}  // namespace

std::unique_ptr<LiveSource> makeMiracastSource(const SourceDef& d) { return std::make_unique<MiracastSource>(d); }
std::unique_ptr<LiveSource> makeWgcWindowSource(const SourceDef& d) { return std::make_unique<WgcWindowSource>(d); }

#else   // MinGW test builds: no C++/WinRT

std::unique_ptr<LiveSource> makeMiracastSource(const SourceDef&) { return makeUnsupported("Miracast needs the Windows (MSVC) build of the engine"); }
std::unique_ptr<LiveSource> makeWgcWindowSource(const SourceDef& d) { return makeWindowGrabSource(d); }

#endif
