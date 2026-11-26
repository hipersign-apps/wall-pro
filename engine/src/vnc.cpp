// View-only VNC client (RFB 3.3 / 3.7 / 3.8), written from the public protocol (RFC 6143).
// Encodings: Raw, CopyRect, Hextile, DesktopSize. Security: None and VNC password (DES via Windows CNG).
// No third-party code, so nothing GPL ends up in the engine.
#include "engine.h"
#include <bcrypt.h>
#include <chrono>

void FrameStore::put(const uint8_t* bgra, int w, int h, int stride) {
    std::lock_guard<std::mutex> g(mu_);
    f_.pixels.resize(size_t(w) * h * 4);
    for (int y = 0; y < h; ++y) memcpy(&f_.pixels[size_t(y) * w * 4], bgra + size_t(y) * stride, size_t(w) * 4);
    f_.w = w; f_.h = h; ++f_.seq;
}
bool FrameStore::get(Frame& out, uint64_t haveSeq) {
    std::lock_guard<std::mutex> g(mu_);
    if (f_.seq == haveSeq || f_.w == 0) return false;
    out.pixels = f_.pixels; out.w = f_.w; out.h = f_.h; out.seq = f_.seq;
    return true;
}
void FrameStore::set(const std::string& s, const std::string& d) { std::lock_guard<std::mutex> g(mu_); state_ = s; detail_ = d; }

namespace {

struct RfbError : std::runtime_error { using std::runtime_error::runtime_error; };

class VncSource : public LiveSource {
public:
    explicit VncSource(SourceDef d) : def_(std::move(d)) { th_ = std::thread([this] { run(); }); }
    ~VncSource() override {
        stop_ = true;
        SOCKET s = sock_.exchange(INVALID_SOCKET);
        if (s != INVALID_SOCKET) { shutdown(s, SD_BOTH); closesocket(s); }
        if (th_.joinable()) th_.join();
    }
    bool latest(Frame& out, uint64_t have) override { return fs_.get(out, have); }
    std::string state() const override { return fs_.state(); }
    std::string detail() const override { return fs_.detail(); }
    bool controllable() const override { return true; }

    // Mouse and keyboard to the VNC server. Runs on the render thread; writes are serialised with the session's own.
    void input(const json& ev) override {
        if (!ready_ || w_ <= 0 || h_ <= 0) return;
        const std::string k = ev.value("k", "");
        auto pos = [&](uint16_t& x, uint16_t& y) {
            x = uint16_t(std::max(0.0, std::min(1.0, ev.value("x", 0.0))) * (w_ - 1));
            y = uint16_t(std::max(0.0, std::min(1.0, ev.value("y", 0.0))) * (h_ - 1));
        };
        try {
            if (k == "move" || k == "down" || k == "up") {
                static const uint8_t bit[3] = {1, 2, 4};  // left, middle, right
                int b = std::max(0, std::min(2, ev.value("b", 0)));
                if (k == "down") mask_ |= bit[b]; else if (k == "up") mask_ &= uint8_t(~bit[b]);
                uint16_t x, y; pos(x, y); pointer(mask_, x, y);
            } else if (k == "wheel") {
                uint16_t x, y; pos(x, y);
                uint8_t wb = ev.value("dy", 0.0) < 0 ? 8 : 16;  // up : down
                int steps = std::max(1, std::min(10, int(std::abs(ev.value("dy", 0.0)) / 100)));
                for (int i = 0; i < steps; ++i) { pointer(uint8_t(mask_ | wb), x, y); pointer(mask_, x, y); }
            } else if (k == "key") {
                uint32_t ks = kvmKeysym(ev.value("code", ""), ev.value("key", ""));
                if (!ks) return;
                uint8_t m[8] = {4, uint8_t(ev.value("down", true) ? 1 : 0), 0, 0, uint8_t(ks >> 24), uint8_t(ks >> 16), uint8_t(ks >> 8), uint8_t(ks)};
                std::lock_guard<std::mutex> g(wmu_); writeAll(m, sizeof m);
            }
        } catch (...) {}  // the session thread notices a broken connection and reconnects
    }

private:
    void pointer(uint8_t mask, uint16_t x, uint16_t y) {
        uint8_t m[6] = {5, mask, uint8_t(x >> 8), uint8_t(x), uint8_t(y >> 8), uint8_t(y)};
        std::lock_guard<std::mutex> g(wmu_); writeAll(m, sizeof m);
    }
    // ---------- socket helpers ----------
    void readExact(void* buf, size_t n) {
        auto* p = static_cast<char*>(buf);
        while (n > 0) {
            if (stop_) throw RfbError("stopped");
            SOCKET s = sock_;
            fd_set rd; FD_ZERO(&rd); FD_SET(s, &rd);
            timeval tv{0, 200000};
            int r = select(0, &rd, nullptr, nullptr, &tv);
            if (r == 0) continue;
            if (r < 0) throw RfbError("connection lost");
            int got = recv(s, p, int(std::min<size_t>(n, 1 << 20)), 0);
            if (got <= 0) throw RfbError("connection closed by the VNC server");
            p += got; n -= size_t(got);
        }
    }
    uint8_t u8() { uint8_t v; readExact(&v, 1); return v; }
    uint16_t u16() { uint8_t b[2]; readExact(b, 2); return uint16_t(b[0] << 8 | b[1]); }
    uint32_t u32() { uint8_t b[4]; readExact(b, 4); return uint32_t(b[0]) << 24 | uint32_t(b[1]) << 16 | uint32_t(b[2]) << 8 | b[3]; }
    void skip(size_t n) { char tmp[4096]; while (n) { size_t k = std::min(n, sizeof tmp); readExact(tmp, k); n -= k; } }
    void writeAll(const void* buf, size_t n) {
        const char* p = static_cast<const char*>(buf);
        while (n > 0) { int s = send(sock_, p, int(n), 0); if (s <= 0) throw RfbError("send failed"); p += s; n -= size_t(s); }
    }
    std::string reason() { uint32_t n = u32(); if (n > 4096) throw RfbError("bad reason"); std::string s(n, '\0'); readExact(&s[0], n); return s; }

    void connectTo() {
        std::string host = def_.uri; std::string port = "5900";
        auto c = host.rfind(':');
        if (c != std::string::npos && host.find(']') == std::string::npos) {
            int p = atoi(host.c_str() + c + 1); host = host.substr(0, c);
            port = std::to_string(p > 0 && p < 100 ? 5900 + p : p);  // "host:1" means display 1
        }
        addrinfo hints{}, *res = nullptr; hints.ai_socktype = SOCK_STREAM;
        if (getaddrinfo(host.c_str(), port.c_str(), &hints, &res) != 0 || !res) throw RfbError("cannot resolve " + host);
        SOCKET s = INVALID_SOCKET;
        for (addrinfo* a = res; a && s == INVALID_SOCKET; a = a->ai_next) {
            s = socket(a->ai_family, a->ai_socktype, a->ai_protocol);
            if (s == INVALID_SOCKET) continue;
            u_long nb = 1; ioctlsocket(s, FIONBIO, &nb);
            connect(s, a->ai_addr, int(a->ai_addrlen));
            fd_set wr; FD_ZERO(&wr); FD_SET(s, &wr); timeval tv{8, 0};
            if (select(0, nullptr, &wr, nullptr, &tv) != 1) { closesocket(s); s = INVALID_SOCKET; continue; }
            int err = 0; int len = sizeof err; getsockopt(s, SOL_SOCKET, SO_ERROR, reinterpret_cast<char*>(&err), &len);
            if (err) { closesocket(s); s = INVALID_SOCKET; continue; }
            nb = 0; ioctlsocket(s, FIONBIO, &nb);
        }
        freeaddrinfo(res);
        if (s == INVALID_SOCKET) throw RfbError("cannot connect to " + host + ":" + port);
        BOOL on = TRUE; setsockopt(s, SOL_SOCKET, SO_KEEPALIVE, reinterpret_cast<const char*>(&on), sizeof on);
        setsockopt(s, IPPROTO_TCP, TCP_NODELAY, reinterpret_cast<const char*>(&on), sizeof on);
        int big = 4 << 20; setsockopt(s, SOL_SOCKET, SO_RCVBUF, reinterpret_cast<const char*>(&big), sizeof big);
        sock_ = s;
    }

    // VNC password authentication: DES-encrypt the 16-byte challenge with the password (bits mirrored).
    static bool vncDes(const std::string& password, uint8_t challenge[16]) {
        uint8_t key[8] = {0};
        for (size_t i = 0; i < 8 && i < password.size(); ++i) {
            uint8_t c = uint8_t(password[i]), r = 0;
            for (int b = 0; b < 8; ++b) if (c & (1 << b)) r |= uint8_t(1 << (7 - b));
            key[i] = r;
        }
        BCRYPT_ALG_HANDLE alg = nullptr; BCRYPT_KEY_HANDLE k = nullptr; bool ok = false;
        if (BCryptOpenAlgorithmProvider(&alg, BCRYPT_DES_ALGORITHM, nullptr, 0) == 0 &&
            BCryptSetProperty(alg, BCRYPT_CHAINING_MODE, (PUCHAR)BCRYPT_CHAIN_MODE_ECB, sizeof(BCRYPT_CHAIN_MODE_ECB), 0) == 0 &&
            BCryptGenerateSymmetricKey(alg, &k, nullptr, 0, key, 8, 0) == 0) {
            ULONG out = 0; uint8_t res[16];
            ok = BCryptEncrypt(k, challenge, 16, nullptr, nullptr, 0, res, 16, &out, 0) == 0 && out == 16;
            if (ok) memcpy(challenge, res, 16);
        }
        if (k) BCryptDestroyKey(k);
        if (alg) BCryptCloseAlgorithmProvider(alg, 0);
        return ok;
    }

    void handshake() {
        char ver[13] = {0}; readExact(ver, 12);
        if (strncmp(ver, "RFB ", 4) != 0) throw RfbError("not a VNC server");
        int major = atoi(ver + 4), minor = atoi(ver + 8);
        int v = (major == 3 && minor >= 8) || major > 3 ? 8 : (major == 3 && minor == 7) ? 7 : 3;
        std::string mine = v == 8 ? "RFB 003.008\n" : v == 7 ? "RFB 003.007\n" : "RFB 003.003\n";
        writeAll(mine.data(), 12);
        uint32_t sec = 0;
        if (v >= 7) {
            uint8_t n = u8();
            if (n == 0) throw RfbError("VNC server refused: " + reason());
            std::vector<uint8_t> types(n); readExact(types.data(), n);
            bool hasNone = false, hasVnc = false;
            for (uint8_t t : types) { hasNone |= t == 1; hasVnc |= t == 2; }
            if (hasVnc && (!def_.secret.empty() || !hasNone)) sec = 2; else if (hasNone) sec = 1;
            else throw RfbError("the VNC server needs a sign-in method Wall Pro does not support yet; set it to \"VNC password\"");
            uint8_t s8 = uint8_t(sec); writeAll(&s8, 1);
        } else {
            sec = u32();
            if (sec == 0) throw RfbError("VNC server refused: " + reason());
            if (sec != 1 && sec != 2) throw RfbError("unsupported VNC security type");
        }
        if (sec == 2) {
            uint8_t ch[16]; readExact(ch, 16);
            if (!vncDes(def_.secret, ch)) throw RfbError("could not encrypt the VNC password");
            writeAll(ch, 16);
        }
        if (sec == 2 || v == 8) {
            uint32_t r = u32();
            if (r != 0) throw RfbError(v == 8 ? "VNC sign-in failed: " + reason() : "VNC sign-in failed (wrong password?)");
        }
        uint8_t shared = 1; writeAll(&shared, 1);
        w_ = u16(); h_ = u16(); skip(16);
        uint32_t nl = u32(); name_.resize(std::min<uint32_t>(nl, 256)); readExact(&name_[0], name_.size()); skip(nl - name_.size());
        fb_.assign(size_t(w_) * h_ * 4, 0);
        // 32-bit true colour, little endian, xRGB -> bytes B,G,R,x in memory = BGRA for Direct2D.
        uint8_t pf[20] = {0, 0, 0, 0, 32, 24, 0, 1, 0, 255, 0, 255, 0, 255, 16, 8, 0, 0, 0, 0};
        writeAll(pf, 20);
        const int32_t enc[] = {5 /*Hextile*/, 1 /*CopyRect*/, 0 /*Raw*/, -223 /*DesktopSize*/};
        uint8_t se[4 + 4 * 4] = {2, 0, 0, 4};
        for (int i = 0; i < 4; ++i) { uint32_t e = uint32_t(enc[i]); se[4 + i * 4] = uint8_t(e >> 24); se[5 + i * 4] = uint8_t(e >> 16); se[6 + i * 4] = uint8_t(e >> 8); se[7 + i * 4] = uint8_t(e); }
        writeAll(se, sizeof se);
        request(false);
    }

    void request(bool incremental) {
        uint8_t m[10] = {3, uint8_t(incremental ? 1 : 0), 0, 0, 0, 0, uint8_t(w_ >> 8), uint8_t(w_), uint8_t(h_ >> 8), uint8_t(h_)};
        std::lock_guard<std::mutex> g(wmu_); writeAll(m, 10);
    }

    void fill(int x, int y, int w, int h, uint32_t px) {
        if (x < 0 || y < 0 || x + w > w_ || y + h > h_) throw RfbError("rectangle outside the screen");
        for (int r = 0; r < h; ++r) { auto* p = reinterpret_cast<uint32_t*>(&fb_[(size_t(y + r) * w_ + x) * 4]); for (int c = 0; c < w; ++c) p[c] = px; }
    }
    uint32_t pixel() { uint32_t p; readExact(&p, 4); return p | 0xFF000000u; }

    void hextile(int rx, int ry, int rw, int rh) {
        uint32_t bg = 0xFF000000u, fg = 0xFFFFFFFFu;
        std::vector<uint8_t> raw;
        for (int ty = ry; ty < ry + rh; ty += 16)
            for (int tx = rx; tx < rx + rw; tx += 16) {
                int tw = std::min(16, rx + rw - tx), th = std::min(16, ry + rh - ty);
                uint8_t sub = u8();
                if (sub & 1) {  // raw tile
                    raw.resize(size_t(tw) * th * 4); readExact(raw.data(), raw.size());
                    for (int r = 0; r < th; ++r) memcpy(&fb_[(size_t(ty + r) * w_ + tx) * 4], &raw[size_t(r) * tw * 4], size_t(tw) * 4);
                    continue;
                }
                if (sub & 2) bg = pixel();
                fill(tx, ty, tw, th, bg);
                if (sub & 4) fg = pixel();
                if (sub & 8) {
                    int n = u8();
                    for (int i = 0; i < n; ++i) {
                        uint32_t c = (sub & 16) ? pixel() : fg;
                        uint8_t xy = u8(), wh = u8();
                        int sx = xy >> 4, sy = xy & 15, sw = (wh >> 4) + 1, sh = (wh & 15) + 1;
                        if (sx + sw > tw || sy + sh > th) throw RfbError("bad hextile");
                        fill(tx + sx, ty + sy, sw, sh, c);
                    }
                }
            }
    }

    void update() {
        skip(1);
        int n = u16();
        for (int i = 0; i < n; ++i) {
            int x = u16(), y = u16(), w = u16(), h = u16();
            int32_t enc = int32_t(u32());
            if (enc == -223) {  // desktop resized
                w_ = w; h_ = h; fb_.assign(size_t(w_) * h_ * 4, 0);
                continue;
            }
            if (x + w > w_ || y + h > h_) throw RfbError("rectangle outside the screen");
            if (enc == 0) {
                for (int r = 0; r < h; ++r) readExact(&fb_[(size_t(y + r) * w_ + x) * 4], size_t(w) * 4);
                for (int r = 0; r < h; ++r) { auto* p = reinterpret_cast<uint32_t*>(&fb_[(size_t(y + r) * w_ + x) * 4]); for (int c = 0; c < w; ++c) p[c] |= 0xFF000000u; }
            } else if (enc == 1) {
                int sx = u16(), sy = u16();
                if (sx + w > w_ || sy + h > h_) throw RfbError("bad copy rectangle");
                std::vector<uint8_t> tmp(size_t(w) * h * 4);
                for (int r = 0; r < h; ++r) memcpy(&tmp[size_t(r) * w * 4], &fb_[(size_t(sy + r) * w_ + sx) * 4], size_t(w) * 4);
                for (int r = 0; r < h; ++r) memcpy(&fb_[(size_t(y + r) * w_ + x) * 4], &tmp[size_t(r) * w * 4], size_t(w) * 4);
            } else if (enc == 5) {
                hextile(x, y, w, h);
            } else {
                throw RfbError("VNC server used an unsupported encoding " + std::to_string(enc));
            }
        }
    }

    void session() {
        connectTo();
        fs_.set("connecting", "Signing in");
        handshake();
        ready_ = true;
        fs_.set("connecting", "Connected to " + name_);
        auto lastPub = std::chrono::steady_clock::now() - std::chrono::seconds(1);
        bool dirty = false;
        while (!stop_) {
            uint8_t type = u8();
            switch (type) {
            case 0: update(); dirty = true; request(true); break;
            case 1: { skip(1); u16(); int n = u16(); skip(size_t(n) * 6); break; }
            case 2: break;
            case 3: { skip(3); uint32_t n = u32(); skip(n); break; }
            default: throw RfbError("unexpected message from the VNC server");
            }
            auto now = std::chrono::steady_clock::now();
            if (dirty && now - lastPub > std::chrono::milliseconds(33)) {  // at most ~30 pictures a second
                fs_.put(fb_.data(), w_, h_, w_ * 4);
                fs_.set("playing", name_ + " \xC2\xB7 " + std::to_string(w_) + "\xC3\x97" + std::to_string(h_));
                lastPub = now; dirty = false;
            }
        }
    }

    void run() {
        while (!stop_) {
            try { ready_ = false; session(); }
            catch (const std::exception& e) {
                if (stop_) break;
                fs_.set("connecting", e.what());
                logLine(def_.name + " (VNC): " + e.what());
            }
            SOCKET s = sock_.exchange(INVALID_SOCKET);
            if (s != INVALID_SOCKET) closesocket(s);
            for (int i = 0; i < def_.reconnectSec * 10 && !stop_; ++i) std::this_thread::sleep_for(std::chrono::milliseconds(100));
        }
    }

    SourceDef def_;
    std::thread th_;
    std::atomic<bool> stop_{false};
    std::atomic<SOCKET> sock_{INVALID_SOCKET};
    std::atomic<bool> ready_{false};
    std::mutex wmu_;
    uint8_t mask_ = 0;
    FrameStore fs_;
    std::vector<uint8_t> fb_;
    int w_ = 0, h_ = 0;
    std::string name_;
};

}  // namespace

std::unique_ptr<LiveSource> makeVncSource(const SourceDef& d) { return std::make_unique<VncSource>(d); }
