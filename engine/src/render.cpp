#include <cstring>
// Drawing with Direct2D on a Direct3D 11 device: every window of the scene, test patterns,
// captions, borders and "no signal" slates. One swap chain covers the whole wall (or the preview window).
#include "engine.h"
#include <deque>
#include "gridmap.h"
#include "yuv.h"
#include <atomic>
#include <cmath>
#include <cstdio>
#include <condition_variable>

#ifndef D2DERR_RECREATE_TARGET
#define D2DERR_RECREATE_TARGET ((HRESULT)0x8899000CL)
#endif

namespace {
const D2D1_COLOR_F kWhite{1, 1, 1, 1}, kMuted{0.62f, 0.66f, 0.74f, 1}, kSlate{0.05f, 0.06f, 0.09f, 1}, kAccent{0.24f, 0.43f, 1, 1};
std::map<int, Com<IDWriteTextFormat>> g_fonts;
// 2 Jan 2027 (V-Server, two cards, full wall: 9 ms of work and 27 ms of waiting for a frame, 26 pictures a second): with two
// buffers a frame that misses the screen's refresh has to wait for the next one before the drawing can go on. A third buffer
// lets it go on meanwhile. The gain is to be read in the HEALTH line ("ms wait").
constexpr UINT kBuffers = 3;
}

double nowSeconds() {
    static LARGE_INTEGER f{}; if (!f.QuadPart) QueryPerformanceFrequency(&f);
    LARGE_INTEGER c; QueryPerformanceCounter(&c);
    return double(c.QuadPart) / double(f.QuadPart);
}

D2D1_COLOR_F hexColor(const std::string& hex, float alpha) {
    unsigned r = 0, g = 0, b = 0;
    if (hex.size() == 7 && hex[0] == '#' && sscanf_s(hex.c_str() + 1, "%02x%02x%02x", &r, &g, &b) == 3)
        return D2D1::ColorF(r / 255.f, g / 255.f, b / 255.f, alpha);
    return D2D1::ColorF(0, 0, 0, alpha);
}

std::string base64(const std::vector<uint8_t>& b) {
    static const char* t = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    std::string o; o.reserve((b.size() + 2) / 3 * 4);
    for (size_t i = 0; i < b.size(); i += 3) {
        uint32_t v = uint32_t(b[i]) << 16 | (i + 1 < b.size() ? uint32_t(b[i + 1]) << 8 : 0) | (i + 2 < b.size() ? b[i + 2] : 0);
        o += t[v >> 18 & 63]; o += t[v >> 12 & 63];
        o += i + 1 < b.size() ? t[v >> 6 & 63] : '='; o += i + 2 < b.size() ? t[v & 63] : '=';
    }
    return o;
}

// ---- 2 Jan 2027: YUY2 pictures from capture inputs, turned into colours by the graphics card (see yuv.h) ----
std::string engineDataDir();
static std::atomic<bool> g_yuvOk{false};
bool yuvCapture() { return g_yuvOk; }

namespace {
// Off with the file no-fast-capture.txt in the data folder (for support, without a new build) or WALLPRO_YUV=0.
bool yuvDisabled() {
    char b[8] = {0}; GetEnvironmentVariableA("WALLPRO_YUV", b, sizeof b);
    return b[0] == '0' || GetFileAttributesA((engineDataDir() + "\\no-fast-capture.txt").c_str()) != INVALID_FILE_ATTRIBUTES;
}
// Tests (WALLPRO_YUV_TEST=1 under Wine; the file yuv-test.txt in the Windows smoke test): every picture with an even
// width is handed over as YUY2, whatever its source. Read once, when the engine starts.
bool yuvTest() { static const bool on = [] { char b[8] = {0}; GetEnvironmentVariableA("WALLPRO_YUV_TEST", b, sizeof b); return b[0] == '1' || GetFileAttributesA((engineDataDir() + "\\yuv-test.txt").c_str()) != INVALID_FILE_ATTRIBUTES; }(); return on; }

// The newest picture of a source. The format belongs to the picture: a source that does not set it gives BGRA.
bool takePicture(LiveSource* src, Frame& f, uint64_t have) {
    const int fmt = f.fmt, cs = f.cs;
    f.fmt = kFmtBgra; f.cs = 0;
    if (!src->latest(f, have)) { f.fmt = fmt; f.cs = cs; return false; }
    if (yuvTest() && f.fmt == kFmtBgra && f.w > 1 && !(f.w & 1) && f.pixels.size() >= size_t(f.w) * f.h * 4) {
        std::vector<uint8_t> y(size_t(f.w) * f.h * 2);
        bgraToYuy2(f.pixels.data(), f.w, f.h, y.data());
        f.pixels.swap(y); f.fmt = kFmtYuy2; f.cs = 0;
    }
    return true;
}

const char kYuvVs[] = "float4 main(uint id : SV_VertexID) : SV_Position { return float4(id == 1 ? 3.0 : -1.0, id == 2 ? -3.0 : 1.0, 0, 1); }";
const char kYuvPs[] =
    "Texture2D t : register(t0);\n"
    "cbuffer C : register(b0) { float4 r0; float4 r1; float4 r2; };\n"
    "float4 main(float4 pos : SV_Position) : SV_Target {\n"
    "  float x = floor(pos.x);\n"
    "  float4 p = t.Load(int3(int(x * 0.5), int(pos.y), 0));\n"     // one texel = two pixels: b = Y0, g = U, r = Y1, a = V
    "  float4 v = float4(lerp(p.b, p.r, step(0.5, frac(x * 0.5))), p.g, p.a, 1);\n"
    "  return float4(dot(r0, v), dot(r1, v), dot(r2, v), 1);\n"
    "}\n";
typedef HRESULT (WINAPI* CompileFn)(LPCVOID, SIZE_T, LPCSTR, const void*, void*, LPCSTR, LPCSTR, UINT, UINT, ID3DBlob**, ID3DBlob**);
// The two small programs, compiled once with the compiler that is part of Windows.
bool yuvBlobs(ID3DBlob** vs, ID3DBlob** ps, std::string& why) {
    static Com<ID3DBlob> v, p; static int state = 0; static std::string err;
    if (state == 0) {
        state = -1;
        HMODULE m = LoadLibraryA("d3dcompiler_47.dll");
        CompileFn fn = m ? reinterpret_cast<CompileFn>(reinterpret_cast<void*>(GetProcAddress(m, "D3DCompile"))) : nullptr;
        if (!fn) err = "d3dcompiler_47.dll is missing";
        else {
            Com<ID3DBlob> e1, e2;
            const HRESULT h1 = fn(kYuvVs, sizeof kYuvVs - 1, "yuv-vs", nullptr, nullptr, "main", "vs_4_0", 0, 0, v.put(), e1.put());
            const HRESULT h2 = fn(kYuvPs, sizeof kYuvPs - 1, "yuv-ps", nullptr, nullptr, "main", "ps_4_0", 0, 0, p.put(), e2.put());
            if (SUCCEEDED(h1) && SUCCEEDED(h2) && v && p) state = 1;
            else { ID3DBlob* e = e1 ? e1.get() : e2.get(); err = "the colour program did not compile" + (e ? ": " + std::string(static_cast<const char*>(e->GetBufferPointer()), e->GetBufferSize()).substr(0, 200) : std::string()); }
        }
    }
    why = err; *vs = v.get(); *ps = p.get();
    return state == 1;
}
}  // namespace

// The textures of one YUY2 picture on one card. dc may be null (the check at the start needs no Direct2D picture).
bool Renderer::yuvMake(ID3D11Device* dev, ID2D1DeviceContext* dc, Up& up, int w, int h) {
    up.drop();
    D3D11_TEXTURE2D_DESC td{}; td.Width = UINT(w); td.Height = UINT(h); td.MipLevels = td.ArraySize = 1; td.Format = DXGI_FORMAT_B8G8R8A8_UNORM; td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_DEFAULT; td.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    bool ok = SUCCEEDED(dev->CreateTexture2D(&td, nullptr, up.tex.put())) && SUCCEEDED(dev->CreateRenderTargetView(up.tex.get(), nullptr, up.rtv.put()));
    td.Width = UINT(w / 2); td.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    ok = ok && SUCCEEDED(dev->CreateTexture2D(&td, nullptr, up.ytex.put())) && SUCCEEDED(dev->CreateShaderResourceView(up.ytex.get(), nullptr, up.ysrv.put()));
    td.Usage = D3D11_USAGE_STAGING; td.BindFlags = 0; td.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    for (auto& s : up.stage) ok = ok && SUCCEEDED(dev->CreateTexture2D(&td, nullptr, s.put()));
    if (ok && dc) {
        Com<IDXGISurface> surf;
        D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE, D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE));
        ok = SUCCEEDED(up.tex.as(surf)) && SUCCEEDED(dc->CreateBitmapFromDxgiSurface(surf.get(), &bp, up.bmp.put()));
    }
    if (!ok) { up.drop(); return false; }
    up.w = w; up.h = h; up.fmt = kFmtYuy2;
    return true;
}

// ytex -> tex, as colours. Only ever called outside Direct2D's BeginDraw/EndDraw; it leaves nothing of its own bound.
void Renderer::yuvDraw(ID3D11DeviceContext* ctx, YuvGpu& g, Up& up, int cs) {
    if (g.cs != cs) { float r[3][4]; yuvRows(cs, r); ctx->UpdateSubresource(g.cb.get(), 0, nullptr, r, 0, 0); g.cs = cs; }
    D3D11_VIEWPORT vp{0, 0, float(up.w), float(up.h), 0, 1};
    ID3D11RenderTargetView* rt = up.rtv.get(); ID3D11Buffer* cb = g.cb.get(); ID3D11ShaderResourceView* sv = up.ysrv.get();
    ctx->OMSetRenderTargets(1, &rt, nullptr);
    ctx->OMSetBlendState(nullptr, nullptr, 0xffffffff); ctx->OMSetDepthStencilState(nullptr, 0);
    ctx->RSSetState(nullptr); ctx->RSSetViewports(1, &vp);
    ctx->IASetInputLayout(nullptr); ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    ctx->VSSetShader(g.vs.get(), nullptr, 0); ctx->GSSetShader(nullptr, nullptr, 0); ctx->PSSetShader(g.ps.get(), nullptr, 0);
    ctx->PSSetConstantBuffers(0, 1, &cb); ctx->PSSetShaderResources(0, 1, &sv);
    ctx->Draw(3, 0);
    sv = nullptr; ctx->PSSetShaderResources(0, 1, &sv);
    ctx->OMSetRenderTargets(0, nullptr, nullptr);
}

// What this card needs to turn YUY2 into colours, made once and then checked with a small picture: the card's answer
// must be the same as the arithmetic in yuv.h. A card that fails keeps the old way for every input.
Renderer::YuvGpu& Renderer::yuvFor(ID3D11Device* dev, ID3D11DeviceContext* ctx) {
    auto it = yuvGpu_.find(dev);
    if (it != yuvGpu_.end()) return it->second;
    YuvGpu& g = yuvGpu_[dev];
    std::string why; ID3DBlob *vb = nullptr, *pb = nullptr;
    if (!yuvBlobs(&vb, &pb, why)) { logLine("Capture inputs in full colour, as before: " + why); return g; }
    D3D11_BUFFER_DESC bd{}; bd.ByteWidth = 48; bd.Usage = D3D11_USAGE_DEFAULT; bd.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    if (FAILED(dev->CreateVertexShader(vb->GetBufferPointer(), vb->GetBufferSize(), nullptr, g.vs.put())) ||
        FAILED(dev->CreatePixelShader(pb->GetBufferPointer(), pb->GetBufferSize(), nullptr, g.ps.put())) ||
        FAILED(dev->CreateBuffer(&bd, nullptr, g.cb.put()))) { logLine("Capture inputs in full colour, as before: the graphics card did not take the colour program"); return g; }
    const int W = 16, H = 4;
    Up up; uint8_t src[W * H * 2], want[W * H * 4];
    for (int i = 0; i < W * H * 2; ++i) src[i] = (i & 1) ? uint8_t(40 + (i * 37) % 180) : uint8_t(16 + (i * 53) % 220);
    D3D11_TEXTURE2D_DESC td{}; td.Width = W; td.Height = H; td.MipLevels = td.ArraySize = 1; td.Format = DXGI_FORMAT_B8G8R8A8_UNORM; td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_STAGING; td.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    Com<ID3D11Texture2D> back; D3D11_MAPPED_SUBRESOURCE m{};
    int worst = 999;
    for (int cs = 0; cs < 4 && yuvMake(dev, nullptr, up, W, H) && SUCCEEDED(dev->CreateTexture2D(&td, nullptr, back.put())); cs += 3) {   // BT.709 16-235, then BT.601 0-255
        ctx->UpdateSubresource(up.ytex.get(), 0, nullptr, src, W * 2, 0);
        yuvDraw(ctx, g, up, cs);
        ctx->CopyResource(back.get(), up.tex.get());
        if (FAILED(ctx->Map(back.get(), 0, D3D11_MAP_READ, 0, &m))) { worst = 999; break; }
        yuy2ToBgra(src, W, H, cs, want);
        if (cs == 0) worst = 0;
        for (int y = 0; y < H; ++y) for (int x = 0; x < W; ++x) for (int c = 0; c < 3; ++c)
            worst = std::max(worst, std::abs(int(static_cast<const uint8_t*>(m.pData)[size_t(y) * m.RowPitch + x * 4 + c]) - int(want[(y * W + x) * 4 + c])));
        ctx->Unmap(back.get(), 0); back.reset();
    }
    g.ok = worst <= 2;
    if (!g.ok) logLine("Capture inputs in full colour, as before: the graphics card's colours were off by " + std::to_string(worst) + " in the check");
    return g;
}

// Whether capture inputs hand over YUY2 from now on: every card of the wall has to pass the check.
void Renderer::yuvDecide() {
    bool on = !yuvDisabled() && dev_ && ctx_;
    if (on) { on = yuvFor(dev_.get(), ctx_.get()).ok; for (auto& e : extras_) on = on && yuvFor(e->dev.get(), e->ctx.get()).ok; }
    if (!yuvSaid_ || on != g_yuvOk) {
        yuvSaid_ = true;
        logLine(on ? "Capture inputs: taken in the cards' own format (YUY2); the graphics cards make the colours (checked on " + std::to_string(extras_.size() + 1) + (extras_.empty() ? " card)" : " cards)")
                   : yuvDisabled() ? "Capture inputs in full colour, as before: switched off (no-fast-capture.txt)" : "Capture inputs in full colour, as before");
    }
    g_yuvOk = on;
}

bool Renderer::init(HWND hwnd) {
    hwnd_ = hwnd;
    yuvGpu_.clear();
    t0_ = nowSeconds();
    UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
    D3D_FEATURE_LEVEL fl[] = {D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1, D3D_FEATURE_LEVEL_10_0};
    HRESULT hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, fl, 4, D3D11_SDK_VERSION, dev_.put(), nullptr, ctx_.put());
    if (FAILED(hr)) hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, fl + 1, 3, D3D11_SDK_VERSION, dev_.put(), nullptr, ctx_.put());
    if (FAILED(hr)) hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, flags, fl + 1, 3, D3D11_SDK_VERSION, dev_.put(), nullptr, ctx_.put());
    if (FAILED(hr)) { logLine("D3D11CreateDevice failed"); return false; }

    Com<IDXGIDevice> dxdev; dev_.as(dxdev);
    Com<IDXGIAdapter> adapter; dxdev->GetAdapter(adapter.put());
    DXGI_ADAPTER_DESC ad{}; adapter->GetDesc(&ad); adapter_ = narrow(ad.Description); luid_ = ad.AdapterLuid;
    Com<IDXGIFactory2> fac; adapter->GetParent(__uuidof(IDXGIFactory2), reinterpret_cast<void**>(fac.put()));
    if (!fac) { logLine("DXGI 1.2 not available"); return false; }

    DXGI_SWAP_CHAIN_DESC1 sd{};
    sd.Format = DXGI_FORMAT_B8G8R8A8_UNORM; sd.SampleDesc.Count = 1; sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    sd.BufferCount = kBuffers; sd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD; sd.Scaling = DXGI_SCALING_STRETCH;
    hr = fac->CreateSwapChainForHwnd(dev_.get(), hwnd, &sd, nullptr, nullptr, swap_.put());
    if (FAILED(hr)) {  // Windows 8.1 and older drivers: sequential flip
        sd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        hr = fac->CreateSwapChainForHwnd(dev_.get(), hwnd, &sd, nullptr, nullptr, swap_.put());
    }
    if (FAILED(hr)) { logLine("CreateSwapChainForHwnd failed"); return false; }
    fac->MakeWindowAssociation(hwnd, DXGI_MWA_NO_ALT_ENTER);

    D2D1_FACTORY_OPTIONS fo{}; fo.debugLevel = D2D1_DEBUG_LEVEL_NONE;
    if (FAILED(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, __uuidof(ID2D1Factory1), &fo, reinterpret_cast<void**>(d2f_.put())))) return false;
    if (FAILED(d2f_->CreateDevice(dxdev.get(), d2dev_.put()))) return false;
    fx_.clear(); off_.clear(); snaps_.clear(); snapSpare_.clear();   // 1.2: effects belong to the old drawing contexts
    if (FAILED(d2dev_->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS_NONE, dc_.put()))) return false;
    dc_->SetDpi(96, 96);
    DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), reinterpret_cast<IUnknown**>(dw_.put()));
    CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, __uuidof(IWICImagingFactory), reinterpret_cast<void**>(wic_.put()));
    dc_->CreateSolidColorBrush(kWhite, brush_.put());
    return createTarget();
}

bool Renderer::createTarget() {
    Com<IDXGISurface> surf;
    if (FAILED(swap_->GetBuffer(0, __uuidof(IDXGISurface), reinterpret_cast<void**>(surf.put())))) return false;
    D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_TARGET | D2D1_BITMAP_OPTIONS_CANNOT_DRAW,
                                                         D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE), 96, 96);
    if (FAILED(dc_->CreateBitmapFromDxgiSurface(surf.get(), &bp, target_.put()))) return false;
    dc_->SetTarget(target_.get());
    return true;
}

void Renderer::resize() {
    if (!swap_) return;
    dc_->SetTarget(nullptr); target_.reset();
    // 1 Jan 2027: a refused resize left the old (preview) size, so only a part of the wall was drawn. Let go of everything
    // that still holds the old picture, try again, and say so in the log.
    HRESULT hr = swap_->ResizeBuffers(0, 0, 0, DXGI_FORMAT_UNKNOWN, 0);
    if (FAILED(hr)) { ctx_->ClearState(); ctx_->Flush(); hr = swap_->ResizeBuffers(0, 0, 0, DXGI_FORMAT_UNKNOWN, 0); }
    const bool ok = createTarget();
    if (FAILED(hr) || !ok) { char b[80]; snprintf(b, sizeof b, "The wall's picture could not take its new size (0x%08lX)", (unsigned long)hr); logLine(b); }
}

void Renderer::applyAudio(const Scene& sc) {
    // A source plays sound when at least one of its windows has audio on and the master is not muted, at that
    // window's level. 1.2: windows with a sound priority (1-9) take turns: only the highest one whose source has a
    // picture plays, so when it loses its signal the next one takes over. Priority 0 always plays.
    std::vector<const WinDef*> aw;
    for (const WinDef& w : sc.windows) if (w.audio) aw.push_back(&w);
    for (const Scene& x : sc.walls) for (const WinDef& w : x.windows) if (w.audio) aw.push_back(&w);
    auto alive = [&](const WinDef* w) { auto it = slots_.find(shown(*w).id); return it != slots_.end() && it->second.live && it->second.live->state() == "playing"; };
    int top = 0;
    for (auto* w : aw) if (w->audioPrio > top && alive(w)) top = w->audioPrio;
    std::map<std::string, int> want;   // source -> loudest window level
    for (auto* w : aw) {
        if (w->audioPrio > 0 && w->audioPrio != top) continue;
        auto& v = want[shown(*w).id]; v = std::max(v, w->vol);
    }
    // 1.4: each page source learns the picture shape of (the first) window showing it.
    std::map<std::string, std::string> fits;
    for (const WinDef& w : sc.windows) fits.emplace(shown(w).id, w.fit);
    for (const Scene& x : sc.walls) for (const WinDef& w : x.windows) fits.emplace(shown(w).id, w.fit);
    for (auto& [id, f] : fits) if (auto it = slots_.find(id); it != slots_.end() && it->second.live) it->second.live->setFit(f);
    const double master = std::max(0, std::min(100, sc.masterVolume)) / 100.0;
    for (auto& [id, sl] : slots_) {
        if (!sl.live) continue;
        auto it = want.find(id);
        sl.live->setAudio(!sc.masterMute && it != want.end(), master * (it != want.end() ? it->second / 100.0 : 1.0));
    }
}

bool Renderer::frame(const Scene& sc, bool linkUp, double fps) {
    (void)fps;
    ++tick_;
    if (tick_ % 15 == 0) applyAudio(sc);
    if (tick_ % 120 == 0 && !sideUse_.empty()) {
        const double now = nowSeconds();
        for (auto it = sideUse_.begin(); it != sideUse_.end();) {
            if (now - it->second < 20) { ++it; continue; }
            bool onWall = false;
            for (auto& w : sc.windows) { if (w.src.id == it->first) onWall = true; for (auto& c : w.src.items) if (c.id == it->first) onWall = true; }
            for (auto& x : sc.walls) for (auto& w : x.windows) if (w.src.id == it->first) onWall = true;
            for (auto& w : sc.watch) if (w.id == it->first) onWall = true;
            if (!onWall) { auto sl = slots_.find(it->first); if (sl != slots_.end()) { ground(sl->second); retireSource(std::move(sl->second.live)); slots_.erase(sl); } }   // off the drawing thread
            it = sideUse_.erase(it);
        }
    }
    if (!target_) return true;
    cur_ = 0;
    const double tf0 = nowSeconds();
    loadPictures();
    const double tf1 = nowSeconds();
    base_ = extras_.empty() ? D2D1::Matrix3x2F::Identity()
                            : D2D1::Matrix3x2F::Translation(float(wallRect_.left - primaryRect_.left), float(wallRect_.top - primaryRect_.top));
    dc_->BeginDraw();
    dc_->SetTransform(D2D1::Matrix3x2F::Identity());
    dc_->Clear(D2D1::ColorF(0, 0, 0, 1));
    D2D1_SIZE_F sz = extras_.empty() ? target_->GetSize() : wallSize_;
    if (!extras_.empty()) cull_ = target_->GetSize();
    drawWalls(dc_.get(), sc, sz);
    if (fading_) {
        const double t = (nowSeconds() - fadeStart_) * 1000.0 / std::max(1, fadeMs_);
        if (t >= 1.0) { fading_ = false; fadeFrom_ = Scene(); dropSourcesNotIn(sc); }
        else {
            dc_->SetTransform(D2D1::Matrix3x2F::Identity());
            dc_->PushLayer(D2D1::LayerParameters1(D2D1::InfiniteRect(), nullptr, D2D1_ANTIALIAS_MODE_ALIASED, D2D1::IdentityMatrix(), float(1.0 - t)), nullptr);
            inFade_ = true; drawMain(dc_.get(), fadeFrom_, sz); inFade_ = false;
            dc_->SetTransform(D2D1::Matrix3x2F::Identity());
            dc_->PopLayer();
        }
    }
    if (!linkUp) {  // small notice; the wall keeps showing the last layout
        dc_->SetTransform(D2D1::Matrix3x2F::Identity());
        sz = target_->GetSize();
        D2D1_RECT_F r = D2D1::RectF(sz.width - 330, sz.height - 44, sz.width - 12, sz.height - 12);
        brush_->SetColor(D2D1::ColorF(0, 0, 0, 0.7f)); dc_->FillRectangle(r, brush_.get());
        drawText(dc_.get(), L"Reconnecting to control server…", r, 15, kMuted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    }
    cull_ = D2D1::SizeF(0, 0);
    HRESULT hr = dc_->EndDraw();
    if (hr == HRESULT(D2DERR_RECREATE_TARGET)) return false;
    // The other graphics cards draw their monitors from the same frames (uploaded to each card).
    for (size_t i = 0; i < extras_.size(); ++i) { cur_ = int(i) + 1; if (!drawSurface(extras_[i].get(), sc, linkUp)) { cur_ = 0; return false; } }
    cur_ = 0; base_ = D2D1::Matrix3x2F::Identity();
    applyWants(sc);
    const double tf2 = nowSeconds();
    for (auto& x : extras_) x->swap->Present(0, 0);   // composed by Windows, no tearing; only the primary waits for vsync
    const double tf3 = nowSeconds();
    hr = swap_->Present(1, 0);
    tOther_ += tf3 - tf2;   // the part of the wait that is for the other graphics cards
    tLoad_ += tf1 - tf0; tDraw_ += tf2 - tf1; tPresent_ += nowSeconds() - tf2; ++tFrames_;
    if (!upOff_ && pick_.frame(nowSeconds(), tf2 - tf0, nowSeconds() - tf0, int(loaded_ - picsAt_))) {
        char b[160]; snprintf(b, sizeof b, "Loading pictures: one by one %.1f ms a frame, together %.1f ms: %s", pick_.plainMs(), pick_.togetherMs(), pick_.together() ? "together" : "one by one");
        logLine(b);
    }
    picsAt_ = loaded_;
    return !(hr == HRESULT(DXGI_ERROR_DEVICE_REMOVED) || hr == HRESULT(DXGI_ERROR_DEVICE_RESET));
}

// 1 Jan 2027: screens a few pixels out of line in Windows. Each display's part of the wall is drawn exactly on its own
// monitor; before, the wall was one picture over the whole desktop and a screen showed a strip of its neighbour.
std::vector<RECT> Renderer::mainMonitors(const Scene& sc) const {
    std::vector<RECT> out;
    if (!span_ || sc.hasRegion() || !sc.walls.empty()) return out;
    std::vector<GridRect> m;
    for (const RECT& r : monitors_) m.push_back({int(r.left), int(r.top), int(r.right - r.left), int(r.bottom - r.top)});
    for (const GridRect& g : gridMonitors(std::move(m), sc.cols, sc.rows)) out.push_back(RECT{g.x, g.y, g.x + g.w, g.y + g.h});
    return out;
}

void Renderer::drawMain(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F sz) {
    const auto mons = mainMonitors(sc);
    if (mons.empty()) { drawScene(dc, sc, sz, false); return; }
    const D2D1_MATRIX_3X2_F surf = base_;
    for (size_t i = 0; i < mons.size(); ++i) {
        const RECT& r = mons[i];
        const float w = float(r.right - r.left), h = float(r.bottom - r.top), x = float(r.left - wallRect_.left), y = float(r.top - wallRect_.top);
        const float sx = x + surf._31, sy = y + surf._32;   // on this card's surface; a monitor of the other card is skipped
        if (cull_.width > 0 && (sx >= cull_.width || sy >= cull_.height || sx + w <= 0 || sy + h <= 0)) continue;
        dc->SetTransform(surf);
        dc->PushAxisAlignedClip(D2D1::RectF(x, y, x + w, y + h), D2D1_ANTIALIAS_MODE_ALIASED);
        base_ = D2D1::Matrix3x2F::Translation(x - float(int(i) % sc.cols) * w, y - float(int(i) / sc.cols) * h) * surf;
        drawScene(dc, sc, D2D1::SizeF(w * sc.cols, h * sc.rows), false);
        base_ = surf;
        dc->SetTransform(surf);
        dc->PopAxisAlignedClip();
    }
}

// Several walls on one engine: each wall is drawn into its own part of the desktop. In the preview window (or
// when no wall has a region) the main wall fills the target as before.
void Renderer::drawWalls(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F sz) {
    if (!span_ || (!sc.hasRegion() && sc.walls.empty())) { drawMain(dc, sc, sz); return; }
    const D2D1_MATRIX_3X2_F surf = base_;
    auto one = [&](const Scene& w) {
        RECT r = w.hasRegion() ? w.region : wallRect_;
        const float x = float(r.left - wallRect_.left), y = float(r.top - wallRect_.top), rw = float(r.right - r.left), rh = float(r.bottom - r.top);
        dc->SetTransform(surf);
        dc->PushAxisAlignedClip(D2D1::RectF(x, y, x + rw, y + rh), D2D1_ANTIALIAS_MODE_ALIASED);
        base_ = D2D1::Matrix3x2F::Translation(x, y) * surf;
        drawScene(dc, w, D2D1::SizeF(rw, rh), false);
        base_ = surf;
        dc->SetTransform(surf);
        dc->PopAxisAlignedClip();
    };
    one(sc);
    for (const Scene& w : sc.walls) if (!w.virt) one(w);
}

bool Renderer::drawSurface(Surface* s, const Scene& sc, bool linkUp) {
    (void)linkUp;
    if (!s->target) return true;
    base_ = D2D1::Matrix3x2F::Translation(float(wallRect_.left - s->rect.left), float(wallRect_.top - s->rect.top));
    // Draw with this card's brush and pictures (the drawing code uses the members).
    std::swap(brush_, s->brush); std::swap(images_, s->images);
    s->dc->BeginDraw();
    s->dc->SetTransform(D2D1::Matrix3x2F::Identity());
    s->dc->Clear(D2D1::ColorF(0, 0, 0, 1));
    cull_ = s->target->GetSize();
    drawWalls(s->dc.get(), sc, wallSize_);
    cull_ = D2D1::SizeF(0, 0);
    if (fading_) {
        const double t = (nowSeconds() - fadeStart_) * 1000.0 / std::max(1, fadeMs_);
        if (t < 1.0) {
            s->dc->SetTransform(D2D1::Matrix3x2F::Identity());
            s->dc->PushLayer(D2D1::LayerParameters1(D2D1::InfiniteRect(), nullptr, D2D1_ANTIALIAS_MODE_ALIASED, D2D1::IdentityMatrix(), float(1.0 - t)), nullptr);
            inFade_ = true; drawMain(s->dc.get(), fadeFrom_, wallSize_); inFade_ = false;
            s->dc->SetTransform(D2D1::Matrix3x2F::Identity());
            s->dc->PopLayer();
        }
    }
    HRESULT hr = s->dc->EndDraw();
    std::swap(brush_, s->brush); std::swap(images_, s->images);
    return hr != HRESULT(D2DERR_RECREATE_TARGET);
}

std::string Renderer::setSurfaces(const RECT& wall, const RECT& primary, const std::vector<std::pair<HWND, OutputGroup>>& extras) {
    for (auto& [id, sl] : slots_) { ground(sl); sl.xb.clear(); }   // before the cards go: their buffers may be in use
    for (auto& e : extras_) yuvGpu_.erase(e->dev.get());
    extras_.clear();
    wallRect_ = wall; primaryRect_ = primary;
    wallSize_ = D2D1::SizeF(float(wall.right - wall.left), float(wall.bottom - wall.top));
    if (extras.empty()) { yuvDecide(); return "one graphics surface"; }
    Com<IDXGIFactory1> fac;
    if (FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(fac.put())))) return "DXGI factory failed";
    std::string desc = adapter_;
    for (auto& [hwnd, g] : extras) {
        auto s = std::make_unique<Surface>();
        s->hwnd = hwnd; s->rect = g.rect; s->adapter = g.adapter; s->luid = g.luid;
        Com<IDXGIAdapter1> ad;
        for (UINT i = 0; fac->EnumAdapters1(i, ad.put()) != DXGI_ERROR_NOT_FOUND; ++i) {
            DXGI_ADAPTER_DESC1 d{}; ad->GetDesc1(&d);
            if (d.AdapterLuid.LowPart == g.luid.LowPart && d.AdapterLuid.HighPart == g.luid.HighPart) break;
            ad.reset();
        }
        UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
        D3D_FEATURE_LEVEL fl[] = {D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1, D3D_FEATURE_LEVEL_10_0};
        HRESULT hr = ad ? D3D11CreateDevice(ad.get(), D3D_DRIVER_TYPE_UNKNOWN, nullptr, flags, fl + 1, 3, D3D11_SDK_VERSION, s->dev.put(), nullptr, s->ctx.put())
                        : D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, fl + 1, 3, D3D11_SDK_VERSION, s->dev.put(), nullptr, s->ctx.put());
        if (FAILED(hr)) { logLine("Second graphics card: could not create a device on " + g.adapter); continue; }
        Com<IDXGIDevice> dxdev; s->dev.as(dxdev);
        Com<IDXGIAdapter> a2; dxdev->GetAdapter(a2.put());
        Com<IDXGIFactory2> f2; a2->GetParent(__uuidof(IDXGIFactory2), reinterpret_cast<void**>(f2.put()));
        DXGI_SWAP_CHAIN_DESC1 sd{};
        sd.Format = DXGI_FORMAT_B8G8R8A8_UNORM; sd.SampleDesc.Count = 1; sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        sd.BufferCount = kBuffers; sd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD; sd.Scaling = DXGI_SCALING_STRETCH;
        if (!f2 || FAILED(f2->CreateSwapChainForHwnd(s->dev.get(), hwnd, &sd, nullptr, nullptr, s->swap.put()))) { logLine("Second graphics card: no swap chain"); continue; }
        f2->MakeWindowAssociation(hwnd, DXGI_MWA_NO_ALT_ENTER);
        fx_.clear(); off_.clear();
        if (FAILED(d2f_->CreateDevice(dxdev.get(), s->d2dev.put())) || FAILED(s->d2dev->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS_NONE, s->dc.put()))) continue;
        s->dc->SetDpi(96, 96);
        s->dc->CreateSolidColorBrush(kWhite, s->brush.put());
        Com<IDXGISurface> surf;
        if (FAILED(s->swap->GetBuffer(0, __uuidof(IDXGISurface), reinterpret_cast<void**>(surf.put())))) continue;
        D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_TARGET | D2D1_BITMAP_OPTIONS_CANNOT_DRAW,
                                                             D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE), 96, 96);
        if (FAILED(s->dc->CreateBitmapFromDxgiSurface(surf.get(), &bp, s->target.put()))) continue;
        s->dc->SetTarget(s->target.get());
        desc += " + " + g.adapter;
        extras_.push_back(std::move(s));
    }
    yuvDecide();
    return std::to_string(extras_.size() + 1) + " graphics surfaces: " + desc;
}

json Renderer::surfaces() const {
    json a = json::array();
    auto add = [&](const std::string& n, const RECT& r) { a.push_back({{"adapter", n}, {"x", r.left}, {"y", r.top}, {"w", r.right - r.left}, {"h", r.bottom - r.top}}); };
    if (extras_.empty()) { RECT r{}; if (hwnd_) GetWindowRect(hwnd_, &r); add(adapter_, r); return a; }
    add(adapter_, primaryRect_);
    for (auto& s : extras_) add(s->adapter, s->rect);
    return a;
}

void Renderer::drawScene(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F t, bool forSnapshot) {
    if (sc.led && !forSnapshot) { drawLedScene(dc, sc, t); return; }
    const float W = float(sc.width()), H = float(sc.height());
    const float s = std::min(t.width / W, t.height / H);
    const float ox = (t.width - W * s) / 2, oy = (t.height - H * s) / 2;
    const D2D1_MATRIX_3X2_F m = D2D1::Matrix3x2F::Scale(s, s) * D2D1::Matrix3x2F::Translation(ox, oy) * (forSnapshot ? snapBase_ : base_);
    dc->SetTransform(m);
    drawBackground(dc, sc, W, H);
    if (sc.bezel > 0 && (sc.cols > 1 || sc.rows > 1) && !forSnapshot) {
        // Bezel compensation: the layout is stretched over a canvas that includes the hidden strips behind
        // the display frames, and each display shows only its own part of it, so lines stay straight.
        const float B = float(sc.bezel);
        const float sx = (W + (sc.cols - 1) * B) / W, sy = (H + (sc.rows - 1) * B) / H;
        for (int row = 0; row < sc.rows; ++row)
            for (int col = 0; col < sc.cols; ++col) {
                dc->SetTransform(m);
                dc->PushAxisAlignedClip(D2D1::RectF(float(col * sc.dw), float(row * sc.dh), float((col + 1) * sc.dw), float((row + 1) * sc.dh)), D2D1_ANTIALIAS_MODE_ALIASED);
                dc->SetTransform(D2D1::Matrix3x2F::Scale(sx, sy) * D2D1::Matrix3x2F::Translation(-col * B, -row * B) * m);
                drawLayer(dc, sc);
                dc->SetTransform(m);
                dc->PopAxisAlignedClip();
            }
    } else {
        drawLayer(dc, sc);
    }
    dc->SetTransform(m);
    if (!inFade_ && !noInk && (sc.wallId.empty() || sc.wallId == "main") && (ink.board || !ink.strokes.empty())) drawInk(dc, W, H);
    drawCaptions(dc, sc);
    drawMessage(dc, sc);
    drawPointers(dc, sc);
    if (!sc.watermark.empty()) {   // licensing: small, on every display, also in snapshots
        const std::wstring wm = widen(sc.watermark);
        const float fs = std::max(14.f, float(sc.dh) * 0.026f);
        for (int row = 0; row < sc.rows; ++row)
            for (int col = 0; col < sc.cols; ++col) {
                const float x1 = float((col + 1) * sc.dw) - fs, y1 = float((row + 1) * sc.dh) - fs * 0.8f;
                D2D1_RECT_F r = D2D1::RectF(x1 - fs * 22, y1 - fs * 1.8f, x1, y1);
                drawText(dc, wm, r, fs, D2D1::ColorF(1, 1, 1, 0.55f), true, DWRITE_TEXT_ALIGNMENT_TRAILING, DWRITE_PARAGRAPH_ALIGNMENT_FAR);
            }
    }
    // In the preview window, faint lines show where the physical displays meet. Never on the wall itself: with the screens
    // a few pixels out of line in Windows the desktop is not exactly the wall's size, and the lines showed at the screens'
    // edges (first six-screen controller, 1 Jan 2027).
    if (!forSnapshot && !span_ && (ox > 0.5f || oy > 0.5f || std::fabs(t.width - W) > 1)) {
        brush_->SetColor(D2D1::ColorF(1, 1, 1, 0.18f));
        for (int c = 1; c < sc.cols; ++c) dc->DrawLine(D2D1::Point2F(float(c * sc.dw), 0), D2D1::Point2F(float(c * sc.dw), H), brush_.get(), 2 / s);
        for (int r = 1; r < sc.rows; ++r) dc->DrawLine(D2D1::Point2F(0, float(r * sc.dh)), D2D1::Point2F(W, float(r * sc.dh)), brush_.get(), 2 / s);
    }
}

// 1.0 LED wall: the outputs are cols×rows of outW×outH; each output shows its dw×dh tile of the wall 1:1 at
// (ledX, ledY) and black around it, so an LED processor that takes only that area gets every wall pixel unscaled.
void Renderer::drawLedScene(ID2D1DeviceContext* dc, const Scene& sc, D2D1_SIZE_F t) {
    const float W = float(sc.width()), H = float(sc.height());
    const float OW = float(sc.outWidth()), OH = float(sc.outHeight());
    const float s = std::min(t.width / OW, t.height / OH);
    const float ox = (t.width - OW * s) / 2, oy = (t.height - OH * s) / 2;
    const D2D1_MATRIX_3X2_F m = D2D1::Matrix3x2F::Scale(s, s) * D2D1::Matrix3x2F::Translation(ox, oy) * base_;
    dc->SetTransform(m);
    brush_->SetColor(D2D1::ColorF(0, 0, 0, 1)); dc->FillRectangle(D2D1::RectF(0, 0, OW, OH), brush_.get());
    for (int row = 0; row < sc.rows; ++row)
        for (int col = 0; col < sc.cols; ++col) {
            const float x0 = float(col * sc.outW + sc.ledX), y0 = float(row * sc.outH + sc.ledY);
            dc->SetTransform(m);
            dc->PushAxisAlignedClip(D2D1::RectF(x0, y0, x0 + sc.dw, y0 + sc.dh), D2D1_ANTIALIAS_MODE_ALIASED);
            const D2D1_MATRIX_3X2_F tm = D2D1::Matrix3x2F::Translation(x0 - float(col * sc.dw), y0 - float(row * sc.dh)) * m;
            dc->SetTransform(tm);
            drawBackground(dc, sc, W, H);
            drawLayer(dc, sc);
            dc->SetTransform(tm);
            if (!inFade_ && !noInk && (sc.wallId.empty() || sc.wallId == "main") && (ink.board || !ink.strokes.empty())) drawInk(dc, W, H);
            drawCaptions(dc, sc);
            drawMessage(dc, sc);
            drawPointers(dc, sc);
            if (!sc.watermark.empty()) {
                const float fs = std::max(12.f, float(sc.dh) * 0.04f);
                const float x1 = float((col + 1) * sc.dw) - fs * 0.6f, y1 = float((row + 1) * sc.dh) - fs * 0.5f;
                drawText(dc, widen(sc.watermark), D2D1::RectF(x1 - fs * 22, y1 - fs * 1.8f, x1, y1), fs, D2D1::ColorF(1, 1, 1, 0.55f), true, DWRITE_TEXT_ALIGNMENT_TRAILING, DWRITE_PARAGRAPH_ALIGNMENT_FAR);
            }
            dc->SetTransform(m);
            dc->PopAxisAlignedClip();
        }
    // In the preview window, show where each output and its LED area are.
    if (!span_ && (ox > 0.5f || oy > 0.5f || std::fabs(t.width - OW) > 1)) {
        dc->SetTransform(m);
        brush_->SetColor(D2D1::ColorF(1, 1, 1, 0.18f));
        for (int c = 1; c < sc.cols; ++c) dc->DrawLine(D2D1::Point2F(float(c * sc.outW), 0), D2D1::Point2F(float(c * sc.outW), OH), brush_.get(), 2 / s);
        for (int r = 1; r < sc.rows; ++r) dc->DrawLine(D2D1::Point2F(0, float(r * sc.outH)), D2D1::Point2F(OW, float(r * sc.outH)), brush_.get(), 2 / s);
    }
}

static Com<ID2D1Bitmap1> loadImage(IWICImagingFactory* wic, ID2D1DeviceContext* dc, const std::string& path, std::string& err);

void Renderer::beginFade(const Scene& from, int ms) { fadeFrom_ = from; fadeStart_ = nowSeconds(); fadeMs_ = ms; fading_ = true; }

// ---------- 0.9 ink ----------
// 1.2 message on the wall: a band (top, middle or bottom) or the whole screen, repeated on every display (or, since
// 12 Dec 2026, once across the entire wall) so it can be
// read from anywhere. Emergency is red, warning amber, info dark blue; it can blink.
void Renderer::drawMessage(ID2D1DeviceContext* dc, const Scene& sc) {
    if (sc.msgText.empty()) return;
    const std::wstring t = widen(sc.msgText);
    const D2D1_COLOR_F bg = sc.msgStyle == "emergency" ? D2D1::ColorF(0.80f, 0.07f, 0.09f, 0.94f) : sc.msgStyle == "warning" ? D2D1::ColorF(0.96f, 0.66f, 0.05f, 0.94f) : D2D1::ColorF(0.06f, 0.12f, 0.30f, 0.92f);
    const D2D1_COLOR_F fg = sc.msgStyle == "warning" ? D2D1::ColorF(0.10f, 0.07f, 0.01f, 1) : D2D1::ColorF(1, 1, 1, 1);
    if (sc.msgBlink && std::fmod(nowSeconds() - t0_, 1.2) > 0.85) return;   // off for a moment every 1.2 s
    // 12 Dec 2026: across the entire wall. "full" fills the wall with one message; a band runs the full width of the wall
    // and sits inside one row of displays (top row, bottom row or the middle row), so no horizontal bezel cuts the text.
    if (sc.msgSpan) {
        const float W = float(sc.width()), H = float(sc.height()), dh = float(sc.dh);
        D2D1_RECT_F r;
        if (sc.msgPos == "full") r = D2D1::RectF(0, 0, W, H);
        else {
            const int row = sc.msgPos == "top" ? 0 : sc.msgPos == "middle" ? (sc.rows - 1) / 2 : sc.rows - 1;
            const float bh = dh * 0.26f, y0 = row * dh;
            const float top = sc.msgPos == "top" ? y0 : sc.msgPos == "middle" ? y0 + (dh - bh) / 2 : y0 + dh - bh;
            r = D2D1::RectF(0, top, W, top + bh);
        }
        brush_->SetColor(bg); dc->FillRectangle(r, brush_.get());
        const float rh = r.bottom - r.top, rw = r.right - r.left;
        const float fs = std::max(18.f, std::min(rh * (sc.msgPos == "full" ? 0.14f : 0.42f), rw * 0.06f));
        drawText(dc, t, D2D1::RectF(r.left + float(sc.dw) * 0.04f, r.top + rh * 0.06f, r.right - float(sc.dw) * 0.04f, r.bottom - rh * 0.06f), fs, fg, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        return;
    }
    for (int row = 0; row < sc.rows; ++row)
        for (int col = 0; col < sc.cols; ++col) {
            const float x0 = float(col * sc.dw), y0 = float(row * sc.dh), w = float(sc.dw), h = float(sc.dh);
            D2D1_RECT_F r;
            if (sc.msgPos == "full") r = D2D1::RectF(x0, y0, x0 + w, y0 + h);
            else {
                const float bh = h * 0.22f;
                const float top = sc.msgPos == "top" ? y0 : sc.msgPos == "middle" ? y0 + (h - bh) / 2 : y0 + h - bh;
                r = D2D1::RectF(x0, top, x0 + w, top + bh);
            }
            brush_->SetColor(bg); dc->FillRectangle(r, brush_.get());
            const float rh = r.bottom - r.top, fs = std::max(18.f, std::min(rh * (sc.msgPos == "full" ? 0.12f : 0.34f), w * 0.05f));
            drawText(dc, t, D2D1::RectF(r.left + w * 0.04f, r.top + rh * 0.06f, r.right - w * 0.04f, r.bottom - rh * 0.06f), fs, fg, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        }
}

// 1.6 meeting-room AI: captions in a dark band across the whole wall, readable from the back of the room.
// A message on the wall (drawn after) covers them; they go when the server stops sending (20 s safety).
void Renderer::drawCaptions(ID2D1DeviceContext* dc, const Scene& sc) {
    if (captions.lines.empty() || nowSeconds() - captions.at > 20) return;
    if ((sc.wallId.empty() ? std::string("main") : sc.wallId) != captions.wall) return;
    const float W = float(sc.width()), H = float(sc.height());
    const float fs = std::max(18.f, float(sc.dh) * std::clamp(captions.size, 0.02f, 0.12f));
    const float lh = fs * 1.32f, pad = fs * 0.45f;
    const float bh = lh * float(captions.lines.size()) + pad * 2;
    const float bw = std::min(W, std::max(float(sc.dw), fs * 34.f));   // about 60 characters a line on a wide wall
    const float x0 = (W - bw) / 2, y0 = captions.top ? fs * 0.6f : H - bh - fs * 0.6f;
    brush_->SetColor(D2D1::ColorF(0, 0, 0, 0.74f));
    dc->FillRoundedRectangle(D2D1::RoundedRect(D2D1::RectF(x0, y0, x0 + bw, y0 + bh), fs * 0.3f, fs * 0.3f), brush_.get());
    for (size_t i = 0; i < captions.lines.size(); ++i) {
        const float y = y0 + pad + lh * float(i);
        // Older lines a little dimmer, so the eye finds the newest.
        const float a = i + 1 == captions.lines.size() ? 1.f : 0.82f;
        drawText(dc, captions.lines[i], D2D1::RectF(x0 + pad, y, x0 + bw - pad, y + lh), fs, D2D1::ColorF(1, 1, 1, a), false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    }
}

// 1.4 control room: an arrow with the operator's name for each pointer on this wall; hidden 10 s after it last moved.
void Renderer::drawPointers(ID2D1DeviceContext* dc, const Scene& sc) {
    if (pointers.empty() || !d2f_) return;
    const double now = nowSeconds();
    const std::string wall = sc.wallId.empty() ? "main" : sc.wallId;
    for (const WallPointer& p : pointers) {
        if (now - p.at > 10 || (p.wall.empty() ? "main" : p.wall) != wall) continue;
        const float k = std::max(24.f, float(sc.dh) * 0.045f);   // arrow height: easy to find from across the room
        Com<ID2D1PathGeometry> g; Com<ID2D1GeometrySink> s;
        if (FAILED(d2f_->CreatePathGeometry(g.put())) || FAILED(g->Open(s.put()))) continue;
        const float x = p.x, y = p.y;
        s->BeginFigure(D2D1::Point2F(x, y), D2D1_FIGURE_BEGIN_FILLED);
        const D2D1_POINT_2F pts[] = { {x, y + k}, {x + k * 0.27f, y + k * 0.75f}, {x + k * 0.47f, y + k * 1.15f}, {x + k * 0.62f, y + k * 1.08f},
                                      {x + k * 0.43f, y + k * 0.68f}, {x + k * 0.78f, y + k * 0.68f} };
        s->AddLines(pts, 6);
        s->EndFigure(D2D1_FIGURE_END_CLOSED); s->Close();
        brush_->SetColor(p.color); dc->FillGeometry(g.get(), brush_.get());
        brush_->SetColor(D2D1::ColorF(1, 1, 1, 1)); dc->DrawGeometry(g.get(), brush_.get(), std::max(1.5f, k * 0.07f));
        if (!p.name.empty()) {
            const float fs = k * 0.5f; const std::wstring t = widen(p.name);
            const D2D1_RECT_F r = D2D1::RectF(x + k * 0.7f, y + k * 1.05f, x + k * 0.7f + fs * 0.62f * float(t.size()) + fs, y + k * 1.05f + fs * 1.6f);
            brush_->SetColor(p.color); dc->FillRoundedRectangle(D2D1::RoundedRect(r, fs * 0.35f, fs * 0.35f), brush_.get());
            drawText(dc, t, D2D1::RectF(r.left + fs * 0.4f, r.top, r.right - fs * 0.2f, r.bottom), fs, D2D1::ColorF(1, 1, 1, 1), true, DWRITE_TEXT_ALIGNMENT_LEADING, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        }
    }
}

void Renderer::drawInk(ID2D1DeviceContext* dc, float W, float H) {
    if (ink.board) { brush_->SetColor(ink.bg); dc->FillRectangle(D2D1::RectF(0, 0, W, H), brush_.get()); }
    if (!d2f_) return;
    Com<ID2D1StrokeStyle> round;
    d2f_->CreateStrokeStyle(D2D1::StrokeStyleProperties(D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_LINE_JOIN_ROUND), nullptr, 0, round.put());
    auto P = [&](const D2D1_POINT_2F& p) { return D2D1::Point2F(p.x * W, p.y * H); };
    for (const InkStroke& s : ink.strokes) {
        if (s.pts.empty()) continue;
        const float w = std::max(1.f, s.width * H);
        D2D1_COLOR_F c = s.color;
        if (s.tool == "text") {
            if (s.text.empty()) continue;
            const float fs = std::max(10.f, s.width * H);
            const D2D1_POINT_2F a = P(s.pts[0]);
            drawText(dc, s.text, D2D1::RectF(a.x, a.y, a.x + W, a.y + fs * 4), fs, c, true, DWRITE_TEXT_ALIGNMENT_LEADING, DWRITE_PARAGRAPH_ALIGNMENT_NEAR);
            continue;
        }
        if (s.tool == "hl") c.a = 0.38f;
        brush_->SetColor(c);
        const D2D1_POINT_2F a = P(s.pts.front()), b = P(s.pts.back());
        if (s.tool == "line" || s.tool == "arrow") {
            dc->DrawLine(a, b, brush_.get(), w, round.get());
            if (s.tool == "arrow") {
                const float dx = b.x - a.x, dy = b.y - a.y, len = std::sqrt(dx * dx + dy * dy);
                if (len > 1) {
                    const float ux = dx / len, uy = dy / len, hl = std::max(w * 4.f, std::min(len * 0.35f, w * 7.f));
                    dc->DrawLine(b, D2D1::Point2F(b.x - hl * (ux * 0.866f - uy * 0.5f), b.y - hl * (uy * 0.866f + ux * 0.5f)), brush_.get(), w, round.get());
                    dc->DrawLine(b, D2D1::Point2F(b.x - hl * (ux * 0.866f + uy * 0.5f), b.y - hl * (uy * 0.866f - ux * 0.5f)), brush_.get(), w, round.get());
                }
            }
        } else if (s.tool == "rect") {
            dc->DrawRectangle(D2D1::RectF(std::min(a.x, b.x), std::min(a.y, b.y), std::max(a.x, b.x), std::max(a.y, b.y)), brush_.get(), w, round.get());
        } else if (s.tool == "ellipse") {
            dc->DrawEllipse(D2D1::Ellipse(D2D1::Point2F((a.x + b.x) / 2, (a.y + b.y) / 2), std::fabs(b.x - a.x) / 2, std::fabs(b.y - a.y) / 2), brush_.get(), w, round.get());
        } else {   // pen, highlighter: smooth path through the points
            const float lw = s.tool == "hl" ? w * 3.f : w;
            if (s.pts.size() == 1) { dc->FillEllipse(D2D1::Ellipse(a, lw / 2, lw / 2), brush_.get()); continue; }
            Com<ID2D1PathGeometry> g; Com<ID2D1GeometrySink> k;
            if (FAILED(d2f_->CreatePathGeometry(g.put())) || FAILED(g->Open(k.put()))) continue;
            k->BeginFigure(a, D2D1_FIGURE_BEGIN_HOLLOW);
            for (size_t i = 1; i + 1 < s.pts.size(); ++i) {   // quadratic curves through midpoints
                const D2D1_POINT_2F p = P(s.pts[i]), q = P(s.pts[i + 1]);
                k->AddQuadraticBezier(D2D1::QuadraticBezierSegment(p, D2D1::Point2F((p.x + q.x) / 2, (p.y + q.y) / 2)));
            }
            k->AddLine(b);
            k->EndFigure(D2D1_FIGURE_END_OPEN); k->Close();
            dc->DrawGeometry(g.get(), brush_.get(), lw, round.get());
        }
    }
}

bool Renderer::screenToWall(const Scene& sc, POINT p, float& nx, float& ny) {
    RECT r{};
    if (const auto mons = mainMonitors(sc); !mons.empty()) {
        for (size_t i = 0; i < mons.size(); ++i) if (PtInRect(&mons[i], p)) {
            const RECT& m = mons[i];
            nx = (float(int(i) % sc.cols) + float(p.x - m.left) / float(m.right - m.left)) / float(sc.cols);
            ny = (float(int(i) / sc.cols) + float(p.y - m.top) / float(m.bottom - m.top)) / float(sc.rows);
            return true;
        }
        return false;
    }
    if (span_) {
        r = sc.hasRegion() ? sc.region : wallRect_;
        if (r.right <= r.left && hwnd_) GetWindowRect(hwnd_, &r);
    } else if (hwnd_) {
        GetClientRect(hwnd_, &r);
        POINT tl{r.left, r.top}, br{r.right, r.bottom}; ClientToScreen(hwnd_, &tl); ClientToScreen(hwnd_, &br);
        r = RECT{tl.x, tl.y, br.x, br.y};
    }
    const float rw = float(r.right - r.left), rh = float(r.bottom - r.top), W = float(sc.width()), H = float(sc.height());
    if (rw <= 0 || rh <= 0 || W <= 0 || H <= 0) return false;
    const float s = std::min(rw / W, rh / H), ox = (rw - W * s) / 2, oy = (rh - H * s) / 2;
    nx = (float(p.x - r.left) - ox) / (W * s); ny = (float(p.y - r.top) - oy) / (H * s);
    return nx >= 0 && nx <= 1 && ny >= 0 && ny <= 1;
}

void Renderer::drawBackground(ID2D1DeviceContext* dc, const Scene& sc, float W, float H) {
    brush_->SetColor(hexColor(sc.bg)); dc->FillRectangle(D2D1::RectF(0, 0, W, H), brush_.get());
    if (sc.background.empty()) return;
    auto it = images_.find(sc.background);
    if (it == images_.end()) { std::string err; images_[sc.background] = loadImage(wic_.get(), dc, sc.background, err); it = images_.find(sc.background); }
    if (!it->second) return;
    // Cover the whole wall, keeping the picture's shape.
    D2D1_SIZE_F is = it->second->GetSize();
    const float k = std::max(W / is.width, H / is.height), vw = W / k, vh = H / k;
    D2D1_RECT_F src = D2D1::RectF((is.width - vw) / 2, (is.height - vh) / 2, (is.width + vw) / 2, (is.height + vh) / 2);
    D2D1_RECT_F dst = D2D1::RectF(0, 0, W, H);
    dc->DrawBitmap(it->second.get(), &dst, 1.0f, D2D1_INTERPOLATION_MODE_HIGH_QUALITY_CUBIC, &src, nullptr);
}

const SourceDef& Renderer::shown(const WinDef& w) {
    if (w.src.type != "cycle" || w.src.items.empty()) return w.src;
    const auto n = w.src.items.size();
    const auto i = size_t(nowSeconds() / std::max(1, w.src.interval)) % n;
    return w.src.items[i];
}

bool needsSlotPublic(const SourceDef& d);
static bool needsSlot(const SourceDef& d) { return d.type != "pattern" && d.type != "image" && d.type != "clock" && d.type != "ticker" && d.type != "cycle"; }

bool needsSlotPublic(const SourceDef& d) { return needsSlot(d); }

void Renderer::drawLayer(ID2D1DeviceContext* dc, const Scene& sc) {
    for (const SourceDef& d : sc.watch) if (needsSlot(d)) slot(d);  // running, not drawn
    // 2 Jan 2027 (V-Server: layouts with 78 to 150 windows piled on six displays took 26 ms a frame to draw): a window
    // that lies wholly under a later window which is certain to paint its whole rectangle is not drawn. "Certain" is
    // kept narrow: a live picture that is already there, not see-through, not turned, mirrored or adjusted. Every
    // window is clipped to its own rectangle, so nothing of a skipped window could have shown.
    const size_t nw = sc.windows.size();
    std::vector<char> under(nw, 0);
    if (nw > 1) {
        std::vector<char> solid(nw, 0);
        for (size_t j = 0; j < nw; ++j) {
            const WinDef& w = sc.windows[j];
            if (w.opacity < 0.999f || w.rotate % 360 != 0 || w.flipH || w.flipV || w.adjusted() || w.src.type == "cycle" || !needsSlot(w.src)) continue;
            auto it = slots_.find(w.src.id);
            if (it == slots_.end() || !it->second.live) continue;
            const Slot& sl = it->second;
            solid[j] = cur_ > 0 ? (size_t(cur_) <= sl.xb.size() && sl.xb[size_t(cur_ - 1)].bmp) : bool(sl.bmp);
        }
        for (size_t i = 0; i + 1 < nw; ++i) {
            const WinDef& a = sc.windows[i];
            for (size_t j = i + 1; j < nw && !under[i]; ++j) {
                const WinDef& b = sc.windows[j];
                under[i] = solid[j] && b.x <= a.x + 0.01 && b.y <= a.y + 0.01 && b.x + b.w >= a.x + a.w - 0.01 && b.y + b.h >= a.y + a.h - 0.01;
            }
        }
    }
    for (size_t wi = 0; wi < nw; ++wi) {
        const WinDef& w = sc.windows[wi];
        // Keep every source of a cycle running, so the switch to the next one is instant.
        if (w.src.type == "cycle") for (const SourceDef& c : w.src.items) if (needsSlot(c)) slot(c);
        if (under[wi]) {
            // Its source keeps running and its picture is still looked at (no signal, black, frozen), but not loaded.
            if (w.src.type != "cycle" && needsSlot(w.src)) {
                Slot& sl = slot(w.src);
                if (sl.fetched != tick_ && !sl.fly) { sl.fetched = tick_; if (sl.live && takePicture(sl.live.get(), sl.frame, sl.frame.seq)) { checkPicture(sl); ++sl.taken; ++picsTaken_; } }
            }
            continue;
        }
        D2D1_RECT_F r = D2D1::RectF(float(w.x), float(w.y), float(w.x + w.w), float(w.y + w.h));
        dc->PushAxisAlignedClip(r, D2D1_ANTIALIAS_MODE_ALIASED);
        const bool layer = w.opacity < 0.999f;
        if (layer) dc->PushLayer(D2D1::LayerParameters1(r, nullptr, D2D1_ANTIALIAS_MODE_ALIASED, D2D1::IdentityMatrix(), w.opacity), nullptr);
        if (w.rotate || w.flipH || w.flipV) {
            // Draw into a rectangle of the turned shape, then mirror and rotate it about the window's centre.
            D2D1_MATRIX_3X2_F t0; dc->GetTransform(&t0);
            const float cx = (r.left + r.right) / 2, cy = (r.top + r.bottom) / 2, hw = (r.right - r.left) / 2, hh = (r.bottom - r.top) / 2;
            // 10 Dec 2026 (note 1): any angle. The picture keeps the window's shape (turned on its side when the angle
            // is nearer 90 or 270) and is made just small enough that, turned, it still fits inside the window; at 0,
            // 90, 180 and 270 degrees this is exactly the window (or its turned shape) as before.
            const float rad = float(w.rotate) * 3.14159265f / 180.f, ac = std::fabs(std::cos(rad)), as = std::fabs(std::sin(rad));
            const bool swap = as > ac;
            float pw = swap ? 2 * hh : 2 * hw, ph = swap ? 2 * hw : 2 * hh;
            const float bw = pw * ac + ph * as, bh = pw * as + ph * ac;
            const float k = std::min(1.f, std::min(bw > 0 ? 2 * hw / bw : 1.f, bh > 0 ? 2 * hh / bh : 1.f));
            pw *= k; ph *= k;
            D2D1_RECT_F rr = D2D1::RectF(cx - pw / 2, cy - ph / 2, cx + pw / 2, cy + ph / 2);
            const D2D1_MATRIX_3X2_F flip = D2D1::Matrix3x2F::Scale(w.flipH ? -1.f : 1.f, w.flipV ? -1.f : 1.f, D2D1::Point2F(cx, cy));
            dc->SetTransform(flip * D2D1::Matrix3x2F::Rotation(float(w.rotate), D2D1::Point2F(cx, cy)) * t0);
            drawWindow(dc, sc, w, rr);
            dc->SetTransform(t0);
        } else {
            drawWindow(dc, sc, w, r);
        }
        drawDecor(dc, sc, w, r);
        if (layer) dc->PopLayer();
        dc->PopAxisAlignedClip();
    }
}

// 1.2 picture controls. Brightness, contrast, saturation, hue and colour temperature are one colour matrix; gamma,
// sharpening and the colour key are further Direct2D effects (sharpen and chroma key need Windows 10 or later).
namespace {
const CLSID kSharpen = {0xC9B887CB, 0xC5FF, 0x4DC5, {0x97, 0x79, 0x27, 0x3D, 0xCF, 0x41, 0x7C, 0x7D}};
const CLSID kChromaKey = {0x74C01F5B, 0x2A0D, 0x408C, {0x88, 0xE2, 0xC7, 0xA3, 0xC7, 0x19, 0x77, 0x42}};
const CLSID kColorMatrix = {0x921F03D6, 0x641C, 0x47DF, {0x85, 0x2D, 0xB4, 0xBB, 0x61, 0x53, 0xAE, 0x11}};
const CLSID kGammaTransfer = {0x409444C4, 0xC419, 0x41A0, {0xB0, 0xC1, 0x8C, 0xD0, 0xC0, 0xA1, 0x8E, 0x42}};
struct Aff { float m[4][4]; float o[4]; };   // row vector: out = in * m + o (RGBA)
Aff ident() { Aff a{}; for (int i = 0; i < 4; ++i) a.m[i][i] = 1; return a; }
Aff then(const Aff& a, const Aff& b) {      // first a, then b
    Aff r{};
    for (int i = 0; i < 4; ++i) for (int j = 0; j < 4; ++j) { float s = 0; for (int k = 0; k < 4; ++k) s += a.m[i][k] * b.m[k][j]; r.m[i][j] = s; }
    for (int j = 0; j < 4; ++j) { float s = b.o[j]; for (int k = 0; k < 4; ++k) s += a.o[k] * b.m[k][j]; r.o[j] = s; }
    return r;
}
}

ID2D1Image* Renderer::adjust(ID2D1DeviceContext* dc, ID2D1Bitmap1* bmp, const WinDef& w) {
    Fx& f = fx_[{dc, w.id}];
    ID2D1Image* img = bmp;
    // Colour matrix: temperature, saturation, hue, contrast, brightness.
    if (w.bright != 0 || w.contrast != 0 || w.sat != 0 || w.hue != 0 || w.temp != 0) {
        if (!f.matrix && FAILED(dc->CreateEffect(kColorMatrix, f.matrix.put()))) f.matrix.reset();
        if (f.matrix) {
            Aff a = ident();
            if (w.temp != 0) { Aff t = ident(); t.m[0][0] = 1 + w.temp / 400.f; t.m[2][2] = 1 - w.temp / 400.f; a = then(a, t); }
            if (w.sat != 0) {
                const float s = 1 + w.sat / 100.f, lr = 0.2126f, lg = 0.7152f, lb = 0.0722f; Aff t = ident();
                const float L[3] = {lr, lg, lb};
                for (int i = 0; i < 3; ++i) for (int j = 0; j < 3; ++j) t.m[i][j] = (1 - s) * L[i] + (i == j ? s : 0);
                a = then(a, t);
            }
            if (w.hue != 0) {
                const float rad = w.hue * 3.14159265f / 180.f, c = std::cos(rad), s = std::sin(rad); Aff t = ident();
                // Rotation about the grey axis (luminance-preserving approximation, as in the SVG feColorMatrix hueRotate).
                const float M[3][3] = {{0.213f + c * 0.787f - s * 0.213f, 0.213f - c * 0.213f + s * 0.143f, 0.213f - c * 0.213f - s * 0.787f},
                                       {0.715f - c * 0.715f - s * 0.715f, 0.715f + c * 0.285f + s * 0.140f, 0.715f - c * 0.715f + s * 0.715f},
                                       {0.072f - c * 0.072f + s * 0.928f, 0.072f - c * 0.072f - s * 0.283f, 0.072f + c * 0.928f + s * 0.072f}};
                for (int i = 0; i < 3; ++i) for (int j = 0; j < 3; ++j) t.m[i][j] = M[i][j];
                a = then(a, t);
            }
            if (w.contrast != 0) { const float k = 1 + w.contrast / 100.f; Aff t = ident(); for (int i = 0; i < 3; ++i) { t.m[i][i] = k; t.o[i] = 0.5f * (1 - k); } a = then(a, t); }
            if (w.bright != 0) { Aff t = ident(); for (int i = 0; i < 3; ++i) t.o[i] = w.bright / 200.f; a = then(a, t); }
            D2D1_MATRIX_5X4_F m;
            for (int i = 0; i < 4; ++i) for (int j = 0; j < 4; ++j) m.m[i][j] = a.m[i][j];
            for (int j = 0; j < 4; ++j) m.m[4][j] = a.o[j];
            f.matrix->SetValue(D2D1_COLORMATRIX_PROP_COLOR_MATRIX, m);
            f.matrix->SetValue(D2D1_COLORMATRIX_PROP_CLAMP_OUTPUT, TRUE);
            f.matrix->SetInput(0, img);
            f.matrix->GetOutput(&img); img->Release();   // the effect keeps its output alive
        }
    }
    if (w.gamma != 1) {
        if (!f.gamma && FAILED(dc->CreateEffect(kGammaTransfer, f.gamma.put()))) f.gamma.reset();
        if (f.gamma) {
            const float e = 1.f / w.gamma;
            f.gamma->SetValue(D2D1_GAMMATRANSFER_PROP_RED_EXPONENT, e); f.gamma->SetValue(D2D1_GAMMATRANSFER_PROP_GREEN_EXPONENT, e);
            f.gamma->SetValue(D2D1_GAMMATRANSFER_PROP_BLUE_EXPONENT, e); f.gamma->SetValue(D2D1_GAMMATRANSFER_PROP_ALPHA_DISABLE, TRUE);
            f.gamma->SetInput(0, img); f.gamma->GetOutput(&img); img->Release();
        }
    }
    if (w.sharp > 0) {
        if (!f.sharpen && FAILED(dc->CreateEffect(kSharpen, f.sharpen.put()))) f.sharpen.reset();
        if (f.sharpen) {
            f.sharpen->SetValue(0, w.sharp / 10.f);    // D2D1_SHARPEN_PROP_SHARPNESS 0..10
            f.sharpen->SetValue(1, 0.f);               // D2D1_SHARPEN_PROP_THRESHOLD
            f.sharpen->SetInput(0, img); f.sharpen->GetOutput(&img); img->Release();
        }
    }
    if (w.key) {
        if (!f.chroma && FAILED(dc->CreateEffect(kChromaKey, f.chroma.put()))) f.chroma.reset();
        if (f.chroma) {
            const D2D1_VECTOR_3F col = {w.keyR, w.keyG, w.keyB};
            f.chroma->SetValue(0, col);                      // D2D1_CHROMAKEY_PROP_COLOR
            f.chroma->SetValue(1, w.keyTol / 100.f);         // TOLERANCE
            f.chroma->SetValue(2, FALSE);                    // INVERT_ALPHA
            f.chroma->SetValue(3, TRUE);                     // FEATHER
            f.chroma->SetInput(0, img); f.chroma->GetOutput(&img); img->Release();
        }
    }
    return img;
}

// Draws a picture into the window: stretched, fitted with bars, or filling the window and cropped.
void Renderer::drawBitmapShaped(ID2D1DeviceContext* dc, ID2D1Bitmap1* bmp, const WinDef& w, D2D1_RECT_F r, D2D1_INTERPOLATION_MODE mode) {
    D2D1_SIZE_F bs = bmp->GetSize();
    double crop[4] = {w.crop[0], w.crop[1], w.crop[2], w.crop[3]};
    if (auto f = framing.find(w.src.id); f != framing.end()) {
        // ease towards the server's framing over about a second
        const double now = nowSeconds(), dt = std::clamp(now - f->second.at, 0.0, 0.5);
        f->second.at = now;
        const double a = 1 - std::exp(-dt / 0.45);
        for (int i = 0; i < 4; ++i) { f->second.cur[i] += (f->second.target[i] - f->second.cur[i]) * a; crop[i] = f->second.cur[i]; }
    }
    D2D1_RECT_F src = D2D1::RectF(float(bs.width * crop[0] / 100), float(bs.height * crop[1] / 100),
                                  float(bs.width * (1 - crop[2] / 100)), float(bs.height * (1 - crop[3] / 100)));
    const float sw = src.right - src.left, sh = src.bottom - src.top, rw = r.right - r.left, rh = r.bottom - r.top;
    D2D1_RECT_F dst = r;
    if (w.fit == "fit" && sw > 0 && sh > 0) {
        const float k = std::min(rw / sw, rh / sh), dw = sw * k, dh = sh * k;
        brush_->SetColor(D2D1::ColorF(0, 0, 0, 1)); dc->FillRectangle(r, brush_.get());
        dst = D2D1::RectF(r.left + (rw - dw) / 2, r.top + (rh - dh) / 2, r.left + (rw + dw) / 2, r.top + (rh + dh) / 2);
    } else if (w.fit == "fill" && sw > 0 && sh > 0) {
        const float k = std::max(rw / sw, rh / sh), vw = rw / k, vh = rh / k;
        const float cx = (src.left + src.right) / 2, cy = (src.top + src.bottom) / 2;
        src = D2D1::RectF(cx - vw / 2, cy - vh / 2, cx + vw / 2, cy + vh / 2);
    }
    if (w.adjusted() && sw > 0 && sh > 0) {
        if (ID2D1Image* img = adjust(dc, bmp, w); img != bmp) {
            // Effects are drawn 1:1: scale the source rectangle onto the window with the transform.
            D2D1_MATRIX_3X2_F t0; dc->GetTransform(&t0);
            dc->SetTransform(D2D1::Matrix3x2F::Translation(-src.left, -src.top) * D2D1::Matrix3x2F::Scale((dst.right - dst.left) / sw, (dst.bottom - dst.top) / sh) *
                             D2D1::Matrix3x2F::Translation(dst.left, dst.top) * t0);
            const D2D1_POINT_2F at = D2D1::Point2F(src.left, src.top);
            dc->DrawImage(img, &at, &src, mode, D2D1_COMPOSITE_MODE_SOURCE_OVER);
            dc->SetTransform(t0);
            return;
        }
    }
    dc->DrawBitmap(bmp, &dst, 1.0f, mode, &src, nullptr);
}

Renderer::Slot& Renderer::slot(const SourceDef& d) {
    auto it = slots_.find(d.id);
    if (it != slots_.end() && it->second.def == d) return it->second;
    Slot& sl = slots_[d.id];
    ground(sl);
    retireSource(std::move(sl.live));  // 22 Dec 2026: the old decoder stops on a background thread, not here
    retireSource(std::move(sl.pend)); sl.onLow = sl.pendLow = false; sl.smallSince = sl.pendAt = sl.lowBadUntil = 0;
    sl.bmp.reset(); sl.up = Up(); sl.frame = Frame(); sl.bw = sl.bh = 0; sl.xb.clear(); sl.pseq = 0; sl.fetched = ~0ull; sl.wantSet = -1; sl.wantMax = 0; sl.lowSince = 0;
    sl.def = d;
    sl.live = makeSource(d);
    return sl;
}

void Renderer::dropSourcesNotIn(const Scene& scIn) {
    // Every wall's windows count as in use.
    Scene sc = scIn;
    for (const Scene& w : scIn.walls) { sc.windows.insert(sc.windows.end(), w.windows.begin(), w.windows.end()); sc.watch.insert(sc.watch.end(), w.watch.begin(), w.watch.end()); }
    for (auto it = cycleState_.begin(); it != cycleState_.end();) {
        bool used = false;
        for (auto& w : sc.windows) if (w.src.id == it->first) used = true;
        if (!used) it = cycleState_.erase(it); else ++it;
    }
    for (auto it = slots_.begin(); it != slots_.end();) {
        bool used = false;
        for (auto& w : sc.windows) {
            if (w.src.id == it->first && (w.src == it->second.def)) used = true;
            for (auto& c : w.src.items) if (c.id == it->first && c == it->second.def) used = true;
        }
        for (auto& w : sc.watch) if (w.id == it->first && w == it->second.def) used = true;
        auto su = sideUse_.find(it->first);
        if (su != sideUse_.end() && nowSeconds() - su->second < 20) used = true;
        if (!used) { ground(it->second); retireSource(std::move(it->second.live)); retireSource(std::move(it->second.pend)); it = slots_.erase(it); } else ++it;   // closed off the drawing thread
    }
}

ID2D1Bitmap1* Renderer::bitmapFor(ID2D1DeviceContext* dc, const SourceDef& d) {
    Slot& sl = slot(d);
    // 28 Dec 2026 (more cameras, step 2): the newest picture is taken once per frame, by whichever graphics card draws
    // the source first, and then loaded only onto the cards whose screens show it (drawWindow skips the others). It used
    // to be fetched on the first card always and loaded onto every card.
    if (sl.fetched != tick_) {
        sl.fetched = tick_;
        if (sl.live && takePicture(sl.live.get(), sl.frame, sl.frame.seq)) { checkPicture(sl); ++sl.taken; ++picsTaken_; }
    }
    // A YUY2 picture that reaches this point (the first one of a source, or one whose size has just changed) is turned
    // into colours here, on the processor; the ones after it go through loadPictures and the graphics card.
    auto bgra = [&]() -> const uint8_t* {
        if (sl.frame.fmt != kFmtYuy2) return sl.frame.pixels.data();
        conv_.resize(size_t(sl.frame.w) * sl.frame.h * 4);
        if (sl.frame.pixels.size() >= size_t(sl.frame.w) * sl.frame.h * 2) yuy2ToBgra(sl.frame.pixels.data(), sl.frame.w, sl.frame.h, sl.frame.cs, conv_.data());
        return conv_.data();
    };
    if (sl.frame.pixels.empty() || sl.frame.w <= 0) return cur_ > 0 ? (size_t(cur_) <= sl.xb.size() ? sl.xb[size_t(cur_ - 1)].bmp.get() : nullptr) : sl.bmp.get();
    if (cur_ > 0) {
        // Another graphics card: its own copy of the picture, loaded once per new frame.
        if (sl.xb.size() < extras_.size()) sl.xb.resize(extras_.size());
        XBmp& x = sl.xb[size_t(cur_ - 1)];
        x.up.drawn = tick_;
        if (x.seq != sl.frame.seq) {
            if (!x.bmp || x.w != sl.frame.w || x.h != sl.frame.h) {
                x.bmp.reset(); x.up.drop();
                D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE, D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE));
                dc->CreateBitmap(D2D1::SizeU(sl.frame.w, sl.frame.h), nullptr, 0, &bp, x.bmp.put());
                x.w = sl.frame.w; x.h = sl.frame.h;
            }
            if (x.bmp) { x.bmp->CopyFromMemory(nullptr, bgra(), UINT32(sl.frame.w * 4)); bytesUp_ += size_t(sl.frame.w) * sl.frame.h * 4; ++loaded_; }
            x.seq = sl.frame.seq;
        }
        return x.bmp.get();
    }
    if (!offDraw_) sl.up.drawn = tick_;
    if (sl.pseq != sl.frame.seq) {
        if (!sl.bmp || sl.bw != sl.frame.w || sl.bh != sl.frame.h) {
            sl.bmp.reset(); sl.up.drop();
            D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE, D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE));
            dc->CreateBitmap(D2D1::SizeU(sl.frame.w, sl.frame.h), nullptr, 0, &bp, sl.bmp.put());
            sl.bw = sl.frame.w; sl.bh = sl.frame.h;
        }
        if (sl.bmp) { sl.bmp->CopyFromMemory(nullptr, bgra(), UINT32(sl.frame.w * 4)); bytesUp_ += size_t(sl.frame.w) * sl.frame.h * 4; ++loaded_; }
        sl.pseq = sl.frame.seq;
    }
    return sl.bmp.get();
}

// 28 Dec 2026 (more cameras, step 3): how wide the whole picture must be for this window to show it sharp, from the
// window's size on the screen (all scaling, rotation and the bezel stretch are in the drawing transform), its crop and
// its fit. The biggest need of the last half second is sent to the source (applyWants).
void Renderer::noteWant(Slot& sl, ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r) {
    const int fw = sl.frame.w > 0 ? sl.frame.w : sl.bw, fh = sl.frame.h > 0 ? sl.frame.h : sl.bh;
    if (fw <= 0 || fh <= 0) return;
    if (framing.count(w.src.id)) { sl.wantMax = 1e9; return; }   // auto framing zooms into the picture: keep it whole
    D2D1_MATRIX_3X2_F m; dc->GetTransform(&m);
    const double tx = std::hypot(m._11, m._12), ty = std::hypot(m._21, m._22);
    const double ww = (r.right - r.left) * tx, wh = (r.bottom - r.top) * ty;
    const double kx = std::max(0.05, 1 - (w.crop[0] + w.crop[2]) / 100), ky = std::max(0.05, 1 - (w.crop[1] + w.crop[3]) / 100);
    const double aspect = double(fw) / fh, nx = ww / kx, ny = wh * aspect / ky;
    const double need = w.fit == "fit" ? std::min(nx, ny) : std::max(nx, ny);
    if (need > sl.wantMax) sl.wantMax = need;
}

// 28 Dec 2026 (more cameras, step 4): a camera with a small second stream (sub-stream) shows it while every window of
// the camera is narrower than lowBelow, and its main stream as soon as one is wider. The other stream is opened next to
// the one on the wall, and takes its place once its pictures flow, so the window never goes black. A small stream that
// does not start within 15 s is given up for 5 minutes (the main one keeps showing). If the small stream fails later on,
// its own backup address is the main stream, so the camera still shows.
void Renderer::streamFor(Slot& sl, const Scene& sc, double need, double now) {
    if (sl.def.uriLow.empty()) return;
    // not "small": Windows headers define that word as char, so the build failed (30 Dec 2026)
    const bool isSmall = sc.lowBelow > 0 && need > 0 && need < 1e8 && need < sc.lowBelow;
    const bool big = !isSmall && need > 0;          // not drawn lately: leave it as it is
    bool wantLow = sl.pend ? sl.pendLow : sl.onLow;
    if (isSmall) { if (sl.smallSince == 0) sl.smallSince = now; } else sl.smallSince = 0;
    if (!wantLow && isSmall && now - sl.smallSince >= 3 && now >= sl.lowBadUntil) wantLow = true;   // smaller: after 3 s
    if (wantLow && big) wantLow = false;                                                            // bigger: at once
    if (sl.pend && sl.pendLow != wantLow) { retireSource(std::move(sl.pend)); }                    // changed its mind
    if (!sl.pend && wantLow != sl.onLow) {
        SourceDef d = sl.def; d.uriLow.clear();
        if (wantLow) { d.uri = sl.def.uriLow; d.backup = sl.def.uri; }
        sl.pend = makeSource(d); sl.pendLow = wantLow; sl.pendAt = now;
        logLine(std::string("camera ") + sl.def.id + ": opening its " + (wantLow ? "small" : "main") + " stream");
    }
    if (!sl.pend) return;
    const std::string st = sl.pend->state();
    if (st == "playing") {
        ground(sl); retireSource(std::move(sl.live)); sl.live = std::move(sl.pend); sl.onLow = sl.pendLow;
        sl.wantSet = -1; sl.lowSince = 0; sl.changed = now; sl.blackSince = 0; sl.rateT = 0; sl.fetched = ~0ull;
        if (sc.shrink && need > 0 && need < 1e8) { const int w = int(std::ceil(need * 1.1 / 16) * 16); sl.wantSet = w; sl.live->setWant(w); }
        logLine(std::string("camera ") + sl.def.id + ": now on its " + (sl.onLow ? "small" : "main") + " stream");
    } else if (now - sl.pendAt > 15) {
        logLine(std::string("camera ") + sl.def.id + ": its " + (sl.pendLow ? "small" : "main") + " stream did not start (" + sl.pend->detail() + ")");
        if (sl.pendLow) sl.lowBadUntil = now + 300;
        retireSource(std::move(sl.pend));
        if (!sl.onLow) return;
        // on the small stream and the main one will not start: stay on the small one, try again in a while
        sl.pendAt = now;
    }
}

void Renderer::applyWants(const Scene& sc) {
    const double now = nowSeconds();
    if (now - wantAt_ < 0.5) return;
    wantAt_ = now;
    for (auto& [id, sl] : slots_) {
        if (!sl.live) continue;
        const double need = sl.wantMax;
        streamFor(sl, sc, need, now);   // 28 Dec 2026 (step 4): small or main stream, before wantMax is cleared
        sl.wantMax = 0;
        if (sc.shrink && need <= 0) continue;   // not drawn in the last half second: leave it as it is
        int want = -1;
        if (sc.shrink && need < 1e8) want = int(std::ceil(need * 1.1 / 16) * 16);   // a little room, in steps of 16
        auto put = [&](int v) { sl.wantSet = v; sl.lowSince = 0; sl.live->setWant(v); };
        if (want == -1) { if (sl.wantSet != -1) put(-1); continue; }
        if (sl.wantSet != -1 && want > sl.wantSet) { put(want); continue; }           // a window grew: at once
        if (sl.wantSet == -1 || want < sl.wantSet * 3 / 4) {                          // smaller: when it has stayed so for 3 s
            if (sl.lowSince == 0) sl.lowSince = now;
            else if (now - sl.lowSince >= 3) put(want);
        } else sl.lowSince = 0;
    }
}

static Com<ID2D1Bitmap1> loadImage(IWICImagingFactory* wic, ID2D1DeviceContext* dc, const std::string& path, std::string& err) {
    Com<ID2D1Bitmap1> out;
    Com<IWICBitmapDecoder> dec; Com<IWICBitmapFrameDecode> fr; Com<IWICFormatConverter> conv;
    if (!wic || FAILED(wic->CreateDecoderFromFilename(widen(path).c_str(), nullptr, GENERIC_READ, WICDecodeMetadataCacheOnLoad, dec.put()))) { err = "Cannot open the image file"; return out; }
    if (FAILED(dec->GetFrame(0, fr.put())) || FAILED(wic->CreateFormatConverter(conv.put())) ||
        FAILED(conv->Initialize(fr.get(), GUID_WICPixelFormat32bppPBGRA, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom))) { err = "Unsupported image format"; return out; }
    if (FAILED(dc->CreateBitmapFromWicBitmap(conv.get(), nullptr, out.put()))) err = "Image too large for the GPU";
    return out;
}

void Renderer::drawWindow(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r) {
    if (w.src.type == "cycle") {
        if (w.src.items.empty()) { drawSlate(dc, r, L"Nothing to cycle", L"Add sources to this cycle", false); cycleState_[w.src.id] = "error"; return; }
        WinDef child = w;
        child.src = shown(w);
        child.caption.clear(); child.border.clear();  // the cycle window's label and border are drawn once, upright
        auto it = slots_.find(child.src.id);
        cycleState_[w.src.id] = needsSlot(child.src) ? (it != slots_.end() && it->second.live ? it->second.live->state() : "connecting") : "playing";
        drawWindow(dc, sc, child, r);
        return;
    }
    // 28 Dec 2026 (more cameras, step 2): with several graphics cards, a window that is not on this card's screens is
    // not drawn here, so its picture is not loaded onto this card.
    if (cull_.width > 0) {
        D2D1_MATRIX_3X2_F m; dc->GetTransform(&m);
        float x0 = 1e30f, y0 = 1e30f, x1 = -1e30f, y1 = -1e30f;
        for (const D2D1_POINT_2F p : {D2D1::Point2F(r.left, r.top), D2D1::Point2F(r.right, r.top), D2D1::Point2F(r.left, r.bottom), D2D1::Point2F(r.right, r.bottom)}) {
            const D2D1_POINT_2F q = D2D1::Point2F(p.x * m._11 + p.y * m._21 + m._31, p.x * m._12 + p.y * m._22 + m._32);
            x0 = std::min(x0, q.x); y0 = std::min(y0, q.y); x1 = std::max(x1, q.x); y1 = std::max(y1, q.y);
        }
        if (x1 <= 0 || y1 <= 0 || x0 >= cull_.width || y0 >= cull_.height) return;
    }
    const std::string& t = w.src.type;
    const float ww = r.right - r.left, wh = r.bottom - r.top;
    // Pictures the engine draws itself are cropped by drawing them larger, offset, inside the window's clip.
    D2D1_RECT_F gr = r;
    if (t == "pattern" || t == "clock" || t == "ticker") {
        const double kx = std::max(0.12, 1 - (w.crop[0] + w.crop[2]) / 100), ky = std::max(0.12, 1 - (w.crop[1] + w.crop[3]) / 100);
        const float fw = float(ww / kx), fh = float(wh / ky);
        gr = D2D1::RectF(r.left - float(fw * w.crop[0] / 100), r.top - float(fh * w.crop[1] / 100), 0, 0);
        gr.right = gr.left + fw; gr.bottom = gr.top + fh;
    }
    if (t == "pattern") {
        drawPattern(dc, sc, w, gr);
    } else if (t == "clock") {
        drawClock(dc, w, gr);
    } else if (t == "ticker") {
        drawTicker(dc, w, gr);
    } else if (t == "image") {
        auto it = images_.find(w.src.uri);
        if (it == images_.end()) { std::string err; images_[w.src.uri] = loadImage(wic_.get(), dc, w.src.uri, err); imageErr_[w.src.uri] = err; it = images_.find(w.src.uri); }
        if (it->second) {
            drawBitmapShaped(dc, it->second.get(), w, r, D2D1_INTERPOLATION_MODE_HIGH_QUALITY_CUBIC);
        } else drawSlate(dc, r, L"Image unavailable", widen(imageErr_[w.src.uri]), false);
    } else {
        ID2D1Bitmap1* bmp = bitmapFor(dc, w.src);
        Slot& sl = slots_[w.src.id];
        noteWant(sl, dc, w, r);
        std::string st = sl.live ? sl.live->state() : "error";
        if (bmp) {
            drawBitmapShaped(dc, bmp, w, r, D2D1_INTERPOLATION_MODE_LINEAR);
            if (st != "playing") {  // keep the last picture, dimmed, while reconnecting
                brush_->SetColor(D2D1::ColorF(0, 0, 0, 0.55f)); dc->FillRectangle(r, brush_.get());
                drawText(dc, st == "nosignal" ? L"No signal" : L"Reconnecting…", r, std::max(18.f, wh * 0.05f), kWhite, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
            }
        } else {
            std::wstring big = st == "nosignal" ? L"No signal" : st == "unsupported" ? L"Not available yet" : st == "error" ? L"Source error" : L"Connecting…";
            drawSlate(dc, r, big, widen(sl.live ? sl.live->detail() : std::string()), st == "connecting" || st == "reconnecting");
        }
    }
}

// Label and border of a window, drawn after the picture and outside its rotation so the words stay upright.
void Renderer::drawDecor(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r) {
    const float ww = r.right - r.left, wh = r.bottom - r.top;
    if (!w.border.empty()) {
        float bw = w.borderW > 0 ? float(w.borderW) : std::max(4.f, std::min(ww, wh) * 0.006f);
        float a = 1.0f;
        if (w.blink) a = 0.25f + 0.75f * float(0.5 + 0.5 * std::cos(nowSeconds() * 2 * 3.14159265));  // about once a second
        brush_->SetColor(hexColor(w.border, a));
        dc->DrawRectangle(D2D1::RectF(r.left + bw / 2, r.top + bw / 2, r.right - bw / 2, r.bottom - bw / 2), brush_.get(), bw);
    }
    if (w.caption.empty()) return;
    std::string text = w.caption;
    if (w.src.type == "cycle" && !w.src.items.empty()) text += " \xC2\xB7 " + shown(w).name;
    float fs = sc.labelSize > 0 ? float(sc.labelSize) : std::max(18.f, std::min(30.f, wh * 0.035f));
    fs = std::min(fs, std::max(10.f, wh * 0.4f));
    std::wstring cap = widen(text);
    Com<IDWriteTextLayout> lay;
    auto key = 100000 + int(fs);  // label formats stay left-aligned, separate from drawText's
    if (!g_fonts.count(key)) {
        dw_->CreateTextFormat(L"Segoe UI", nullptr, DWRITE_FONT_WEIGHT_SEMI_BOLD, DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, float(int(fs)), L"en-us", g_fonts[key].put());
        if (g_fonts[key]) { g_fonts[key]->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP); }
    }
    if (!g_fonts[key]) return;
    dw_->CreateTextLayout(cap.c_str(), UINT32(cap.size()), g_fonts[key].get(), std::max(10.f, ww - fs * 2), fs * 2, lay.put());
    if (!lay) return;
    DWRITE_TEXT_METRICS tm{}; lay->GetMetrics(&tm);
    const float pad = fs * 0.4f, bwid = std::min(tm.width, ww - fs * 2) + fs * 0.8f, bht = tm.height + fs * 0.4f;
    const char h = w.labelPos.size() == 2 ? w.labelPos[1] : 'l', v = w.labelPos.empty() ? 't' : w.labelPos[0];
    const float x = h == 'r' ? r.right - pad - bwid : h == 'c' ? (r.left + r.right - bwid) / 2 : r.left + pad;
    const float y = v == 'b' ? r.bottom - pad - bht : r.top + pad;
    D2D1_RECT_F box = D2D1::RectF(x, y, x + bwid, y + bht);
    brush_->SetColor(hexColor(sc.labelBg, sc.labelBgAlpha)); dc->FillRoundedRectangle(D2D1::RoundedRect(box, fs * 0.25f, fs * 0.25f), brush_.get());
    brush_->SetColor(hexColor(sc.labelColor));
    dc->PushAxisAlignedClip(box, D2D1_ANTIALIAS_MODE_ALIASED);
    dc->DrawTextLayout(D2D1::Point2F(box.left + fs * 0.4f, box.top + fs * 0.2f), lay.get(), brush_.get());
    dc->PopAxisAlignedClip();
}

void Renderer::drawText(ID2D1DeviceContext* dc, const std::wstring& t, D2D1_RECT_F r, float size, D2D1_COLOR_F c, bool bold,
                        DWRITE_TEXT_ALIGNMENT al, DWRITE_PARAGRAPH_ALIGNMENT pal) {
    int key = int(size) * 2 + (bold ? 1 : 0);
    auto& f = g_fonts[key];
    if (!f) dw_->CreateTextFormat(L"Segoe UI", nullptr, bold ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_NORMAL, DWRITE_FONT_STYLE_NORMAL,
                                  DWRITE_FONT_STRETCH_NORMAL, float(int(size)), L"en-us", f.put());
    if (!f) return;
    f->SetTextAlignment(al); f->SetParagraphAlignment(pal);
    brush_->SetColor(c);
    dc->DrawText(t.c_str(), UINT32(t.size()), f.get(), r, brush_.get(), D2D1_DRAW_TEXT_OPTIONS_CLIP);
}

void Renderer::drawSlate(ID2D1DeviceContext* dc, D2D1_RECT_F r, const std::wstring& big, const std::wstring& sub, bool spinner) {
    brush_->SetColor(kSlate); dc->FillRectangle(r, brush_.get());
    const float w = r.right - r.left, h = r.bottom - r.top, cx = (r.left + r.right) / 2, cy = (r.top + r.bottom) / 2;
    const float fs = std::max(16.f, std::min(w, h * 1.78f) * 0.045f);
    drawText(dc, big, D2D1::RectF(r.left, cy - fs * 0.9f, r.right, cy + fs * 0.6f), fs, kWhite, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    if (!sub.empty())
        drawText(dc, sub, D2D1::RectF(r.left + w * 0.05f, cy + fs * 0.7f, r.right - w * 0.05f, cy + fs * 3.2f), fs * 0.5f, kMuted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_NEAR);
    if (spinner) {
        double t = nowSeconds() - t0_;
        float rad = fs * 0.7f, y = cy - fs * 2.2f;
        for (int i = 0; i < 10; ++i) {
            double a = i / 10.0 * 6.2832 + t * 4;
            float alpha = float(0.15 + 0.85 * fmod(i / 10.0 + t * 0.64, 1.0));
            brush_->SetColor(D2D1::ColorF(kAccent.r, kAccent.g, kAccent.b, alpha));
            dc->FillEllipse(D2D1::Ellipse(D2D1::Point2F(cx + rad * float(cos(a)), y + rad * float(sin(a))), fs * 0.09f, fs * 0.09f), brush_.get());
        }
    }
}

void Renderer::drawClock(ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r) {
    static const wchar_t* days[] = {L"Sunday", L"Monday", L"Tuesday", L"Wednesday", L"Thursday", L"Friday", L"Saturday"};
    static const wchar_t* months[] = {L"January", L"February", L"March", L"April", L"May", L"June", L"July", L"August", L"September", L"October", L"November", L"December"};
    const float ww = r.right - r.left, wh = r.bottom - r.top;
    brush_->SetColor(hexColor(w.src.bg)); dc->FillRectangle(r, brush_.get());
    SYSTEMTIME t; GetLocalTime(&t);
    wchar_t tm[32], dt[96];
    if (w.src.uri == "seconds") swprintf(tm, 32, L"%02u:%02u:%02u", t.wHour, t.wMinute, t.wSecond);
    else swprintf(tm, 32, L"%02u:%02u", t.wHour, t.wMinute);
    swprintf(dt, 96, L"%ls, %u %ls %u", days[t.wDayOfWeek % 7], t.wDay, months[(t.wMonth + 11) % 12], t.wYear);
    const D2D1_COLOR_F c = hexColor(w.src.color), muted = hexColor(w.src.color, 0.72f);
    if (w.src.uri == "date") {
        drawText(dc, dt, r, std::min(wh * 0.4f, ww / 13.f), c, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    } else if (w.src.uri == "datetime") {
        const float big = std::min(wh * 0.5f, ww / (w.src.uri == "seconds" ? 5.f : 3.4f));
        drawText(dc, tm, D2D1::RectF(r.left, r.top, r.right, r.top + wh * 0.68f), big, c, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_FAR);
        drawText(dc, dt, D2D1::RectF(r.left, r.top + wh * 0.68f, r.right, r.bottom), std::min(wh * 0.14f, ww / 16.f), muted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_NEAR);
    } else {
        drawText(dc, tm, r, std::min(wh * 0.62f, ww / (w.src.uri == "seconds" ? 4.6f : 3.0f)), c, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
    }
}

void Renderer::drawTicker(ID2D1DeviceContext* dc, const WinDef& w, D2D1_RECT_F r) {
    static std::map<std::wstring, Com<IDWriteTextLayout>> cache;
    const float ww = r.right - r.left, wh = r.bottom - r.top;
    brush_->SetColor(hexColor(w.src.bg)); dc->FillRectangle(r, brush_.get());
    const int fs = std::max(12, int(wh * 0.55f));
    const std::wstring text = widen(w.src.uri);
    const std::wstring key = text + L"\x1f" + std::to_wstring(fs);
    auto& lay = cache[key];
    if (!lay) {
        if (cache.size() > 64) { cache.clear(); }
        Com<IDWriteTextFormat> f;
        dw_->CreateTextFormat(L"Segoe UI", nullptr, DWRITE_FONT_WEIGHT_SEMI_BOLD, DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, float(fs), L"en-us", f.put());
        if (!f) return;
        f->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP);
        dw_->CreateTextLayout(text.c_str(), UINT32(text.size()), f.get(), 100000.f, float(fs) * 1.5f, cache[key].put());
    }
    auto& l2 = cache[key];
    if (!l2) return;
    DWRITE_TEXT_METRICS tm{}; l2->GetMetrics(&tm);
    // Scrolls right to left; the next pass starts as soon as the text has fully left the window.
    const double period = (tm.widthIncludingTrailingWhitespace + ww) / std::max(10, w.src.speed);
    const double t = fmod(nowSeconds(), period);
    const float x = r.right - float(t * w.src.speed);
    brush_->SetColor(hexColor(w.src.color));
    dc->DrawTextLayout(D2D1::Point2F(x, r.top + (wh - tm.height) / 2), l2.get(), brush_.get(), D2D1_DRAW_TEXT_OPTIONS_CLIP);
}

void Renderer::drawPattern(ID2D1DeviceContext* dc, const Scene& sc, const WinDef& w, D2D1_RECT_F r) {
    const std::string& p = w.src.uri;
    const float ww = r.right - r.left, wh = r.bottom - r.top;
    if (p == "bars") {
        const D2D1_COLOR_F top[7] = {{.75f, .75f, .75f, 1}, {.75f, .75f, 0, 1}, {0, .75f, .75f, 1}, {0, .75f, 0, 1}, {.75f, 0, .75f, 1}, {.75f, 0, 0, 1}, {0, 0, .75f, 1}};
        const D2D1_COLOR_F low[7] = {{0, 0, .75f, 1}, {0, 0, 0, 1}, {.75f, 0, .75f, 1}, {0, 0, 0, 1}, {0, .75f, .75f, 1}, {0, 0, 0, 1}, {.75f, .75f, .75f, 1}};
        for (int i = 0; i < 7; ++i) {
            float x0 = r.left + ww * i / 7, x1 = r.left + ww * (i + 1) / 7;
            brush_->SetColor(top[i]); dc->FillRectangle(D2D1::RectF(x0, r.top, x1, r.top + wh * 0.67f), brush_.get());
            brush_->SetColor(low[i]); dc->FillRectangle(D2D1::RectF(x0, r.top + wh * 0.67f, x1, r.top + wh * 0.75f), brush_.get());
        }
        for (int i = 0; i < 6; ++i) {  // grey ramp
            float v = i / 5.f;
            brush_->SetColor(D2D1::ColorF(v, v, v, 1));
            dc->FillRectangle(D2D1::RectF(r.left + ww * i / 6, r.top + wh * 0.75f, r.left + ww * (i + 1) / 6, r.bottom), brush_.get());
        }
    } else if (p == "grid") {
        brush_->SetColor(D2D1::ColorF(0, 0, 0, 1)); dc->FillRectangle(r, brush_.get());
        brush_->SetColor(D2D1::ColorF(1, 1, 1, 0.85f));
        // Lines on a wall-wide 120 px grid so they must continue straight across display edges.
        for (float x = std::ceil(r.left / 120) * 120; x < r.right; x += 120) dc->DrawLine(D2D1::Point2F(x, r.top), D2D1::Point2F(x, r.bottom), brush_.get(), 2);
        for (float y = std::ceil(r.top / 120) * 120; y < r.bottom; y += 120) dc->DrawLine(D2D1::Point2F(r.left, y), D2D1::Point2F(r.right, y), brush_.get(), 2);
        brush_->SetColor(D2D1::ColorF(1, 0.85f, 0.2f, 1));
        dc->DrawLine(D2D1::Point2F(r.left, r.top), D2D1::Point2F(r.right, r.bottom), brush_.get(), 3);
        dc->DrawLine(D2D1::Point2F(r.right, r.top), D2D1::Point2F(r.left, r.bottom), brush_.get(), 3);
        float rad = std::min(ww, wh) * 0.4f;
        dc->DrawEllipse(D2D1::Ellipse(D2D1::Point2F((r.left + r.right) / 2, (r.top + r.bottom) / 2), rad, rad), brush_.get(), 4);
        brush_->SetColor(kWhite); dc->DrawRectangle(r, brush_.get(), 6);
    } else if (p == "motion") {
        brush_->SetColor(D2D1::ColorF(0.06f, 0.07f, 0.1f, 1)); dc->FillRectangle(r, brush_.get());
        double t = nowSeconds() - t0_;
        float px = r.left + float(fmod(t / 4.0, 1.0)) * ww, py = r.top + float(fmod(t / 3.0, 1.0)) * wh;
        brush_->SetColor(kWhite);
        dc->FillRectangle(D2D1::RectF(px - ww * 0.01f, r.top, px + ww * 0.01f, r.bottom), brush_.get());
        brush_->SetColor(kAccent);
        dc->FillRectangle(D2D1::RectF(r.left, py - wh * 0.012f, r.right, py + wh * 0.012f), brush_.get());
        wchar_t buf[64]; swprintf(buf, 64, L"Frame %llu", static_cast<unsigned long long>(tick_));
        drawText(dc, buf, D2D1::RectF(r.left, r.top, r.right, r.bottom), wh * 0.08f, kWhite, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        drawText(dc, L"A smooth bar means no dropped frames", D2D1::RectF(r.left, r.top + wh * 0.62f, r.right, r.bottom), wh * 0.03f, kMuted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_NEAR);
    } else if (p == "cabinets") {
        // 1.0 LED cabinets: every cabinet outlined and numbered, counted per output from its top-left corner, so a
        // missing, swapped or mis-mapped cabinet stands out. Alternating colours show where one ends.
        const int cw = sc.cabW > 0 ? sc.cabW : 128, ch = sc.cabH > 0 ? sc.cabH : 128;
        brush_->SetColor(D2D1::ColorF(0, 0, 0, 1)); dc->FillRectangle(r, brush_.get());
        for (int row = 0; row < sc.rows; ++row)
            for (int col = 0; col < sc.cols; ++col) {
                const float dx = float(col * sc.dw), dy = float(row * sc.dh);
                const int nx = (sc.dw + cw - 1) / cw, ny = (sc.dh + ch - 1) / ch, disp = row * sc.cols + col + 1;
                for (int j = 0; j < ny; ++j)
                    for (int i = 0; i < nx; ++i) {
                        D2D1_RECT_F c = D2D1::RectF(dx + i * cw, dy + j * ch, std::min(dx + (i + 1) * cw, dx + sc.dw), std::min(dy + (j + 1) * ch, dy + sc.dh));
                        D2D1_RECT_F x = D2D1::RectF(std::max(c.left, r.left), std::max(c.top, r.top), std::min(c.right, r.right), std::min(c.bottom, r.bottom));
                        if (x.right <= x.left || x.bottom <= x.top) continue;
                        const bool odd = (i + j) % 2;
                        brush_->SetColor(odd ? D2D1::ColorF(0.09f, 0.16f, 0.34f, 1) : D2D1::ColorF(0.16f, 0.09f, 0.30f, 1)); dc->FillRectangle(c, brush_.get());
                        brush_->SetColor(D2D1::ColorF(1, 1, 1, 0.9f)); dc->DrawRectangle(D2D1::RectF(c.left + 0.5f, c.top + 0.5f, c.right - 0.5f, c.bottom - 0.5f), brush_.get(), 1);
                        // corner ticks in red/green to check orientation (top-left red, bottom-right green)
                        const float k = std::max(4.f, std::min(c.right - c.left, c.bottom - c.top) * 0.12f);
                        brush_->SetColor(D2D1::ColorF(1, 0.2f, 0.2f, 1)); dc->FillRectangle(D2D1::RectF(c.left + 1, c.top + 1, c.left + k, c.top + 3), brush_.get()); dc->FillRectangle(D2D1::RectF(c.left + 1, c.top + 1, c.left + 3, c.top + k), brush_.get());
                        brush_->SetColor(D2D1::ColorF(0.2f, 1, 0.3f, 1)); dc->FillRectangle(D2D1::RectF(c.right - k, c.bottom - 3, c.right - 1, c.bottom - 1), brush_.get()); dc->FillRectangle(D2D1::RectF(c.right - 3, c.bottom - k, c.right - 1, c.bottom - 1), brush_.get());
                        const float fs = std::max(8.f, std::min(c.right - c.left, c.bottom - c.top) * 0.22f);
                        wchar_t b1[32]; swprintf(b1, 32, L"%d", j * nx + i + 1);
                        drawText(dc, b1, c, fs, kWhite, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
                        wchar_t b2[48]; swprintf(b2, 48, L"O%d \u00b7 C%d R%d", disp, i + 1, j + 1);
                        drawText(dc, b2, D2D1::RectF(c.left, c.bottom - fs * 0.9f, c.right, c.bottom - 2), fs * 0.38f, kMuted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
                    }
                brush_->SetColor(D2D1::ColorF(1, 0.85f, 0.2f, 1)); dc->DrawRectangle(D2D1::RectF(dx + 1.5f, dy + 1.5f, dx + sc.dw - 1.5f, dy + sc.dh - 1.5f), brush_.get(), 3);
            }
    } else {  // ident: big display numbers
        for (int row = 0; row < sc.rows; ++row)
            for (int col = 0; col < sc.cols; ++col) {
                D2D1_RECT_F c = D2D1::RectF(float(col * sc.dw), float(row * sc.dh), float((col + 1) * sc.dw), float((row + 1) * sc.dh));
                D2D1_RECT_F x = D2D1::RectF(std::max(c.left, r.left), std::max(c.top, r.top), std::min(c.right, r.right), std::min(c.bottom, r.bottom));
                if (x.right <= x.left || x.bottom <= x.top) continue;
                int n = row * sc.cols + col + 1;
                brush_->SetColor((row + col) % 2 ? D2D1::ColorF(0.08f, 0.12f, 0.24f, 1) : D2D1::ColorF(0.05f, 0.07f, 0.14f, 1));
                dc->FillRectangle(x, brush_.get());
                brush_->SetColor(kAccent); dc->DrawRectangle(x, brush_.get(), 8);
                float fs = std::min(x.right - x.left, x.bottom - x.top) * 0.5f;
                drawText(dc, std::to_wstring(n), x, fs, kWhite, true, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
                wchar_t sub[96]; swprintf(sub, 96, L"Display %d · column %d, row %d", n, col + 1, row + 1);
                drawText(dc, sub, D2D1::RectF(x.left, x.bottom - fs * 0.35f, x.right, x.bottom - fs * 0.08f), fs * 0.09f, kMuted, false, DWRITE_TEXT_ALIGNMENT_CENTER, DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
            }
    }
}

// 1.2 signal health: twice a second, 64 brightness samples across the picture. A picture whose samples do not move
// is "still" (a frozen camera or a stalled stream); one whose samples are all dark is "black".
void Renderer::checkPicture(Slot& sl) {
    const double now = nowSeconds();
    if (sl.changed == 0) sl.changed = now;
    if (now - sl.picAt < 0.5) return;
    const Frame& f = sl.frame;
    const bool yuv = f.fmt == kFmtYuy2;
    if (f.w < 16 || f.h < 16 || f.pixels.size() < size_t(f.w) * f.h * (yuv ? 2 : 4)) return;
    sl.picAt = now;
    uint8_t cur[64]; int maxDiff = 0, maxLuma = 0, sum = 0;
    for (int y = 0; y < 8; ++y)
        for (int x = 0; x < 8; ++x) {
            const int px = f.w * (2 * x + 1) / 16, py = f.h * (2 * y + 1) / 16;
            const uint8_t* q = f.pixels.data() + (size_t(py) * f.w + size_t(px)) * 4;
            int l = yuv ? yuy2Luma(f.pixels.data(), f.w, px, py, f.cs) : (q[2] * 77 + q[1] * 150 + q[0] * 29) >> 8;   // BGRA
            cur[y * 8 + x] = uint8_t(l); sum += l; maxLuma = std::max(maxLuma, l);
            if (sl.hasSig) maxDiff = std::max(maxDiff, std::abs(l - int(sl.sig[y * 8 + x])));
        }
    // Camera noise moves a few levels; a real still picture does not move at all.
    if (!sl.hasSig || maxDiff > 3) sl.changed = now;
    std::memcpy(sl.sig, cur, 64); sl.hasSig = true;
    const bool black = sum / 64 < 16 && maxLuma < 40;
    if (!black) sl.blackSince = 0; else if (sl.blackSince == 0) sl.blackSince = now;
}

json Renderer::sourceStates() const {
    json a = json::array();
    for (auto& [id, sl] : slots_) {
        if (!sl.live) continue;
        std::string st = sl.live->state();
        json j = {{"id", id}, {"state", st == "reconnecting" ? "connecting" : st}, {"fmt", sl.live->detail()}, {"audio", sl.live->hasAudio()}};
        if (!sl.def.uriLow.empty()) j["stream"] = sl.onLow ? "small" : "main";   // 28 Dec 2026 (step 4)
        if (int pk = sl.live->audioPeak(); pk > -100) j["peak"] = pk;   // 1.2 sound meter (dB)
        // 1.2: how long the picture has not changed / has been black (whole seconds), for sources that are drawn.
        if (st == "playing" && sl.hasSig) {
            const double now = nowSeconds();
            j["still"] = int(now - sl.changed);
            j["black"] = sl.blackSince > 0 ? int(now - sl.blackSince) : 0;
        }
        // 28 Dec 2026 (load test): pictures per second the source made, the wall drew, and missed; the size drawn.
        {
            const double now = nowSeconds();
            uint64_t made = 0, missed = 0; sl.live->counters(made, missed);
            if (sl.rateT > 0 && now - sl.rateT >= 0.5) {
                const double dt = now - sl.rateT;
                sl.pps = (sl.taken - sl.takenAt) / dt; sl.mps = (made - sl.madeAt) / dt; sl.dps = (missed - sl.missedAt) / dt;
            }
            if (sl.rateT == 0 || now - sl.rateT >= 0.5) { sl.rateT = now; sl.takenAt = sl.taken; sl.madeAt = made; sl.missedAt = missed; }
            j["pps"] = std::round(sl.pps * 10) / 10; j["made"] = std::round(sl.mps * 10) / 10; j["miss"] = std::round(sl.dps * 10) / 10;
            if (sl.frame.w > 0) j["size"] = std::to_string(sl.frame.w) + "x" + std::to_string(sl.frame.h);
            if (sl.wantSet > 0) j["want"] = sl.wantSet;
        }
        a.push_back(j);
    }
    for (auto& [id, st] : cycleState_)
        a.push_back({{"id", id}, {"state", st == "reconnecting" ? "connecting" : st}, {"fmt", "Cycling"}, {"audio", false}});
    return a;
}

void Renderer::snapshot(const Scene& sc, int width, PicDone done) {
    UINT32 w = UINT32(std::max(160, std::min(width, 1920)));
    UINT32 h = UINT32(std::max(90.0, w * sc.height() / sc.width()));
    encodeLater(w, h, [&](ID2D1DeviceContext* dc) { drawScene(dc, sc, D2D1::SizeF(float(w), float(h)), true); }, std::move(done));
}

void Renderer::input(const SourceDef& d, const json& events) {
    if (!needsSlotPublic(d)) return;
    // A page someone is controlling stays open 2 minutes after the last input, not the usual 20 s, so a pause while
    // reading does not close and reload it (sources on the wall are never closed anyway).
    sideUse_[d.id] = nowSeconds() + 100;
    Slot& sl = slot(d);
    if (!sl.live || !sl.live->controllable() || !events.is_array()) return;
    for (const json& ev : events) if (ev.is_object()) sl.live->input(ev);
}

void Renderer::sourceSnapshot(const Scene& sc, const SourceDef& d, int width, json& info, const std::function<PicDone(const json&)>& done) {
    float aw = 16, ah = 9;
    std::string state = "playing", detail;
    bool ctl = false;
    if (needsSlotPublic(d)) {
        sideUse_[d.id] = std::max(sideUse_[d.id], nowSeconds());
        Slot& sl = slot(d);
        if (sl.live) { state = sl.live->state(); detail = sl.live->detail(); ctl = sl.live->controllable(); }
        offDraw_ = true; if (dc_) bitmapFor(dc_.get(), d); offDraw_ = false;
        if (sl.bw > 0 && sl.bh > 0) { aw = float(sl.bw); ah = float(sl.bh); }
    }
    info = {{"state", state == "reconnecting" ? "connecting" : state}, {"detail", detail}, {"controllable", ctl}, {"w", int(aw)}, {"h", int(ah)}};
    UINT32 w = UINT32(std::max(160, std::min(width, 1920)));
    UINT32 h = UINT32(std::max(90.f, w * ah / aw));
    WinDef wd; wd.id = "preview"; wd.src = d; wd.fit = "fit";
    encodeLater(w, h, [&](ID2D1DeviceContext* dc) { drawWindow(dc, sc, wd, D2D1::RectF(0, 0, float(w), float(h))); }, done(info));
}

bool Renderer::drawOffscreen(const std::string& key, UINT32 w, UINT32 h, const std::function<void(ID2D1DeviceContext*)>& draw,
                             const std::function<void(const uint8_t*, UINT32)>& use, bool late) {
    if (!dc_) return false;
    cur_ = 0;
    const double now = nowSeconds();
    for (auto it = off_.begin(); it != off_.end();) it = (now - it->second.used > 30 && it->first != key) ? off_.erase(it) : std::next(it);
    OffBuf& ob = off_[key];
    ob.used = now;
    if (!ob.target || ob.w != w || ob.h != h) {
        ob = OffBuf{}; ob.used = now;
        auto fmt = D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE);
        D2D1_BITMAP_PROPERTIES1 p1 = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_TARGET, fmt);
        D2D1_BITMAP_PROPERTIES1 p2 = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_CPU_READ | D2D1_BITMAP_OPTIONS_CANNOT_DRAW, fmt);
        bool ok = SUCCEEDED(dc_->CreateBitmap(D2D1::SizeU(w, h), nullptr, 0, &p1, ob.target.put()));
        for (int i = 0; ok && i < (late ? 2 : 1); ++i) ok = SUCCEEDED(dc_->CreateBitmap(D2D1::SizeU(w, h), nullptr, 0, &p2, ob.cpu[i].put()));
        if (!ok) { off_.erase(key); return false; }
        ob.w = w; ob.h = h;
    }
    dc_->SetTarget(ob.target.get());
    dc_->BeginDraw();
    dc_->SetTransform(D2D1::Matrix3x2F::Identity());
    dc_->Clear(D2D1::ColorF(0, 0, 0, 1));
    draw(dc_.get());
    HRESULT hr = dc_->EndDraw();
    dc_->SetTarget(target_.get());
    if (FAILED(hr)) return false;
    D2D1_POINT_2U origin = D2D1::Point2U(0, 0);
    D2D1_RECT_U all = D2D1::RectU(0, 0, w, h);
    const int put = late ? ob.next : 0;
    if (!ob.cpu[put] || FAILED(ob.cpu[put]->CopyFromBitmap(&origin, ob.target.get(), &all))) return false;
    // Late: hand over the frame copied on the previous call (its copy has finished by now), not this one.
    const int get = late ? 1 - put : put;
    ob.full[put] = true;
    if (late) ob.next = get;
    if (!ob.full[get] || !ob.cpu[get]) return true;
    D2D1_MAPPED_RECT mr{};
    if (FAILED(ob.cpu[get]->Map(D2D1_MAP_OPTIONS_READ, &mr))) return false;
    use(mr.bits, mr.pitch);
    ob.cpu[get]->Unmap();
    return true;
}

// A JPEG or PNG from BGRA pixels. Any thread with COM.
static std::vector<uint8_t> encodePixels(IWICImagingFactory* wic, const std::vector<uint8_t>& bits, UINT32 w, UINT32 h, bool asPng) {
    std::vector<uint8_t> out;
    const UINT32 pitch = w * 4;
    Com<IWICBitmap> wb; Com<IWICFormatConverter> conv; Com<IStream> stm; Com<IWICBitmapEncoder> enc; Com<IWICBitmapFrameEncode> fr;
    bool ok = wic && SUCCEEDED(wic->CreateBitmapFromMemory(w, h, GUID_WICPixelFormat32bppBGR, pitch, pitch * h, const_cast<BYTE*>(bits.data()), wb.put()));
    ok = ok && SUCCEEDED(wic->CreateFormatConverter(conv.put())) &&
         SUCCEEDED(conv->Initialize(wb.get(), GUID_WICPixelFormat24bppBGR, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom)) &&
         SUCCEEDED(CreateStreamOnHGlobal(nullptr, TRUE, stm.put())) &&
         SUCCEEDED(wic->CreateEncoder(asPng ? GUID_ContainerFormatPng : GUID_ContainerFormatJpeg, nullptr, enc.put())) &&
         SUCCEEDED(enc->Initialize(stm.get(), WICBitmapEncoderNoCache)) &&
         SUCCEEDED(enc->CreateNewFrame(fr.put(), nullptr)) && SUCCEEDED(fr->Initialize(nullptr)) && SUCCEEDED(fr->SetSize(w, h));
    if (ok) { WICPixelFormatGUID pf = GUID_WICPixelFormat24bppBGR; ok = SUCCEEDED(fr->SetPixelFormat(&pf)); }
    ok = ok && SUCCEEDED(fr->WriteSource(conv.get(), nullptr)) && SUCCEEDED(fr->Commit()) && SUCCEEDED(enc->Commit());
    if (!ok) return out;
    STATSTG stat{}; stm->Stat(&stat, STATFLAG_NONAME);
    LARGE_INTEGER zero{}; stm->Seek(zero, STREAM_SEEK_SET, nullptr);
    out.resize(size_t(stat.cbSize.QuadPart));
    ULONG got = 0; stm->Read(out.data(), ULONG(out.size()), &got); out.resize(got);
    return out;
}

namespace {
// Makes the pictures for the console, in order, on a thread of its own. Lives as long as the engine.
struct PicMaker {
    struct Job { std::vector<uint8_t> bits; UINT32 w, h; bool png; Renderer::PicDone done; };
    std::mutex mu; std::condition_variable cv; std::vector<Job> q;
    PicMaker() { std::thread([this] { run(); }).detach(); }
    void run() {
        CoInitializeEx(nullptr, COINIT_MULTITHREADED);
        IWICImagingFactory* wic = nullptr;   // kept: the thread never ends
        CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, __uuidof(IWICImagingFactory), reinterpret_cast<void**>(&wic));
        for (;;) {
            std::vector<Job> now;
            { std::unique_lock<std::mutex> g(mu); cv.wait(g, [&] { return !q.empty(); }); now.swap(q); }
            for (Job& j : now) { std::vector<uint8_t> out; try { out = encodePixels(wic, j.bits, j.w, j.h, j.png); } catch (...) {} j.done(std::move(out)); }
        }
    }
};
PicMaker& picMaker() { static PicMaker* p = new PicMaker(); return *p; }

// A few threads that bring pictures to the graphics cards' buffers while the wall is being drawn. They live as long as
// the engine. No job may throw.
struct Loaders {
    std::mutex mu; std::condition_variable go, fin; std::deque<std::pair<std::function<void()>, std::atomic<bool>*>> q;
    Loaders() { const unsigned n = std::max(2u, std::min(6u, std::thread::hardware_concurrency() / 3)); for (unsigned i = 0; i < n; ++i) std::thread([this] { work(); }).detach(); }
    void work() {
        std::unique_lock<std::mutex> g(mu);
        for (;;) {
            go.wait(g, [&] { return !q.empty(); });
            auto j = std::move(q.front()); q.pop_front();
            g.unlock(); j.first(); g.lock();
            *j.second = false; fin.notify_all();
        }
    }
    void add(std::function<void()> f, std::atomic<bool>* busy) { *busy = true; { std::lock_guard<std::mutex> g(mu); q.emplace_back(std::move(f), busy); } go.notify_one(); }
    void wait(std::atomic<bool>* busy) { std::unique_lock<std::mutex> g(mu); fin.wait(g, [&] { return !*busy; }); }
};
Loaders& loaders() { static Loaders* t = new Loaders(); return *t; }
}  // namespace

void Renderer::timings(double& load, double& draw, double& present, double& other) {
    const double n = std::max(1, tFrames_) / 1000.0;
    load = tLoad_ / n; draw = tDraw_ / n; present = tPresent_ / n; other = tOther_ / n;
    tLoad_ = tDraw_ = tPresent_ = tOther_ = 0; tFrames_ = 0;
}

// 2 Jan 2027 (V-Server: with six Full HD pictures, 16 of the 38 ms of a frame went into loading them, although several
// threads did it, because the drawing waited for them): a picture is now brought to the graphics cards' buffers while the
// wall is drawn, and shown one frame later. A flight is one picture of one source on its way to the cards that show it.
// Every Direct3D call is made here, on the drawing thread; the threads only copy memory. While a flight is under way
// nobody else may touch the source (land or ground it first).
struct Renderer::Flight {
    struct To { int card = 0; ID3D11DeviceContext* ctx = nullptr; Com<ID3D11Texture2D> tex, st; Com<ID2D1Bitmap1> bmp; D3D11_MAPPED_SUBRESOURCE m{}; };
    std::vector<To> to; int w = 0, h = 0; bool yuv = false;   // the size and format the buffers are made for
    Frame f; std::atomic<bool> busy{false}; bool got = false, fits = false;
    ~Flight() { for (To& t : to) t.ctx->Unmap(t.st.get(), 0); }
};

// The flight has arrived: its picture becomes the source's picture, on every card it was brought to.
void Renderer::land(Slot& sl) {
    if (!sl.fly) return;
    Flight& fl = *sl.fly;
    if (fl.busy) loaders().wait(&fl.busy);
    if (!fl.got) return;                       // nothing new yet: the buffers wait for the next picture
    fl.got = false;
    std::swap(sl.frame, fl.f);
    checkPicture(sl); ++sl.taken; ++picsTaken_;
    for (Flight::To& t : fl.to) {
        t.ctx->Unmap(t.st.get(), 0);
        if (!fl.fits) continue;                // the picture's size has changed: bitmapFor loads this one
        Up* up = nullptr; Com<ID2D1Bitmap1>* bmp = nullptr; int *bw = nullptr, *bh = nullptr; uint64_t* seq = nullptr;
        if (t.card == 0) { up = &sl.up; bmp = &sl.bmp; bw = &sl.bw; bh = &sl.bh; seq = &sl.pseq; }
        else if (size_t(t.card) <= sl.xb.size()) { XBmp& x = sl.xb[size_t(t.card - 1)]; up = &x.up; bmp = &x.bmp; bw = &x.w; bh = &x.h; seq = &x.seq; }
        else continue;
        if ((fl.yuv ? up->ytex : up->tex).get() != t.tex.get()) continue;
        t.ctx->CopyResource(t.tex.get(), t.st.get());
        if (fl.yuv) {   // the card turns the bytes into colours
            ID3D11Device* dev = t.card ? (size_t(t.card) <= extras_.size() ? extras_[size_t(t.card - 1)]->dev.get() : nullptr) : dev_.get();
            YuvGpu* g = dev ? &yuvFor(dev, t.ctx) : nullptr;
            if (!g || !g->ok) continue;
            yuvDraw(t.ctx, *g, *up, sl.frame.cs);
        }
        if (t.bmp) { *bmp = t.bmp; *bw = fl.w; *bh = fl.h; }
        *seq = sl.frame.seq; bytesUp_ += sl.frame.pixels.size(); ++loaded_;
    }
    fl.to.clear();
}

// Before a source is closed or its cards change: the flight ends, and a picture it had already taken is not lost.
void Renderer::ground(Slot& sl) { if (sl.fly) { land(sl); sl.fly.reset(); } }

// 1 Jan 2027: see engine.h. Anything that does not work here is left to bitmapFor, which loads a picture the plain way.
void Renderer::loadPictures() {
    static const std::string force = [] { char b[16] = {0}; GetEnvironmentVariableA("WALLPRO_LOAD_TEST", b, sizeof b); return std::string(b); }();   // tests: together or plain
    const bool together = !upOff_ && (force.empty() ? pick_.together() : force == "together");
    auto recent = [&](const Up& u) { return u.drawn && tick_ - u.drawn <= 2; };
    for (auto& [id, sl] : slots_) {
        bool use = sl.live && recent(sl.up);
        for (auto& x : sl.xb) use = use || (sl.live && recent(x.up));
        // YUY2 pictures always go this way when the cards can turn them into colours: it is the only way that spares the processor.
        const bool yuv = sl.frame.fmt == kFmtYuy2 && g_yuvOk;
        if (!use || upOff_ || !(together || yuv) || (sl.frame.fmt == kFmtYuy2 && !yuv)) { ground(sl); continue; }
        if (sl.fly && sl.fly->busy) { sl.fetched = tick_; continue; }   // still on its way: the last picture stays one frame longer
        land(sl);
        const int w = sl.frame.w, h = sl.frame.h;
        if (w <= 0 || h <= 0 || sl.fetched == tick_) { ground(sl); continue; }   // the first picture is loaded the plain way
        if (!sl.fly) sl.fly = std::make_shared<Flight>();
        Flight& fl = *sl.fly;
        // the cards that show this source now; buffers kept from an earlier frame are used again if they still suit
        std::vector<int> cards;
        if (recent(sl.up)) cards.push_back(0);
        for (size_t i = 0; i < sl.xb.size() && i < extras_.size(); ++i) if (recent(sl.xb[i].up)) cards.push_back(int(i) + 1);
        bool same = fl.w == w && fl.h == h && fl.yuv == yuv && fl.to.size() == cards.size();
        for (size_t i = 0; same && i < cards.size(); ++i) { const Up& u = cards[i] ? sl.xb[size_t(cards[i] - 1)].up : sl.up; same = fl.to[i].card == cards[i] && (yuv ? u.ytex : u.tex).get() == fl.to[i].tex.get(); }
        if (!same) {
            for (Flight::To& t : fl.to) t.ctx->Unmap(t.st.get(), 0);
            fl.to.clear(); fl.w = w; fl.h = h; fl.yuv = yuv;
            bool ok = true;
            for (int c : cards) {
                ID3D11Device* dev = c ? extras_[size_t(c - 1)]->dev.get() : dev_.get();
                ID3D11DeviceContext* ctx = c ? extras_[size_t(c - 1)]->ctx.get() : ctx_.get();
                ID2D1DeviceContext* dc = c ? extras_[size_t(c - 1)]->dc.get() : dc_.get();
                Up& up = c ? sl.xb[size_t(c - 1)].up : sl.up;
                Flight::To t; t.card = c; t.ctx = ctx;
                if (yuv && (!up.tex || up.w != w || up.h != h || up.fmt != kFmtYuy2)) {
                    if (!yuvFor(dev, ctx).ok || !yuvMake(dev, dc, up, w, h)) {
                        g_yuvOk = false; logLine("Capture inputs in full colour again: a graphics card did not take the YUY2 picture");   // the inputs start again (gst.cpp)
                        for (auto& [i2, s2] : slots_) ground(s2);
                        return;
                    }
                } else if (!yuv && (!up.tex || up.w != w || up.h != h || up.fmt != kFmtBgra)) {
                    up.drop();
                    D3D11_TEXTURE2D_DESC td{}; td.Width = UINT(w); td.Height = UINT(h); td.MipLevels = td.ArraySize = 1; td.Format = DXGI_FORMAT_B8G8R8A8_UNORM; td.SampleDesc.Count = 1;
                    td.Usage = D3D11_USAGE_DEFAULT; td.BindFlags = D3D11_BIND_SHADER_RESOURCE;
                    Com<ID3D11Texture2D> tex; Com<IDXGISurface> surf; Com<ID2D1Bitmap1> b;
                    D2D1_BITMAP_PROPERTIES1 bp = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_NONE, D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE));
                    bool made = SUCCEEDED(dev->CreateTexture2D(&td, nullptr, tex.put())) && SUCCEEDED(tex.as(surf)) && SUCCEEDED(dc->CreateBitmapFromDxgiSurface(surf.get(), &bp, b.put()));
                    td.Usage = D3D11_USAGE_STAGING; td.BindFlags = 0; td.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
                    for (auto& s : up.stage) made = made && SUCCEEDED(dev->CreateTexture2D(&td, nullptr, s.put()));
                    if (!made) {
                        up.drop(); upOff_ = true; logLine("Pictures are loaded one by one (this graphics card does not take them together)");
                        for (auto& [i2, s2] : slots_) ground(s2);
                        return;
                    }
                    up.tex = tex; up.bmp = b; up.w = w; up.h = h;
                }
                t.tex = yuv ? up.ytex : up.tex; t.bmp = up.bmp;   // shown from the first picture that arrives in it
                bool mapped = false;
                for (int i = 0; i < 3 && !mapped; ++i) {   // a buffer the card has finished with; never wait for one
                    const int n = (up.next + i) % 3;
                    if (FAILED(ctx->Map(up.stage[n].get(), 0, D3D11_MAP_WRITE, UINT(D3D11_MAP_FLAG_DO_NOT_WAIT), &t.m))) continue;
                    t.st = up.stage[n]; up.next = (n + 1) % 3; mapped = true;
                }
                if (!mapped) { ok = false; break; }
                fl.to.push_back(t);
            }
            if (!ok) { ground(sl); sl.fetched = tick_; continue; }   // every buffer still in use: next frame
        }
        sl.fetched = tick_;
        LiveSource* src = sl.live.get(); const uint64_t have = sl.frame.seq; Flight* p = &fl;
        loaders().add([p, src, have] {
            try {
                if (!takePicture(src, p->f, have)) return;
                const Frame& f = p->f; const bool fy = f.fmt == kFmtYuy2; const size_t row = size_t(f.w) * (fy ? 2 : 4);
                p->fits = f.w == p->w && f.h == p->h && fy == p->yuv && f.pixels.size() >= row * size_t(f.h);
                if (p->fits) for (auto& t : p->to) for (int y = 0; y < f.h; ++y) memcpy(static_cast<uint8_t*>(t.m.pData) + size_t(y) * t.m.RowPitch, f.pixels.data() + size_t(y) * row, row);
                p->got = true;
            } catch (...) {}
        }, &fl.busy);
    }
}

void Renderer::encodeLater(UINT32 w, UINT32 h, const std::function<void(ID2D1DeviceContext*)>& draw, PicDone done) {
    auto fmt = D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_IGNORE);
    Snap s; s.w = w; s.h = h; s.png = png; s.tick = tick_; s.at = nowSeconds(); s.done = std::move(done);
    if (!dc_ || snaps_.size() >= 60) { s.done({}); return; }
    for (auto it = snapSpare_.begin(); it != snapSpare_.end(); ++it) if (it->w == w && it->h == h) { s.cpu = it->cpu; snapSpare_.erase(it); break; }
    D2D1_BITMAP_PROPERTIES1 pr = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_CPU_READ | D2D1_BITMAP_OPTIONS_CANNOT_DRAW, fmt), pt = D2D1::BitmapProperties1(D2D1_BITMAP_OPTIONS_TARGET, fmt);
    if (!s.cpu && FAILED(dc_->CreateBitmap(D2D1::SizeU(w, h), nullptr, 0, &pr, s.cpu.put()))) { s.done({}); return; }
    cur_ = 0;
    for (auto it = off_.begin(); it != off_.end();) it = s.at - it->second.used > 30 ? off_.erase(it) : std::next(it);
    OffBuf& ob = off_["snap:" + std::to_string(w) + "x" + std::to_string(h)];
    ob.used = s.at;
    if (!ob.target && FAILED(dc_->CreateBitmap(D2D1::SizeU(w, h), nullptr, 0, &pt, ob.target.put()))) { s.done({}); return; }
    offDraw_ = true;
    dc_->SetTarget(ob.target.get());
    dc_->BeginDraw();
    dc_->SetTransform(D2D1::Matrix3x2F::Identity());
    dc_->Clear(D2D1::ColorF(0, 0, 0, 1));
    draw(dc_.get());
    HRESULT hr = dc_->EndDraw();
    dc_->SetTarget(target_.get());
    offDraw_ = false;
    D2D1_POINT_2U origin = D2D1::Point2U(0, 0); D2D1_RECT_U all = D2D1::RectU(0, 0, w, h);
    if (FAILED(hr) || FAILED(s.cpu->CopyFromBitmap(&origin, ob.target.get(), &all))) { s.done({}); return; }
    snaps_.push_back(std::move(s));
}

void Renderer::pumpSnaps() {
    const double now = nowSeconds();
    while (!snaps_.empty()) {
        Snap& s = snaps_.front();
        if (tick_ == s.tick && now - s.at < 0.1) return;   // the card may still be drawing it: after the next frame (or 0.1 s, minimised)
        PicMaker::Job j; j.w = s.w; j.h = s.h; j.png = s.png; j.done = std::move(s.done);
        D2D1_MAPPED_RECT mr{};
        if (SUCCEEDED(s.cpu->Map(D2D1_MAP_OPTIONS_READ, &mr))) {
            j.bits.resize(size_t(s.w) * s.h * 4);
            for (UINT32 y = 0; y < s.h; ++y) memcpy(&j.bits[size_t(y) * s.w * 4], mr.bits + size_t(y) * mr.pitch, size_t(s.w) * 4);
            s.cpu->Unmap();
        }
        if (snapSpare_.size() < 8) snapSpare_.push_back({s.cpu, s.w, s.h});
        snaps_.erase(snaps_.begin());
        if (j.bits.empty()) { j.done({}); continue; }
        PicMaker& p = picMaker(); { std::lock_guard<std::mutex> g(p.mu); p.q.push_back(std::move(j)); } p.cv.notify_one();
    }
}

bool Renderer::recordFrame(const Scene& sc, const RecTarget& t, UINT32 w, UINT32 h, const std::function<void(const uint8_t*, UINT32)>& use) {
    if (t.kind == "source") {
        if (needsSlotPublic(t.src)) {
            sideUse_[t.src.id] = std::max(sideUse_[t.src.id], nowSeconds());   // keep it running while it is recorded, on the wall or not
            slot(t.src);
            if (dc_) bitmapFor(dc_.get(), t.src);
        }
        WinDef wd; wd.id = "rec:" + t.src.id; wd.src = t.src; wd.fit = "fit";
        return drawOffscreen(t.key, w, h, [&](ID2D1DeviceContext* dc) { drawWindow(dc, sc, wd, D2D1::RectF(0, 0, float(w), float(h))); }, use, true);
    }
    const Scene* wall = &sc;
    for (const Scene& x : sc.walls) if (!t.wallId.empty() && x.wallId == t.wallId) wall = &x;
    const float rw = std::clamp(t.rw, 0.02f, 1.f), rh = std::clamp(t.rh, 0.02f, 1.f);
    const float rx = std::clamp(t.rx, 0.f, 1.f - rw), ry = std::clamp(t.ry, 0.f, 1.f - rh);
    // The whole wall is drawn at a size where the region becomes w×h, shifted so the region starts at 0,0.
    const D2D1_SIZE_F full = D2D1::SizeF(float(w) / rw, float(h) / rh);
    snapBase_ = D2D1::Matrix3x2F::Translation(-rx * full.width, -ry * full.height);
    const bool ok = drawOffscreen(t.key, w, h, [&](ID2D1DeviceContext* dc) { drawScene(dc, *wall, full, true); }, use, true);
    snapBase_ = D2D1::Matrix3x2F::Identity();
    return ok;
}
