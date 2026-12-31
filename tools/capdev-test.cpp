// 31 Dec 2026: tests engine/src/capdev.h with the devices of the first 14-input controller.
//   g++ -std=c++17 -Wall -o /tmp/capdev-test tools/capdev-test.cpp && /tmp/capdev-test
#include "../engine/src/capdev.h"
#include <cstdio>
static int fails = 0;
static void ok(bool c, const char* what) { std::printf("%s %s\n", c ? "ok  " : "FAIL", what); if (!c) ++fails; }
static std::string path(int card, int ch, bool ds) {
    char b[300]; std::snprintf(b, sizeof b, "\\\\?\\%s#ven_1cd7&dev_00%s&subsys_00%d%d0001&rev_01#8&%d%dabc&0&00%d800400000#{%s}\\global",
        ds ? "pci" : "PCI", card == 3 ? "08" : "10", card, ch, card, ch, ch, ds ? "65e8773d-8f56-11d0-a3b9-00a0c9223196" : "e5323777-f976-4f5b-9b55-b94699c46e44");
    return b;
}
static std::string name(int card, int ch) { return "Video (0" + std::to_string(card) + "-" + std::to_string(ch) + " Pro Capture " + (card == 3 ? "Dual" : "Quad") + " HDMI)"; }
int main() {
    std::vector<CapDev> good, bad, ds;
    for (int c = 0; c < 4; ++c) for (int i = 0; i < (c == 3 ? 2 : 4); ++i) {
        good.push_back({name(c, i), path(c, i, false)});
        bad.push_back({c == 1 ? "Video (Pro Capture)" : name(c, i), path(c, i, false)});
        ds.push_back({name(c, i), path(c, i, true)});
    }
    auto g = capList(good, ds);
    ok(g.size() == 14 && std::none_of(g.begin(), g.end(), [](const CapEntry& e) { return e.byPath || e.dshow; }), "normal names: 14 inputs, opened by name as before");
    auto b = capList(bad, ds);
    ok(b.size() == 14, "card 01 with generic names: still 14 inputs, no extras");
    ok(std::none_of(b.begin(), b.end(), [](const CapEntry& e) { return e.dshow || e.name == "Video (Pro Capture)"; }), "no DirectShow copies and no generic entry");
    bool right = true;
    for (int i = 0; i < 4; ++i) { auto* e = capFind(b, name(1, i)); right = right && e && e->byPath && e->path == path(1, i, false); }
    ok(right, "each channel of card 01 is opened by its own path");
    ok(!capFind(b, name(0, 0))->byPath, "the other cards are opened by name");
    auto noPath = ds; for (auto& d : noPath) d.path.clear();
    auto n = capList(bad, noPath);
    ok(n.size() == 14 && capFind(n, name(1, 2)) && capFind(n, name(1, 2))->dshow, "without paths: card 01 falls back to DirectShow, no generic entry");
    ok(capList(good, {}).size() == 14, "DirectShow list empty: nothing is lost");
    ok(capList(bad, {}).size() == 11, "DirectShow list empty and generic names: as before");
    auto w = capList({{"USB Camera", "\\\\?\\usb#a#1#{x}"}, {"USB Camera", "\\\\?\\usb#a#2#{x}"}}, {{"USB Camera", "\\\\?\\usb#a#1#{y}"}, {"USB Camera", "\\\\?\\usb#a#2#{y}"}});
    ok(w.size() == 1 && !w[0].byPath, "two webcams with one name: one entry, as before");
    auto o = capList({}, {{"Datapath 1", ""}});
    ok(o.size() == 1 && o[0].dshow, "a card with only a DirectShow driver is listed");
    ok(capFind(g, "video (00-0 PRO capture quad hdmi)") != nullptr, "names are compared without upper and lower case");
    std::printf(fails ? "%d FAILED\n" : "ALL OK\n", fails); return fails ? 1 : 0;
}
