// RDP sources. Each connection runs in its own helper process, WallRdp.exe (built on FreeRDP, Apache 2.0),
// which writes the remote screen into shared memory. A crash or hang in an RDP session can therefore never
// take the wall down; the helper is restarted after the reconnect delay.
#include "engine.h"
#include "rdp_shm.h"
#include <chrono>

namespace {

std::wstring helperPath() {
    wchar_t p[MAX_PATH]; GetModuleFileNameW(nullptr, p, MAX_PATH);
    std::wstring d(p); return d.substr(0, d.find_last_of(L'\\')) + L"\\WallRdp.exe";
}

std::wstring quoteArg(const std::wstring& s) {
    std::wstring o = L"\"";
    for (wchar_t c : s) { if (c == L'"') o += L'\\'; o += c; }
    return o + L"\"";
}

class RdpSource : public LiveSource {
public:
    explicit RdpSource(SourceDef d) : def_(std::move(d)) {
        static std::atomic<int> n{0};
        shmName_ = L"Local\\HipersignWallRdp-" + std::to_wstring(GetCurrentProcessId()) + L"-" + std::to_wstring(++n);
        job_ = CreateJobObjectW(nullptr, nullptr);  // helpers die with the engine
        JOBOBJECT_EXTENDED_LIMIT_INFORMATION li{}; li.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
        if (job_) SetInformationJobObject(job_, JobObjectExtendedLimitInformation, &li, sizeof li);
        th_ = std::thread([this] { run(); });
    }
    ~RdpSource() override {
        stop_ = true;
        if (th_.joinable()) th_.join();
        if (job_) CloseHandle(job_);
    }
    bool latest(Frame& out, uint64_t have) override { return fs_.get(out, have); }
    std::string state() const override { return fs_.state(); }
    std::string detail() const override { return fs_.detail(); }
    bool controllable() const override { return true; }

    // Mouse and keyboard go to WallRdp.exe as text lines on its standard input (see rdp-helper/main.c).
    void input(const json& ev) override {
        const std::string k = ev.value("k", "");
        const int W = fw_, H = fh_;
        if (W <= 0 || H <= 0) return;
        const int x = int(std::max(0.0, std::min(1.0, ev.value("x", 0.0))) * (W - 1)), y = int(std::max(0.0, std::min(1.0, ev.value("y", 0.0))) * (H - 1));
        char line[96] = {0};
        if (k == "move") snprintf(line, sizeof line, "m %d %d\n", x, y);
        else if (k == "down" || k == "up") snprintf(line, sizeof line, "b %d %d %d %d\n", std::max(0, std::min(2, ev.value("b", 0))), k == "down" ? 1 : 0, x, y);
        else if (k == "wheel") snprintf(line, sizeof line, "w %d %d %d\n", ev.value("dy", 0.0) < 0 ? 120 : -120, x, y);
        else if (k == "key") {
            int sc = 0; bool ext = false;
            if (!kvmScancode(ev.value("code", ""), sc, ext)) return;
            snprintf(line, sizeof line, "k %d %d %d\n", sc, ext ? 1 : 0, ev.value("down", true) ? 1 : 0);
        } else return;
        std::lock_guard<std::mutex> g(inMu_);
        if (in_) { DWORD n = 0; if (!WriteFile(in_, line, DWORD(strlen(line)), &n, nullptr)) { CloseHandle(in_); in_ = nullptr; } }
    }

private:
    void run() {
        if (GetFileAttributesW(helperPath().c_str()) == INVALID_FILE_ATTRIBUTES) { fs_.set("unsupported", "The RDP helper (WallRdp.exe) is not installed"); return; }
        int w = std::max(640, std::min(def_.width, RDP_MAX_W)), h = std::max(480, std::min(def_.height, RDP_MAX_H));
        HANDLE map = CreateFileMappingW(INVALID_HANDLE_VALUE, nullptr, PAGE_READWRITE, 0, DWORD(RDP_SHM_SIZE), shmName_.c_str());
        auto* shm = map ? static_cast<uint8_t*>(MapViewOfFile(map, FILE_MAP_ALL_ACCESS, 0, 0, RDP_SHM_SIZE)) : nullptr;
        if (!shm) { fs_.set("error", "Could not create shared memory for RDP"); if (map) CloseHandle(map); return; }
        auto* hdr = reinterpret_cast<RdpShmHeader*>(shm);
        while (!stop_) {
            memset(hdr, 0, sizeof *hdr);
            fs_.set("connecting", "Connecting to " + def_.uri);
            PROCESS_INFORMATION pi{};
            if (!spawn(w, h, pi)) { fs_.set("error", "Could not start WallRdp.exe"); wait(); continue; }
            uint64_t seen = 0;
            std::vector<uint8_t> buf;
            while (!stop_ && WaitForSingleObject(pi.hProcess, 30) == WAIT_TIMEOUT) {
                uint64_t s1 = hdr->seq;
                if (s1 != seen && (s1 & 1) == 0 && hdr->w > 0 && hdr->h > 0 && hdr->w <= RDP_MAX_W && hdr->h <= RDP_MAX_H) {
                    uint32_t fw = hdr->w, fh = hdr->h;
                    buf.assign(shm + RDP_SHM_PIXELS, shm + RDP_SHM_PIXELS + size_t(fw) * fh * 4);
                    if (hdr->seq == s1) { fs_.put(buf.data(), int(fw), int(fh), int(fw) * 4); seen = s1; fw_ = int(fw); fh_ = int(fh); }
                }
                std::string st(hdr->state, strnlen(hdr->state, sizeof hdr->state)), dt(hdr->detail, strnlen(hdr->detail, sizeof hdr->detail));
                if (!st.empty()) fs_.set(st, dt);
            }
            { std::lock_guard<std::mutex> g(inMu_); if (in_) { CloseHandle(in_); in_ = nullptr; } }
            if (WaitForSingleObject(pi.hProcess, 0) == WAIT_TIMEOUT) TerminateProcess(pi.hProcess, 0);
            WaitForSingleObject(pi.hProcess, 2000);
            DWORD code = 0; GetExitCodeProcess(pi.hProcess, &code);
            CloseHandle(pi.hProcess); CloseHandle(pi.hThread);
            if (stop_) break;
            std::string dt(hdr->detail, strnlen(hdr->detail, sizeof hdr->detail));
            fs_.set("connecting", dt.empty() ? "RDP session ended (code " + std::to_string(code) + ")" : dt);
            logLine(def_.name + " (RDP): " + (dt.empty() ? "helper exited " + std::to_string(code) : dt));
            wait();
        }
        UnmapViewOfFile(shm); CloseHandle(map);
    }

    void wait() { for (int i = 0; i < def_.reconnectSec * 10 && !stop_; ++i) std::this_thread::sleep_for(std::chrono::milliseconds(100)); }

    bool spawn(int w, int h, PROCESS_INFORMATION& pi) {
        std::string host = def_.uri; int port = 3389;
        auto c = host.rfind(':');
        if (c != std::string::npos && host.find(']') == std::string::npos) { port = atoi(host.c_str() + c + 1); host = host.substr(0, c); }
        std::wstring cmd = quoteArg(helperPath()) + L" --host " + quoteArg(widen(host)) + L" --port " + std::to_wstring(port) +
            L" --user " + quoteArg(widen(def_.user)) + L" --width " + std::to_wstring(w) + L" --height " + std::to_wstring(h) + L" --shm " + quoteArg(shmName_);
        SECURITY_ATTRIBUTES sa{sizeof sa, nullptr, TRUE};
        HANDLE rd = nullptr, wr = nullptr;
        if (!CreatePipe(&rd, &wr, &sa, 0)) return false;
        SetHandleInformation(wr, HANDLE_FLAG_INHERIT, 0);
        STARTUPINFOW si{}; si.cb = sizeof si; si.dwFlags = STARTF_USESTDHANDLES; si.hStdInput = rd;
        si.hStdOutput = GetStdHandle(STD_OUTPUT_HANDLE); si.hStdError = GetStdHandle(STD_ERROR_HANDLE);
        std::vector<wchar_t> cl(cmd.begin(), cmd.end()); cl.push_back(0);
        BOOL ok = CreateProcessW(nullptr, cl.data(), nullptr, nullptr, TRUE, CREATE_NO_WINDOW | CREATE_SUSPENDED, nullptr, nullptr, &si, &pi);
        CloseHandle(rd);
        if (!ok) { CloseHandle(wr); return false; }
        if (job_) AssignProcessToJobObject(job_, pi.hProcess);
        ResumeThread(pi.hThread);
        // The password goes over a pipe, never on the command line where other programs could read it.
        std::string pw = def_.secret + "\n"; DWORD n = 0;
        WriteFile(wr, pw.data(), DWORD(pw.size()), &n, nullptr);
        SecureZeroMemory(&pw[0], pw.size());
        { std::lock_guard<std::mutex> g(inMu_); in_ = wr; }  // kept open for mouse and keyboard
        return true;
    }

    SourceDef def_;
    std::wstring shmName_;
    HANDLE job_ = nullptr;
    std::thread th_;
    std::atomic<bool> stop_{false};
    std::mutex inMu_;
    HANDLE in_ = nullptr;
    std::atomic<int> fw_{0}, fh_{0};
    FrameStore fs_;
};

}  // namespace

std::unique_ptr<LiveSource> makeRdpSource(const SourceDef& d) { return std::make_unique<RdpSource>(d); }
