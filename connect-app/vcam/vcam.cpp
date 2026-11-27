// Hipersign Room Camera: a Windows 11 software virtual camera (MFCreateVirtualCamera). Windows' Frame Server loads
// this DLL, creates the activator below by its CLSID and asks it for a Media Foundation media source. The source
// offers NV12 at 1920x1080, 1280x720 and 640x360, 30 fps; each frame comes from the shared section written by the
// Hipersign Room Connect app (shared.h), scaled to the size the meeting app picked. Without frames it shows a dark
// slate. The app also calls HrcCreateCamera/HrcRemoveCamera here to add and remove the camera while it runs.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <sddl.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <ks.h>
#include <ksmedia.h>
#include <devicetopology.h>   // IKsControl (the Windows SDK declares it here as well as in ksproxy.h)
#include <new>
#include <atomic>
#include <vector>
#include <cmath>
#include <cstring>
#ifdef __MINGW32__
#include "mfcompat.h"    // declarations MinGW lacks (compile check only; releases are built with the Windows SDK)
#else
#include <mfvirtualcamera.h>
#endif
#include "shared.h"

#pragma comment(lib, "mfplat.lib")
#pragma comment(lib, "mf.lib")
#pragma comment(lib, "mfuuid.lib")
#pragma comment(lib, "advapi32.lib")

static HMODULE g_module;
static std::atomic<long> g_objects{0}, g_locks{0};
static const IID kIID_IKsControl = {0x28f54685, 0x06fd, 0x11d2, {0xb2, 0x7a, 0x00, 0xa0, 0xc9, 0x22, 0x31, 0x96}};
static const CLSID CLSID_HrcCamera = {0x98fb5781, 0xb349, 0x417d, {0x90, 0x77, 0xe6, 0xd6, 0x49, 0x9b, 0x02, 0xec}};

template <class T> static void SafeRelease(T*& p) { if (p) { p->Release(); p = nullptr; } }
#define RETURN_IF_FAILED(x) do { HRESULT hr__ = (x); if (FAILED(hr__)) return hr__; } while (0)

// ---------- frames from the app ----------
class FrameSource {
public:
    ~FrameSource() { if (view_) UnmapViewOfFile(view_); if (map_) CloseHandle(map_); }
    // Creates (or opens) the section. Frame Server runs as a service, so it may create Global\ names; the
    // descriptor lets the signed-in user's app write into it.
    HrcShared* get() {
        if (view_) return view_;
        if (GetTickCount64() - lastTry_ < 1000) return nullptr;
        lastTry_ = GetTickCount64();
        PSECURITY_DESCRIPTOR sd = nullptr;
        SECURITY_ATTRIBUTES sa{sizeof sa, nullptr, FALSE};
        if (ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GRGW;;;IU)(A;;GRGW;;;AC)S:(ML;;NW;;;LW)", SDDL_REVISION_1, &sd, nullptr))
            sa.lpSecurityDescriptor = sd;
        map_ = CreateFileMappingW(INVALID_HANDLE_VALUE, sa.lpSecurityDescriptor ? &sa : nullptr, PAGE_READWRITE, 0, HRC_SECTION_SIZE, HRC_SECTION_NAME);
        if (!map_) map_ = OpenFileMappingW(FILE_MAP_ALL_ACCESS, FALSE, HRC_SECTION_NAME);
        if (sd) LocalFree(sd);
        if (!map_) return nullptr;
        view_ = static_cast<HrcShared*>(MapViewOfFile(map_, FILE_MAP_ALL_ACCESS, 0, 0, HRC_SECTION_SIZE));
        if (view_ && view_->magic != HRC_MAGIC) { view_->version = 1; view_->seq = 0; view_->width = view_->height = 0; view_->magic = HRC_MAGIC; }
        return view_;
    }
    // Copies the latest frame scaled to w x h NV12 (dst with the given stride). False when no fresh frame exists.
    bool copy(BYTE* dst, LONG stride, UINT w, UINT h) {
        HrcShared* s = get();
        if (!s) return false;
        s->readAt = (int64_t)GetTickCount64(); s->wantW = w; s->wantH = h;
        for (int tries = 0; tries < 3; ++tries) {
            int64_t a = s->seq;
            if (a & 1) { Sleep(1); continue; }
            UINT sw = s->width, sh = s->height;
            if (sw == 0 || sh == 0 || sw > HRC_MAX_W || sh > HRC_MAX_H || GetTickCount64() - (uint64_t)s->writtenAt > 3000) return false;
            const BYTE* src = reinterpret_cast<const BYTE*>(s) + HRC_DATA_OFFSET;
            scaleNv12(src, sw, sh, dst, stride, w, h);
            MemoryBarrier();
            if (s->seq == a) return true;
        }
        return false;
    }
    static void scaleNv12(const BYTE* src, UINT sw, UINT sh, BYTE* dst, LONG ds, UINT dw, UINT dh) {
        std::vector<UINT> xs(dw); for (UINT x = 0; x < dw; ++x) xs[x] = (UINT)((uint64_t)x * sw / dw);
        for (UINT y = 0; y < dh; ++y) {                                    // luma
            const BYTE* r = src + (size_t)((uint64_t)y * sh / dh) * sw; BYTE* o = dst + (size_t)y * ds;
            if (sw == dw) memcpy(o, r, dw); else for (UINT x = 0; x < dw; ++x) o[x] = r[xs[x]];
        }
        const BYTE* suv = src + (size_t)sw * sh; BYTE* duv = dst + (size_t)ds * dh;
        for (UINT y = 0; y < dh / 2; ++y) {                                // interleaved chroma
            const BYTE* r = suv + (size_t)((uint64_t)y * (sh / 2) / (dh / 2)) * sw; BYTE* o = duv + (size_t)y * ds;
            if (sw == dw) memcpy(o, r, dw);
            else for (UINT x = 0; x < dw / 2; ++x) { UINT sx = (UINT)((uint64_t)x * (sw / 2) / (dw / 2)); o[2 * x] = r[2 * sx]; o[2 * x + 1] = r[2 * sx + 1]; }
        }
    }
    // "Waiting for the room camera": dark blue with a soft lighter band, so the meeting shows something calm.
    static void slate(BYTE* dst, LONG stride, UINT w, UINT h) {
        for (UINT y = 0; y < h; ++y) {
            BYTE v = (BYTE)(28 + 10 * (1.0 - std::abs((double)y / h - 0.5) * 2));
            memset(dst + (size_t)y * stride, v, w);
        }
        BYTE* uv = dst + (size_t)stride * h;
        for (UINT y = 0; y < h / 2; ++y) { BYTE* o = uv + (size_t)y * stride; for (UINT x = 0; x < w / 2; ++x) { o[2 * x] = 150; o[2 * x + 1] = 118; } }
    }
private:
    HANDLE map_ = nullptr; HrcShared* view_ = nullptr; uint64_t lastTry_ = 0;
};

// ---------- the stream ----------
class Source;
class Stream : public IMFMediaStream2, public IKsControl {
public:
    Stream(Source* src, IMFStreamDescriptor* sd) : src_(src), sd_(sd) { sd_->AddRef(); ++g_objects; }
    ~Stream() { SafeRelease(sd_); SafeRelease(queue_); SafeRelease(attrs_); SafeRelease(alloc_); --g_objects; }
    HRESULT Init() {
        RETURN_IF_FAILED(MFCreateEventQueue(&queue_));
        RETURN_IF_FAILED(MFCreateAttributes(&attrs_, 8));
        attrs_->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, PINNAME_VIDEO_CAPTURE);
        attrs_->SetUINT32(MF_DEVICESTREAM_STREAM_ID, 0);
        attrs_->SetUINT32(MF_DEVICESTREAM_FRAMESERVER_SHARED, 1);
        attrs_->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, MFFrameSourceTypes_Color);
        return S_OK;
    }
    IMFAttributes* Attributes() { return attrs_; }
    void SetAllocator(IMFVideoSampleAllocatorEx* a) { CritSec l(cs_); SafeRelease(alloc_); alloc_ = a; if (a) a->AddRef(); }

    HRESULT Start() {
        CritSec l(cs_);
        IMFMediaTypeHandler* h = nullptr; IMFMediaType* mt = nullptr;
        RETURN_IF_FAILED(sd_->GetMediaTypeHandler(&h));
        HRESULT hr = h->GetCurrentMediaType(&mt); h->Release();
        if (FAILED(hr)) return hr;
        MFGetAttributeSize(mt, MF_MT_FRAME_SIZE, &w_, &h_);
        if (alloc_) { alloc_->UninitializeSampleAllocator(); hr = alloc_->InitializeSampleAllocator(10, mt); }
        mt->Release();
        if (FAILED(hr)) return hr;
        state_ = MF_STREAM_STATE_RUNNING; start_ = MFGetSystemTime(); frames_ = 0;
        return queue_->QueueEventParamVar(MEStreamStarted, GUID_NULL, S_OK, nullptr);
    }
    HRESULT Stop() { CritSec l(cs_); state_ = MF_STREAM_STATE_STOPPED; if (alloc_) alloc_->UninitializeSampleAllocator(); return queue_ ? queue_->QueueEventParamVar(MEStreamStopped, GUID_NULL, S_OK, nullptr) : S_OK; }
    void Shutdown() { CritSec l(cs_); if (queue_) queue_->Shutdown(); shut_ = true; if (alloc_) alloc_->UninitializeSampleAllocator(); }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == __uuidof(IMFMediaEventGenerator) || riid == __uuidof(IMFMediaStream) || riid == __uuidof(IMFMediaStream2)) *ppv = static_cast<IMFMediaStream2*>(this);
        else if (riid == kIID_IKsControl) *ppv = static_cast<IKsControl*>(this);
        else { *ppv = nullptr; return E_NOINTERFACE; }
        AddRef(); return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return ++ref_; }
    STDMETHODIMP_(ULONG) Release() override { ULONG r = --ref_; if (!r) delete this; return r; }
    // IMFMediaEventGenerator
    STDMETHODIMP BeginGetEvent(IMFAsyncCallback* cb, IUnknown* st) override { CritSec l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->BeginGetEvent(cb, st); }
    STDMETHODIMP EndGetEvent(IMFAsyncResult* r, IMFMediaEvent** e) override { CritSec l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->EndGetEvent(r, e); }
    STDMETHODIMP GetEvent(DWORD f, IMFMediaEvent** e) override { IMFMediaEventQueue* q; { CritSec l(cs_); if (shut_) return MF_E_SHUTDOWN; q = queue_; q->AddRef(); } HRESULT hr = q->GetEvent(f, e); q->Release(); return hr; }
    STDMETHODIMP QueueEvent(MediaEventType t, REFGUID g, HRESULT s, const PROPVARIANT* v) override { CritSec l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->QueueEventParamVar(t, g, s, v); }
    // IMFMediaStream
    STDMETHODIMP GetMediaSource(IMFMediaSource** pp) override;
    STDMETHODIMP GetStreamDescriptor(IMFStreamDescriptor** pp) override { if (!pp) return E_POINTER; *pp = sd_; sd_->AddRef(); return S_OK; }
    STDMETHODIMP RequestSample(IUnknown* token) override {
        IMFSample* s = nullptr;
        {
            CritSec l(cs_);
            if (shut_) return MF_E_SHUTDOWN;
            if (state_ != MF_STREAM_STATE_RUNNING) return MF_E_INVALIDREQUEST;
            HRESULT hr = alloc_ ? alloc_->AllocateSample(&s) : NewSample(&s);
            if (FAILED(hr)) return hr;
            Fill(s);
            LONGLONG t = start_ + frames_ * 333333; ++frames_;
            s->SetSampleTime(MFGetSystemTime()); s->SetSampleDuration(333333);
            (void)t;
            if (token) s->SetUnknown(MFSampleExtension_Token, token);
        }
        HRESULT hr = queue_->QueueEventParamUnk(MEMediaSample, GUID_NULL, S_OK, s);
        s->Release();
        return hr;
    }
    // IMFMediaStream2
    STDMETHODIMP SetStreamState(MF_STREAM_STATE v) override {
        if (v == MF_STREAM_STATE_RUNNING) return Start();
        if (v == MF_STREAM_STATE_STOPPED) return Stop();
        CritSec l(cs_); state_ = v; return S_OK;
    }
    STDMETHODIMP GetStreamState(MF_STREAM_STATE* v) override { if (!v) return E_POINTER; CritSec l(cs_); *v = state_; return S_OK; }
    // IKsControl: no camera controls (exposure, zoom...) to report
    STDMETHODIMP KsProperty(PKSPROPERTY, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }

private:
    struct CritSec { CRITICAL_SECTION& c; explicit CritSec(CRITICAL_SECTION& x) : c(x) { EnterCriticalSection(&c); } ~CritSec() { LeaveCriticalSection(&c); } };
    struct Cs { CRITICAL_SECTION c; Cs() { InitializeCriticalSection(&c); } ~Cs() { DeleteCriticalSection(&c); } operator CRITICAL_SECTION&() { return c; } } cs_;
    HRESULT NewSample(IMFSample** pp) {
        IMFMediaBuffer* b = nullptr;
        RETURN_IF_FAILED(MFCreate2DMediaBuffer(w_, h_, MFVideoFormat_NV12.Data1, FALSE, &b));
        HRESULT hr = MFCreateSample(pp);
        if (SUCCEEDED(hr)) hr = (*pp)->AddBuffer(b);
        b->Release();
        return hr;
    }
    void Fill(IMFSample* s) {
        IMFMediaBuffer* b = nullptr; if (FAILED(s->GetBufferByIndex(0, &b))) return;
        IMF2DBuffer2* b2 = nullptr; BYTE* scan = nullptr; BYTE* start = nullptr; LONG pitch = 0; DWORD len = 0;
        if (SUCCEEDED(b->QueryInterface(IID_PPV_ARGS(&b2))) && SUCCEEDED(b2->Lock2DSize(MF2DBuffer_LockFlags_Write, &scan, &pitch, &start, &len))) {
            if (pitch > 0 && !frames_src_.copy(scan, pitch, w_, h_)) FrameSource::slate(scan, pitch, w_, h_);
            b2->Unlock2D();
        } else {
            BYTE* p = nullptr; DWORD max = 0;
            if (SUCCEEDED(b->Lock(&p, &max, nullptr))) { if (!frames_src_.copy(p, (LONG)w_, w_, h_)) FrameSource::slate(p, (LONG)w_, w_, h_); b->SetCurrentLength(w_ * h_ * 3 / 2); b->Unlock(); }
        }
        SafeRelease(b2); b->Release();
    }
    std::atomic<ULONG> ref_{1};
    Source* src_;
    IMFStreamDescriptor* sd_ = nullptr;
    IMFMediaEventQueue* queue_ = nullptr;
    IMFAttributes* attrs_ = nullptr;
    IMFVideoSampleAllocatorEx* alloc_ = nullptr;
    MF_STREAM_STATE state_ = MF_STREAM_STATE_STOPPED;
    UINT32 w_ = 1920, h_ = 1080;
    LONGLONG start_ = 0, frames_ = 0;
    bool shut_ = false;
    FrameSource frames_src_;
};

// ---------- the media source ----------
class Source : public IMFMediaSourceEx, public IMFGetService, public IKsControl, public IMFSampleAllocatorControl {
public:
    Source() { ++g_objects; InitializeCriticalSection(&cs_); }
    ~Source() { SafeRelease(stream_); SafeRelease(pd_); SafeRelease(queue_); SafeRelease(attrs_); DeleteCriticalSection(&cs_); --g_objects; }

    HRESULT Init(IMFAttributes* from) {
        RETURN_IF_FAILED(MFCreateEventQueue(&queue_));
        RETURN_IF_FAILED(MFCreateAttributes(&attrs_, 4));
        if (from) from->CopyAllItems(attrs_);
        const UINT32 sizes[][2] = {{1920, 1080}, {1280, 720}, {640, 360}};
        IMFMediaType* types[3] = {};
        HRESULT hr = S_OK;
        for (int i = 0; i < 3 && SUCCEEDED(hr); ++i) {
            hr = MFCreateMediaType(&types[i]);
            if (FAILED(hr)) break;
            IMFMediaType* t = types[i];
            t->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
            t->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_NV12);
            MFSetAttributeSize(t, MF_MT_FRAME_SIZE, sizes[i][0], sizes[i][1]);
            MFSetAttributeRatio(t, MF_MT_FRAME_RATE, 30, 1);
            MFSetAttributeRatio(t, MF_MT_PIXEL_ASPECT_RATIO, 1, 1);
            t->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive);
            t->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT, TRUE);
            t->SetUINT32(MF_MT_DEFAULT_STRIDE, sizes[i][0]);
            t->SetUINT32(MF_MT_SAMPLE_SIZE, sizes[i][0] * sizes[i][1] * 3 / 2);
        }
        IMFStreamDescriptor* sd = nullptr;
        if (SUCCEEDED(hr)) hr = MFCreateStreamDescriptor(0, 3, types, &sd);
        if (SUCCEEDED(hr)) {
            IMFMediaTypeHandler* h = nullptr;
            if (SUCCEEDED(sd->GetMediaTypeHandler(&h))) { h->SetCurrentMediaType(types[0]); h->Release(); }
            sd->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, PINNAME_VIDEO_CAPTURE);
            sd->SetUINT32(MF_DEVICESTREAM_STREAM_ID, 0);
            sd->SetUINT32(MF_DEVICESTREAM_FRAMESERVER_SHARED, 1);
            sd->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, MFFrameSourceTypes_Color);
            stream_ = new (std::nothrow) Stream(this, sd);
            hr = stream_ ? stream_->Init() : E_OUTOFMEMORY;
        }
        if (SUCCEEDED(hr)) hr = MFCreatePresentationDescriptor(1, &sd, &pd_);
        if (SUCCEEDED(hr)) hr = pd_->SelectStream(0);
        SafeRelease(sd);
        for (auto* t : types) SafeRelease(t);
        return hr;
    }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == __uuidof(IMFMediaEventGenerator) || riid == __uuidof(IMFMediaSource) || riid == __uuidof(IMFMediaSourceEx)) *ppv = static_cast<IMFMediaSourceEx*>(this);
        else if (riid == __uuidof(IMFGetService)) *ppv = static_cast<IMFGetService*>(this);
        else if (riid == kIID_IKsControl) *ppv = static_cast<IKsControl*>(this);
        else if (riid == __uuidof(IMFSampleAllocatorControl)) *ppv = static_cast<IMFSampleAllocatorControl*>(this);
        else { *ppv = nullptr; return E_NOINTERFACE; }
        AddRef(); return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return ++ref_; }
    STDMETHODIMP_(ULONG) Release() override { ULONG r = --ref_; if (!r) delete this; return r; }
    // IMFMediaEventGenerator
    STDMETHODIMP BeginGetEvent(IMFAsyncCallback* cb, IUnknown* st) override { Lock l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->BeginGetEvent(cb, st); }
    STDMETHODIMP EndGetEvent(IMFAsyncResult* r, IMFMediaEvent** e) override { Lock l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->EndGetEvent(r, e); }
    STDMETHODIMP GetEvent(DWORD f, IMFMediaEvent** e) override { IMFMediaEventQueue* q; { Lock l(cs_); if (shut_) return MF_E_SHUTDOWN; q = queue_; q->AddRef(); } HRESULT hr = q->GetEvent(f, e); q->Release(); return hr; }
    STDMETHODIMP QueueEvent(MediaEventType t, REFGUID g, HRESULT s, const PROPVARIANT* v) override { Lock l(cs_); return shut_ ? MF_E_SHUTDOWN : queue_->QueueEventParamVar(t, g, s, v); }
    // IMFMediaSource
    STDMETHODIMP GetCharacteristics(DWORD* c) override { if (!c) return E_POINTER; *c = MFMEDIASOURCE_IS_LIVE; return S_OK; }
    STDMETHODIMP CreatePresentationDescriptor(IMFPresentationDescriptor** pp) override { Lock l(cs_); if (shut_) return MF_E_SHUTDOWN; return pd_->Clone(pp); }
    STDMETHODIMP Start(IMFPresentationDescriptor* pd, const GUID* fmt, const PROPVARIANT*) override {
        if (!pd) return E_INVALIDARG;
        if (fmt && *fmt != GUID_NULL) return MF_E_UNSUPPORTED_TIME_FORMAT;
        Lock l(cs_);
        if (shut_) return MF_E_SHUTDOWN;
        // Take the media type the meeting app chose.
        BOOL sel = FALSE; IMFStreamDescriptor* sd = nullptr;
        if (SUCCEEDED(pd->GetStreamDescriptorByIndex(0, &sel, &sd))) {
            IMFMediaTypeHandler* h = nullptr; IMFMediaType* mt = nullptr; IMFMediaTypeHandler* mine = nullptr; IMFStreamDescriptor* my = nullptr;
            if (SUCCEEDED(sd->GetMediaTypeHandler(&h)) && SUCCEEDED(h->GetCurrentMediaType(&mt)) && SUCCEEDED(stream_->GetStreamDescriptor(&my)) && SUCCEEDED(my->GetMediaTypeHandler(&mine)))
                mine->SetCurrentMediaType(mt);
            SafeRelease(mine); SafeRelease(my); SafeRelease(mt); SafeRelease(h); sd->Release();
        }
        PROPVARIANT now; PropVariantInit(&now); now.vt = VT_I8; now.hVal.QuadPart = MFGetSystemTime();
        HRESULT hr = queue_->QueueEventParamUnk(started_ ? MEUpdatedStream : MENewStream, GUID_NULL, S_OK, static_cast<IMFMediaStream2*>(stream_));
        if (SUCCEEDED(hr)) hr = stream_->Start();
        if (SUCCEEDED(hr)) hr = queue_->QueueEventParamVar(MESourceStarted, GUID_NULL, S_OK, &now);
        started_ = SUCCEEDED(hr);
        return hr;
    }
    STDMETHODIMP Stop() override {
        Lock l(cs_); if (shut_) return MF_E_SHUTDOWN;
        stream_->Stop();
        PROPVARIANT now; PropVariantInit(&now); now.vt = VT_I8; now.hVal.QuadPart = MFGetSystemTime();
        return queue_->QueueEventParamVar(MESourceStopped, GUID_NULL, S_OK, &now);
    }
    STDMETHODIMP Pause() override { return MF_E_INVALID_STATE_TRANSITION; }
    STDMETHODIMP Shutdown() override {
        Lock l(cs_); if (shut_) return S_OK;
        shut_ = true; if (stream_) stream_->Shutdown(); if (queue_) queue_->Shutdown();
        return S_OK;
    }
    // IMFMediaSourceEx
    STDMETHODIMP GetSourceAttributes(IMFAttributes** pp) override { if (!pp) return E_POINTER; *pp = attrs_; attrs_->AddRef(); return S_OK; }
    STDMETHODIMP GetStreamAttributes(DWORD id, IMFAttributes** pp) override { if (!pp) return E_POINTER; if (id != 0) return MF_E_INVALIDSTREAMNUMBER; *pp = stream_->Attributes(); (*pp)->AddRef(); return S_OK; }
    STDMETHODIMP SetD3DManager(IUnknown*) override { return S_OK; }
    // IMFGetService
    STDMETHODIMP GetService(REFGUID, REFIID, LPVOID*) override { return MF_E_UNSUPPORTED_SERVICE; }
    // IKsControl
    STDMETHODIMP KsProperty(PKSPROPERTY, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    STDMETHODIMP KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    STDMETHODIMP KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG*) override { return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    // IMFSampleAllocatorControl
    STDMETHODIMP SetDefaultAllocator(DWORD id, IUnknown* a) override {
        if (id != 0) return MF_E_INVALIDSTREAMNUMBER;
        IMFVideoSampleAllocatorEx* ex = nullptr;
        if (a) RETURN_IF_FAILED(a->QueryInterface(IID_PPV_ARGS(&ex)));
        stream_->SetAllocator(ex); SafeRelease(ex);
        return S_OK;
    }
    STDMETHODIMP GetAllocatorUsage(DWORD id, DWORD* inputId, MFSampleAllocatorUsage* usage) override {
        if (id != 0) return MF_E_INVALIDSTREAMNUMBER;
        if (!inputId || !usage) return E_POINTER;
        *inputId = id; *usage = MFSampleAllocatorUsage_UsesProvidedAllocator; return S_OK;
    }

private:
    struct Lock { CRITICAL_SECTION& c; explicit Lock(CRITICAL_SECTION& x) : c(x) { EnterCriticalSection(&c); } ~Lock() { LeaveCriticalSection(&c); } };
    std::atomic<ULONG> ref_{1};
    CRITICAL_SECTION cs_;
    IMFMediaEventQueue* queue_ = nullptr;
    IMFAttributes* attrs_ = nullptr;
    IMFPresentationDescriptor* pd_ = nullptr;
    Stream* stream_ = nullptr;
    bool shut_ = false, started_ = false;
};

STDMETHODIMP Stream::GetMediaSource(IMFMediaSource** pp) { if (!pp) return E_POINTER; return src_->QueryInterface(IID_PPV_ARGS(pp)); }

// ---------- the activator Frame Server creates by CLSID ----------
class Activator : public IMFActivate {
public:
    Activator() { ++g_objects; MFCreateAttributes(&attrs_, 4); }
    ~Activator() { SafeRelease(source_); SafeRelease(attrs_); --g_objects; }
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == __uuidof(IMFAttributes) || riid == __uuidof(IMFActivate)) { *ppv = static_cast<IMFActivate*>(this); AddRef(); return S_OK; }
        *ppv = nullptr; return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return ++ref_; }
    STDMETHODIMP_(ULONG) Release() override { ULONG r = --ref_; if (!r) delete this; return r; }
    STDMETHODIMP ActivateObject(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (!source_) {
            Source* s = new (std::nothrow) Source(); if (!s) return E_OUTOFMEMORY;
            HRESULT hr = s->Init(attrs_);
            if (FAILED(hr)) { s->Release(); return hr; }
            source_ = s;
        }
        return source_->QueryInterface(riid, ppv);
    }
    STDMETHODIMP ShutdownObject() override { if (source_) { source_->Shutdown(); SafeRelease(source_); } return S_OK; }
    STDMETHODIMP DetachObject() override { SafeRelease(source_); return S_OK; }
    // IMFAttributes: forwarded
#define FWD(name, sig, args) STDMETHODIMP name sig override { return attrs_->name args; }
    FWD(GetItem, (REFGUID k, PROPVARIANT* v), (k, v)) FWD(GetItemType, (REFGUID k, MF_ATTRIBUTE_TYPE* t), (k, t))
    FWD(CompareItem, (REFGUID k, REFPROPVARIANT v, BOOL* r), (k, v, r)) FWD(Compare, (IMFAttributes* t, MF_ATTRIBUTES_MATCH_TYPE m, BOOL* r), (t, m, r))
    FWD(GetUINT32, (REFGUID k, UINT32* v), (k, v)) FWD(GetUINT64, (REFGUID k, UINT64* v), (k, v)) FWD(GetDouble, (REFGUID k, double* v), (k, v))
    FWD(GetGUID, (REFGUID k, GUID* v), (k, v)) FWD(GetStringLength, (REFGUID k, UINT32* v), (k, v))
    FWD(GetString, (REFGUID k, LPWSTR v, UINT32 n, UINT32* l), (k, v, n, l)) FWD(GetAllocatedString, (REFGUID k, LPWSTR* v, UINT32* l), (k, v, l))
    FWD(GetBlobSize, (REFGUID k, UINT32* v), (k, v)) FWD(GetBlob, (REFGUID k, UINT8* b, UINT32 n, UINT32* l), (k, b, n, l))
    FWD(GetAllocatedBlob, (REFGUID k, UINT8** b, UINT32* l), (k, b, l)) FWD(GetUnknown, (REFGUID k, REFIID r, LPVOID* p), (k, r, p))
    FWD(SetItem, (REFGUID k, REFPROPVARIANT v), (k, v)) FWD(DeleteItem, (REFGUID k), (k)) FWD(DeleteAllItems, (), ())
    FWD(SetUINT32, (REFGUID k, UINT32 v), (k, v)) FWD(SetUINT64, (REFGUID k, UINT64 v), (k, v)) FWD(SetDouble, (REFGUID k, double v), (k, v))
    FWD(SetGUID, (REFGUID k, REFGUID v), (k, v)) FWD(SetString, (REFGUID k, LPCWSTR v), (k, v)) FWD(SetBlob, (REFGUID k, const UINT8* b, UINT32 n), (k, b, n))
    FWD(SetUnknown, (REFGUID k, IUnknown* u), (k, u)) FWD(LockStore, (), ()) FWD(UnlockStore, (), ()) FWD(GetCount, (UINT32* n), (n))
    FWD(GetItemByIndex, (UINT32 i, GUID* k, PROPVARIANT* v), (i, k, v)) FWD(CopyAllItems, (IMFAttributes* d), (d))
#undef FWD
private:
    std::atomic<ULONG> ref_{1};
    IMFAttributes* attrs_ = nullptr;
    Source* source_ = nullptr;
};

class Factory : public IClassFactory {
public:
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override { if (riid == IID_IUnknown || riid == IID_IClassFactory) { *ppv = this; AddRef(); return S_OK; } *ppv = nullptr; return E_NOINTERFACE; }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; }
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override {
        if (outer) return CLASS_E_NOAGGREGATION;
        Activator* a = new (std::nothrow) Activator(); if (!a) return E_OUTOFMEMORY;
        HRESULT hr = a->QueryInterface(riid, ppv); a->Release(); return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override { lock ? ++g_locks : --g_locks; return S_OK; }
};
static Factory g_factory;

// ---------- DLL exports ----------
extern "C" BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID) { if (reason == DLL_PROCESS_ATTACH) { g_module = h; DisableThreadLibraryCalls(h); } return TRUE; }
extern "C" HRESULT __stdcall DllCanUnloadNow() { return g_objects == 0 && g_locks == 0 ? S_OK : S_FALSE; }
extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID riid, LPVOID* ppv) {
    if (clsid != CLSID_HrcCamera) return CLASS_E_CLASSNOTAVAILABLE;
    return g_factory.QueryInterface(riid, ppv);
}
static const wchar_t* kKey = L"Software\\Classes\\CLSID\\" HRC_CLSID_STRING;
extern "C" HRESULT __stdcall DllRegisterServer() {
    wchar_t path[MAX_PATH]; GetModuleFileNameW(g_module, path, MAX_PATH);
    HKEY k = nullptr, s = nullptr;
    LONG r = RegCreateKeyExW(HKEY_LOCAL_MACHINE, kKey, 0, nullptr, 0, KEY_WRITE, nullptr, &k, nullptr);
    if (r != ERROR_SUCCESS) return HRESULT_FROM_WIN32(r);
    RegSetValueExW(k, nullptr, 0, REG_SZ, reinterpret_cast<const BYTE*>(HRC_FRIENDLY_NAME), sizeof(HRC_FRIENDLY_NAME));
    r = RegCreateKeyExW(k, L"InprocServer32", 0, nullptr, 0, KEY_WRITE, nullptr, &s, nullptr);
    if (r == ERROR_SUCCESS) {
        RegSetValueExW(s, nullptr, 0, REG_SZ, reinterpret_cast<const BYTE*>(path), (DWORD)((wcslen(path) + 1) * sizeof(wchar_t)));
        RegSetValueExW(s, L"ThreadingModel", 0, REG_SZ, reinterpret_cast<const BYTE*>(L"Both"), sizeof(L"Both"));
        RegCloseKey(s);
    }
    RegCloseKey(k);
    return HRESULT_FROM_WIN32(r);
}
extern "C" HRESULT __stdcall DllUnregisterServer() { LONG r = RegDeleteTreeW(HKEY_LOCAL_MACHINE, kKey); return r == ERROR_SUCCESS || r == ERROR_FILE_NOT_FOUND ? S_OK : HRESULT_FROM_WIN32(r); }

// ---------- used by the app: add the camera for this session, remove it on exit ----------
// Returns an opaque handle (the IMFVirtualCamera) or an HRESULT; the camera exists while the handle lives.
extern "C" __declspec(dllexport) HRESULT __stdcall HrcCreateCamera(void** handle) {
    if (!handle) return E_POINTER;
    *handle = nullptr;
    IMFVirtualCamera* cam = nullptr;
    // Looked up at run time: mfsensorgroup.dll has MFCreateVirtualCamera from Windows 11 (build 22000) on.
    using CreateFn = HRESULT(WINAPI*)(int, int, int, LPCWSTR, LPCWSTR, const GUID*, ULONG, IMFVirtualCamera**);
    HMODULE sg = LoadLibraryExW(L"mfsensorgroup.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
    auto create = sg ? reinterpret_cast<CreateFn>(GetProcAddress(sg, "MFCreateVirtualCamera")) : nullptr;
    if (!create) return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
    HRESULT hr = create(MFVirtualCameraType_SoftwareCameraSource, MFVirtualCameraLifetime_Session, MFVirtualCameraAccess_CurrentUser,
                                       HRC_FRIENDLY_NAME, HRC_CLSID_STRING, nullptr, 0, &cam);
    if (FAILED(hr)) return hr;
    hr = cam->Start(nullptr);
    if (FAILED(hr)) { cam->Shutdown(); cam->Release(); return hr; }
    *handle = cam;
    return S_OK;
}
extern "C" __declspec(dllexport) HRESULT __stdcall HrcRemoveCamera(void* handle) {
    auto* cam = static_cast<IMFVirtualCamera*>(handle);
    if (!cam) return S_OK;
    cam->Stop(); cam->Remove(); cam->Shutdown(); cam->Release();
    return S_OK;
}
