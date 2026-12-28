// Connection to the control server: one JSON message per line over 127.0.0.1:5251.
// If the server goes away the engine keeps showing the last scene and reconnects every second.
#include "engine.h"
#include <chrono>

Link::Link(std::string host, int port) : host_(std::move(host)), port_(port) {}

Link::~Link() {
    stop_ = true;
    { std::lock_guard<std::mutex> g(sendMu_); if (sock_ != INVALID_SOCKET) { shutdown(sock_, SD_BOTH); closesocket(sock_); sock_ = INVALID_SOCKET; } }
    if (th_.joinable()) th_.join();
}

void Link::start() { th_ = std::thread([this] { run(); }); }

void Link::send(const json& j) {
    std::string line = j.dump(-1, ' ', false, json::error_handler_t::replace) + "\n";
    std::lock_guard<std::mutex> g(sendMu_);
    if (sock_ == INVALID_SOCKET) return;
    const char* p = line.data(); int left = int(line.size());
    while (left > 0) {
        int n = ::send(sock_, p, left, 0);
        if (n <= 0) { closesocket(sock_); sock_ = INVALID_SOCKET; connected_ = false; return; }
        p += n; left -= n;
    }
}

std::vector<json> Link::drain() {
    std::lock_guard<std::mutex> g(mu_);
    std::vector<json> out; out.swap(inbox_);
    return out;
}

void Link::run() {
    while (!stop_) {
        addrinfo hints{}, *res = nullptr;
        hints.ai_family = AF_INET; hints.ai_socktype = SOCK_STREAM;
        SOCKET s = INVALID_SOCKET;
        if (getaddrinfo(host_.c_str(), std::to_string(port_).c_str(), &hints, &res) == 0 && res) {
            s = socket(res->ai_family, res->ai_socktype, res->ai_protocol);
            if (s != INVALID_SOCKET && connect(s, res->ai_addr, int(res->ai_addrlen)) != 0) { closesocket(s); s = INVALID_SOCKET; }
            freeaddrinfo(res);
        }
        if (s == INVALID_SOCKET) { std::this_thread::sleep_for(std::chrono::seconds(1)); continue; }
        BOOL nd = TRUE; setsockopt(s, IPPROTO_TCP, TCP_NODELAY, reinterpret_cast<const char*>(&nd), sizeof nd);
        { std::lock_guard<std::mutex> g(sendMu_); sock_ = s; }
        connected_ = true;
        if (onConnect) onConnect();
        std::string buf;
        char chunk[65536];
        while (!stop_) {
            int n = recv(s, chunk, sizeof chunk, 0);
            if (n <= 0) break;
            buf.append(chunk, size_t(n));
            size_t pos;
            while ((pos = buf.find('\n')) != std::string::npos) {
                std::string line = buf.substr(0, pos); buf.erase(0, pos + 1);
                if (line.empty()) continue;
                try { auto j = json::parse(line); std::lock_guard<std::mutex> g(mu_); inbox_.push_back(std::move(j)); }
                catch (...) { logLine("bad message from server"); }
            }
            if (buf.size() > (64u << 20)) buf.clear();
        }
        connected_ = false;
        { std::lock_guard<std::mutex> g(sendMu_); if (sock_ != INVALID_SOCKET) { closesocket(sock_); sock_ = INVALID_SOCKET; } }
        if (!stop_) std::this_thread::sleep_for(std::chrono::seconds(1));
    }
}

static double num(const json& j, const char* k, double d = 0) { auto it = j.find(k); return it != j.end() && it->is_number() ? it->get<double>() : d; }
static std::string str(const json& j, const char* k) { auto it = j.find(k); return it != j.end() && it->is_string() ? it->get<std::string>() : std::string(); }

static SourceDef parseSource(const json& sj, const std::string& audioOut);
SourceDef parseSourceDef(const json& sj, const std::string& audioOut) { return parseSource(sj, audioOut); }

static SourceDef parseSource(const json& sj, const std::string& audioOut) {
    SourceDef d;
    d.id = str(sj, "id"); d.type = str(sj, "type"); d.name = str(sj, "name");
    d.uri = str(sj, "uri"); d.backup = str(sj, "backup"); d.uriLow = str(sj, "uriLow");
    auto t = str(sj, "transport"); if (!t.empty()) d.transport = t;
    d.lowLatency = sj.value("lowLatency", true);
    d.loop = sj.value("loop", true);
    d.reconnectSec = std::max(1, int(num(sj, "reconnectSec", 5)));
    d.user = str(sj, "user"); d.secret = str(sj, "secret"); d.audioDevice = str(sj, "audioDevice");
    d.reload = std::max(0, int(num(sj, "reload", 0))); d.zoom = std::max(25, int(num(sj, "zoom", 100)));
    d.width = std::max(320, int(num(sj, "width", 1920))); d.height = std::max(180, int(num(sj, "height", 1080)));
    if (auto c = str(sj, "color"); !c.empty()) d.color = c;
    if (auto b = str(sj, "bg"); !b.empty()) d.bg = b;
    d.speed = std::max(10, int(num(sj, "speed", 160))); d.interval = std::max(1, int(num(sj, "interval", 10)));
    if (auto it = sj.find("items"); it != sj.end() && it->is_array())
        for (const json& c : *it) if (c.is_object() && str(c, "type") != "cycle") d.items.push_back(parseSource(c, audioOut));
    d.audioOut = audioOut;
    if (auto o = str(sj, "audioOut"); !o.empty()) d.audioOut = o;   // 1.2: this source's own speakers
    // Pages (web, wireless share, welcome, PDF) play through Windows' default output: the browser cannot be routed,
    // and a changed output must not restart them (that dropped a running wireless share).
    if (d.type == "web" || d.type == "document" || d.type == "share" || d.type == "welcome") d.audioOut.clear();
    d.audioDelay = std::max(0, std::min(5000, int(num(sj, "audioDelay", 0))));
    return d;
}

InkStroke parseStroke(const json& j) {
    InkStroke s;
    s.id = str(j, "id"); s.tool = str(j, "tool"); if (s.tool.empty()) s.tool = "pen";
    s.color = hexColor(str(j, "color").empty() ? std::string("#e5484d") : str(j, "color"));
    s.width = float(std::clamp(num(j, "width", 0.004), 0.0005, 0.2));
    s.text = widen(str(j, "text"));
    auto it = j.find("p");
    if (it != j.end() && it->is_array())
        for (size_t i = 0; i + 1 < it->size() && s.pts.size() < 20000; i += 2)
            if ((*it)[i].is_number() && (*it)[i + 1].is_number()) s.pts.push_back(D2D1::Point2F((*it)[i].get<float>(), (*it)[i + 1].get<float>()));
    return s;
}

Scene parseScene(const json& j) {
    Scene s;
    s.layout = str(j, "layout");
    if (auto m = str(j, "mode"); !m.empty()) s.mode = m;
    if (auto it = j.find("wall"); it != j.end() && it->is_object()) {
        const json& w = *it;
        s.name = str(w, "name"); s.bg = str(w, "bg"); if (s.bg.empty()) s.bg = "#000000";
        s.cols = std::max(1, int(num(w, "cols", 2))); s.rows = std::max(1, int(num(w, "rows", 2)));
        s.led = w.value("led", false);
        s.dw = std::max(s.led ? 32 : 320, int(num(w, "dw", 1920))); s.dh = std::max(s.led ? 32 : 180, int(num(w, "dh", 1080)));
        s.bezel = std::max(0, std::min(400, int(num(w, "bezel", 0))));
        if (s.led) {
            s.outW = std::max(s.dw, int(num(w, "outW", 1920))); s.outH = std::max(s.dh, int(num(w, "outH", 1080)));
            s.ledX = std::max(0, std::min(s.outW - s.dw, int(num(w, "ledX", 0)))); s.ledY = std::max(0, std::min(s.outH - s.dh, int(num(w, "ledY", 0))));
            s.bezel = 0;
        }
        s.cabW = std::max(0, std::min(2048, int(num(w, "cabW", 0)))); s.cabH = std::max(0, std::min(2048, int(num(w, "cabH", 0))));
    }
    s.background = str(j, "background");
    if (auto it = j.find("shrink"); it != j.end() && it->is_boolean()) s.shrink = it->get<bool>();   // 28 Dec 2026 (absent = on)
    if (auto it = j.find("lowBelow"); it != j.end() && it->is_number()) s.lowBelow = std::max(0, it->get<int>());
    s.transitionMs = std::max(0, std::min(3000, int(num(j, "transition", 0))));
    s.watermark = str(j, "watermark");
    if (auto mj = j.find("message"); mj != j.end() && mj->is_object()) {
        s.msgText = str(*mj, "text"); if (s.msgText.size() > 400) s.msgText.resize(400);
        if (auto v = str(*mj, "style"); v == "emergency" || v == "warning" || v == "info") s.msgStyle = v;
        if (auto v = str(*mj, "pos"); v == "top" || v == "middle" || v == "bottom" || v == "full") s.msgPos = v;
        s.msgBlink = mj->value("blink", false);
        s.msgSpan = mj->value("span", false);
    }
    if (s.watermark.size() > 120) s.watermark.resize(120);
    if (auto lb = j.find("labels"); lb != j.end() && lb->is_object()) {
        s.labelSize = std::max(0, std::min(200, int(num(*lb, "size", 0))));
        if (auto c = str(*lb, "color"); c.size() == 7 && c[0] == '#') s.labelColor = c;
        if (auto c = str(*lb, "bg"); c.size() == 7 && c[0] == '#') s.labelBg = c;
        s.labelBgAlpha = float(std::max(0.0, std::min(1.0, num(*lb, "bgOpacity", 66) / 100.0)));
    }
    {
    }
    if (auto a = j.find("audio"); a != j.end() && a->is_object()) {
        s.masterVolume = int(num(*a, "volume", 80)); s.masterMute = a->value("mute", false); s.audioOut = str(*a, "out");
    }
    if (auto it = j.find("watch"); it != j.end() && it->is_array())
        for (const json& w : *it) if (w.is_object()) s.watch.push_back(parseSource(w, s.audioOut));
    if (auto it = j.find("windows"); it != j.end() && it->is_array()) {
        for (const json& w : *it) {
            WinDef d;
            d.id = str(w, "id"); d.caption = str(w, "caption"); d.border = str(w, "border");
            d.x = num(w, "x"); d.y = num(w, "y"); d.w = num(w, "w"); d.h = num(w, "h"); d.z = int(num(w, "z"));
            if (auto c = w.find("crop"); c != w.end() && c->is_array() && c->size() == 4)
                for (int i = 0; i < 4; ++i) d.crop[i] = (*c)[i].is_number() ? (*c)[i].get<double>() : 0;
            d.audio = w.value("audio", false);
            d.vol = std::max(0, std::min(150, int(num(w, "vol", 100)))); d.audioPrio = std::max(0, std::min(9, int(num(w, "audioPrio", 0))));
            if (auto f = str(w, "fit"); f == "fit" || f == "fill") d.fit = f;
            d.opacity = float(std::max(0.05, std::min(1.0, num(w, "opacity", 100) / 100.0)));
            { int r = int(num(w, "rotate", 0)) % 360; d.rotate = r < 0 ? r + 360 : r; }   // any whole angle (10 Dec 2026)
            d.flipH = w.value("flipH", false); d.flipV = w.value("flipV", false);
            auto cl = [](double v, double lo, double hi) { return float(std::max(lo, std::min(hi, v))); };
            d.bright = cl(num(w, "bright", 0), -100, 100); d.contrast = cl(num(w, "contrast", 0), -100, 100);
            d.sat = cl(num(w, "sat", 0), -100, 100); d.hue = cl(num(w, "hue", 0), -180, 180); d.temp = cl(num(w, "temp", 0), -100, 100);
            d.gamma = cl(num(w, "gamma", 1), 0.2, 3); d.sharp = cl(num(w, "sharp", 0), 0, 100);
            if (auto k = str(w, "key"); k.size() == 7 && k[0] == '#') {
                unsigned v = unsigned(strtoul(k.c_str() + 1, nullptr, 16));
                d.key = true; d.keyR = ((v >> 16) & 255) / 255.f; d.keyG = ((v >> 8) & 255) / 255.f; d.keyB = (v & 255) / 255.f;
                d.keyTol = cl(num(w, "keyTol", 20), 0, 100);
            }
            if (auto p = str(w, "labelPos"); p == "tc" || p == "tr" || p == "bl" || p == "bc" || p == "br") d.labelPos = p;
            d.borderW = std::max(0, std::min(60, int(num(w, "borderW", 0))));
            d.blink = w.value("blink", false);
            if (auto sj = w.find("src"); sj != w.end() && sj->is_object()) d.src = parseSource(*sj, s.audioOut);
            if (d.w > 0 && d.h > 0) s.windows.push_back(std::move(d));
        }
        std::stable_sort(s.windows.begin(), s.windows.end(), [](const WinDef& a, const WinDef& b) { return a.z < b.z; });
    }
    s.wallId = str(j, "wallId");
    if (auto r = j.find("region"); r != j.end() && r->is_object()) {
        s.region.left = LONG(num(*r, "x")); s.region.top = LONG(num(*r, "y"));
        s.region.right = s.region.left + LONG(num(*r, "w")); s.region.bottom = s.region.top + LONG(num(*r, "h"));
    }
    if (auto ws = j.find("walls"); ws != j.end() && ws->is_array())
        for (const json& w : *ws) if (w.is_object() && s.walls.size() < 16) {
            json sub = w; sub["audio"] = j.value("audio", json::object());   // one sound output for the whole engine
            Scene x = parseScene(sub);
            x.walls.clear();
            x.virt = w.value("virtual", false);   // 1.5: a wall made only of display nodes
            if (x.hasRegion() || x.virt) s.walls.push_back(std::move(x));
        }
    return s;
}
