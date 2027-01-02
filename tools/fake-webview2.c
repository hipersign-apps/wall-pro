// A stand-in for WebView2Loader.dll (Wine has no WebView2): every page "loads" at once and sends one Full HD picture.
// It keeps and gives back references to the engine's callbacks exactly as COM asks, and counts what is still held in
// C:\fake-webview2.txt ("pages opened, pages closed"). Used by tools/engine-web-memory-test.py.
//   x86_64-w64-mingw32-gcc -shared -o WebView2Loader.dll tools/fake-webview2.c -lole32 -static (add -I with an EventToken.h if only eventtoken.h is there)
#define CINTERFACE
#define COBJMACROS
#include <windows.h>
#include <objbase.h>
#include <stdio.h>
#include <stdlib.h>
#include "../engine/third_party/webview2/WebView2.h"

static HRESULT STDMETHODCALLTYPE none(void) { return E_NOTIMPL; }
static ULONG opened, closed; static WCHAR *frame;
static void note(void) { FILE *f = fopen("C:\\fake-webview2.txt", "w"); if (f) { fprintf(f, "%lu %lu\n", opened, closed); fclose(f); } }
#define FILL(v) do { void **p = (void **)&(v); for (size_t i = 0; i < sizeof(v) / sizeof(void *); ++i) p[i] = (void *)none; } while (0)

typedef struct Page { const void *wvVt; const void *ctlVt; const void *rcvVt; const void *setVt; LONG ref; IUnknown *held[32]; int n; BOOL open;
    ICoreWebView2DevToolsProtocolEventReceivedEventHandler *onFrame; } Page;
typedef struct { const void *vt; } Args;
static ICoreWebView2Vtbl wvV; static ICoreWebView2ControllerVtbl ctlV; static ICoreWebView2DevToolsProtocolEventReceiverVtbl rcvV;
static ICoreWebView2SettingsVtbl setV; static ICoreWebView2DevToolsProtocolEventReceivedEventArgsVtbl argV; static ICoreWebView2EnvironmentVtbl envV;

static ULONG unref(Page *p) { LONG r = InterlockedDecrement(&p->ref); if (!r) free(p); return r; }
static void hold(Page *p, void *h) { if (h && p->n < 32) { IUnknown_AddRef((IUnknown *)h); p->held[p->n++] = h; } }
#define PAGE(field, self) ((Page *)((char *)(self) - offsetof(Page, field)))
#define REFS(name, field) \
    static ULONG STDMETHODCALLTYPE name##Add(void *s) { return InterlockedIncrement(&PAGE(field, s)->ref); } \
    static ULONG STDMETHODCALLTYPE name##Rel(void *s) { return unref(PAGE(field, s)); }
REFS(wv, wvVt) REFS(ctl, ctlVt) REFS(rcv, rcvVt) REFS(set, setVt)
static HRESULT STDMETHODCALLTYPE noQi(void *s, REFIID i, void **o) { (void)s; (void)i; *o = NULL; return E_NOINTERFACE; }
static HRESULT STDMETHODCALLTYPE addAny(void *s, void *h, EventRegistrationToken *t) { (void)t; hold(PAGE(wvVt, s), h); return S_OK; }
static HRESULT STDMETHODCALLTYPE getSettings(void *s, void **o) { Page *p = PAGE(wvVt, s); InterlockedIncrement(&p->ref); *o = &p->setVt; return S_OK; }
static HRESULT STDMETHODCALLTYPE getReceiver(void *s, LPCWSTR n, void **o) { (void)n; Page *p = PAGE(wvVt, s); InterlockedIncrement(&p->ref); *o = &p->rcvVt; return S_OK; }
static HRESULT STDMETHODCALLTYPE addFrame(void *s, void *h, EventRegistrationToken *t) { (void)t; Page *p = PAGE(rcvVt, s); hold(p, h); p->onFrame = h; return S_OK; }
static HRESULT STDMETHODCALLTYPE argJson(void *s, LPWSTR *o) { (void)s; size_t n = (wcslen(frame) + 1) * 2; *o = CoTaskMemAlloc(n); memcpy(*o, frame, n); return S_OK; }
static ULONG STDMETHODCALLTYPE one(void *s) { (void)s; return 1; }
static HRESULT STDMETHODCALLTYPE call(void *s, LPCWSTR m, LPCWSTR a, ICoreWebView2CallDevToolsProtocolMethodCompletedHandler *h) {
    (void)a; Page *p = PAGE(wvVt, s);
    if (!wcscmp(m, L"Page.startScreencast") && p->onFrame && frame) { Args x = { &argV }; p->onFrame->lpVtbl->Invoke(p->onFrame, (void *)&p->wvVt, (void *)&x); }
    if (h) { IUnknown_AddRef((IUnknown *)h); h->lpVtbl->Invoke(h, S_OK, L"{}"); IUnknown_Release((IUnknown *)h); }
    return S_OK;
}
static HRESULT STDMETHODCALLTYPE ok2(void *s, void *a) { (void)s; (void)a; return S_OK; }
static HRESULT STDMETHODCALLTYPE getWv(void *s, void **o) { Page *p = PAGE(ctlVt, s); InterlockedIncrement(&p->ref); *o = &p->wvVt; return S_OK; }
static HRESULT STDMETHODCALLTYPE closePage(void *s) {
    Page *p = PAGE(ctlVt, s); if (!p->open) return S_OK;
    p->open = FALSE; p->onFrame = NULL; for (int i = 0; i < p->n; ++i) IUnknown_Release(p->held[i]);
    p->n = 0; ++closed; note(); return S_OK;
}
static HRESULT STDMETHODCALLTYPE createCtl(void *s, HWND w, ICoreWebView2CreateCoreWebView2ControllerCompletedHandler *h) {
    (void)s; (void)w; Page *p = calloc(1, sizeof *p);
    p->wvVt = &wvV; p->ctlVt = &ctlV; p->rcvVt = &rcvV; p->setVt = &setV; p->ref = 1; p->open = TRUE; ++opened; note();
    IUnknown_AddRef((IUnknown *)h); h->lpVtbl->Invoke(h, S_OK, (void *)&p->ctlVt); IUnknown_Release((IUnknown *)h);
    unref(p); return S_OK;
}
static struct { const void *vt; } env = { &envV };
HRESULT STDMETHODCALLTYPE CreateCoreWebView2EnvironmentWithOptions(PCWSTR a, PCWSTR b, ICoreWebView2EnvironmentOptions *o, ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler *h) {
    (void)a; (void)b; (void)o;
    FILL(wvV); FILL(ctlV); FILL(rcvV); FILL(setV); FILL(argV); FILL(envV);
    wvV.QueryInterface = (void *)noQi; wvV.AddRef = (void *)wvAdd; wvV.Release = (void *)wvRel; wvV.get_Settings = (void *)getSettings;
    wvV.add_ContainsFullScreenElementChanged = (void *)addAny; wvV.add_NavigationCompleted = (void *)addAny;
    wvV.GetDevToolsProtocolEventReceiver = (void *)getReceiver; wvV.CallDevToolsProtocolMethod = (void *)call; wvV.Navigate = (void *)ok2;
    ctlV.QueryInterface = (void *)noQi; ctlV.AddRef = (void *)ctlAdd; ctlV.Release = (void *)ctlRel; ctlV.get_CoreWebView2 = (void *)getWv; ctlV.Close = (void *)closePage;
    rcvV.AddRef = (void *)rcvAdd; rcvV.Release = (void *)rcvRel; rcvV.add_DevToolsProtocolEventReceived = (void *)addFrame;
    setV.AddRef = (void *)setAdd; setV.Release = (void *)setRel; argV.get_ParameterObjectAsJson = (void *)argJson;
    envV.AddRef = (void *)one; envV.Release = (void *)one; envV.CreateCoreWebView2Controller = (void *)createCtl;
    FILE *f = fopen("C:\\fake-webview2-frame.txt", "rb");   // the base64 JPEG, written by the test
    if (f) { fseek(f, 0, SEEK_END); long n = ftell(f); rewind(f); char *b64 = malloc(n + 1); n = (long)fread(b64, 1, n, f); b64[n] = 0; fclose(f);
        const WCHAR *head = L"{\"data\":\"", *tail = L"\",\"metadata\":{},\"sessionId\":1}";
        WCHAR *w = frame = malloc((n + 80) * 2); wcscpy(w, head); w += wcslen(head); for (long i = 0; i < n; ++i) *w++ = (WCHAR)b64[i]; wcscpy(w, tail); free(b64); }
    IUnknown_AddRef((IUnknown *)h); h->lpVtbl->Invoke(h, S_OK, (void *)&env); IUnknown_Release((IUnknown *)h);
    return S_OK;
}
