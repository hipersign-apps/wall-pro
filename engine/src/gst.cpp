// Live video through GStreamer, loaded at run time so the engine starts even where GStreamer is missing.
// GStreamer is LGPL and is used as separate DLLs from the official Windows runtime installer.
#include "engine.h"
#include "yuv.h"
#include "capdev.h"
#include <cwctype>
#include <mfapi.h>
#include <mfidl.h>
#include <chrono>
#include <condition_variable>
#include <cmath>
#include <mmdeviceapi.h>
#include <dshow.h>
#include <initguid.h>
#include <functiondiscoverykeys_devpkey.h>

// 22 Dec 2026 (V-Server crash): the GStreamer plugins (gstmediafoundation.dll for capture cards, and others) are built
// with a new Visual C++ and need the Microsoft C++ runtime 14.40 or newer. The V-Server had 14.26 (2020) in System32:
// the plugin's std::mutex then reads address 0 inside msvcp140.dll and the engine dies with 0xC0000005 on every start.
// The engine itself uses the static runtime, so it ships an up-to-date copy of the runtime DLLs in engine\crt and loads
// them first: Windows then gives the plugins the copy already loaded instead of the old one in System32.
static std::string fileVersion(const std::wstring& path) {
    DWORD h = 0, n = GetFileVersionInfoSizeW(path.c_str(), &h);
    if (!n) return "";
    std::vector<char> buf(n);
    VS_FIXEDFILEINFO* fi = nullptr; UINT len = 0;
    if (!GetFileVersionInfoW(path.c_str(), 0, n, buf.data()) || !VerQueryValueW(buf.data(), L"\\", (void**)&fi, &len) || !fi) return "";
    char out[64]; snprintf(out, sizeof out, "%u.%u.%u.%u", HIWORD(fi->dwFileVersionMS), LOWORD(fi->dwFileVersionMS), HIWORD(fi->dwFileVersionLS), LOWORD(fi->dwFileVersionLS));
    return out;
}
static int versionKey(const std::string& v) { int a = 0, b = 0; sscanf(v.c_str(), "%d.%d", &a, &b); return a * 1000 + b; }
static void preloadCppRuntime() {
    wchar_t exe[MAX_PATH]; GetModuleFileNameW(nullptr, exe, MAX_PATH);
    std::wstring dir(exe); dir = dir.substr(0, dir.find_last_of(L"\\/")) + L"\\crt";
    wchar_t sys[MAX_PATH]; GetSystemDirectoryW(sys, MAX_PATH);
    auto sysVer = fileVersion(std::wstring(sys) + L"\\msvcp140.dll"), ownVer = fileVersion(dir + L"\\msvcp140.dll");
    bool oldSys = !sysVer.empty() && versionKey(sysVer) < 14040;
    if (ownVer.empty()) {
        logLine("C++ runtime: Windows has " + (sysVer.empty() ? std::string("none") : sysVer) + " (no copy of our own in engine\\crt)" +
                (oldSys ? ". It is older than 14.40: capture and video plugins can crash. Install the newest Microsoft Visual C++ Redistributable (x64)." : ""));
        return;
    }
    if (!sysVer.empty() && versionKey(sysVer) >= versionKey(ownVer)) { logLine("C++ runtime: Windows has " + sysVer + " (our copy " + ownVer + " not needed)"); return; }
    int loaded = 0;
    for (const wchar_t* n : {L"vcruntime140.dll", L"vcruntime140_1.dll", L"msvcp140.dll", L"msvcp140_1.dll", L"msvcp140_2.dll", L"msvcp140_atomic_wait.dll", L"msvcp140_codecvt_ids.dll", L"concrt140.dll"}) {
        auto p = dir + L"\\" + n;
        if (GetFileAttributesW(p.c_str()) == INVALID_FILE_ATTRIBUTES) continue;
        if (LoadLibraryExW(p.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32)) loaded++;
    }
    logLine("C++ runtime: using our own " + ownVer + " (" + std::to_string(loaded) + " files); Windows has " + (sysVer.empty() ? std::string("none") : sysVer) +
            (oldSys ? ", too old for the video plugins: install the newest Microsoft Visual C++ Redistributable (x64)" : ""));
}

namespace {

// ---- the few GStreamer/GLib types and functions we use, declared by hand ----
typedef void GstElement; typedef void GstBus; typedef void GstMessage; typedef void GstSample;
typedef void GstBuffer; typedef void GstCaps; typedef void GstStructure;
struct GError { uint32_t domain; int code; char* message; };
struct GstMapInfo { void* memory; int flags; uint8_t* data; size_t size; size_t maxsize; void* user_data[4]; void* reserved[4]; };
enum { GST_STATE_NULL = 1, GST_STATE_READY = 2, GST_STATE_PAUSED = 3, GST_STATE_PLAYING = 4 };
enum { GST_MESSAGE_EOS = 1 << 0, GST_MESSAGE_ERROR = 1 << 1, GST_MESSAGE_ELEMENT = 1 << 15 };
enum { GST_MAP_READ = 1, GST_MAP_WRITE = 2 };
enum { GST_FORMAT_TIME = 3 };
enum { GST_SEEK_FLAG_FLUSH = 1 << 0, GST_SEEK_FLAG_KEY_UNIT = 1 << 2 };

struct Api {
    bool ok = false;
    std::string why = "not loaded";
    void (*init)(int*, char***) = nullptr;
    GstElement* (*parse_launch)(const char*, GError**) = nullptr;
    int (*set_state)(GstElement*, int) = nullptr;
    GstElement* (*bin_get_by_name)(GstElement*, const char*) = nullptr;
    void (*object_unref)(void*) = nullptr;
    GstBus* (*get_bus)(GstElement*) = nullptr;
    GstMessage* (*bus_pop)(GstBus*, uint64_t, int) = nullptr;
    void (*mini_unref)(void*) = nullptr;
    void (*parse_error)(GstMessage*, GError**, char**) = nullptr;
    int (*seek_simple)(GstElement*, int, int, int64_t) = nullptr;
    GstSample* (*try_pull)(GstElement*, uint64_t) = nullptr;
    GstBuffer* (*sample_buffer)(GstSample*) = nullptr;
    GstCaps* (*sample_caps)(GstSample*) = nullptr;
    GstStructure* (*caps_structure)(GstCaps*, unsigned) = nullptr;
    int (*structure_int)(GstStructure*, const char*, int*) = nullptr;
    int (*buffer_map)(GstBuffer*, GstMapInfo*, int) = nullptr;
    void (*buffer_unmap)(GstBuffer*, GstMapInfo*) = nullptr;
    void (*error_free)(GError*) = nullptr;
    void (*gfree)(void*) = nullptr;
    void (*object_set)(void*, const char*, ...) = nullptr;
    void* (*factory_find)(const char*) = nullptr;
    GstStructure* (*message_structure)(GstMessage*) = nullptr;
    int (*query_position)(GstElement*, int, int64_t*) = nullptr;
    int (*query_duration)(GstElement*, int, int64_t*) = nullptr;
    char* (*structure_string)(GstStructure*) = nullptr;
    // 1.3 recording
    int (*appsrc_push)(GstElement*, GstBuffer*) = nullptr;
    int (*appsrc_eos)(GstElement*) = nullptr;
    int (*send_event)(GstElement*, void*) = nullptr;
    void* (*event_new_eos)() = nullptr;
    GstBuffer* (*buffer_new)(void*, size_t, void*) = nullptr;
    int (*seek)(GstElement*, double, int, int, int, int64_t, int, int64_t) = nullptr;
    // 28 Dec 2026 (more cameras): change a picture's size while it plays
    GstCaps* (*caps_from_string)(const char*) = nullptr;
    void* (*get_static_pad)(GstElement*, const char*) = nullptr;
    GstCaps* (*pad_current_caps)(void*) = nullptr;
};

Api& api() {
    static Api a;
    static std::once_flag once;
    std::call_once(once, [] {
        // The official runtime installer sets this variable; fall back to the default install folder.
        // Look where the runtime installer puts it: its environment variables first (they may not have reached
        // this process yet right after installing), then the usual folders.
        std::vector<std::wstring> roots;
        wchar_t buf[MAX_PATH];
        for (const wchar_t* var : {L"GSTREAMER_1_0_ROOT_MSVC_X86_64", L"GSTREAMER_ROOT_X86_64"})
            if (GetEnvironmentVariableW(var, buf, MAX_PATH)) roots.push_back(buf);
        roots.push_back(L"C:\\Program Files\\gstreamer\\1.0\\msvc_x86_64");
        roots.push_back(L"C:\\gstreamer\\1.0\\msvc_x86_64");
        std::wstring bin;
        for (auto r : roots) {
            if (!r.empty() && r.back() == L'\\') r.pop_back();
            if (GetFileAttributesW((r + L"\\bin\\gstreamer-1.0-0.dll").c_str()) != INVALID_FILE_ATTRIBUTES) { bin = r + L"\\bin"; break; }
        }
        if (bin.empty()) { a.why = "GStreamer runtime not installed"; return; }
        preloadCppRuntime();   // 22 Dec 2026: before any GStreamer DLL (see the function)
        SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_DEFAULT_DIRS | LOAD_LIBRARY_SEARCH_USER_DIRS);
        AddDllDirectory(bin.c_str());
        auto load = [&](const wchar_t* n) { return LoadLibraryExW((bin + L"\\" + n).c_str(), nullptr, LOAD_LIBRARY_SEARCH_DEFAULT_DIRS | LOAD_LIBRARY_SEARCH_USER_DIRS); };
        HMODULE core = load(L"gstreamer-1.0-0.dll"), app = load(L"gstapp-1.0-0.dll"), glib = load(L"glib-2.0-0.dll"), gobj = load(L"gobject-2.0-0.dll");
        if (!core || !app || !glib || !gobj) { a.why = "GStreamer runtime not found in " + narrow(bin); return; }
        bool all = true;
        auto get = [&](HMODULE m, const char* n) { FARPROC p = GetProcAddress(m, n); if (!p) { all = false; a.why = std::string("missing ") + n; } return p; };
#define BIND(field, mod, name) a.field = reinterpret_cast<decltype(a.field)>(get(mod, name))
        BIND(init, core, "gst_init"); BIND(parse_launch, core, "gst_parse_launch"); BIND(set_state, core, "gst_element_set_state");
        BIND(bin_get_by_name, core, "gst_bin_get_by_name"); BIND(object_unref, core, "gst_object_unref"); BIND(get_bus, core, "gst_element_get_bus");
        BIND(bus_pop, core, "gst_bus_timed_pop_filtered"); BIND(mini_unref, core, "gst_mini_object_unref"); BIND(parse_error, core, "gst_message_parse_error");
        BIND(seek_simple, core, "gst_element_seek_simple"); BIND(try_pull, app, "gst_app_sink_try_pull_sample"); BIND(sample_buffer, core, "gst_sample_get_buffer");
        BIND(sample_caps, core, "gst_sample_get_caps"); BIND(caps_structure, core, "gst_caps_get_structure"); BIND(structure_int, core, "gst_structure_get_int");
        BIND(buffer_map, core, "gst_buffer_map"); BIND(buffer_unmap, core, "gst_buffer_unmap"); BIND(error_free, glib, "g_error_free"); BIND(gfree, glib, "g_free"); BIND(object_set, gobj, "g_object_set");
        BIND(factory_find, core, "gst_element_factory_find");
        BIND(message_structure, core, "gst_message_get_structure");
        BIND(query_position, core, "gst_element_query_position"); BIND(query_duration, core, "gst_element_query_duration"); BIND(structure_string, core, "gst_structure_to_string");
        BIND(appsrc_push, app, "gst_app_src_push_buffer"); BIND(appsrc_eos, app, "gst_app_src_end_of_stream"); BIND(buffer_new, core, "gst_buffer_new_allocate");
        BIND(send_event, core, "gst_element_send_event"); BIND(event_new_eos, core, "gst_event_new_eos");
        BIND(seek, core, "gst_element_seek");
        BIND(caps_from_string, core, "gst_caps_from_string"); BIND(get_static_pad, core, "gst_element_get_static_pad"); BIND(pad_current_caps, core, "gst_pad_get_current_caps");
#undef BIND
        if (!all) return;
        a.init(nullptr, nullptr);
        a.ok = true; a.why = "GStreamer loaded from " + narrow(bin);
    });
    return a;
}

std::string quote(const std::string& s) {  // value for a gst-launch description
    std::string o = "\"";
    for (char c : s) { if (c == '"' || c == '\\') o += '\\'; o += c; }
    return o + "\"";
}

bool startsWith(const std::string& s, const char* p) { return _strnicmp(s.c_str(), p, strlen(p)) == 0; }

std::vector<CapDev> mediaFoundationDevices() {
    std::vector<CapDev> out;
    if (FAILED(MFStartup(MF_VERSION, MFSTARTUP_LITE))) return out;
    IMFAttributes* attr = nullptr;
    if (SUCCEEDED(MFCreateAttributes(&attr, 1)) &&
        SUCCEEDED(attr->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE, MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID))) {
        IMFActivate** devs = nullptr; UINT32 n = 0;
        if (SUCCEEDED(MFEnumDeviceSources(attr, &devs, &n))) {
            for (UINT32 i = 0; i < n; ++i) {
                WCHAR* name = nullptr; WCHAR* link = nullptr; UINT32 len = 0;
                if (SUCCEEDED(devs[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME, &name, &len))) {
                    CapDev d; d.name = narrow(name); CoTaskMemFree(name);
                    if (SUCCEEDED(devs[i]->GetAllocatedString(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_SYMBOLIC_LINK, &link, &len))) { d.path = narrow(link); CoTaskMemFree(link); }
                    out.push_back(std::move(d));
                }
                devs[i]->Release();
            }
            CoTaskMemFree(devs);
        }
    }
    if (attr) attr->Release();
    MFShutdown();
    return out;
}

// Cards that only have a DirectShow driver (Blackmagic DeckLink, some Datapath and Matrox models) are not seen by Media
// Foundation. DeckLink inputs are opened through Blackmagic's SDK ("decklink:N"), so they are only counted here.
std::vector<CapDev> directShowDevices(int& decks) {
    std::vector<CapDev> out; decks = 0;
    ICreateDevEnum* de = nullptr;
    if (FAILED(CoCreateInstance(CLSID_SystemDeviceEnum, nullptr, CLSCTX_INPROC_SERVER, IID_ICreateDevEnum, reinterpret_cast<void**>(&de)))) return out;
    IEnumMoniker* em = nullptr;
    if (de->CreateClassEnumerator(CLSID_VideoInputDeviceCategory, &em, 0) == S_OK) {
        IMoniker* mk = nullptr;
        while (em->Next(1, &mk, nullptr) == S_OK) {
            IPropertyBag* bag = nullptr;
            if (SUCCEEDED(mk->BindToStorage(nullptr, nullptr, IID_IPropertyBag, reinterpret_cast<void**>(&bag)))) {
                auto text = [&](const wchar_t* key) {
                    std::string r; VARIANT v; VariantInit(&v);
                    if (SUCCEEDED(bag->Read(key, &v, nullptr)) && v.vt == VT_BSTR && v.bstrVal) r = narrow(v.bstrVal);
                    VariantClear(&v); return r;
                };
                CapDev d; d.name = text(L"FriendlyName"); d.path = text(L"DevicePath");
                if (capLower(d.name).find("decklink") != std::string::npos) ++decks;
                else if (!d.name.empty()) out.push_back(std::move(d));
                bag->Release();
            }
            mk->Release();
        }
        em->Release();
    }
    de->Release();
    return out;
}

// The capture channels of this PC, from both lists (see capdev.h). Kept for 5 s: fourteen inputs opening together ask once.
std::vector<CapEntry> captureEntries(int* decksOut = nullptr) {
    static std::mutex mu; static std::vector<CapEntry> kept; static int decks = 0; static double at = -100; static std::string told;
    std::lock_guard<std::mutex> g(mu);
    if (nowSeconds() - at > 5) {
        const bool com = SUCCEEDED(CoInitializeEx(nullptr, COINIT_MULTITHREADED));
        const auto mf = mediaFoundationDevices();
        const auto ds = directShowDevices(decks);
        if (com) CoUninitialize();
        kept = capList(mf, ds); at = nowSeconds();
        std::string note;
        for (const CapEntry& e : kept) if (e.byPath) note += (note.empty() ? "" : ", ") + e.name;
        if (note != told) { told = note; logLine(note.empty() ? "Capture inputs: Windows lists every channel by its own name again" : "Capture inputs: Windows lists these under another name, opened by their device path: " + note); }
    }
    if (decksOut) *decksOut = decks;
    return kept;
}

class GstSource : public LiveSource {
public:
    explicit GstSource(SourceDef d) : def_(std::move(d)) { th_ = std::thread([this] { run(); }); }
    ~GstSource() override { stop_ = true; if (th_.joinable()) th_.join(); }
    bool closeOffThread() const override { return true; }

    bool latest(Frame& out, uint64_t haveSeq) override {
        std::lock_guard<std::mutex> g(mu_);
        if (frame_.seq == haveSeq || frame_.w == 0) return false;
        // 28 Dec 2026 (more cameras, step 2): the one reader takes the picture itself instead of a copy. The buffers
        // are swapped, so the next picture is written into the reader's old one and nothing is allocated. A capture
        // input shown by several sources (SharedCapture) still hands out copies.
        if (shared_) {
            // Right after a second reader joins, the buffer here can still be the first reader's old one: wait for the next.
            if (frame_.pixels.size() < size_t(frame_.w) * frame_.h * (frame_.fmt == kFmtYuy2 ? 2 : 4)) return false;
            out.pixels = frame_.pixels; out.w = frame_.w; out.h = frame_.h; out.fmt = frame_.fmt; out.cs = frame_.cs; out.seq = frame_.seq; return true;
        }
        if (!fresh_) return false;
        std::swap(out.pixels, frame_.pixels); out.w = frame_.w; out.h = frame_.h; out.fmt = frame_.fmt; out.cs = frame_.cs; out.seq = frame_.seq; fresh_ = false;
        return true;
    }
    void shareOut() override { std::lock_guard<std::mutex> g(mu_); shared_ = true; }
    void shareEnd() override { std::lock_guard<std::mutex> g(mu_); shared_ = false; }
    // 28 Dec 2026 (more cameras, step 3): the size the wall needs, as the width of the whole picture in pixels
    // (-1 = the source's own size). The picture is made smaller right after the decoder, before it is turned into
    // full colour, so a Full HD camera in a small window costs little. The shape of the picture is kept.
    void setWant(int width) override { want_ = width; }
    void counters(uint64_t& made, uint64_t& missed) const override { std::lock_guard<std::mutex> g(mu_); made = made_; missed = missed_; }
    std::string state() const override { std::lock_guard<std::mutex> g(mu_); return state_; }
    std::string detail() const override { std::lock_guard<std::mutex> g(mu_); return detail_; }
    void setAudio(bool on, double level) override { audioOn_ = on; audioLevel_ = level; }
    bool hasAudio() const override { return withAudio() && !noAudio_; }

private:
    void set(const std::string& s, const std::string& d) { std::lock_guard<std::mutex> g(mu_); state_ = s; detail_ = d; }

    // RTSP cameras stay video-only: their audio is rarely wanted and an unused stream can stall rtspsrc.
    bool withAudio() const {
        if (def_.type == "hdmi") return !def_.audioDevice.empty();
        if (def_.type == "media") return true;
        return def_.type == "stream" && !startsWith(def_.uri, "rtsp://") && !startsWith(def_.uri, "rtsps://") && !startsWith(def_.uri, "srt://");
    }

    std::string audioTail() const {
        // Silent mode still takes the sound track (an unlinked track stops the whole stream) but throws it away.
        if (noAudio_) return " ! audioconvert ! fakesink sync=false async=false";
        // async=false: a file without sound must not hold up the picture while the sink waits for data.
        std::string sink = "wasapi2sink async=false low-latency=true";
        if (!def_.audioOut.empty()) sink += " device=" + quote(def_.audioOut);
        if (def_.audioDelay > 0) sink += " ts-offset=" + std::to_string(int64_t(def_.audioDelay) * 1000000);   // 1.2 lip sync
        // 1.2: "level" measures the source's own sound (before the volume) for the meters, five times a second.
        return " ! audioconvert ! audioresample ! level name=lvl interval=200000000 post-messages=true ! volume name=vol mute=true ! " + sink;
    }

    // "This PC" monitors through DXGI desktop duplication. (Application windows use wingrab.cpp instead.)
    bool resolveDesktop(std::string& why) {
        (void)why;
        const std::string& a = def_.uri;
        int mon = startsWith(a, "monitor:") ? std::max(1, atoi(a.c_str() + 8)) : 1;
        capture_ = "d3d11screencapturesrc show-cursor=true monitor-index=" + std::to_string(mon - 1);
        return true;
    }

    // 31 Dec 2026: the capture element for a channel name. Usually Media Foundation by name; by the device's path when
    // Windows lists the channel under another name; through DirectShow when only DirectShow has it (see capdev.h).
    std::string captureElement(const std::string& name) const {
        const auto list = captureEntries();
        const CapEntry* e = capFind(list, name);
        if (e && e->byPath) return "mfvideosrc device-path=" + quote(e->path);
        if (e && e->dshow) return "dshowvideosrc device-name=" + quote(e->name);
        return "mfvideosrc device-name=" + quote(name);
    }

    std::string pipeline(const std::string& uri) const {
        // videoconvert straight after the decoder: it only accepts video, so delayed linking cannot
        // connect the audio pad to the picture branch (and audioconvert only accepts audio).
        // 28 Dec 2026 (more cameras, step 3): "fit" is where the picture gets the size of its window (see setWant).
        const std::string fit = " ! videoscale name=scl ! capsfilter name=fit caps=video/x-raw";
        const std::string vtail = " ! videoconvert" + fit + " ! queue max-size-buffers=3 ! videoconvert ! video/x-raw,format=BGRA ! appsink name=sink max-buffers=2 drop=true";
        // 22 Dec 2026 (V-Server crash): files and streams are scaled to at most 3840x2160 before they reach the wall.
        // An 8K video (7680x4320) is 132 MB a frame in BGRA, sixty times a second: it stalled the engine loop and ran it
        // out of memory. No display of a wall window needs more than 4K; the aspect ratio is kept.
        const std::string vtailBig = " ! videoconvert ! videoscale name=scl ! capsfilter name=fit caps=\"" + std::string(kBig) + "\""
                                     " ! queue max-size-buffers=3 ! videoconvert ! video/x-raw,format=BGRA ! appsink name=sink max-buffers=2 drop=true";
        // Live pictures someone controls (operator PCs, SRT streams): a slow conversion drops old frames instead of
        // letting the delay grow (with the queue above full, the stream backed up and control lagged by seconds).
        const std::string vtailLive = " ! queue max-size-buffers=2 leaky=downstream ! videoconvert" + fit + " ! videoconvert ! video/x-raw,format=BGRA ! appsink name=sink max-buffers=1 drop=true";
        if (def_.type == "hdmi") {
            // Capture inputs: "decklink:N" (Blackmagic, through its own SDK), "dshow:<name>" (cards whose driver is
            // DirectShow only), otherwise the Windows Media Foundation device name (Magewell, AVerMedia, USB...).
            std::string p;
            const bool deck = startsWith(uri, "decklink:");
            if (deck) p = "decklinkvideosrc device-number=" + std::to_string(std::max(0, atoi(uri.c_str() + 9))) + " mode=auto connection=auto";
            else if (startsWith(uri, "dshow:")) p = "dshowvideosrc device-name=" + quote(uri.substr(6));
            else p = captureElement(uri);
            // 22 Dec 2026: without a size, Media Foundation takes the first format the driver lists; the Magewell Pro
            // Capture Quad gave 2048x2048 (the driver scales to any size). Ask for the card's normal size first
            // (3840x2160 on 4K cards, else 1920x1080); every third attempt takes whatever the driver offers, so a
            // card that does not have that size still works.
            if (!deck && capTry_ % 3 != 2) {
                std::string low = uri; for (auto& c : low) c = char(tolower((unsigned char)c));
                const bool k4 = low.find("4k") != std::string::npos || low.find("uhd") != std::string::npos;
                p += std::string(" ! video/x-raw,") + (yuv_ ? "format=YUY2," : "") + (k4 ? "width=3840,height=2160" : "width=1920,height=1080");
            } else if (!deck && yuv_) p += " ! video/x-raw,format=YUY2";
            // 2 Jan 2027: YUY2 is asked of the card by name. Left to itself, Media Foundation handed over 24-bit colour (BGR),
            // which the processor then had to convert. A card that has no YUY2 gives an error at once, and the next
            // attempt takes the picture as before (yuvBad_). Blackmagic cards send UYVY; that is turned into YUY2 here.
            // 2 Jan 2027: the card's own format (YUY2, two bytes a pixel) goes to the wall as it is; the graphics card turns
            // it into colours (yuv.h). Before, every picture was turned into four bytes a pixel here, on the processor.
            const std::string vtailYuv = " ! videoconvert" + fit + " ! queue max-size-buffers=3 ! videoconvert ! video/x-raw,format=YUY2 ! appsink name=sink max-buffers=2 drop=true";
            p += " ! queue max-size-buffers=2 leaky=downstream" + (yuv_ ? vtailYuv : vtail) + " sync=false";
            if (withAudio() && !noAudio_) {
                if (deck && def_.audioDevice == "embedded")   // sound carried in the SDI/HDMI signal
                    p += " decklinkaudiosrc device-number=" + std::to_string(std::max(0, atoi(uri.c_str() + 9))) + " ! queue max-size-time=200000000 leaky=downstream" + audioTail();
                else if (def_.audioDevice != "embedded")
                    p += " wasapi2src device=" + quote(def_.audioDevice) + " low-latency=true ! queue max-size-time=200000000 leaky=downstream" + audioTail();
            }
            return p;
        }
        if (def_.type == "desktop")  // two ways to get the picture out of the GPU; the second is tried if the first fails
            return capture_ + (deskTry_ % 2 == 0 ? " ! d3d11download" : " ! d3d11convert ! video/x-raw(memory:D3D11Memory),format=BGRA ! d3d11download") +
                   " ! queue max-size-buffers=2 leaky=downstream" + vtail + " sync=false";
        if (def_.type == "airplay") {
            // The AirPlay helper (uxplay.exe) sends the phone's decrypted H.264 as RTP to this local port.
            int port = atoi(uri.c_str()); if (port <= 0) port = 5300;
            return "udpsrc address=127.0.0.1 port=" + std::to_string(port) + " buffer-size=4194304"
                   " caps=\"application/x-rtp,media=video,clock-rate=90000,encoding-name=H264,payload=96\""
                   " ! rtpjitterbuffer latency=60 drop-on-latency=true ! rtph264depay ! h264parse ! decodebin" + vtail + " sync=false";
        }
        if (def_.type == "sender") {
            // 1.5 operator node: the Hipersign Operator app on an operator PC sends H.264 in MPEG-TS over SRT to this UDP
            // port, encrypted with the source's passphrase. The engine waits as the listener; when the PC stops or goes
            // away the stream ends and the pipeline waits again.
            int port = atoi(uri.c_str()); if (port <= 0) port = 9100;
            // Always the short SRT buffer: operator screens are on the LAN and people control them from the wall.
            std::string p = "srtsrc uri=" + quote("srt://:" + std::to_string(port) + "?mode=listener") + " latency=120 wait-for-connection=true";
            if (!def_.secret.empty()) p += " passphrase=" + quote(def_.secret) + " pbkeylen=16";
            return p + " ! tsdemux ! h264parse ! decodebin" + vtailLive + " sync=false";
        }
        if (def_.type == "media")
            return "filesrc location=" + quote(uri) + " ! decodebin name=d d." + vtailBig + " sync=true d." + audioTail();
        if (startsWith(uri, "srt://")) {
            // 1.5 display node player (and SRT streams in general): H.264 in MPEG-TS over SRT, played as it arrives.
            // SRT hands each packet over at its send time + the latency, so every node of a wall shows a frame together.
            std::string p = "srtsrc uri=" + quote(uri) + " latency=" + (def_.lowLatency ? "120" : "300") + " wait-for-connection=true";
            if (!def_.secret.empty()) p += " passphrase=" + quote(def_.secret) + " pbkeylen=16";
            return p + " ! tsdemux ! h264parse ! decodebin" + vtailLive + " sync=false";
        }
        if (startsWith(uri, "rtsp://") || startsWith(uri, "rtsps://")) {
            std::string proto = def_.transport == "UDP" ? "udp" : "tcp";
            const std::string cred = def_.user.empty() ? "" : " user-id=" + quote(def_.user) + " user-pw=" + quote(def_.secret);
            return "rtspsrc location=" + quote(uri) + cred + " latency=" + (def_.lowLatency ? "80" : "500") + " protocols=" + proto +
                   " drop-on-latency=true ! decodebin" + vtailBig + " sync=false";
        }
        bool http = startsWith(uri, "http");
        return "uridecodebin uri=" + quote(uri) + " name=d d." + vtailBig + (http ? " sync=true" : " sync=false") + " d." + audioTail();
    }

    void run() {
        // 22 Dec 2026: an exception in this thread (out of memory for a frame, a bad caps value) used to reach
        // std::terminate, which ends the whole engine with 0xC0000409. Now the source reports it and tries again.
        for (int round = 0; !stop_; ++round) {
            try { runOnce(); return; }
            catch (const std::exception& e) { set("error", std::string("Stopped: ") + e.what()); logLine(def_.name + ": stopped by an error (" + e.what() + "); trying again"); }
            catch (...) { set("error", "Stopped by an error"); logLine(def_.name + ": stopped by an unknown error; trying again"); }
            for (int i = 0; i < std::min(300, 20 * (round + 1)) && !stop_; ++i) std::this_thread::sleep_for(std::chrono::milliseconds(100));
        }
    }
    void runOnce() {
        Api& a = api();
        if (!a.ok) { set("unsupported", "Install the GStreamer runtime to play video (" + a.why + ")"); return; }
        int attempt = 0;
        bool useBackup = false;
        if (withAudio() && def_.audioOut.empty()) {
            bool com = SUCCEEDED(CoInitializeEx(nullptr, COINIT_MULTITHREADED));
            if (listAudioDevices(false).empty()) { noAudio_ = true; logLine(def_.name + ": no sound output on this PC, playing without sound"); }
            if (com) CoUninitialize();
        }
        while (!stop_) {
            std::string uri = useBackup && !def_.backup.empty() ? def_.backup : def_.uri;
            if (!again_) set(attempt == 0 ? "connecting" : "reconnecting", useBackup ? "Trying backup address" : "Attempt " + std::to_string(attempt + 1));
            uint64_t before = frameSeq();
            bool triedAudio = withAudio() && !noAudio_;
            again_ = false;
            std::string why = play(uri);
            if (stop_) break;
            if (again_) { attempt = 0; continue; }   // a looping video starting again: no error, no wait
            if (def_.type == "sender") {   // 1.5: the operator PC stopped: listen again at once, nothing to report
                logLine(def_.name + ": " + why);
                for (int i = 0; i < 5 && !stop_; ++i) std::this_thread::sleep_for(std::chrono::milliseconds(100));
                continue;
            }
            if (def_.type == "desktop" && frameSeq() == before) ++deskTry_;
            // No picture at all while the sound branch was on: the audio output may be missing or busy
            // (no speakers on the controller, unplugged HDMI audio). Retry once without sound; if the
            // picture then plays, this source stays silent rather than going dark.
            if (triedAudio && frameSeq() == before) {
                noAudio_ = true;
                uint64_t b2 = frameSeq();
                std::string why2 = play(uri);
                if (stop_) break;
                if (frameSeq() != b2) {
                    logLine(def_.name + ": playing without sound (" + why + ")");
                    why = why2;
                } else {
                    noAudio_ = false;  // not a sound problem; keep sound for the next attempt
                }
            }
            ++attempt;
            if (!def_.backup.empty()) useBackup = !useBackup;
            set(def_.type == "hdmi" || def_.type == "desktop" ? "nosignal" : "reconnecting", why);
            if (def_.type == "hdmi") ++capTry_;
            // 22 Dec 2026: a capture input without a signal is opened again after 5 s, 10 s, 20 s, then once a minute,
            // not every few seconds for ever: closing and reopening a capture source is where the engine crashed.
            int waitSec = def_.reconnectSec;
            if (def_.type == "hdmi") waitSec = std::min(60, std::max(def_.reconnectSec, 5) << std::min(attempt - 1, 4));
            if (def_.type != "hdmi" || attempt <= 3 || attempt % 10 == 0) logLine(def_.name + ": " + why + (def_.type == "hdmi" ? " (next try in " + std::to_string(waitSec) + " s)" : ""));
            for (int i = 0; i < waitSec * 10 && !stop_; ++i) std::this_thread::sleep_for(std::chrono::milliseconds(100));
        }
    }

    // Plays until error or stop. Returns the reason it stopped.
    std::string play(const std::string& uri) {
        Api& a = api();
        if (def_.type == "desktop") { std::string why; if (!resolveDesktop(why)) return why; }
        yuv_ = def_.type == "hdmi" && yuvCapture() && !yuvBad_;
        int csW = 0, csH = 0;
        GError* err = nullptr;
        GstElement* pipe = a.parse_launch(pipeline(uri).c_str(), &err);
        if (err) { std::string m = err->message ? err->message : "parse error"; a.error_free(err); if (pipe) a.object_unref(pipe); return m; }
        if (!pipe) return "could not build pipeline";
        GstElement* sink = a.bin_get_by_name(pipe, "sink");
        GstElement* vol = a.bin_get_by_name(pipe, "vol");
        GstElement* fitEl = a.bin_get_by_name(pipe, "fit");
        GstElement* sclEl = a.bin_get_by_name(pipe, "scl");
        int appliedWant = -1, nativeW = 0, nativeH = 0;   // -1: the pipeline's own size
        const bool big = pipeline(uri).find(kBig) != std::string::npos;
        int appliedOn = -1; double appliedLevel = -1;
        GstBus* bus = a.get_bus(pipe);
        a.set_state(pipe, GST_STATE_PLAYING);
        std::string why;
        auto lastFrame = std::chrono::steady_clock::now();
        // A still desktop sends no new frames, and nor does a phone whose screen is not changing (AirPlay).
        bool live = def_.type != "media" && def_.type != "desktop" && def_.type != "airplay" && def_.type != "sender";
        if (def_.type == "airplay") set("nosignal", "Waiting for an iPhone, iPad or Mac (AirPlay)");
        if (def_.type == "sender") set("nosignal", "Waiting for the operator PC (Hipersign Operator \xE2\x86\x92 Send to wall)");
        bool paused = false, ended = false;
        // 1.1: play a looping video again from the start. A seek right after the end is refused by some files
        // (and some leave the pipeline waiting for ever), so fall back to stopping and starting the pipeline.
        // If the seek is refused, the pipeline is built again (play() returns with again_ set).
        auto rewind = [&]() -> bool {
            lastFrame = std::chrono::steady_clock::now();
            return a.seek_simple(pipe, GST_FORMAT_TIME, GST_SEEK_FLAG_FLUSH | GST_SEEK_FLAG_KEY_UNIT, 0) != 0;
        };
        bool gotFrame = false;
        while (!stop_) {
            if ((paused || ended) && !hasCmd()) { std::this_thread::sleep_for(std::chrono::milliseconds(50)); continue; }
            if (GstSample* smp = a.try_pull(sink, 100ull * 1000 * 1000)) {  // 100 ms
                GstCaps* caps = a.sample_caps(smp);
                GstStructure* st = caps ? a.caps_structure(caps, 0) : nullptr;
                int w = 0, h = 0;
                if (st) { a.structure_int(st, "width", &w); a.structure_int(st, "height", &h); }
                GstBuffer* buf = a.sample_buffer(smp);
                GstMapInfo mi{};
                if (buf && w > 0 && h > 0 && a.buffer_map(buf, &mi, GST_MAP_READ)) {
                    const int bpp = yuv_ ? 2 : 4;
                    size_t need = size_t(w) * h * bpp;
                    if (yuv_ && (w != csW || h != csH)) {   // the colour space, from the caps (once per size)
                        csW = w; csH = h;
                        if (char* t = st ? a.structure_string(st) : nullptr) { cs_ = yuvColourSpace(t, nativeH > 0 ? nativeH : h); a.gfree(t); }
                    }
                    if (mi.size >= need && !(yuv_ && (w & 1))) {
                        // Capture cards and USB HDMI sticks often send a solid colour when no cable is connected.
                        // A picture that stays one flat colour for 5 s counts as "no signal" (it is still shown).
                        bool blank = false;
                        if (def_.type == "hdmi") {
                            if (blankCheck(mi.data, w, h, bpp)) { if (!blankSince_) blankSince_ = nowSeconds(); }
                            else blankSince_ = 0;
                            blank = blankSince_ && nowSeconds() - blankSince_ > 5;
                        }
                        // 1 Jan 2027: copied before the lock is taken. The wall waited for this copy (8 MB) to finish.
                        back_.assign(mi.data, mi.data + need);
                        std::lock_guard<std::mutex> g(mu_);
                        ++made_; if (fresh_ && !shared_) ++missed_;   // the wall had not taken the last one yet
                        std::swap(frame_.pixels, back_);
                        frame_.w = w; frame_.h = h; frame_.fmt = yuv_ ? kFmtYuy2 : kFmtBgra; frame_.cs = cs_; ++frame_.seq; fresh_ = true;
                        if (blank) { state_ = "nosignal"; detail_ = "No signal (blank picture)"; }
                        // A capture input made smaller for its window still reports the size of its signal.
                        else { const bool own = def_.type == "hdmi" && nativeW > 0 && nativeH > 0; state_ = "playing"; detail_ = std::to_string(own ? nativeW : w) + "\xC3\x97" + std::to_string(own ? nativeH : h); }
                    }
                    a.buffer_unmap(buf, &mi);
                }
                a.mini_unref(smp);
                lastFrame = std::chrono::steady_clock::now(); gotFrame = true;
            }
            if (yuv_ && !yuvCapture()) { why = "taken in full colour again"; break; }
            if (fitEl && gotFrame) applyWant(fitEl, sclEl, big, appliedWant, nativeW, nativeH);
            if (vol) {
                int on = audioOn_ ? 1 : 0; double lv = audioLevel_;
                if (on != appliedOn || std::fabs(lv - appliedLevel) > 0.005) {
                    a.object_set(vol, "mute", int(!on), "volume", lv, nullptr);
                    appliedOn = on; appliedLevel = lv;
                }
            }
            // 1.2 sound meter: "level" messages carry peak=(double){ -12.3, -14.0 } per channel.
            while (GstMessage* lm = a.bus_pop(bus, 0, GST_MESSAGE_ELEMENT)) {
                if (GstStructure* st = a.message_structure(lm)) {
                    if (char* txt = a.structure_string(st)) {
                        std::string sTxt(txt); a.gfree(txt);
                        auto p = sTxt.find("peak=(double){");
                        if (sTxt.rfind("level", 0) == 0 && p != std::string::npos) {
                            double best = -200; const char* c = sTxt.c_str() + p + 14;
                            while (*c && *c != '}') { char* e = nullptr; double v = strtod(c, &e); if (e == c) { ++c; continue; } best = std::max(best, v); c = e; }
                            peak_ = int(std::max(-100.0, best)); peakAt_ = nowSeconds();
                        }
                    }
                }
                a.mini_unref(lm);
            }
            if (GstMessage* m = a.bus_pop(bus, 0, GST_MESSAGE_ERROR)) {
                GError* e = nullptr; char* dbg = nullptr;
                a.parse_error(m, &e, &dbg);
                why = e && e->message ? e->message : "stream error";
                // GStreamer's own detail (which element, why) goes to the engine log for support.
                if (dbg && *dbg) logLine(def_.name + ": " + why + " [" + std::string(dbg).substr(0, 400) + "]");
                if (e) a.error_free(e);
                if (dbg) a.gfree(dbg);
                a.mini_unref(m);
                break;
            }
            // Video controls from the console: play again, pause, play.
            if (std::string c = takeCmd(); !c.empty()) {
                if (c == "restart") { a.set_state(pipe, GST_STATE_PLAYING); a.seek_simple(pipe, GST_FORMAT_TIME, GST_SEEK_FLAG_FLUSH | GST_SEEK_FLAG_KEY_UNIT, 0); paused = false; ended = false; set("playing", detail()); }
                else if (c == "pause" && !ended) { a.set_state(pipe, GST_STATE_PAUSED); paused = true; set("paused", "Paused"); }
                else if (c == "play") {
                    if (ended) a.seek_simple(pipe, GST_FORMAT_TIME, GST_SEEK_FLAG_FLUSH | GST_SEEK_FLAG_KEY_UNIT, 0);
                    a.set_state(pipe, GST_STATE_PLAYING); paused = false; ended = false; set("playing", detail());
                }
            }
            if (GstMessage* m = a.bus_pop(bus, 0, GST_MESSAGE_EOS)) {
                a.mini_unref(m);
                if (def_.type == "sender") { why = "the operator PC stopped sending"; break; }   // listen again
                if (!live && def_.loop) { if (rewind()) continue; again_ = true; why = "loop"; break; }  // loop files
                if (!live) { ended = true; set("ended", "Finished (showing the last picture)"); continue; }   // play once: hold the last frame
                why = "stream ended"; break;
            }
            // A looping video that has stopped giving pictures (no end message, or a rewind that did nothing) starts
            // again from the beginning; after a few tries the pipeline is rebuilt like a failed stream.
            // QA: some videos hold one picture for several seconds (slides made into a video), so a pause in pictures
            // only counts as the end when the player is at the end, or after 20 s if the length is not known.
            if (def_.type == "media" && def_.loop && gotFrame && !paused && !ended) {
                const auto quiet = std::chrono::steady_clock::now() - lastFrame;
                if (quiet > std::chrono::seconds(3)) {
                    int64_t pos = -1, dur = -1;
                    a.query_position(pipe, GST_FORMAT_TIME, &pos); a.query_duration(pipe, GST_FORMAT_TIME, &dur);
                    const bool atEnd = dur > 0 && pos >= 0 && pos >= dur - 500000000LL;
                    if (atEnd || quiet > std::chrono::seconds(20)) {
                        logLine(def_.name + (atEnd ? ": at the end without an end message, playing it again" : ": no new picture for 20 s, playing it again"));
                        again_ = true; why = "loop"; break;
                    }
                }
            }
            // A live source that stops sending frames for 10 s is treated as lost.
            // 22 Dec 2026: capture cards get 30 s (a card switching signal formats can pause for several seconds).
            if (live && def_.type == "hdmi" && std::chrono::steady_clock::now() - lastFrame > std::chrono::seconds(30)) { why = "no frames for 30 s"; break; }
            if (live && def_.type != "hdmi" && std::chrono::steady_clock::now() - lastFrame > std::chrono::seconds(10)) { why = "no frames for 10 s"; break; }
        }
        a.set_state(pipe, GST_STATE_NULL);
        if (bus) a.object_unref(bus);
        if (sink) a.object_unref(sink);
        if (vol) a.object_unref(vol);
        if (fitEl) a.object_unref(fitEl);
        if (sclEl) a.object_unref(sclEl);
        a.object_unref(pipe);
        // A card or driver that cannot give YUY2 (no picture came at all): the next attempt takes it as before.
        if (yuv_ && !gotFrame && !why.empty() && !stop_) { yuvBad_ = true; logLine(def_.name + ": no picture as YUY2 (" + why + "); taken in full colour from now on"); }
        return why.empty() ? "stopped" : why;
    }

    // Gives the "fit" step the size the wall asks for (setWant). The source's own size is read from the step's input,
    // so the shape is kept; nothing is made larger than the source. A change is applied while the picture plays.
    // 1 Jan 2027: read before the scaling. It was read after it, so an input that had been made small for a preview
    // (176x100) was taken for a small one: its size was shown wrong, and a medium window got it at full size again.
    void applyWant(GstElement* fitEl, GstElement* sclEl, bool big, int& applied, int& nw, int& nh) {
        Api& a = api();
        const int want = want_;
        if (want == applied && nw > 0) return;
        if (void* pad = a.get_static_pad(sclEl ? sclEl : fitEl, "sink")) {
            if (GstCaps* c = a.pad_current_caps(pad)) {
                if (GstStructure* st = a.caps_structure(c, 0)) { int w = 0, h = 0; a.structure_int(st, "width", &w); a.structure_int(st, "height", &h); if (w > 0 && h > 0) { nw = w; nh = h; }
                    // 2 Jan 2027: what a capture card really sends (format, size, rate), once per start: each input costs the V-Server far
                    // more of the processor than its conversion should.
                    if (def_.type == "hdmi" && !saidCaps_) if (char* t = a.structure_string(st)) { saidCaps_ = true; logLine(def_.name + ": the card sends " + std::string(t).substr(0, 260)); a.gfree(t); } }
                a.mini_unref(c);
            }
            a.object_unref(pad);
        }
        if (nw <= 0 || nh <= 0) return;   // not known yet: next time
        std::string caps;
        int ow = 0, oh = 0;
        if (want > 0) {
            int lim = nw; if (big) lim = std::min(lim, std::max(16, int(int64_t(nw) * std::min(3840.0 / nw, 2160.0 / nh) + 0.5)));
            if (want < lim * 9 / 10) {
                ow = std::max(64, (want + 7) / 8 * 8);
                oh = std::max(16, int(int64_t(ow) * nh / nw + 1) / 2 * 2);
                caps = "video/x-raw,width=" + std::to_string(ow) + ",height=" + std::to_string(oh);
            }
        }
        if (caps.empty()) caps = big ? kBig : "video/x-raw";
        if (GstCaps* c = a.caps_from_string(caps.c_str())) { a.object_set(fitEl, "caps", c, nullptr); a.mini_unref(c); }
        if (want != applied && (applied > 0 || ow > 0)) logLine(def_.name + ": picture size for the wall " + (ow ? std::to_string(ow) + "x" + std::to_string(oh) : std::string("as sent")) + " (source " + std::to_string(nw) + "x" + std::to_string(nh) + ")");
        applied = want;
    }

    SourceDef def_;
    std::string capture_;
    double blankSince_ = 0;
    // True when 64 samples across the picture are all within a few levels of each other.
    static bool blankCheck(const uint8_t* p, int w, int h, int bpp) {
        int lo = 255 * 3, hi = 0;
        for (int y = 0; y < 8; ++y)
            for (int x = 0; x < 8; ++x) {
                const uint8_t* q = p + (size_t(h * (2 * y + 1) / 16) * w + size_t(w * (2 * x + 1) / 16)) * bpp;
                int v = bpp == 2 ? q[0] * 3 : q[0] + q[1] + q[2];   // YUY2: the brightness byte
                lo = std::min(lo, v); hi = std::max(hi, v);
            }
        return hi - lo <= 12;
    }
    int deskTry_ = 0;
    bool yuv_ = false, yuvBad_ = false; int cs_ = 0;   // 2 Jan 2027: this input hands over YUY2 (see pipeline())
    int capTry_ = 0;   // 22 Dec 2026: capture attempts (every third one takes the driver's own size)
    std::thread th_;
    std::atomic<bool> stop_{false};
    // 1.0 video controls
    std::mutex cmdMu_; std::string cmd_;
    std::string takeCmd() { std::lock_guard<std::mutex> g(cmdMu_); std::string c; c.swap(cmd_); return c; }
    bool hasCmd() { std::lock_guard<std::mutex> g(cmdMu_); return !cmd_.empty(); }
public:
    bool controllable() const override { return def_.type == "media"; }
    void input(const json& ev) override {
        if (def_.type != "media") return;
        std::string k = ev.value("k", "");
        if (k == "restart" || k == "pause" || k == "play") { std::lock_guard<std::mutex> g(cmdMu_); cmd_ = k; }
    }
private:
    std::atomic<bool> audioOn_{false};
    std::atomic<bool> noAudio_{false};
    bool saidCaps_ = false;
    bool again_ = false;   // play() ended only to play a looping video again from the start
    uint64_t frameSeq() const { std::lock_guard<std::mutex> g(mu_); return frame_.seq; }
    std::atomic<double> audioLevel_{0.8};
    std::atomic<int> peak_{-100}; std::atomic<double> peakAt_{0};
public:
    int audioPeak() const override { return nowSeconds() - peakAt_ < 1.5 ? int(peak_) : -100; }
private:
    mutable std::mutex mu_;
    Frame frame_;
    std::vector<uint8_t> back_;        // the next picture, filled by the source's own thread
    bool fresh_ = false, shared_ = false;
    uint64_t made_ = 0, missed_ = 0;   // a picture not taken yet; read by several sources (copies, not swaps)
    std::atomic<int> want_{-1};
    std::string state_ = "connecting", detail_;
    static constexpr const char* kBig = "video/x-raw,width=[16,3840],height=[16,2160]";
};

class UnsupportedSource : public LiveSource {
public:
    explicit UnsupportedSource(std::string why) : why_(std::move(why)) {}
    bool latest(Frame&, uint64_t) override { return false; }
    std::string state() const override { return "unsupported"; }
    std::string detail() const override { return why_; }
private:
    std::string why_;
};

}  // namespace

bool gstAvailable() { return api().ok; }
// 0.8 hardware check: which GStreamer elements this PC has (hardware decoders, capture routes).
json gstElements() {
    json o = json::object();
    Api& a = api(); if (!a.ok) return o;
    for (const char* n : {"d3d11h264dec", "d3d11h265dec", "nvh264dec", "nvh265dec", "qsvh264dec", "mfvideosrc", "dshowvideosrc", "decklinkvideosrc", "rtspsrc", "srtsrc", "d3d11screencapturesrc"}) {
        void* f = a.factory_find(n);
        o[n] = f != nullptr;
        if (f) a.object_unref(f);
    }
    return o;
}
std::string gstStatus() { return api().why; }

// ---- 22 Dec 2026 (V-Server crash): capture channels are opened once and closed off the drawing thread ----
// On the V-Server, seven input entries pointed at four Magewell channels (one channel four times), and the console's
// live pictures opened and closed every one of them every few seconds. Each close ran on the drawing thread (the
// "Slow engine loop" of 3 to 7 s) and the close-and-reopen of a Media Foundation capture source is where the engine
// crashed. Now: one pipeline per physical channel, shared by every source and window that shows it; it stays open
// for 2 minutes after the last one lets go; and sources are always destroyed on a background thread.
namespace {
struct Reaper {
    std::mutex mu; std::condition_variable cv; std::vector<std::shared_ptr<LiveSource>> q;
    struct Shared {
        std::shared_ptr<LiveSource> src; int users = 0; double idleSince = 0;
        std::map<const void*, int> wants;   // 31 Dec 2026: the width each reader needs (-1 = the source's own size)
        void apply() {
            int w = 0;
            for (auto& [who, v] : wants) { if (v <= 0) { w = -1; break; } w = std::max(w, v); }
            if (src && !wants.empty()) src->setWant(w);
        }
    };
    std::map<std::string, Shared> caps;
    Reaper() { std::thread([this] { loop(); }).detach(); }
    void loop() {
        for (;;) {
            std::vector<std::shared_ptr<LiveSource>> doomed;
            {
                std::unique_lock<std::mutex> g(mu);
                cv.wait_for(g, std::chrono::seconds(1), [&] { return !q.empty(); });
                doomed.swap(q);
                const double now = nowSeconds();
                for (auto it = caps.begin(); it != caps.end();)
                    if (it->second.users == 0 && now - it->second.idleSince > 120) { doomed.push_back(std::move(it->second.src)); it = caps.erase(it); }
                    else ++it;
            }
            doomed.clear();   // the destructors (pipeline to NULL, thread join) run here, not on the drawing thread
        }
    }
};
Reaper& reaper() { static Reaper* r = new Reaper(); return *r; }   // never destroyed: lives as long as the engine

// 2 Jan 2027: capture channels open now (also those nobody shows, kept for 2 minutes) and the pictures they have made.
class SharedCapture : public LiveSource {
public:
    // Made with the reaper's lock held (makeGstSource).
    // 31 Dec 2026 (14 inputs, engine at 9 to 20 pictures a second): pictures are copied only while a channel really has
    // several readers (it was always), and the size the wall needs now reaches the capture channel. Before, every small
    // preview on the Sources page was converted at full size, sixty times a second.
    SharedCapture(std::string key, Reaper::Shared& sh) : key_(std::move(key)), s_(sh.src) {
        if (++sh.users > 1) s_->shareOut();
        sh.wants[this] = -1; sh.apply();
    }
    ~SharedCapture() override {
        Reaper& r = reaper(); std::lock_guard<std::mutex> g(r.mu);
        auto it = r.caps.find(key_);
        if (it != r.caps.end() && it->second.src == s_) {
            it->second.wants.erase(this); it->second.apply();
            if (--it->second.users == 0) it->second.idleSince = nowSeconds();
            else if (it->second.users == 1) s_->shareEnd();   // 1 Jan 2027: a channel read twice for a moment (a layout change) was copied for ever after
        }
        r.q.push_back(std::move(s_)); r.cv.notify_one();
    }
    bool latest(Frame& out, uint64_t haveSeq) override { return s_->latest(out, haveSeq); }
    void setWant(int width) override {
        Reaper& r = reaper(); std::lock_guard<std::mutex> g(r.mu);
        auto it = r.caps.find(key_);
        if (it != r.caps.end() && it->second.src == s_) { it->second.wants[this] = width; it->second.apply(); }
    }
    std::string state() const override { return s_->state(); }
    std::string detail() const override { return s_->detail(); }
    void setAudio(bool on, double level) override { s_->setAudio(on, level); }
    bool hasAudio() const override { return s_->hasAudio(); }
    int audioPeak() const override { return s_->audioPeak(); }
    bool closeOffThread() const override { return true; }
    void counters(uint64_t& made, uint64_t& missed) const override { s_->counters(made, missed); }
private:
    std::string key_; std::shared_ptr<LiveSource> s_;
};
}  // namespace

void captureFigures(int& open, uint64_t& made) {
    Reaper& r = reaper(); std::lock_guard<std::mutex> g(r.mu); open = 0; made = 0;
    for (auto& [k, c] : r.caps) if (c.src) { uint64_t m = 0, x = 0; c.src->counters(m, x); ++open; made += m; }
}
void retireSource(std::unique_ptr<LiveSource> s) {
    if (!s) return;
    if (!s->closeOffThread()) { s.reset(); return; }   // web pages, pictures and the rest close here, as before
    Reaper& r = reaper(); std::lock_guard<std::mutex> g(r.mu);
    r.q.push_back(std::shared_ptr<LiveSource>(std::move(s))); r.cv.notify_one();
}

std::unique_ptr<LiveSource> makeGstSource(const SourceDef& d) {
    if (d.type != "hdmi") return std::make_unique<GstSource>(d);
    // The same channel with the same sound settings is the same pipeline, whatever the source entry is called.
    std::string key = d.uri + "\x1f" + d.audioDevice + "\x1f" + d.audioOut + "\x1f" + std::to_string(d.audioDelay);
    Reaper& r = reaper(); std::lock_guard<std::mutex> g(r.mu);
    auto& sh = r.caps[key];
    if (!sh.src) sh.src = std::make_shared<GstSource>(d);
    return std::make_unique<SharedCapture>(key, sh);
}
std::unique_ptr<LiveSource> makeUnsupported(const std::string& why) { return std::make_unique<UnsupportedSource>(why); }

std::unique_ptr<LiveSource> makeSource(const SourceDef& d) {
    if (d.type == "web" || d.type == "document" || d.type == "share" || d.type == "welcome") return makeWebSource(d);
    if (d.type == "desktop" && startsWith(d.uri, "window:")) return makeWindowGrabSource(d);
    if (d.type == "desktop" && startsWith(d.uri, "wgc:")) return makeWgcWindowSource(d);
    if (d.type == "miracast") return makeMiracastSource(d);
    if (d.type == "vnc") return makeVncSource(d);
    if (d.type == "rdp") return makeRdpSource(d);
    return makeGstSource(d);
}

// Titles of the application windows on this PC, for the "This PC" source form.
std::vector<std::string> listWindowTitles() {
    std::vector<std::string> out;
    EnumWindows([](HWND h, LPARAM lp) -> BOOL {
        auto* v = reinterpret_cast<std::vector<std::string>*>(lp);
        if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) || v->size() >= 40) return TRUE;
        wchar_t cls[64]; GetClassNameW(h, cls, 64);
        if (wcsncmp(cls, L"HipersignWall", 13) == 0 || wcscmp(cls, L"Progman") == 0 || wcscmp(cls, L"Shell_TrayWnd") == 0) return TRUE;
        wchar_t t[256]; int n = GetWindowTextW(h, t, 256);
        if (n > 0) v->push_back(narrow(std::wstring(t, size_t(n))));
        return TRUE;
    }, reinterpret_cast<LPARAM>(&out));
    std::sort(out.begin(), out.end());
    return out;
}

// Capture inputs as Windows sees them (Magewell cards appear here, as does a webcam on an office PC).
std::vector<std::string> listCaptureDevices() {
    int decks = 0;
    std::vector<std::string> out;
    for (const CapEntry& e : captureEntries(&decks)) out.push_back((e.dshow ? "dshow:" : "") + e.name);
    for (int i = 0; i < decks; ++i) out.push_back("decklink:" + std::to_string(i));
    return out;
}

// Windows audio endpoints: capture (HDMI audio from the Magewell cards, line-in, mic) or render (outputs).
std::vector<std::pair<std::string, std::string>> listAudioDevices(bool capture) {
    std::vector<std::pair<std::string, std::string>> out;
    IMMDeviceEnumerator* en = nullptr;
    if (FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, __uuidof(IMMDeviceEnumerator), reinterpret_cast<void**>(&en)))) return out;
    IMMDeviceCollection* col = nullptr;
    if (SUCCEEDED(en->EnumAudioEndpoints(capture ? eCapture : eRender, DEVICE_STATE_ACTIVE, &col))) {
        UINT n = 0; col->GetCount(&n);
        for (UINT i = 0; i < n; ++i) {
            IMMDevice* dev = nullptr;
            if (FAILED(col->Item(i, &dev))) continue;
            LPWSTR id = nullptr; IPropertyStore* ps = nullptr; PROPVARIANT pv; PropVariantInit(&pv);
            if (SUCCEEDED(dev->GetId(&id)) && SUCCEEDED(dev->OpenPropertyStore(STGM_READ, &ps)) && SUCCEEDED(ps->GetValue(PKEY_Device_FriendlyName, &pv)) && pv.vt == VT_LPWSTR)
                out.emplace_back(narrow(id), narrow(pv.pwszVal));
            PropVariantClear(&pv);
            if (ps) ps->Release();
            if (id) CoTaskMemFree(id);
            dev->Release();
        }
        col->Release();
    }
    en->Release();
    return out;
}

// ---------- 1.3 recording ----------
namespace {

std::string fwd(std::string s) { for (char& c : s) if (c == '\\') c = '/'; return s; }

// Encoders in order of preference. Each is tried once on a tiny test picture; the result is kept for the run.
struct EncChoice { const char* element; std::string props; };
std::vector<EncChoice> encoderList(int fps, int kbps) {
    const std::string g = std::to_string(std::max(1, fps * 2)), b = std::to_string(kbps);
    return {
        {"nvh264enc", "bitrate=" + b + " gop-size=" + g},
        {"nvd3d11h264enc", "bitrate=" + b + " gop-size=" + g},
        {"qsvh264enc", "bitrate=" + b + " gop-size=" + g},
        {"mfh264enc", "bitrate=" + b + " gop-size=" + g},
        {"x264enc", "bitrate=" + b + " key-int-max=" + g + " speed-preset=veryfast tune=zerolatency"},
    };
}

bool encoderWorks(const EncChoice& e) {
    static std::mutex mu; static std::map<std::string, bool> known;
    std::lock_guard<std::mutex> g(mu);
    const std::string k = std::string(e.element) + " " + e.props;   // the same encoder with other settings is tried on its own
    auto it = known.find(k);
    if (it != known.end()) return it->second;
    Api& a = api();
    bool ok = false;
    if (a.factory_find(e.element)) {
        std::string desc = "videotestsrc num-buffers=10 ! video/x-raw,width=640,height=360,framerate=25/1 ! videoconvert ! video/x-raw,format=NV12 ! " +
                           std::string(e.element) + " " + e.props + " ! h264parse ! fakesink";
        GError* err = nullptr;
        GstElement* p = a.parse_launch(desc.c_str(), &err);
        if (err) { a.error_free(err); }
        if (p) {
            GstBus* bus = a.get_bus(p);
            a.set_state(p, GST_STATE_PLAYING);
            for (int i = 0; i < 80; ++i) {
                if (GstMessage* m = a.bus_pop(bus, 0, GST_MESSAGE_ERROR)) { a.mini_unref(m); break; }
                if (GstMessage* m = a.bus_pop(bus, 100'000'000ull, GST_MESSAGE_EOS)) { a.mini_unref(m); ok = true; break; }
            }
            a.set_state(p, GST_STATE_NULL);
            a.object_unref(bus); a.object_unref(p);
        }
    }
    logLine(std::string("Video encoder ") + e.element + (e.props.find("low") != std::string::npos ? " (low delay)" : "") + (ok ? ": works" : ": not usable here"));
    return known[k] = ok;
}

class GstWriter : public VideoWriter {
public:
    // 1.5 display node: the same frames, encoded for low delay and served as MPEG-TS over SRT (listener on `port`,
    // AES with `pass`). The node player connects as caller; with nobody connected the frames are dropped.
    bool openStream(int w, int h, int fps, int kbps, int port, const std::string& pass, int latencyMs, std::string& error) {
        streamSink_ = " ! h264parse config-interval=-1 ! mpegtsmux alignment=7 ! srtsink name=out sync=false async=false wait-for-connection=false"
                      " uri=\"srt://:" + std::to_string(port) + "?mode=listener\" latency=" + std::to_string(latencyMs) +
                      (pass.empty() ? std::string() : " passphrase=" + quote(pass) + " pbkeylen=16");
        const std::string g = std::to_string(std::max(1, fps)), b = std::to_string(kbps);
        streamEnc_ = {
            {"nvh264enc", "bitrate=" + b + " gop-size=" + g + " bframes=0 rc-mode=cbr zerolatency=true preset=low-latency-hq"},
            {"nvh264enc", "bitrate=" + b + " gop-size=" + g},
            {"nvd3d11h264enc", "bitrate=" + b + " gop-size=" + g + " bframes=0 rc-mode=cbr"},
            {"nvd3d11h264enc", "bitrate=" + b + " gop-size=" + g},
            {"qsvh264enc", "bitrate=" + b + " gop-size=" + g + " low-latency=true"},
            {"qsvh264enc", "bitrate=" + b + " gop-size=" + g},
            {"mfh264enc", "bitrate=" + b + " gop-size=" + g + " low-latency=true bframes=0"},
            {"mfh264enc", "bitrate=" + b + " gop-size=" + g},
            {"x264enc", "bitrate=" + b + " key-int-max=" + g + " speed-preset=ultrafast tune=zerolatency"},
        };
        return openWith(L"", w, h, fps, 0, kbps, error, "");
    }
    bool open(const std::wstring& pattern, int w, int h, int fps, int segSec, int kbps, std::string& error, bool sound, const std::string& dev) {
        static std::mutex failMu; static std::map<std::string, double> failedAt;
        if (sound) { std::lock_guard<std::mutex> g(failMu); auto f = failedAt.find(dev);
            if (f != failedAt.end() && nowSeconds() - f->second < 600) { sound = false; logLine("Recording without sound: the sound device failed a moment ago"); } }
        if (sound) {
            const char* aac = aacEncoder();
            if (aac) {
                std::string tail = " wasapi2src name=asrc loopback=true low-latency=true";
                if (!dev.empty()) tail += " device=" + quote(dev);
                tail += " ! queue max-size-time=2000000000 leaky=downstream ! audioconvert ! audioresample ! audio/x-raw,rate=48000,channels=2 ! " +
                        std::string(aac) + " ! aacparse ! mux.audio_0";
                std::string err;
                if (openWith(pattern, w, h, fps, segSec, kbps, err, tail)) { sound_ = true; return true; }
                logLine("Recording without sound: " + (err.empty() ? std::string("the sound could not be captured") : err));
                { std::lock_guard<std::mutex> g(failMu); failedAt[dev] = nowSeconds(); }
            } else logLine("Recording without sound: no AAC encoder in GStreamer");
        }
        return openWith(pattern, w, h, fps, segSec, kbps, error, "");
    }
    bool sound() const override { return sound_; }

    static const char* aacEncoder() {
        static const char* found = nullptr; static bool tried = false;
        if (tried) return found;
        tried = true;
        Api& a = api();
        for (const char* e : {"mfaacenc", "avenc_aac", "voaacenc", "fdkaacenc"}) {
            if (!a.factory_find(e)) continue;
            std::string desc = std::string("audiotestsrc num-buffers=20 ! audioconvert ! audioresample ! audio/x-raw,rate=48000,channels=2 ! ") + e + " ! aacparse ! fakesink";
            GError* err = nullptr; GstElement* p = a.parse_launch(desc.c_str(), &err);
            if (err) a.error_free(err);
            if (!p) continue;
            GstBus* bus = a.get_bus(p); bool ok = false;
            a.set_state(p, GST_STATE_PLAYING);
            for (int i = 0; i < 50; ++i) {
                if (GstMessage* m = a.bus_pop(bus, 0, GST_MESSAGE_ERROR)) { a.mini_unref(m); break; }
                if (GstMessage* m = a.bus_pop(bus, 100'000'000ull, GST_MESSAGE_EOS)) { a.mini_unref(m); ok = true; break; }
            }
            a.set_state(p, GST_STATE_NULL); a.object_unref(bus); a.object_unref(p);
            logLine(std::string("Recording sound encoder ") + e + (ok ? ": works" : ": not usable here"));
            if (ok) { found = e; break; }
        }
        return found;
    }

    bool openWith(const std::wstring& pattern, int w, int h, int fps, int segSec, int kbps, std::string& error, const std::string& soundTail) {
        Api& a = api();
        if (!a.ok) { error = "GStreamer is not available: " + a.why; return false; }
        w_ = w & ~1; h_ = h & ~1;
        // Players (browsers, Windows Media Player, phones, most VLC setups) need 4:2:0 colour and at most 4K. Without the
        // NV12 step videoconvert hands the encoder full-colour 4:4:4 (High 4:4:4 profile), which they cannot play.
        int ow = w_, oh = h_;
        if (ow > 3840 || oh > 2160) { double k = std::min(3840.0 / ow, 2160.0 / oh); ow = int(ow * k) & ~1; oh = int(oh * k) & ~1; }
        const std::string out = " ! videoconvert ! videoscale ! video/x-raw,format=NV12,width=" + std::to_string(ow) + ",height=" + std::to_string(oh) + ",pixel-aspect-ratio=1/1";
        if (ow != w_) logLine("Recording at " + std::to_string(ow) + "x" + std::to_string(oh) + " (the wall is " + std::to_string(w_) + "x" + std::to_string(h_) + "; players need 4K or less)");
        for (const EncChoice& e : streamEnc_.empty() ? encoderList(fps, kbps) : streamEnc_) {
            if (!encoderWorks(e)) continue;
            const std::string desc = !streamSink_.empty()
              ? "appsrc name=src is-live=true do-timestamp=true format=time block=false max-bytes=" + std::to_string(size_t(w_) * h_ * 4 * 3) +
                " caps=video/x-raw,format=BGRA,width=" + std::to_string(w_) + ",height=" + std::to_string(h_) + ",framerate=" + std::to_string(fps) + "/1" +
                " ! queue max-size-buffers=2 leaky=downstream" + out + " ! " + e.element + " " + e.props + streamSink_
              :
                "appsrc name=src is-live=true do-timestamp=true format=time block=false max-bytes=" + std::to_string(size_t(w_) * h_ * 4 * 6) +
                " caps=video/x-raw,format=BGRA,width=" + std::to_string(w_) + ",height=" + std::to_string(h_) + ",framerate=" + std::to_string(fps) + "/1" +
                " ! queue max-size-buffers=8 leaky=downstream" + out + " ! " + e.element + " " + e.props +
                " ! h264parse ! splitmuxsink name=mux async-finalize=true muxer-factory=mp4mux sink-factory=filesink"
                // Fragmented MP4: the index is written every second, so a piece plays even if the recording was cut off
                // (PC switched off, engine restarted); browsers, VLC and Windows Media Player all play it.
                " muxer-properties=\"properties,fragment-duration=(uint)1000\""
                " send-keyframe-requests=true max-size-time=" +
                std::to_string(uint64_t(std::max(10, segSec)) * 1000000000ull) + " location=" + quote(fwd(narrow(pattern))) + soundTail;
            GError* err = nullptr;
            GstElement* p = a.parse_launch(desc.c_str(), &err);
            if (err) { error = err->message ? err->message : "pipeline error"; a.error_free(err); if (p) a.object_unref(p); continue; }
            if (!p) continue;
            GstElement* src = a.bin_get_by_name(p, "src");
            if (!src || a.set_state(p, GST_STATE_PLAYING) == 0) {
                if (src) a.object_unref(src);
                a.set_state(p, GST_STATE_NULL); a.object_unref(p);
                if (!soundTail.empty()) { error = "the sound device could not be opened"; return false; }   // try again without sound
                continue;
            }
            GstBus* bus = a.get_bus(p);
            if (!soundTail.empty()) {
                // A sound device that fails tells so within a moment of starting.
                GstMessage* m = a.bus_pop(bus, 400'000'000ull, GST_MESSAGE_ERROR);
                if (m) {
                    GError* ge = nullptr; char* dbg = nullptr; a.parse_error(m, &ge, &dbg);
                    error = ge && ge->message ? ge->message : "sound error";
                    if (ge) a.error_free(ge);
                    if (dbg) a.gfree(dbg);
                    a.mini_unref(m);
                    a.set_state(p, GST_STATE_NULL); a.object_unref(src); a.object_unref(bus); a.object_unref(p);
                    return false;
                }
            }
            pipe_ = p; src_ = src; bus_ = bus; enc_ = e.element;
            logLine(streamSink_.empty() ? "Recording to " + narrow(pattern) + " with " + enc_ : "Display node stream " + std::to_string(w_) + "x" + std::to_string(h_) + " with " + enc_);
            return true;
        }
        if (error.empty()) error = "No video encoder works on this PC (GStreamer plug-ins missing?).";
        return false;
    }
    ~GstWriter() override { finish(); }

    bool push(const uint8_t* bgra, int pitch) override {
        if (!pipe_ || failed_) return false;
        Api& a = api();
        if (GstMessage* m = a.bus_pop(bus_, 0, GST_MESSAGE_ERROR)) {
            GError* e = nullptr; char* dbg = nullptr; a.parse_error(m, &e, &dbg);
            std::lock_guard<std::mutex> g(mu_);
            error_ = e && e->message ? e->message : "encoder error";
            if (e) a.error_free(e);
            if (dbg) a.gfree(dbg);
            a.mini_unref(m);
            failed_ = true; logLine("Recording failed: " + error_);
            return false;
        }
        const size_t row = size_t(w_) * 4, size = row * h_;
        GstBuffer* b = a.buffer_new(nullptr, size, nullptr);
        if (!b) return true;
        GstMapInfo mi{};
        if (!a.buffer_map(b, &mi, GST_MAP_WRITE)) { a.mini_unref(b); return true; }
        for (int y = 0; y < h_; ++y) memcpy(mi.data + y * row, bgra + size_t(y) * pitch, row);
        a.buffer_unmap(b, &mi);
        a.appsrc_push(src_, b);   // takes the buffer
        ++frames_;
        return true;
    }

    void finish() override {
        if (!pipe_) return;
        Api& a = api();
        GstElement *p = pipe_, *src = src_; GstBus* bus = bus_;
        pipe_ = src_ = bus_ = nullptr;
        const uint64_t frames = frames_;
        if (!streamSink_.empty()) {   // a live stream has nothing to close: stop at once
            a.set_state(p, GST_STATE_NULL); a.object_unref(src); a.object_unref(bus); a.object_unref(p);
            logLine("Display node stream stopped after " + std::to_string(frames) + " frames");
            return;
        }
        a.appsrc_eos(src);
        // The sound source runs on its own: it must be told to end too, or the recording never finishes (the cause of
        // recordings with sound that no player could open).
        if (sound_) if (GstElement* as = a.bin_get_by_name(p, "asrc")) { a.send_event(as, a.event_new_eos()); a.object_unref(as); }
        // Wait for the last piece to be closed (main.cpp runs this on its own thread and tells the server when it is saved).
        bool eos = false;
        for (int i = 0; i < 300 && !eos; ++i) {
            if (GstMessage* m = a.bus_pop(bus, 0, GST_MESSAGE_ERROR)) { a.mini_unref(m); break; }
            if (GstMessage* m = a.bus_pop(bus, 100'000'000ull, GST_MESSAGE_EOS)) { a.mini_unref(m); eos = true; }
        }
        if (!eos) logLine("Recording: the last piece was not closed in time (it still plays up to its last second)");
        a.set_state(p, GST_STATE_NULL);
        a.object_unref(src); a.object_unref(bus); a.object_unref(p);
        logLine("Recording ended after " + std::to_string(frames) + " frames");
    }
    std::string error() const override { std::lock_guard<std::mutex> g(mu_); return error_; }
    std::string encoder() const override { return enc_; }
    uint64_t frames() const override { return frames_; }
private:
    GstElement* pipe_ = nullptr; GstElement* src_ = nullptr; GstBus* bus_ = nullptr;
    int w_ = 0, h_ = 0;
    std::atomic<uint64_t> frames_{0};
    bool failed_ = false, sound_ = false;
    std::string enc_, streamSink_;
    std::vector<EncChoice> streamEnc_;
    mutable std::mutex mu_;
    std::string error_;
};

}  // namespace

std::unique_ptr<VideoWriter> makeVideoWriter(const std::wstring& pattern, int w, int h, int fps, int segmentSec, int kbps, std::string& error,
                                             bool sound, const std::string& soundDevice) {
    auto wr = std::make_unique<GstWriter>();
    if (!wr->open(pattern, w, h, fps, segmentSec, kbps, error, sound, soundDevice)) return nullptr;
    return wr;
}

std::unique_ptr<VideoWriter> makeNodeStream(int w, int h, int fps, int kbps, int port, const std::string& pass, int latencyMs, std::string& error) {
    auto wr = std::make_unique<GstWriter>();
    if (!wr->openStream(w, h, fps, kbps, port, pass, latencyMs, error)) return nullptr;
    return wr;
}

void exportRecording(const std::string& glob, const std::string& out, double startSec, double endSec, bool sound,
                     std::function<void(const json&)> done) {
    std::thread([=] {
        Api& a = api();
        auto fail = [&](const std::string& why) { logLine("Recording export failed: " + why); done({{"ok", false}, {"error", why}}); };
        if (!a.ok) return fail("GStreamer is not available: " + a.why);
        // splitmuxsrc reads the pieces written by splitmuxsink back as one stream; the streams are copied, not re-encoded.
        std::string desc = "splitmuxsrc name=s location=" + quote(fwd(glob)) +
                           " s.video_0 ! queue ! h264parse ! mp4mux name=m faststart=true ! filesink location=" + quote(fwd(out));
        if (sound) desc += " s.audio_0 ! queue ! aacparse ! m.";
        GError* err = nullptr;
        GstElement* p = a.parse_launch(desc.c_str(), &err);
        if (err) { std::string e = err->message ? err->message : "pipeline error"; a.error_free(err); if (p) a.object_unref(p); return fail(e); }
        if (!p) return fail("pipeline error");
        GstBus* bus = a.get_bus(p);
        auto errorOn = [&](uint64_t waitNs) -> std::string {
            if (GstMessage* m = a.bus_pop(bus, waitNs, GST_MESSAGE_ERROR)) {
                GError* ge = nullptr; char* dbg = nullptr; a.parse_error(m, &ge, &dbg);
                std::string e = ge && ge->message ? ge->message : "error";
                if (ge) a.error_free(ge);
                if (dbg) a.gfree(dbg);
                a.mini_unref(m);
                return e;
            }
            return "";
        };
        std::string e;
        if (startSec > 0 || endSec > 0) {
            // Paused first (the pieces are opened), then the range, then play to its end.
            a.set_state(p, GST_STATE_PAUSED);
            for (int i = 0; i < 100; ++i) {
                if (!(e = errorOn(0)).empty()) break;
                if (GstMessage* m = a.bus_pop(bus, 100'000'000ull, 1 << 21 /* ASYNC_DONE */)) { a.mini_unref(m); break; }
            }
            if (e.empty() && a.seek) {
                const int64_t s0 = int64_t(std::max(0.0, startSec) * 1e9), s1 = endSec > 0 ? int64_t(endSec * 1e9) : -1;
                // rate 1, TIME format, FLUSH|KEY_UNIT, start SET, stop SET or NONE
                if (!a.seek(p, 1.0, 3, 1 | 4, 1, s0, s1 >= 0 ? 1 : 0, s1)) e = "the start or end time is outside the recording";
            }
        }
        if (e.empty()) {
            a.set_state(p, GST_STATE_PLAYING);
            bool eos = false;
            int64_t lastPos = -1; int still = 0;
            for (int i = 0; i < 36000 && !eos; ++i) {   // at most an hour of copying
                if (!(e = errorOn(0)).empty()) break;
                if (GstMessage* m = a.bus_pop(bus, 100'000'000ull, GST_MESSAGE_EOS)) { a.mini_unref(m); eos = true; break; }
                if (i % 10 == 9) {   // once a second: the copy must move on, or it is stuck (a stream that cannot be linked)
                    int64_t pos = -1;
                    if (a.query_position) a.query_position(p, GST_FORMAT_TIME, &pos);
                    still = pos == lastPos ? still + 1 : 0;
                    lastPos = pos;
                    if (still >= 30) { e = "the copy stopped moving (the pieces may be damaged)"; break; }
                }
            }
            if (!eos && e.empty()) e = "the export took too long";
        }
        a.set_state(p, GST_STATE_NULL);
        a.object_unref(bus); a.object_unref(p);
        if (!e.empty()) { DeleteFileW(widen(out).c_str()); return fail(e); }
        long long bytes = 0;
        WIN32_FILE_ATTRIBUTE_DATA fa{};
        if (GetFileAttributesExW(widen(out).c_str(), GetFileExInfoStandard, &fa)) bytes = (static_cast<long long>(fa.nFileSizeHigh) << 32) | fa.nFileSizeLow;
        logLine("Recording exported to " + out + " (" + std::to_string(bytes) + " bytes)");
        done({{"ok", true}, {"bytes", bytes}});
    }).detach();
}
