/* WallRdp.exe - one view-only RDP session for the Hipersign Wall Engine.
 * Built on FreeRDP 3 (Apache License 2.0). The engine starts it with:
 *   WallRdp.exe --host H --port P --user [DOMAIN\]USER --width W --height H --shm NAME
 * and writes the password, followed by a newline, to its standard input.
 * The remote screen is copied into the shared memory section NAME (see ../src/rdp_shm.h).
 */
#include <winsock2.h>
#include <freerdp/freerdp.h>
#include <freerdp/gdi/gdi.h>
#include <freerdp/settings.h>
#include <freerdp/update.h>
#include <winpr/synch.h>
#include <windows.h>
#include <stdio.h>
#include <string.h>
#include <stdlib.h>
#include "../src/rdp_shm.h"

static RdpShmHeader* g_hdr;
static uint8_t* g_px;
static ULONGLONG g_lastCopy;

static void set_state(const char* st, const char* detail) {
    if (!g_hdr) return;
    strncpy(g_hdr->state, st, sizeof g_hdr->state - 1);
    strncpy(g_hdr->detail, detail ? detail : "", sizeof g_hdr->detail - 1);
    g_hdr->detail[sizeof g_hdr->detail - 1] = 0;
}

static void copy_frame(rdpContext* ctx) {
    rdpGdi* gdi = ctx->gdi;
    if (!gdi || !gdi->primary_buffer || !g_hdr) return;
    UINT32 w = gdi->width, h = gdi->height;
    if (w > RDP_MAX_W || h > RDP_MAX_H) return;
    g_hdr->seq++;  /* odd: writing */
    MemoryBarrier();
    for (UINT32 y = 0; y < h; y++) memcpy(g_px + (size_t)y * w * 4, gdi->primary_buffer + (size_t)y * gdi->stride, (size_t)w * 4);
    g_hdr->w = w; g_hdr->h = h;
    MemoryBarrier();
    g_hdr->seq++;  /* even: complete */
}

static BOOL end_paint(rdpContext* ctx) {
    /* At most ~30 copies a second; the last one always lands via the main loop. */
    ULONGLONG now = GetTickCount64();
    if (now - g_lastCopy >= 33) { copy_frame(ctx); g_lastCopy = now; }
    return TRUE;
}

static BOOL post_connect(freerdp* inst) {
    if (!gdi_init(inst, PIXEL_FORMAT_BGRX32)) return FALSE;
    inst->context->update->EndPaint = end_paint;
    set_state("playing", "Connected");
    return TRUE;
}

static BOOL pre_connect(freerdp* inst) { (void)inst; return TRUE; }

static DWORD accept_cert(freerdp* inst, const char* host, UINT16 port, const char* cn, const char* subject,
                         const char* issuer, const char* fingerprint, DWORD flags) {
    (void)inst; (void)host; (void)port; (void)cn; (void)subject; (void)issuer; (void)fingerprint; (void)flags;
    return 2; /* accept for this session only; walls usually connect to internal PCs with self-signed certificates */
}
static DWORD accept_changed_cert(freerdp* inst, const char* host, UINT16 port, const char* cn, const char* subject,
                                 const char* issuer, const char* fingerprint, const char* old_subject,
                                 const char* old_issuer, const char* old_fingerprint, DWORD flags) {
    (void)old_subject; (void)old_issuer; (void)old_fingerprint;
    return accept_cert(inst, host, port, cn, subject, issuer, fingerprint, flags);
}

static const char* arg(int argc, char** argv, const char* name, const char* def) {
    for (int i = 1; i + 1 < argc; i++) if (strcmp(argv[i], name) == 0) return argv[i + 1];
    return def;
}

int main(int argc, char** argv) {
    const char* host = arg(argc, argv, "--host", NULL);
    const char* shm = arg(argc, argv, "--shm", NULL);
    int port = atoi(arg(argc, argv, "--port", "3389"));
    int width = atoi(arg(argc, argv, "--width", "1920")), height = atoi(arg(argc, argv, "--height", "1080"));
    const char* user = arg(argc, argv, "--user", "");
    if (!host || !shm) { fprintf(stderr, "usage: WallRdp --host H --shm NAME [--port P --user U --width W --height H]\n"); return 64; }

    HANDLE map = OpenFileMappingA(FILE_MAP_ALL_ACCESS, FALSE, shm);
    uint8_t* base = map ? (uint8_t*)MapViewOfFile(map, FILE_MAP_ALL_ACCESS, 0, 0, RDP_SHM_SIZE) : NULL;
    if (!base) { fprintf(stderr, "cannot open shared memory\n"); return 65; }
    g_hdr = (RdpShmHeader*)base; g_px = base + RDP_SHM_PIXELS; g_hdr->magic = 0x50445248;

    char password[512] = {0};
    if (fgets(password, sizeof password, stdin)) password[strcspn(password, "\r\n")] = 0;

    char domain[256] = {0}, name[256] = {0};
    const char* bs = strchr(user, '\\');
    if (bs) { snprintf(domain, sizeof domain, "%.*s", (int)(bs - user), user); snprintf(name, sizeof name, "%s", bs + 1); }
    else snprintf(name, sizeof name, "%s", user);

    /* FreeRDP's own clients start Winsock before connecting; without it every name or address
     * lookup fails and FreeRDP reports "DNS host name was not found". */
    WSADATA wsa;
    if (WSAStartup(MAKEWORD(2, 2), &wsa) != 0) { fprintf(stderr, "WSAStartup failed\n"); return 67; }

    freerdp* inst = freerdp_new();
    if (!inst) return 66;
    inst->PreConnect = pre_connect;
    inst->PostConnect = post_connect;
    inst->VerifyCertificateEx = accept_cert;
    inst->VerifyChangedCertificateEx = accept_changed_cert;
    if (!freerdp_context_new(inst)) return 67;
    rdpSettings* s = inst->context->settings;
    freerdp_settings_set_string(s, FreeRDP_ServerHostname, host);
    freerdp_settings_set_uint32(s, FreeRDP_ServerPort, (UINT32)port);
    if (name[0]) freerdp_settings_set_string(s, FreeRDP_Username, name);
    if (domain[0]) freerdp_settings_set_string(s, FreeRDP_Domain, domain);
    if (password[0]) freerdp_settings_set_string(s, FreeRDP_Password, password);
    SecureZeroMemory(password, sizeof password);
    freerdp_settings_set_uint32(s, FreeRDP_DesktopWidth, (UINT32)width);
    freerdp_settings_set_uint32(s, FreeRDP_DesktopHeight, (UINT32)height);
    freerdp_settings_set_uint32(s, FreeRDP_ColorDepth, 32);
    freerdp_settings_set_bool(s, FreeRDP_SoftwareGdi, TRUE);
    freerdp_settings_set_bool(s, FreeRDP_IgnoreCertificate, TRUE);
    freerdp_settings_set_bool(s, FreeRDP_SupportGraphicsPipeline, FALSE);  /* no dynamic channels loaded */
    freerdp_settings_set_bool(s, FreeRDP_RemoteFxCodec, FALSE);
    freerdp_settings_set_bool(s, FreeRDP_AudioPlayback, FALSE);
    freerdp_settings_set_bool(s, FreeRDP_AutoReconnectionEnabled, TRUE);

    set_state("connecting", "Connecting");
    if (!freerdp_connect(inst)) {
        UINT32 err = freerdp_get_last_error(inst->context);
        const char* msg = freerdp_get_last_error_string(err);
        char detail[224];
        snprintf(detail, sizeof detail, "RDP connection failed: %s", msg ? msg : "unknown error");
        set_state("error", detail);
        freerdp_context_free(inst); freerdp_free(inst);
        return 2;
    }
    while (!freerdp_shall_disconnect_context(inst->context)) {
        HANDLE handles[64];
        DWORD n = freerdp_get_event_handles(inst->context, handles, 64);
        if (n == 0) break;
        WaitForMultipleObjects(n, handles, FALSE, 100);
        if (!freerdp_check_event_handles(inst->context)) break;
        if (GetTickCount64() - g_lastCopy >= 100) { copy_frame(inst->context); g_lastCopy = GetTickCount64(); }
    }
    set_state("connecting", "RDP session ended");
    freerdp_disconnect(inst);
    gdi_free(inst);
    freerdp_context_free(inst);
    freerdp_free(inst);
    return 0;
}
