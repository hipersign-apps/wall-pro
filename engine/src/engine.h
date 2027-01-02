// Hipersign Wall Engine - shared declarations.
// The engine draws whatever scene the control server sends it, across all monitors (or a preview window),
// and reports status back. It never stores configuration of its own.
#pragma once
#ifndef NOMINMAX
#define NOMINMAX
#endif
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#include "loadpick.h"
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <d2d1_1.h>
#include <d2d1_1helper.h>
#include <dwrite.h>
#include <wincodec.h>

#include <algorithm>
#include <atomic>
#include <cstdlib>
#include <cstring>
#include <cstdint>
#include <map>
#include <memory>
#include <mutex>
#include <string>
#include <thread>
#include <vector>
#include <functional>

#include "../third_party/json.hpp"
using json = nlohmann::json;

// The build passes the release version (CMake -DWALL_ENGINE_VERSION=0.9.123); "dev" for local builds.
#ifndef WALL_ENGINE_VERSION
#define WALL_ENGINE_VERSION "dev"
#endif

// ---------- tiny COM pointer (works the same with MSVC and MinGW) ----------
template <class T> class Com {
public:
    Com() = default;
    Com(const Com& o) : p(o.p) { if (p) p->AddRef(); }
    Com& operator=(const Com& o) { if (this != &o) { reset(); p = o.p; if (p) p->AddRef(); } return *this; }
    ~Com() { reset(); }
    T* operator->() const { return p; }
    T* get() const { return p; }
    T** put() { reset(); return &p; }
    explicit operator bool() const { return p != nullptr; }
    void reset() { if (p) { p->Release(); p = nullptr; } }
    template <class U> HRESULT as(Com<U>& out) const { return p->QueryInterface(__uuidof(U), reinterpret_cast<void**>(out.put())); }
private:
    T* p = nullptr;
};

std::wstring widen(const std::string& s);
std::string narrow(const std::wstring& s);
void logLine(const std::string& s);

// ---------- scene sent by the server ----------
struct SourceDef {
    std::string id, type, name, uri, backup, transport = "TCP";
    std::string uriLow;             // 28 Dec 2026 (more cameras, step 4): the camera's small second stream, if any
    std::string user, secret;       // VNC / RDP sign-in (sent only over the local engine link)
    std::string audioDevice;        // HDMI inputs: Windows audio capture endpoint id, if mapped
    std::string audioOut;           // where this source's sound plays (render endpoint id, empty = default)
    int audioDelay = 0;             // 1.2: sound delayed by this many milliseconds (lip sync with a slow display)
    bool lowLatency = true;
    bool loop = true;               // videos: play again when they end (false = hold the last picture)
    int reconnectSec = 5, reload = 0, zoom = 100, width = 1920, height = 1080;
    std::string color = "#ffffff", bg = "#101522";  // clock and ticker
    int speed = 160, interval = 10;                 // ticker pixels per second; cycle seconds per source
    std::vector<SourceDef> items;                   // source cycle: the sources shown in turn
    bool operator==(const SourceDef& o) const {
        return id == o.id && type == o.type && uri == o.uri && backup == o.backup && uriLow == o.uriLow && transport == o.transport &&
               lowLatency == o.lowLatency && loop == o.loop && user == o.user && secret == o.secret && audioDevice == o.audioDevice && audioOut == o.audioOut && audioDelay == o.audioDelay &&
               reload == o.reload && zoom == o.zoom && width == o.width && height == o.height &&
               color == o.color && bg == o.bg && speed == o.speed && interval == o.interval && items == o.items;
    }
};
struct WinDef {
    std::string id, caption, border;
    double x = 0, y = 0, w = 0, h = 0, crop[4] = {0, 0, 0, 0};
    int z = 0;
    bool audio = false;
    std::string fit = "stretch";    // stretch | fit (keep shape, bars) | fill (keep shape, crop)
    float opacity = 1.0f;
    int rotate = 0;                 // 0 to 359 degrees clockwise (any angle since 10 Dec 2026)
    bool flipH = false, flipV = false;  // 1.1: mirror left-right / upside down
    // 1.2 picture controls: -100..100 (0 = unchanged), hue in degrees, gamma 0.2..3 (1 = unchanged), sharpness 0..100,
    // and a colour key (pixels near keyColor become see-through, tolerance 0..100).
    float bright = 0, contrast = 0, sat = 0, hue = 0, temp = 0, gamma = 1, sharp = 0;
    int vol = 100, audioPrio = 0;   // 1.2: this window's sound level (%), and priority: only the highest playing one sounds
    bool key = false; float keyR = 0, keyG = 1, keyB = 0, keyTol = 20;
    bool adjusted() const { return bright != 0 || contrast != 0 || sat != 0 || hue != 0 || temp != 0 || gamma != 1 || sharp > 0 || key; }
    std::string labelPos = "tl";    // 0.8: tl tc tr bl bc br
    int borderW = 0;                // 0.8: border width in wall pixels (0 = automatic)
    bool blink = false;             // 0.8: flashing border (alarms)
    SourceDef src;
};
struct Scene {
    std::string layout, name = "Main wall", bg = "#000000", mode = "auto";
    int cols = 2, rows = 2, dw = 1920, dh = 1080;
    int bezel = 0;                  // wall pixels hidden between two neighbouring displays
    // 1.0 LED wall: per output, the content tile dw×dh is drawn 1:1 at (ledX, ledY) inside an outW×outH output.
    bool led = false;
    int outW = 1920, outH = 1080, ledX = 0, ledY = 0, cabW = 0, cabH = 0;
    double outWidth() const { return led ? double(cols) * outW : width(); }
    double outHeight() const { return led ? double(rows) * outH : height(); }
    std::string background;         // picture behind all windows (file path), optional
    int transitionMs = 0;           // cross-fade when the layout changes
    int labelSize = 0;              // 0.8: window label text size in wall pixels (0 = automatic)
    std::string labelColor = "#ffffff", labelBg = "#000000";
    float labelBgAlpha = 0.66f;
    std::string watermark;          // 0.8 licensing: text shown small on every display (unlicensed copy)
    // 1.2 message on the wall: shown on every display of this wall, over everything else.
    std::string msgText, msgStyle = "info", msgPos = "bottom"; bool msgBlink = false, msgSpan = false;   // msgSpan (12 Dec 2026): once across the entire wall, not on each display
    std::vector<WinDef> windows;
    std::vector<SourceDef> watch;   // kept running off the wall so their signal is reported (room laptop cable)
    int masterVolume = 80;          // 0..100
    bool masterMute = false;
    std::string audioOut;           // render endpoint id; empty = Windows default
    double width() const { return double(cols) * dw; }
    double height() const { return double(rows) * dh; }
    // 0.8 several walls: where this wall sits on the desktop (desktop pixels; w = 0 means the whole desktop),
    // and the other walls driven by the same engine, each with its own layout and region.
    std::string wallId;
    RECT region{0, 0, 0, 0};
    std::vector<Scene> walls;
    bool hasRegion() const { return region.right > region.left && region.bottom > region.top; }
    bool virt = false;              // 1.5: shown only on display nodes (no outputs of this PC); drawn off-screen for them
    bool shrink = true;             // 28 Dec 2026: camera pictures are made as small as their windows need (server setting)
    int lowBelow = 960;             // 28 Dec 2026: cameras with a second stream use it while their windows are narrower (0 = never)
};
Scene parseScene(const json& j);

// 0.9 annotation and whiteboard: strokes drawn over the main wall (points 0..1 of the wall, width as a fraction
// of the wall height). Kept by the server; sent whole ("ink") or piece by piece ("inkadd", "inkpts", "inkdel").
struct InkStroke {
    std::string id, tool = "pen";       // pen, hl (highlighter), line, arrow, rect, ellipse, text
    D2D1_COLOR_F color{1, 0, 0, 1};
    float width = 0.004f;
    std::vector<D2D1_POINT_2F> pts;
    std::wstring text;
};
struct Ink {
    bool board = false;                 // whiteboard: a plain background over the whole main wall
    D2D1_COLOR_F bg{1, 1, 1, 1};
    bool input = false;                 // the room's touch screen draws
    std::vector<InkStroke> strokes;
};
InkStroke parseStroke(const json& j);
SourceDef parseSourceDef(const json& j, const std::string& audioOut);

// ---------- live sources ----------
// A decoded frame, BGRA, top-down, stride = width * 4.
struct Frame {
    std::vector<uint8_t> pixels;
    int w = 0, h = 0;
    int fmt = 0, cs = 0;   // 2 Jan 2027: kFmtBgra or kFmtYuy2 (yuv.h), and YUY2's colour space. Set by whoever fills the pixels.
    uint64_t seq = 0;
};

class LiveSource {
public:
    virtual ~LiveSource() = default;
    // Copies the newest frame if it is newer than `haveSeq`. Returns false when nothing new.
    virtual bool latest(Frame& out, uint64_t haveSeq) = 0;
    virtual std::string state() const = 0;   // playing, connecting, nosignal, error, unsupported
    virtual std::string detail() const = 0;  // format or error text
    // Audio of this source: on/off and level 0..1 (already multiplied by the master level).
    virtual void setAudio(bool on, double level) { (void)on; (void)level; }
    /// 1.4: the picture shape of the window showing it (pages such as the wireless share fit their video to match).
    virtual void setFit(const std::string& fit) { (void)fit; }
    virtual bool hasAudio() const { return false; }
    // 1.2: the loudest channel's peak in dB (below -99 = silence or unknown), for the meters in the console.
    virtual int audioPeak() const { return -100; }
    // Soft KVM: one keyboard or mouse event from the console (see kvm.cpp). Sources that cannot be controlled ignore it.
    virtual void input(const json& ev) { (void)ev; }
    virtual bool controllable() const { return false; }
    // 22 Dec 2026: GStreamer sources may be closed on a background thread (see retireSource); others close where they are.
    virtual bool closeOffThread() const { return false; }
    // 28 Dec 2026 (more cameras): the width in pixels the wall needs of this picture (-1 = its own size). Sources that
    // can make their picture smaller before it is converted (GStreamer) do so; others ignore it.
    virtual void setWant(int width) { (void)width; }
    // Several readers take pictures from this source: hand out copies (see GstSource::latest).
    virtual void shareOut() {}
    virtual void shareEnd() {}   // one reader again: no more copies
    // 28 Dec 2026 (load test): pictures the source made, and pictures replaced by a newer one before the wall took them.
    virtual void counters(uint64_t& made, uint64_t& missed) const { made = missed = 0; }
};

bool kvmScancode(const std::string& code, int& sc, bool& ext);
int kvmVirtualKey(const std::string& code, const std::string& key);
uint32_t kvmKeysym(const std::string& code, const std::string& key);

// Shared helper for sources that produce frames on their own thread.
class FrameStore {
public:
    void put(const uint8_t* bgra, int w, int h, int stride);
    bool get(Frame& out, uint64_t haveSeq);
    void set(const std::string& state, const std::string& detail);
    std::string state() const { std::lock_guard<std::mutex> g(mu_); return state_; }
    std::string detail() const { std::lock_guard<std::mutex> g(mu_); return detail_; }
private:
    mutable std::mutex mu_;
    Frame f_;
    std::string state_ = "connecting", detail_;
};

// 1.3 recording: BGRA frames in, H.264 MP4 files out (GStreamer: NVIDIA, Intel or Windows encoder, else software).
// Files are written in pieces of `segmentSec` seconds (pattern must contain %03d), so a power cut loses at most
// the piece being written. Frames come from the render thread; encoding runs on GStreamer's threads.
class VideoWriter {
public:
    virtual ~VideoWriter() = default;
    virtual bool push(const uint8_t* bgra, int pitch) = 0;   // false once the writer has failed
    virtual void finish() = 0;                                 // ends the last piece cleanly (waits up to 10 s)
    virtual std::string error() const = 0;
    virtual std::string encoder() const = 0;
    virtual uint64_t frames() const = 0;
    virtual bool sound() const { return false; }   // 1.3 step 3: the file carries what the controller plays
};
// sound: also record what plays on the speakers `soundDevice` (empty = default) through Windows loopback, as AAC.
// If that cannot start (no sound device, no AAC encoder), the recording runs without sound.
std::unique_ptr<VideoWriter> makeVideoWriter(const std::wstring& pattern, int w, int h, int fps, int segmentSec, int kbps, std::string& error,
                                             bool sound = false, const std::string& soundDevice = "");
// 1.5 display node: frames encoded for low delay and served as MPEG-TS over SRT, listener on UDP `port` (AES with `pass`).
std::unique_ptr<VideoWriter> makeNodeStream(int w, int h, int fps, int kbps, int port, const std::string& pass, int latencyMs, std::string& error);
// 1.3 step 3: join a recording's pieces (a glob pattern of its MP4 files) into one MP4 without re-encoding, optionally
// only from `startSec` to `endSec` (cut at the nearest key frames). Runs on its own thread; `done` gets
// {ok, error, bytes} and is called on that thread.
void exportRecording(const std::string& glob, const std::string& out, double startSec, double endSec, bool sound,
                     std::function<void(const json&)> done);

std::unique_ptr<LiveSource> makeSource(const SourceDef& d);
std::unique_ptr<LiveSource> makeVncSource(const SourceDef& d);
std::unique_ptr<LiveSource> makeWebSource(const SourceDef& d);
std::unique_ptr<LiveSource> makeRdpSource(const SourceDef& d);
std::vector<std::pair<std::string, std::string>> listAudioDevices(bool capture);
std::vector<std::string> listWindowTitles();
std::unique_ptr<LiveSource> makeWindowGrabSource(const SourceDef& d);
std::unique_ptr<LiveSource> makeWgcWindowSource(const SourceDef& d);   // "wgc:<title>" (miracast.cpp)
std::unique_ptr<LiveSource> makeMiracastSource(const SourceDef& d);   // Wireless Display app window (miracast.cpp)
HWND findWindowByTitle(const std::string& part);  // (id, name)
std::string webStatus();
bool gstAvailable();
json gstElements();
std::string gstStatus();
std::unique_ptr<LiveSource> makeGstSource(const SourceDef& d);
// 22 Dec 2026: destroys a source on a background thread (closing a capture pipeline can take seconds).
void retireSource(std::unique_ptr<LiveSource> s);
void captureFigures(int& open, uint64_t& made);
bool yuvCapture();   // capture inputs may hand over YUY2: every graphics card has shown it can turn it into colours
std::unique_ptr<LiveSource> makeUnsupported(const std::string& why);
bool decodeJpeg(const uint8_t* data, size_t n, std::vector<uint8_t>& bgra, int& w, int& h);  // WIC, any thread with COM
std::vector<std::string> listCaptureDevices();

// ---------- link to the control server ----------
class Link {
public:
    Link(std::string host, int port);
    ~Link();
    void start();
    void send(const json& j);
    bool connected() const { return connected_; }
    // Messages received since the last call, oldest first.
    std::vector<json> drain();
    std::function<void()> onConnect;
private:
    void run();
    std::string host_; int port_;
    std::atomic<bool> stop_{false}, connected_{false};
    std::thread th_;
    std::mutex mu_;
    std::vector<json> inbox_;
    SOCKET sock_ = INVALID_SOCKET;
    std::mutex sendMu_;
};

// ---------- renderer ----------
// 0.8: a group of monitors driven by one graphics card. With several cards, each draws its own monitors.
struct OutputGroup {
    LUID luid{};            // graphics card
    std::string adapter;    // its name
    RECT rect{};            // the group's monitors, in desktop coordinates
    int monitors = 0;
};

class Renderer {
public:
    bool init(HWND hwnd);
    // Multiple graphics cards: the primary window covers `primary` (desktop coordinates) and each extra group
    // gets its own window, device and swap chain. Every surface draws the same wall, shifted to its monitors.
    // An empty list goes back to one window. Returns a short description for the log.
    std::string setSurfaces(const RECT& wall, const RECT& primary, const std::vector<std::pair<HWND, OutputGroup>>& extras);
    LUID adapterLuid() const { return luid_; }
    void setSpan(bool on) { span_ = on; }
    void stopLoading() { for (auto& [id, sl] : slots_) ground(sl); }      // before the engine ends: no picture on its way any more
    void setMonitors(std::vector<RECT> m) { monitors_ = std::move(m); }   // every monitor, in desktop coordinates
    Ink ink;                            // 0.9: drawn over the main wall
    // 1.4 control room: operators' mouse pointers on the wall (from the operator PC app), in wall pixels.
    struct WallPointer { std::string id, wall, name; float x = 0, y = 0; D2D1_COLOR_F color{}; double at = 0; };
    std::vector<WallPointer> pointers;
    // 1.6 meeting-room AI: live captions along the bottom (or top) of a wall; the last line may still change.
    struct Captions { std::string wall = "main"; std::vector<std::wstring> lines; float size = 0.05f; bool top = false; double at = 0; };
    Captions captions;
    // 1.7 auto framing: a crop for one source (the room camera) that the server moves to keep people in the picture;
    // the engine eases towards it so the picture glides instead of jumping.
    struct Framing { double target[4] = {0, 0, 0, 0}, cur[4] = {0, 0, 0, 0}; double at = 0; };
    std::map<std::string, Framing> framing;
    bool noInk = false;                 // snapshot without the drawing (the drawing pages draw it themselves)
    // 0.9: a point on the screen (desktop pixels) as a position on the main wall (0..1); false when outside it.
    bool screenToWall(const Scene& sc, POINT p, float& nx, float& ny);
    // Snapshot of one wall (its own layout, its own size); empty id = the main wall.
    // 1 Jan 2027: pictures for the console no longer hold up the wall. They are drawn here, read back on a later frame
    // and made into a JPEG on another thread; `done` is called there (or here, with nothing, when it failed).
    using PicDone = std::function<void(std::vector<uint8_t>)>;
    void snapshotWall(const Scene& sc, const std::string& wallId, int width, PicDone done) {
        for (const Scene& w : sc.walls) if (w.wallId == wallId) { snapshot(w, width, std::move(done)); return; }
        snapshot(sc, width, std::move(done));
    }
    void pumpSnaps();                   // once per loop: reads back the pictures whose copy has finished
    // Average milliseconds per frame since the last call: getting and loading pictures, drawing, waiting for the screens.
    void timings(double& load, double& draw, double& present, double& other);
    json surfaces() const;
    void resize();
    // Draws the scene into the window and presents. Returns false if the device was lost.
    bool frame(const Scene& sc, bool linkUp, double fps);
    // JPEG of the current scene, `width` pixels wide.
    void snapshot(const Scene& sc, int width, PicDone done);
    std::string adapterName() const { return adapter_; }
    void dropSourcesNotIn(const Scene& sc);
    void applyAudio(const Scene& sc);
    json sourceStates() const;
    // 28 Dec 2026 (load test): pictures taken from all sources and bytes loaded onto graphics cards since the start.
    uint64_t picsTaken() const { return picsTaken_; }
    uint64_t bytesUp() const { return bytesUp_; }
    // Soft KVM and source previews. Both work for sources that are not on the wall too: the source is
    // started on demand and stopped again 20 s after the console last asked for it.
    void input(const SourceDef& d, const json& events);
    // Cross-fade from the scene that was on the wall to the next one (sources of both keep running meanwhile).
    void beginFade(const Scene& from, int ms);
    void sourceSnapshot(const Scene& sc, const SourceDef& d, int width, json& info, const std::function<PicDone(const json&)>& done);
    // 1.3: still pictures as PNG instead of JPEG (snapshot, snapshotWall and sourceSnapshot).
    bool png = false;
    // 1.3 recording: one frame w×h, BGRA, handed to `use` while mapped. A wall (or a region of it, x/y/w/h as
    // 0..1 of the wall) or a source on its own. Keeps a source that is not on the wall running.
    struct RecTarget { std::string key, kind, wallId; SourceDef src; float rx = 0, ry = 0, rw = 1, rh = 1; };
    bool recordFrame(const Scene& sc, const RecTarget& t, UINT32 w, UINT32 h, const std::function<void(const uint8_t*, UINT32)>& use);
private:
    void encodeLater(UINT32 w, UINT32 h, const std::function<void(ID2D1DeviceContext*)>& draw, PicDone done);
    struct Snap { Com<ID2D1Bitmap1> cpu; UINT32 w = 0, h = 0; uint64_t tick = 0; double at = 0; bool png = false; PicDone done; };
    std::vector<Snap> snaps_, snapSpare_;
    // 1 Jan 2027 (six Full HD windows: 22 pictures a second with the processor at 13 %): the newest pictures of all
    // sources on the wall are loaded onto the graphics cards together, by several threads, before the wall is drawn.
    // Each was loaded during the drawing, one after the other.
    struct Flight; struct Slot;
    void loadPictures(); void land(Slot& sl); void ground(Slot& sl);
    LoadPick pick_; uint64_t picsAt_ = 0, loaded_ = 0;   // together or one by one, whichever is faster here
    bool upOff_ = false, offDraw_ = false;   // offDraw_: drawing a picture for the console, not the wall
    double tLoad_ = 0, tDraw_ = 0, tPresent_ = 0, tOther_ = 0; int tFrames_ = 0;
    // Off-screen drawing. `key` names a reusable buffer set (one per recording; "snap:WxH" for pictures). With `late`
    // the frame is read back one call later, so the CPU never waits for the graphics card (recording); otherwise at once.
    bool drawOffscreen(const std::string& key, UINT32 w, UINT32 h, const std::function<void(ID2D1DeviceContext*)>& draw,
                       const std::function<void(const uint8_t*, UINT32)>& use, bool late = false);
    struct OffBuf { Com<ID2D1Bitmap1> target, cpu[2]; bool full[2] = {false, false}; int next = 0; UINT32 w = 0, h = 0; double used = 0; };
    std::map<std::string, OffBuf> off_;
    D2D1_MATRIX_3X2_F snapBase_ = D2D1::Matrix3x2F::Identity(); // region recording: shifts the wall in off-screen drawing
    std::map<std::string, double> sideUse_;
    Scene fadeFrom_;
    double fadeStart_ = 0;
    int fadeMs_ = 0;
    bool fading_ = false;
    void drawBackground(ID2D1DeviceContext* dc, const Scene& sc, float W, float H);
    // Per extra surface: the source's bitmap on that card and the frame it holds.
    // A picture on a card: the texture behind the bitmap and the buffers it is loaded through (see loadPictures).
    // 2 Jan 2027: for a YUY2 picture (fmt = kFmtYuy2) ytex holds the bytes as they came (half as wide, four bytes a texel)
    // and the card draws them into tex as colours (yuvDraw); stage has ytex's size then.
    struct Up { Com<ID3D11Texture2D> tex, stage[3], ytex; Com<ID3D11ShaderResourceView> ysrv; Com<ID3D11RenderTargetView> rtv; Com<ID2D1Bitmap1> bmp; int w = 0, h = 0, next = 0, fmt = 0; uint64_t drawn = 0;
        void drop() { tex.reset(); ytex.reset(); ysrv.reset(); rtv.reset(); bmp.reset(); for (auto& s : stage) s.reset(); w = h = 0; fmt = 0; } };
    struct YuvGpu { Com<ID3D11VertexShader> vs; Com<ID3D11PixelShader> ps; Com<ID3D11Buffer> cb; int cs = -1; bool ok = false; };
    std::map<ID3D11Device*, YuvGpu> yuvGpu_; std::vector<uint8_t> conv_; bool yuvSaid_ = false;
    YuvGpu& yuvFor(ID3D11Device* dev, ID3D11DeviceContext* ctx);
    bool yuvMake(ID3D11Device* dev, ID2D1DeviceContext* dc, Up& up, int w, int h);
    void yuvDraw(ID3D11DeviceContext* ctx, YuvGpu& g, Up& up, int cs);
    void yuvDecide();
    struct XBmp { Com<ID2D1Bitmap1> bmp; int w = 0, h = 0; uint64_t seq = 0; Up up; };
    struct Slot { std::unique_ptr<LiveSource> live; SourceDef def; Com<ID2D1Bitmap1> bmp; Frame frame; int bw = 0, bh = 0; std::vector<XBmp> xb; Up up; std::shared_ptr<Flight> fly;
        // 1.2 signal health: when the picture last changed and since when it has been black (seconds, nowSeconds()).
        double picAt = 0, changed = 0, blackSince = 0; uint8_t sig[64] = {}; bool hasSig = false;
        // 28 Dec 2026 (more cameras): the frame this slot last fetched, the frame on the first card, and the picture
        // size the wall needs (biggest need of the last half second, the size asked of the source, since when less).
        uint64_t fetched = ~0ull, pseq = 0; double wantMax = 0, lowSince = 0; int wantSet = -1;
        // 28 Dec 2026 (more cameras, step 4): a camera with two streams. onLow = the small one is drawn; pend = the other
        // stream, opened and drawn once it plays (the old one shows until then); smallSince = since when the windows are
        // small; pendAt = when pend was opened; lowBadUntil = after a failed switch, wait before trying again.
        bool onLow = false, pendLow = false; std::unique_ptr<LiveSource> pend; double smallSince = 0, pendAt = 0, lowBadUntil = 0;
        // load test figures: pictures taken by the wall, and the counts at the last report (pictures per second)
        uint64_t taken = 0; mutable uint64_t takenAt = 0, madeAt = 0, missedAt = 0; mutable double rateT = 0; mutable double pps = 0, mps = 0, dps = 0; };
    static void checkPicture(Slot& sl);
    void noteWant(Slot& sl, ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r);
    void applyWants(const Scene& sc);
    void streamFor(Slot& sl, const Scene& sc, double need, double now);
    double wantAt_ = 0;
    uint64_t picsTaken_ = 0, bytesUp_ = 0;
    D2D1_SIZE_F cull_{0, 0};   // while drawing a graphics card's own screens (several cards): skip windows outside it
    struct Surface {
        HWND hwnd = nullptr; RECT rect{}; std::string adapter; LUID luid{};
        Com<ID3D11Device> dev; Com<ID3D11DeviceContext> ctx; Com<IDXGISwapChain1> swap; Com<ID2D1Device> d2dev; Com<ID2D1DeviceContext> dc; Com<ID2D1Bitmap1> target;
        Com<ID2D1SolidColorBrush> brush; std::map<std::string, Com<ID2D1Bitmap1>> images;
    };
    std::vector<std::unique_ptr<Surface>> extras_;
    int cur_ = 0;                              // surface being drawn: 0 = primary, i = extras_[i-1]
    D2D1_MATRIX_3X2_F base_ = D2D1::Matrix3x2F::Identity();   // shifts the wall onto the surface's monitors
    D2D1_SIZE_F wallSize_{0, 0};               // whole wall in desktop pixels when there are extra surfaces
    RECT primaryRect_{}, wallRect_{};
    LUID luid_{};
    bool drawSurface(Surface* s, const Scene& sc, bool linkUp);
    void drawWalls(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F sz);
    bool span_ = false;
    std::vector<RECT> monitors_;
    std::vector<RECT> mainMonitors(const Scene& sc) const;                // one monitor per display, when they are not in line (gridmap.h)
    void drawMain(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F sz);
    void drawScene(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F target, bool forSnapshot);
    void drawLedScene(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F target);
    void drawWindow(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r);
    void drawDecor(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r);  // label and border, always upright
    void drawPattern(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r);
    void drawClock(ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r);
    void drawTicker(ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r);
    void drawLayer(ID2D1DeviceContext* dc, const Scene& sc);
    void drawInk(ID2D1DeviceContext* dc, float W, float H);
    bool inFade_ = false;
    void drawBitmapShaped(ID2D1DeviceContext* dc, ID2D1Bitmap1* bmp, const WinDef& w, D2D1_RECT_F r, D2D1_INTERPOLATION_MODE mode);
    void drawMessage(ID2D1DeviceContext* dc, const Scene& sc);
    void drawPointers(ID2D1DeviceContext* dc, const Scene& sc);
    void drawCaptions(ID2D1DeviceContext* dc, const Scene& sc);
    // 1.2 picture controls: one effect chain per window and drawing context, built on first use.
    struct Fx { Com<ID2D1Effect> matrix, gamma, sharpen, chroma; };
    std::map<std::pair<ID2D1DeviceContext*, std::string>, Fx> fx_;
    ID2D1Image* adjust(ID2D1DeviceContext* dc, ID2D1Bitmap1* bmp, const WinDef& w);
    static const SourceDef& shown(const WinDef& w);
    void drawSlate(ID2D1DeviceContext* dc, D2D1_RECT_F r, const std::wstring& big, const std::wstring& sub, bool spinner);
    void drawText(ID2D1DeviceContext* dc, const std::wstring& t, D2D1_RECT_F r, float size, D2D1_COLOR_F c, bool bold, DWRITE_TEXT_ALIGNMENT al, DWRITE_PARAGRAPH_ALIGNMENT pal);
    ID2D1Bitmap1* bitmapFor(ID2D1DeviceContext* dc, const SourceDef& d);
    Slot& slot(const SourceDef& d);
    bool createTarget();

    HWND hwnd_ = nullptr;
    Com<ID3D11Device> dev_;
    Com<ID3D11DeviceContext> ctx_;
    Com<IDXGISwapChain1> swap_;
    Com<ID2D1Factory1> d2f_;
    Com<ID2D1Device> d2dev_;
    Com<ID2D1DeviceContext> dc_;
    Com<ID2D1Bitmap1> target_;
    Com<IDWriteFactory> dw_;
    Com<IWICImagingFactory> wic_;
    Com<ID2D1SolidColorBrush> brush_;
    std::map<std::string, Slot> slots_;
    std::map<std::string, Com<ID2D1Bitmap1>> images_;
    std::map<std::string, std::string> imageErr_;
    std::map<std::string, std::string> cycleState_;   // cycle id -> state of the source it shows now
    std::string adapter_;
    uint64_t tick_ = 0;
    double t0_ = 0;
};

D2D1_COLOR_F hexColor(const std::string& hex, float alpha = 1.0f);
std::string base64(const std::vector<uint8_t>& b);
double nowSeconds();
