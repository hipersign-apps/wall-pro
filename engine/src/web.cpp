// Web page sources through Microsoft Edge WebView2 (part of Windows 10/11).
// Each page runs in its own WebView2 inside a hidden off-screen window on one shared "web" thread.
// Frames come from the DevTools screencast (a JPEG each time the page repaints); if a page sends none,
// a still picture is taken once a second instead. The page renders at the source resolution and is
// then scaled into its wall window like any other source.
#include "engine.h"
#include <objidl.h>
#include "../third_party/webview2/WebView2.h"
#include <chrono>
#include <condition_variable>
#include <string_view>

// ---------- JPEG decode (shared with the RDP and web sources) ----------
bool decodeJpeg(const uint8_t* data, size_t n, std::vector<uint8_t>& bgra, int& w, int& h) {
    static thread_local Com<IWICImagingFactory> wic;
    if (!wic && FAILED(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, __uuidof(IWICImagingFactory), reinterpret_cast<void**>(wic.put())))) return false;
    Com<IWICStream> st; Com<IWICBitmapDecoder> dec; Com<IWICBitmapFrameDecode> fr; Com<IWICFormatConverter> conv;
    if (FAILED(wic->CreateStream(st.put())) || FAILED(st->InitializeFromMemory(const_cast<BYTE*>(data), DWORD(n))) ||
        FAILED(wic->CreateDecoderFromStream(st.get(), nullptr, WICDecodeMetadataCacheOnDemand, dec.put())) ||
        FAILED(dec->GetFrame(0, fr.put())) || FAILED(wic->CreateFormatConverter(conv.put())) ||
        FAILED(conv->Initialize(fr.get(), GUID_WICPixelFormat32bppBGRA, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom))) return false;
    UINT uw = 0, uh = 0; conv->GetSize(&uw, &uh);
    if (!uw || !uh) return false;
    bgra.resize(size_t(uw) * uh * 4);
    if (FAILED(conv->CopyPixels(nullptr, uw * 4, UINT(bgra.size()), bgra.data()))) return false;
    w = int(uw); h = int(uh);
    return true;
}

namespace {

std::vector<uint8_t> unbase64(const std::string& s) {
    static int8_t T[256]; static bool init = false;
    if (!init) { memset(T, -1, sizeof T); const char* a = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"; for (int i = 0; i < 64; ++i) T[uint8_t(a[i])] = int8_t(i); init = true; }
    std::vector<uint8_t> out; out.reserve(s.size() * 3 / 4);
    uint32_t acc = 0; int bits = 0;
    for (unsigned char c : s) {
        if (T[c] < 0) continue;
        acc = acc << 6 | uint32_t(T[c]); bits += 6;
        if (bits >= 8) { bits -= 8; out.push_back(uint8_t(acc >> bits)); }
    }
    return out;
}

// A COM callback object for one WebView2 handler interface, wrapping a std::function.
template <class I, class Sig> class Cb;
template <class I, class... A> class Cb<I, HRESULT(A...)> : public I {
public:
    Cb(const IID& iid, std::function<HRESULT(A...)> f) : iid_(iid), fn_(std::move(f)) {}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (IsEqualIID(riid, iid_) || IsEqualIID(riid, IID_IUnknown)) { *ppv = static_cast<I*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++ref_; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG r = --ref_; if (!r) delete this; return r; }
    HRESULT STDMETHODCALLTYPE Invoke(A... a) override { return fn_(a...); }
private:
    virtual ~Cb() = default;
    const IID& iid_;
    std::function<HRESULT(A...)> fn_;
    std::atomic<ULONG> ref_{1};
};
template <class I, class Sig, class F> I* cb(const IID& iid, F f) { return new Cb<I, Sig>(iid, std::function<Sig>(std::move(f))); }

using CreateEnvFn = HRESULT(STDAPICALLTYPE*)(PCWSTR, PCWSTR, ICoreWebView2EnvironmentOptions*, ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler*);

// Shared between the render thread (reads frames, sets mute) and the web thread (owns WebView2).
struct WebState {
    SourceDef def;
    FrameStore fs;
    std::atomic<bool> gone{false}, mute{true};
    std::atomic<int> vol{100};              // 1.4: wall volume x window level, applied to the page's players
    std::mutex fitMu; std::string fit, appliedFit;   // 1.4: picture shape of the window showing this page
    // Screencast frames are decoded on their own thread so the web thread (shared by every page) stays free for
    // mouse and keyboard; only the newest frame waits, older ones are dropped.
    std::mutex decMu;
    std::condition_variable decCv;
    std::string decData, decInfo;   // newest frame (base64 JPEG) and the status text to show with it
    bool decHave = false, decStop = false;
    std::thread decTh;
    // Flow control: the browser sends the next screencast frame only after the last one is acknowledged. Acknowledging at
    // once let a busy page (a 60 fps video) fill the DevTools channel with pictures, and mouse and keyboard calls waited
    // behind them for seconds. Now a frame is acknowledged once it is decoded, and at most kMaxFps times a second.
    static constexpr double kMaxFps = 30;
    std::atomic<long long> ackSession{-1};   // frame waiting for its acknowledgement
    std::atomic<bool> decBusy{false};
    double ackWaitSince = 0, lastAck = 0;    // web thread
    int framesMin = 0; double framesT = 0;   // web thread: frames in the current minute, for the log
    void startDecoder() {
        decTh = std::thread([this] {
            CoInitializeEx(nullptr, COINIT_MULTITHREADED);
            std::vector<uint8_t> px;
            while (true) {
                std::string data, info;
                {
                    std::unique_lock<std::mutex> g(decMu);
                    decCv.wait(g, [this] { return decHave || decStop; });
                    if (decStop) break;
                    data.swap(decData); info.swap(decInfo); decHave = false;
                }
                auto bytes = unbase64(data);
                int w = 0, h = 0;
                if (decodeJpeg(bytes.data(), bytes.size(), px, w, h)) { fs.put(px.data(), w, h, w * 4); fs.set("playing", info); }
                decBusy = false;
                if (onDecoded) onDecoded();   // the web thread may acknowledge the next frame now
            }
            CoUninitialize();
        });
    }
    std::function<void()> onDecoded;
    ~WebState() { stopDecoder(); }
    void stopDecoder() {
        { std::lock_guard<std::mutex> g(decMu); decStop = true; }
        decCv.notify_all();
        if (decTh.joinable()) decTh.join();
    }
    // web thread only
    HWND hwnd = nullptr;
    ICoreWebView2Controller* ctl = nullptr;
    ICoreWebView2* wv = nullptr;
    bool created = false, screencast = false, capturing = false, applied = false, appliedMute = true;
    int appliedVol = -1;
    // Soft KVM: DevTools calls queued by the render thread, sent on the web thread.
    std::mutex inMu;
    std::vector<std::pair<std::wstring, std::wstring>> cdp;
    double navAt = 0, lastReload = 0, lastShot = 0, logMin = 0;
    int logN = 0;
    // 1.1 page controls from the console: refresh, home, back, zoom, scroll, open another address.
    std::vector<json> acts;                 // under inMu
    std::atomic<int> zoom{100};             // current zoom in %, read by the mouse mapping
    bool reloadPaused = false, toHome = true;
    int homeZoom = 100;
    std::string title, url, home;           // web thread only; home = where the saved address really lands
    // Cut text to at most n bytes without splitting a UTF-8 character.
    static std::string cut(const std::string& t, size_t n) {
        if (t.size() <= n) return t;
        while (n > 0 && (static_cast<unsigned char>(t[n]) & 0xC0) == 0x80) --n;
        return t.substr(0, n) + "\xE2\x80\xA6";
    }
    std::string info(int w, int h) const {
        std::string s = std::to_string(w) + "\xC3\x97" + std::to_string(h);
        if (!title.empty()) s += " \xC2\xB7 " + cut(title, 80);
        if (!url.empty() && !home.empty() && url != home) s += " \xC2\xB7 away from home: " + cut(url, 120);
        if (zoom != homeZoom) s += " \xC2\xB7 zoom " + std::to_string(int(zoom)) + "%";
        if (reloadPaused && def.reload > 0) s += " \xC2\xB7 auto-refresh paused";
        return s;
    }
};

class WebHost {
public:
    static WebHost& get() { static WebHost h; return h; }
    void add(const std::shared_ptr<WebState>& s) {
        std::lock_guard<std::mutex> g(mu_);
        incoming_.push_back(s);
        if (!th_.joinable()) th_ = std::thread([this] { run(); });
    }
    std::string status() { std::lock_guard<std::mutex> g(mu_); return status_; }

private:
    void setStatus(const std::string& s) { std::lock_guard<std::mutex> g(mu_); status_ = s; }

    void run() {
        CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        WNDCLASSEXW wc{}; wc.cbSize = sizeof wc; wc.lpfnWndProc = DefWindowProcW; wc.hInstance = GetModuleHandleW(nullptr); wc.lpszClassName = L"HipersignWallWeb";
        RegisterClassExW(&wc);
        // Keep pages painting although their windows are off screen.
        SetEnvironmentVariableW(L"WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
            L"--disable-features=CalculateNativeWinOcclusion,WebRtcHideLocalIpsWithMdns --disable-backgrounding-occluded-windows --disable-renderer-backgrounding "
            L"--disable-background-timer-throttling --autoplay-policy=no-user-gesture-required");
        // (WebRtcHideLocalIpsWithMdns off: wireless shares see this PC's real address, not a hidden .local name.)
        startEnvironment();
        while (true) {
            MsgWaitForMultipleObjects(1, &wake_, FALSE, pendingAck_ ? 5 : 50, QS_ALLINPUT);
            pendingAck_ = false;
            MSG m;
            while (PeekMessageW(&m, nullptr, 0, 0, PM_REMOVE)) { TranslateMessage(&m); DispatchMessageW(&m); }
            tick();
        }
    }

    void startEnvironment() {
        wchar_t path[MAX_PATH]; GetModuleFileNameW(nullptr, path, MAX_PATH);
        std::wstring dir(path); dir = dir.substr(0, dir.find_last_of(L'\\'));
        HMODULE loader = LoadLibraryW((dir + L"\\WebView2Loader.dll").c_str());
        if (!loader) loader = LoadLibraryW(L"WebView2Loader.dll");
        auto create = loader ? reinterpret_cast<CreateEnvFn>(GetProcAddress(loader, "CreateCoreWebView2EnvironmentWithOptions")) : nullptr;
        if (!create) { failed_ = true; setStatus("WebView2Loader.dll is missing next to WallEngine.exe"); return; }
        wchar_t pd[MAX_PATH]; GetEnvironmentVariableW(L"ProgramData", pd, MAX_PATH);
        std::wstring data = std::wstring(pd) + L"\\Hipersign\\WallPro\\webview";
        HRESULT hr = create(nullptr, data.c_str(), nullptr,
            cb<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler, HRESULT(HRESULT, ICoreWebView2Environment*)>(
                IID_ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler, [this](HRESULT r, ICoreWebView2Environment* env) -> HRESULT {
                    if (FAILED(r) || !env) { failed_ = true; setStatus("WebView2 could not start (0x" + hex(r) + ")"); return S_OK; }
                    env->AddRef(); env_ = env; setStatus("WebView2 ready");
                    return S_OK;
                }));
        if (FAILED(hr)) {
            failed_ = true;
            setStatus(hr == HRESULT_FROM_WIN32(ERROR_FILE_NOT_FOUND) ? "The Microsoft Edge WebView2 runtime is not installed" : "WebView2 could not start (0x" + hex(hr) + ")");
        }
    }

    static bool logBudget(WebState& s) {
        const double t = now();
        if (t - s.logMin > 60) { s.logMin = t; s.logN = 0; }
        return ++s.logN <= 40;
    }
    static std::string hex(HRESULT h) { char b[16]; snprintf(b, sizeof b, "%08lx", static_cast<unsigned long>(h)); return b; }
    static double now() { return nowSeconds(); }

    void tick() {
        {
            std::lock_guard<std::mutex> g(mu_);
            for (auto& s : incoming_) all_.push_back(s);
            incoming_.clear();
        }
        for (auto it = all_.begin(); it != all_.end();) {
            auto& s = *it;
            if (s->gone) { destroy(*s); it = all_.erase(it); continue; }
            if (failed_) { s->fs.set("unsupported", status()); ++it; continue; }
            if (env_ && !s->created) create(s);
            if (s->wv) service(s);
            ++it;
        }
    }

    void create(const std::shared_ptr<WebState>& s) {
        s->created = true;
        s->onDecoded = [this] { wake(); };
        s->startDecoder();
        int w = std::max(320, s->def.width), h = std::max(180, s->def.height);
        int x = GetSystemMetrics(SM_XVIRTUALSCREEN) + GetSystemMetrics(SM_CXVIRTUALSCREEN) + 200;
        s->hwnd = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, L"HipersignWallWeb", L"", WS_POPUP, x, 0, w, h, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
        ShowWindow(s->hwnd, SW_SHOWNOACTIVATE);
        s->fs.set("connecting", "Starting the browser");
        std::shared_ptr<WebState> keep = s;
        env_->CreateCoreWebView2Controller(s->hwnd,
            cb<ICoreWebView2CreateCoreWebView2ControllerCompletedHandler, HRESULT(HRESULT, ICoreWebView2Controller*)>(
                IID_ICoreWebView2CreateCoreWebView2ControllerCompletedHandler, [this, keep, w, h](HRESULT r, ICoreWebView2Controller* ctl) -> HRESULT {
                    if (FAILED(r) || !ctl) { keep->fs.set("error", "Browser failed to start (0x" + hex(r) + ")"); return S_OK; }
                    ctl->AddRef(); keep->ctl = ctl;
                    if (keep->gone) return S_OK;
                    setup(keep, w, h);
                    return S_OK;
                }));
    }

    void setup(const std::shared_ptr<WebState>& self, int w, int h) {
        WebState& s = *self;
        ICoreWebView2Controller3* c3 = nullptr;
        if (SUCCEEDED(s.ctl->QueryInterface(IID_ICoreWebView2Controller3, reinterpret_cast<void**>(&c3))) && c3) {
            c3->put_ShouldDetectMonitorScaleChanges(FALSE);
            c3->put_RasterizationScale(1.0);  // the page renders at exactly the source resolution
            c3->Release();
        }
        RECT b{0, 0, w, h};
        s.ctl->put_Bounds(b);
        s.ctl->put_IsVisible(TRUE);
        s.zoom = s.homeZoom = std::max(25, std::min(400, s.def.zoom));
        s.ctl->put_ZoomFactor(s.zoom / 100.0);
        if (FAILED(s.ctl->get_CoreWebView2(&s.wv)) || !s.wv) { s.fs.set("error", "Browser unavailable"); return; }
        ICoreWebView2Settings* st = nullptr;
        if (SUCCEEDED(s.wv->get_Settings(&st)) && st) {
            st->put_AreDefaultContextMenusEnabled(FALSE); st->put_IsStatusBarEnabled(FALSE);
            st->put_IsZoomControlEnabled(FALSE); st->put_AreDefaultScriptDialogsEnabled(FALSE);
            st->Release();
        }
        // 1.4 full screen: pages on the wall cannot take over a screen, so a full-screen request (YouTube's button or
        // its "f" key, any player, also in frames) makes the element fill the page instead; Escape or the same button
        // ends it. window.__wpFsToggle() (the console's "Video full screen") does it for the biggest video.
        s.wv->AddScriptToExecuteOnDocumentCreated(LR"JS((function(){if(window.__wpFsOn)return;window.__wpFsOn=1;
var cur=null,css='[data-wpfs]{position:fixed!important;left:0!important;top:0!important;right:auto!important;bottom:auto!important;width:100vw!important;height:100vh!important;max-width:none!important;max-height:none!important;min-width:0!important;min-height:0!important;margin:0!important;padding:0!important;border:0!important;transform:none!important;z-index:2147483647!important;background:#000!important}[data-wpfs] video,video[data-wpfs]{object-fit:contain!important;width:100%!important;height:100%!important}html[data-wpfson],html[data-wpfson] body{overflow:hidden!important}';
function sheet(){if(document.getElementById('__wpfscss'))return;var s=document.createElement('style');s.id='__wpfscss';s.textContent=css;(document.head||document.documentElement).appendChild(s)}
function fire(el){['fullscreenchange','webkitfullscreenchange'].forEach(function(n){try{document.dispatchEvent(new Event(n,{bubbles:true}));if(el)el.dispatchEvent(new Event(n,{bubbles:true}))}catch(x){}})}
function up(on){if(window.parent!==window)try{window.parent.postMessage({__wpFs:on},'*')}catch(x){}}
function enter(el){if(!el)return Promise.resolve();sheet();if(cur&&cur!==el)cur.removeAttribute('data-wpfs');cur=el;el.setAttribute('data-wpfs','');document.documentElement.setAttribute('data-wpfson','');up(true);fire(el);setTimeout(function(){try{window.dispatchEvent(new Event('resize'))}catch(x){}},50);return Promise.resolve()}
function leave(){if(!cur)return Promise.resolve();var el=cur;cur=null;el.removeAttribute('data-wpfs');document.documentElement.removeAttribute('data-wpfson');up(false);fire(el);setTimeout(function(){try{window.dispatchEvent(new Event('resize'))}catch(x){}},50);return Promise.resolve()}
var E=Element.prototype;E.requestFullscreen=function(){return enter(this)};E.webkitRequestFullscreen=E.webkitRequestFullScreen=function(){enter(this)};
try{HTMLVideoElement.prototype.webkitEnterFullscreen=function(){enter(this)}}catch(x){}
var D=Document.prototype;D.exitFullscreen=function(){return leave()};D.webkitExitFullscreen=D.webkitCancelFullScreen=function(){leave()};
function get(){return cur}
try{Object.defineProperty(D,'fullscreenElement',{get:get,configurable:true});Object.defineProperty(D,'webkitFullscreenElement',{get:get,configurable:true});Object.defineProperty(D,'webkitCurrentFullScreenElement',{get:get,configurable:true});
Object.defineProperty(D,'fullscreenEnabled',{get:function(){return true},configurable:true});Object.defineProperty(D,'webkitFullscreenEnabled',{get:function(){return true},configurable:true});
Object.defineProperty(D,'webkitIsFullScreen',{get:function(){return !!cur},configurable:true});Object.defineProperty(D,'fullscreen',{get:function(){return !!cur},configurable:true})}catch(x){}
document.addEventListener('keydown',function(e){if(e.key==='Escape'&&cur)leave()},true);
window.addEventListener('message',function(e){var d=e.data;if(!d||typeof d!=='object')return;
if(typeof d.__wpFs==='boolean'){var fr=[].slice.call(document.querySelectorAll('iframe,frame')).filter(function(f){return f.contentWindow===e.source})[0];if(fr){if(d.__wpFs)enter(fr);else if(cur===fr)leave()}}
if(d.__wpFsVideo){toggle(true)}});
function biggest(){var best=null,a=0;[].slice.call(document.querySelectorAll('video')).forEach(function(v){var r=v.getBoundingClientRect(),s=r.width*r.height;if(s>a){a=s;best=v}});return best}
function toggle(fromParent){if(cur){leave();return}var v=biggest();if(v){var p=v.closest('#movie_player,.html5-video-player,[class*=player]')||v;enter(p);return}
for(var i=0;i<window.frames.length;i++)try{window.frames[i].postMessage({__wpFsVideo:1},'*')}catch(x){}}
window.__wpFsToggle=function(){toggle(false)};})();)JS", nullptr);
        // 1.4 sound level: every frame keeps its players at the level the wall sets (reapplied when they start or
        // the page changes their volume); the top frame passes the level on to its frames with postMessage.
        s.wv->AddScriptToExecuteOnDocumentCreated(
            L"(function(){if(window.__wpVolOn)return;window.__wpVolOn=1;var v=1,t=0;"
            L"function ap(e){try{if(Math.abs(e.volume-v)>0.001)e.volume=v}catch(x){}}"
            L"function all(){t=0;document.querySelectorAll('video,audio').forEach(ap)}"
            L"function soon(){if(!t)t=setTimeout(all,400)}"
            L"document.addEventListener('play',function(e){ap(e.target)},true);"
            L"document.addEventListener('volumechange',function(e){ap(e.target)},true);"
            L"window.addEventListener('message',function(e){var d=e.data;if(d&&typeof d.__wpVol==='number'){v=Math.max(0,Math.min(1,d.__wpVol));all();"
            L"for(var i=0;i<window.frames.length;i++)try{window.frames[i].postMessage({__wpVol:v},'*')}catch(x){}}});"
            L"window.addEventListener('message',function(e){if(e.data&&e.data.__wpVolAsk&&e.source)try{e.source.postMessage({__wpVol:v},'*')}catch(x){}});"
            L"if(window.parent!==window)try{window.parent.postMessage({__wpVolAsk:1},'*')}catch(x){}"
            L"window.__wpVol=function(x){window.postMessage({__wpVol:x},'*')};"
            L"var go=function(){try{new MutationObserver(soon).observe(document.documentElement,{childList:true,subtree:true})}catch(x){}};"
            L"if(document.documentElement)go();else document.addEventListener('DOMContentLoaded',go);})();",
            nullptr);
        // No scrollbars on the wall.
        s.wv->AddScriptToExecuteOnDocumentCreated(
            L"(function(){var f=function(){var s=document.createElement('style');s.textContent='::-webkit-scrollbar{display:none!important}html,body{scrollbar-width:none!important}';(document.head||document.documentElement).appendChild(s)};if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',f);else f();})();",
            nullptr);
        std::shared_ptr<WebState> sp = self;  // handlers keep the state alive until WebView2 lets go of them
        EventRegistrationToken tok{};
        s.wv->add_NavigationCompleted(
            cb<ICoreWebView2NavigationCompletedEventHandler, HRESULT(ICoreWebView2*, ICoreWebView2NavigationCompletedEventArgs*)>(
                IID_ICoreWebView2NavigationCompletedEventHandler, [sp](ICoreWebView2*, ICoreWebView2NavigationCompletedEventArgs* a) -> HRESULT {
                    BOOL ok = FALSE; a->get_IsSuccess(&ok);
                    sp->appliedVol = -1;   // a new document starts at full level: set it again
                    { std::lock_guard<std::mutex> g(sp->fitMu); sp->appliedFit.clear(); }
                    if (sp->wv) {
                        LPWSTR u = nullptr, t = nullptr;
                        if (SUCCEEDED(sp->wv->get_Source(&u)) && u) { sp->url = narrow(u); CoTaskMemFree(u); }
                        if (SUCCEEDED(sp->wv->get_DocumentTitle(&t)) && t) { sp->title = narrow(t); CoTaskMemFree(t); }
                        if (sp->url == "about:blank") sp->url.clear();
                        if (sp->toHome && ok && !sp->url.empty()) { sp->home = sp->url; sp->toHome = false; }
                    }
                    if (!ok) {
                        COREWEBVIEW2_WEB_ERROR_STATUS e = COREWEBVIEW2_WEB_ERROR_STATUS_UNKNOWN; a->get_WebErrorStatus(&e);
                        sp->fs.set("error", "Page did not load (error " + std::to_string(int(e)) + ")");
                    }
                    return S_OK;
                }), &tok);
        ICoreWebView2DevToolsProtocolEventReceiver* rcv = nullptr;
        if (SUCCEEDED(s.wv->GetDevToolsProtocolEventReceiver(L"Page.screencastFrame", &rcv)) && rcv) {
            ICoreWebView2* wv = s.wv;
            rcv->add_DevToolsProtocolEventReceived(
                cb<ICoreWebView2DevToolsProtocolEventReceivedEventHandler, HRESULT(ICoreWebView2*, ICoreWebView2DevToolsProtocolEventReceivedEventArgs*)>(
                    IID_ICoreWebView2DevToolsProtocolEventReceivedEventHandler, [sp, wv](ICoreWebView2*, ICoreWebView2DevToolsProtocolEventReceivedEventArgs* a) -> HRESULT {
                        LPWSTR js = nullptr;
                        if (FAILED(a->get_ParameterObjectAsJson(&js)) || !js) return S_OK;
                        // {"data":"<base64>","metadata":{...},"sessionId":N}: take the two fields without parsing the
                        // whole (large) object, acknowledge at once and leave the decoding to the decoder thread.
                        std::wstring_view v(js);
                        long long session = 0;
                        if (auto i = v.find(L"\"sessionId\":"); i != std::wstring_view::npos) session = wcstoll(js + i + 12, nullptr, 10);
                        std::string data;
                        if (auto i = v.find(L"\"data\":\""); i != std::wstring_view::npos) {
                            auto e = v.find(L'"', i + 8);
                            if (e != std::wstring_view::npos) { data.reserve(e - i - 8); for (size_t k = i + 8; k < e; ++k) data.push_back(char(js[k])); }
                        }
                        CoTaskMemFree(js);
                        // Not acknowledged here: service() does it once the decoder is free (flow control, see WebState).
                        sp->ackSession = session; sp->ackWaitSince = now();
                        if (data.empty()) return S_OK;
                        {
                            std::lock_guard<std::mutex> g(sp->decMu);
                            sp->decData.swap(data); sp->decInfo = sp->info(sp->def.width, sp->def.height); sp->decHave = true;
                        }
                        sp->decBusy = true;
                        sp->decCv.notify_one();
                        ++sp->framesMin;
                        sp->screencast = true;
                        return S_OK;
                    }), &tok);
            rcv->Release();
        }
        s.wv->Navigate(widen(s.def.uri).c_str());
        s.navAt = s.lastReload = now();
        std::string params = "{\"format\":\"jpeg\",\"quality\":80,\"maxWidth\":" + std::to_string(w) + ",\"maxHeight\":" + std::to_string(h) + ",\"everyNthFrame\":1}";
        s.wv->CallDevToolsProtocolMethod(L"Page.enable", L"{}", nullptr);
        // The page's window is hidden and never has the keyboard focus; without this, sites that check for focus
        // (video players, search boxes, keyboard shortcuts) ignore what the operator does from the console.
        s.wv->CallDevToolsProtocolMethod(L"Emulation.setFocusEmulationEnabled", L"{\"enabled\":true}", nullptr);
        s.wv->CallDevToolsProtocolMethod(L"Page.startScreencast", widen(params).c_str(), nullptr);
        s.fs.set("connecting", "Loading " + s.def.uri);
    }

    void service(const std::shared_ptr<WebState>& self) {
        WebState& s = *self;
        double t = now();
        bool mute = s.mute;
        if (!s.applied || mute != s.appliedMute) {
            ICoreWebView2_8* w8 = nullptr;
            if (SUCCEEDED(s.wv->QueryInterface(IID_ICoreWebView2_8, reinterpret_cast<void**>(&w8))) && w8) { w8->put_IsMuted(mute ? TRUE : FALSE); w8->Release(); }
            s.applied = true; s.appliedMute = mute;
        }
        // 1.4: WebView2 has no volume of its own, so the level is set on the page's video and audio players
        // (also in frames, e.g. an embedded YouTube player) by the script added to every document.
        {   // 1.4: pages that can (the wireless share) fit their own video like the window does
            std::string f; { std::lock_guard<std::mutex> g(s.fitMu); f = s.fit; }
            if (!f.empty() && f != s.appliedFit) { s.wv->ExecuteScript(widen("window.__wpFit&&window.__wpFit('" + f + "')").c_str(), nullptr); s.appliedFit = f; }
        }
        if (int v = s.vol; v != s.appliedVol) {
            s.wv->ExecuteScript(widen("window.__wpVol&&window.__wpVol(" + std::to_string(v / 100.0) + ")").c_str(), nullptr);
            s.appliedVol = v;
        }
        if (s.def.reload > 0 && !s.reloadPaused && t - s.lastReload >= s.def.reload) { s.wv->Reload(); s.lastReload = t; }
        {
            std::vector<json> q;
            { std::lock_guard<std::mutex> g(s.inMu); q.swap(s.acts); }
            for (auto& a : q) act(self, a, t);
        }
        {
            std::vector<std::pair<std::wstring, std::wstring>> q;
            { std::lock_guard<std::mutex> g(s.inMu); q.swap(s.cdp); }
            for (auto& [m, p] : q) {
                // Clicks and keys (not pointer moves) are logged when sent and when the browser answers, at most 40 a
                // minute, so a page that ignores the console can be told from input that never arrives.
                const bool note = p.find(L"\"mouseMoved\"") == std::wstring::npos && logBudget(s);
                std::string what = note ? narrow(p.substr(0, 90)) : "";
                const double sent = t;
                if (note) logLine("Web input to " + s.def.id + ": " + what);
                s.wv->CallDevToolsProtocolMethod(m.c_str(), p.c_str(), !note ? nullptr :
                    cb<ICoreWebView2CallDevToolsProtocolMethodCompletedHandler, HRESULT(HRESULT, LPCWSTR)>(
                        IID_ICoreWebView2CallDevToolsProtocolMethodCompletedHandler, [id = s.def.id, what, sent](HRESULT hr, LPCWSTR res) -> HRESULT {
                            if (FAILED(hr) || (res && std::wstring_view(res).find(L"error") != std::wstring_view::npos))
                                logLine("Web input to " + id + " refused (0x" + hex(hr) + "): " + (res ? narrow(res).substr(0, 200) : std::string()));
                            else logLine("Web input to " + id + " done in " + std::to_string(int((now() - sent) * 1000)) + " ms");
                            return S_OK;
                        }));
            }
        }
        // Screencast flow control: acknowledge the waiting frame when the decoder is free and the frame rate allows it;
        // after 1 s acknowledge anyway so a stuck decoder can never stop the picture.
        if (long long sid = s.ackSession; sid >= 0) {
            const bool due = (!s.decBusy && t - s.lastAck >= 1.0 / WebState::kMaxFps) || t - s.ackWaitSince > 1.0;
            if (due) {
                s.ackSession = -1; s.lastAck = t;
                s.wv->CallDevToolsProtocolMethod(L"Page.screencastFrameAck", widen("{\"sessionId\":" + std::to_string(sid) + "}").c_str(), nullptr);
            } else if (!s.decBusy) pendingAck_ = true;   // only the frame-rate limit holds it: come back soon
        }
        if (t - s.framesT >= 60) {
            if (s.framesT > 0 && s.framesMin > 0) logLine("Web page frames " + s.def.id + ": " + std::to_string(s.framesMin / 60) + " a second");
            s.framesT = t; s.framesMin = 0;
        }
        // A page that never repaints sends no screencast frames: take a still picture once a second.
        if (!s.screencast && !s.capturing && t - s.navAt > 3 && t - s.lastShot > 1) {
            s.lastShot = t;
            IStream* stm = nullptr;
            if (FAILED(CreateStreamOnHGlobal(nullptr, TRUE, &stm)) || !stm) return;
            s.capturing = true;
            std::shared_ptr<WebState> sp = self;
            HRESULT hr = s.wv->CapturePreview(COREWEBVIEW2_CAPTURE_PREVIEW_IMAGE_FORMAT_JPEG, stm,
                cb<ICoreWebView2CapturePreviewCompletedHandler, HRESULT(HRESULT)>(IID_ICoreWebView2CapturePreviewCompletedHandler, [sp, stm](HRESULT r) -> HRESULT {
                    sp->capturing = false;
                    if (SUCCEEDED(r)) {
                        HGLOBAL hg = nullptr; GetHGlobalFromStream(stm, &hg);
                        STATSTG st{}; stm->Stat(&st, STATFLAG_NONAME);
                        if (hg && st.cbSize.QuadPart > 0) {
                            auto* p = static_cast<const uint8_t*>(GlobalLock(hg));
                            std::vector<uint8_t> px; int w = 0, h = 0;
                            if (p && decodeJpeg(p, size_t(st.cbSize.QuadPart), px, w, h)) {
                                sp->fs.put(px.data(), w, h, w * 4);
                                if (sp->fs.state() != "error") sp->fs.set("playing", sp->info(w, h));
                            }
                            GlobalUnlock(hg);
                        }
                    }
                    stm->Release();
                    return S_OK;
                }));
            if (FAILED(hr)) { s.capturing = false; stm->Release(); }
        }
    }

    // One page control from the console. Runs on the web thread.
    void act(const std::shared_ptr<WebState>& self, const json& a, double t) {
        WebState& s = *self;
        const std::string k = a.value("do", "");
        auto setZoom = [&](int z) { s.zoom = std::max(25, std::min(400, z)); s.ctl->put_ZoomFactor(s.zoom / 100.0); };
        auto js = [&](const std::string& code) { s.wv->ExecuteScript(widen(code).c_str(), nullptr); };
        if (k == "reload") { s.wv->Reload(); s.lastReload = t; }
        else if (k == "hard") {
            // Empty this browser's cache first, then load the page again from the network.
            std::shared_ptr<WebState> sp = self;
            HRESULT hr = s.wv->CallDevToolsProtocolMethod(L"Network.clearBrowserCache", L"{}",
                cb<ICoreWebView2CallDevToolsProtocolMethodCompletedHandler, HRESULT(HRESULT, LPCWSTR)>(
                    IID_ICoreWebView2CallDevToolsProtocolMethodCompletedHandler, [sp](HRESULT, LPCWSTR) -> HRESULT {
                        if (sp->wv && !sp->gone) sp->wv->CallDevToolsProtocolMethod(L"Page.reload", L"{\"ignoreCache\":true}", nullptr);
                        return S_OK;
                    }));
            if (FAILED(hr)) s.wv->Reload();
            s.lastReload = t;
        }
        else if (k == "home") { s.toHome = true; s.wv->Navigate(widen(s.def.uri).c_str()); s.navAt = s.lastReload = t; s.screencast = false; }
        else if (k == "back") s.wv->GoBack();
        else if (k == "forward") s.wv->GoForward();
        else if (k == "pause") s.reloadPaused = true;
        else if (k == "resume") { s.reloadPaused = false; s.lastReload = t; }
        else if (k == "zoomin") setZoom(int(s.zoom) + 10);
        else if (k == "zoomout") setZoom(int(s.zoom) - 10);
        else if (k == "zoomreset") setZoom(s.homeZoom);
        else if (k == "zoom") setZoom(a.value("zoom", 100));
        else if (k == "fullvideo") js("window.__wpFsToggle&&window.__wpFsToggle()");
        else if (k == "top") js("window.scrollTo({top:0,behavior:'smooth'})");
        else if (k == "bottom") js("window.scrollTo({top:document.documentElement.scrollHeight,behavior:'smooth'})");
        else if (k == "scroll") js("window.scrollBy({top:" + std::to_string(std::max(-20000, std::min(20000, a.value("dy", 0)))) + ",behavior:'smooth'})");
        else if (k == "open") {
            const std::string u = a.value("url", "");
            if (u.rfind("http://", 0) == 0 || u.rfind("https://", 0) == 0) { s.wv->Navigate(widen(u).c_str()); s.navAt = s.lastReload = t; s.screencast = false; }
        }
    }

    void destroy(WebState& s) {
        if (s.wv) { s.wv->Release(); s.wv = nullptr; }
        if (s.ctl) { s.ctl->Close(); s.ctl->Release(); s.ctl = nullptr; }
        if (s.hwnd) { DestroyWindow(s.hwnd); s.hwnd = nullptr; }
        s.stopDecoder();
    }

public:
    /// Mouse, keyboard and page controls were queued: handle them now, not at the next 50 ms tick.
    void wake() { SetEvent(wake_); }
private:
    HANDLE wake_ = CreateEventW(nullptr, FALSE, FALSE, nullptr);
    bool pendingAck_ = false;   // web thread: a frame waits only for the frame-rate limit
    std::mutex mu_;
    std::thread th_;
    std::vector<std::shared_ptr<WebState>> incoming_, all_;
    std::string status_ = "WebView2 not started";
    ICoreWebView2Environment* env_ = nullptr;
    std::atomic<bool> failed_{false};
};

class WebSource : public LiveSource {
public:
    explicit WebSource(const SourceDef& d) : st_(std::make_shared<WebState>()) {
        st_->def = d; st_->fs.set("connecting", "Starting the browser");
        WebHost::get().add(st_);
    }
    ~WebSource() override { st_->gone = true; }
    bool latest(Frame& out, uint64_t have) override { return st_->fs.get(out, have); }
    std::string state() const override { return st_->fs.state(); }
    std::string detail() const override { return st_->fs.detail(); }
    void setAudio(bool on, double level) override { st_->mute = !on; st_->vol = int(std::lround(std::clamp(level, 0.0, 1.0) * 100)); }
    void setFit(const std::string& f) override { std::lock_guard<std::mutex> g(st_->fitMu); st_->fit = f; }
    bool hasAudio() const override { return true; }
    bool controllable() const override { return true; }

    // Mouse and keyboard through the DevTools Input domain, in CSS pixels of the page.
    void input(const json& ev) override {
        const SourceDef& d = st_->def;
        if (ev.value("k", "") == "web") {   // 1.1 page control, carried out on the web thread
            std::lock_guard<std::mutex> g(st_->inMu);
            if (st_->acts.size() < 64) st_->acts.push_back(ev);
            WebHost::get().wake();
            return;
        }
        const double z = std::max(25, int(st_->zoom)) / 100.0;
        const double x = std::max(0.0, std::min(1.0, ev.value("x", 0.0))) * d.width / z, y = std::max(0.0, std::min(1.0, ev.value("y", 0.0))) * d.height / z;
        const int mods = ev.value("mods", 0);
        const std::string k = ev.value("k", "");
        static const char* btn[3] = {"left", "middle", "right"};
        const int b = std::max(0, std::min(2, ev.value("b", 0)));
        json p;
        std::string method = "Input.dispatchMouseEvent";
        if (k == "move") p = {{"type", "mouseMoved"}, {"x", x}, {"y", y}, {"modifiers", mods}, {"button", buttons_ ? btn[lastBtn_] : "none"}, {"buttons", buttons_}};
        else if (k == "down" || k == "up") {
            static const int bits[3] = {1, 4, 2};
            if (k == "down") buttons_ |= bits[b]; else buttons_ &= ~bits[b];
            lastBtn_ = b;
            p = {{"type", k == "down" ? "mousePressed" : "mouseReleased"}, {"x", x}, {"y", y}, {"button", btn[b]}, {"buttons", buttons_}, {"clickCount", 1}, {"modifiers", mods}};
        } else if (k == "wheel") p = {{"type", "mouseWheel"}, {"x", x}, {"y", y}, {"deltaX", 0}, {"deltaY", ev.value("dy", 0.0)}, {"modifiers", mods}};
        else if (k == "key") {
            method = "Input.dispatchKeyEvent";
            const std::string key = ev.value("key", ""), code = ev.value("code", "");
            const bool down = ev.value("down", true);
            int chars = 0; for (unsigned char c : key) if ((c & 0xC0) != 0x80) ++chars;  // one character, not a key name like "Tab"
            const bool printable = chars == 1 && static_cast<unsigned char>(key[0]) >= 0x20 && !(mods & 6);
            p = {{"type", down ? (printable ? "keyDown" : "rawKeyDown") : "keyUp"}, {"key", key}, {"code", code}, {"modifiers", mods},
                 {"windowsVirtualKeyCode", kvmVirtualKey(code, key)}};
            if (down && printable) { p["text"] = key; p["unmodifiedText"] = key; }
        } else return;
        {
            std::lock_guard<std::mutex> g(st_->inMu);
            // Mouse moves that have not been sent yet are replaced by the newest one: only where the pointer is now matters.
            if (k == "move" && !st_->cdp.empty() && st_->cdp.back().first == L"Input.dispatchMouseEvent" && st_->cdp.back().second.find(L"\"mouseMoved\"") != std::wstring::npos)
                st_->cdp.back().second = widen(p.dump());
            else if (st_->cdp.size() < 512) st_->cdp.emplace_back(widen(method), widen(p.dump()));
        }
        WebHost::get().wake();
    }
private:
    std::shared_ptr<WebState> st_;
    int buttons_ = 0, lastBtn_ = 0;
};

}  // namespace

std::unique_ptr<LiveSource> makeWebSource(const SourceDef& d) { return std::make_unique<WebSource>(d); }
std::string webStatus() { return WebHost::get().status(); }
