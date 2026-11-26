// Soft KVM: keyboard and mouse events from the web console, translated for each kind of remote screen.
// Events arrive as JSON: {"k":"move|down|up|wheel|key", "x":0..1, "y":0..1, "b":0|1|2, "dy":wheel, "code":"KeyA",
// "key":"a", "down":true, "mods":bits (1 alt, 2 ctrl, 4 meta, 8 shift)}. Positions are fractions of the source picture.
#include "engine.h"

namespace {
struct Key { const char* code; int sc; bool ext; int vk; };
// PC scan codes (set 1) for RDP, and Windows virtual-key codes for web pages, keyed by KeyboardEvent.code.
const Key kKeys[] = {
    {"Escape", 0x01, false, 0x1B}, {"Digit1", 0x02, false, '1'}, {"Digit2", 0x03, false, '2'}, {"Digit3", 0x04, false, '3'},
    {"Digit4", 0x05, false, '4'}, {"Digit5", 0x06, false, '5'}, {"Digit6", 0x07, false, '6'}, {"Digit7", 0x08, false, '7'},
    {"Digit8", 0x09, false, '8'}, {"Digit9", 0x0A, false, '9'}, {"Digit0", 0x0B, false, '0'}, {"Minus", 0x0C, false, 0xBD},
    {"Equal", 0x0D, false, 0xBB}, {"Backspace", 0x0E, false, 0x08}, {"Tab", 0x0F, false, 0x09},
    {"KeyQ", 0x10, false, 'Q'}, {"KeyW", 0x11, false, 'W'}, {"KeyE", 0x12, false, 'E'}, {"KeyR", 0x13, false, 'R'},
    {"KeyT", 0x14, false, 'T'}, {"KeyY", 0x15, false, 'Y'}, {"KeyU", 0x16, false, 'U'}, {"KeyI", 0x17, false, 'I'},
    {"KeyO", 0x18, false, 'O'}, {"KeyP", 0x19, false, 'P'}, {"BracketLeft", 0x1A, false, 0xDB}, {"BracketRight", 0x1B, false, 0xDD},
    {"Enter", 0x1C, false, 0x0D}, {"ControlLeft", 0x1D, false, 0x11},
    {"KeyA", 0x1E, false, 'A'}, {"KeyS", 0x1F, false, 'S'}, {"KeyD", 0x20, false, 'D'}, {"KeyF", 0x21, false, 'F'},
    {"KeyG", 0x22, false, 'G'}, {"KeyH", 0x23, false, 'H'}, {"KeyJ", 0x24, false, 'J'}, {"KeyK", 0x25, false, 'K'},
    {"KeyL", 0x26, false, 'L'}, {"Semicolon", 0x27, false, 0xBA}, {"Quote", 0x28, false, 0xDE}, {"Backquote", 0x29, false, 0xC0},
    {"ShiftLeft", 0x2A, false, 0x10}, {"Backslash", 0x2B, false, 0xDC},
    {"KeyZ", 0x2C, false, 'Z'}, {"KeyX", 0x2D, false, 'X'}, {"KeyC", 0x2E, false, 'C'}, {"KeyV", 0x2F, false, 'V'},
    {"KeyB", 0x30, false, 'B'}, {"KeyN", 0x31, false, 'N'}, {"KeyM", 0x32, false, 'M'}, {"Comma", 0x33, false, 0xBC},
    {"Period", 0x34, false, 0xBE}, {"Slash", 0x35, false, 0xBF}, {"ShiftRight", 0x36, false, 0x10},
    {"NumpadMultiply", 0x37, false, 0x6A}, {"AltLeft", 0x38, false, 0x12}, {"Space", 0x39, false, 0x20}, {"CapsLock", 0x3A, false, 0x14},
    {"F1", 0x3B, false, 0x70}, {"F2", 0x3C, false, 0x71}, {"F3", 0x3D, false, 0x72}, {"F4", 0x3E, false, 0x73},
    {"F5", 0x3F, false, 0x74}, {"F6", 0x40, false, 0x75}, {"F7", 0x41, false, 0x76}, {"F8", 0x42, false, 0x77},
    {"F9", 0x43, false, 0x78}, {"F10", 0x44, false, 0x79}, {"NumLock", 0x45, false, 0x90}, {"ScrollLock", 0x46, false, 0x91},
    {"Numpad7", 0x47, false, 0x67}, {"Numpad8", 0x48, false, 0x68}, {"Numpad9", 0x49, false, 0x69}, {"NumpadSubtract", 0x4A, false, 0x6D},
    {"Numpad4", 0x4B, false, 0x64}, {"Numpad5", 0x4C, false, 0x65}, {"Numpad6", 0x4D, false, 0x66}, {"NumpadAdd", 0x4E, false, 0x6B},
    {"Numpad1", 0x4F, false, 0x61}, {"Numpad2", 0x50, false, 0x62}, {"Numpad3", 0x51, false, 0x63}, {"Numpad0", 0x52, false, 0x60},
    {"NumpadDecimal", 0x53, false, 0x6E}, {"IntlBackslash", 0x56, false, 0xE2}, {"F11", 0x57, false, 0x7A}, {"F12", 0x58, false, 0x7B},
    {"NumpadEnter", 0x1C, true, 0x0D}, {"ControlRight", 0x1D, true, 0x11}, {"NumpadDivide", 0x35, true, 0x6F},
    {"PrintScreen", 0x37, true, 0x2C}, {"AltRight", 0x38, true, 0x12}, {"Home", 0x47, true, 0x24}, {"ArrowUp", 0x48, true, 0x26},
    {"PageUp", 0x49, true, 0x21}, {"ArrowLeft", 0x4B, true, 0x25}, {"ArrowRight", 0x4D, true, 0x27}, {"End", 0x4F, true, 0x23},
    {"ArrowDown", 0x50, true, 0x28}, {"PageDown", 0x51, true, 0x22}, {"Insert", 0x52, true, 0x2D}, {"Delete", 0x53, true, 0x2E},
    {"MetaLeft", 0x5B, true, 0x5B}, {"MetaRight", 0x5C, true, 0x5C}, {"ContextMenu", 0x5D, true, 0x5D},
};
const Key* find(const std::string& code) {
    for (const Key& k : kKeys) if (code == k.code) return &k;
    return nullptr;
}
}  // namespace

bool kvmScancode(const std::string& code, int& sc, bool& ext) {
    const Key* k = find(code); if (!k) return false;
    sc = k->sc; ext = k->ext; return true;
}

int kvmVirtualKey(const std::string& code, const std::string& key) {
    if (const Key* k = find(code)) return k->vk;
    if (key.size() == 1) { char c = key[0]; if (c >= 'a' && c <= 'z') return c - 32; if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return c; }
    return 0;
}

// X11 keysyms for VNC. Printable characters use their Unicode value (Latin-1 directly, others 0x01000000 + code point).
uint32_t kvmKeysym(const std::string& code, const std::string& key) {
    static const std::pair<const char*, uint32_t> named[] = {
        {"Enter", 0xff0d}, {"Backspace", 0xff08}, {"Tab", 0xff09}, {"Escape", 0xff1b}, {"Delete", 0xffff}, {"Home", 0xff50},
        {"ArrowLeft", 0xff51}, {"ArrowUp", 0xff52}, {"ArrowRight", 0xff53}, {"ArrowDown", 0xff54}, {"PageUp", 0xff55},
        {"PageDown", 0xff56}, {"End", 0xff57}, {"Insert", 0xff63}, {"ContextMenu", 0xff67}, {"NumLock", 0xff7f},
        {"CapsLock", 0xffe5}, {"ScrollLock", 0xff14}, {"PrintScreen", 0xff61},
        {"ShiftLeft", 0xffe1}, {"ShiftRight", 0xffe2}, {"ControlLeft", 0xffe3}, {"ControlRight", 0xffe4},
        {"AltLeft", 0xffe9}, {"AltRight", 0xffea}, {"MetaLeft", 0xffeb}, {"MetaRight", 0xffec}, {"NumpadEnter", 0xff8d},
    };
    for (auto& [n, ks] : named) if (code == n) return ks;
    if (code.size() >= 2 && code[0] == 'F' && code[1] >= '1' && code[1] <= '9') { int n = atoi(code.c_str() + 1); if (n >= 1 && n <= 12) return 0xffbe + uint32_t(n - 1); }
    // One character, from the UTF-8 in `key`.
    const auto* p = reinterpret_cast<const unsigned char*>(key.data());
    uint32_t cp = 0; size_t n = key.size();
    if (n == 1 && p[0] < 0x80) cp = p[0];
    else if (n == 2 && (p[0] & 0xE0) == 0xC0) cp = (p[0] & 0x1Fu) << 6 | (p[1] & 0x3Fu);
    else if (n == 3 && (p[0] & 0xF0) == 0xE0) cp = (p[0] & 0x0Fu) << 12 | (p[1] & 0x3Fu) << 6 | (p[2] & 0x3Fu);
    else return 0;
    return cp < 0x100 ? cp : 0x01000000u + cp;
}
