// 1 Jan 2027: tests engine/src/gridmap.h.   g++ -std=c++17 -Wall -o /tmp/gridmap-test tools/gridmap-test.cpp && /tmp/gridmap-test
#include "../engine/src/gridmap.h"
#include <cstdio>
static int fails = 0;
static void ok(bool c, const char* what) { std::printf("%s %s\n", c ? "ok  " : "FAIL", what); if (!c) ++fails; }
int main() {
    const int W = 1920, H = 1080;
    // DESKTOP-H87MQLS, 31 Dec 2026, in the order the engine reported them
    std::vector<GridRect> real{{0, 0, W, H}, {1920, 0, W, H}, {3849, -1080, W, H}, {9, -1080, W, H}, {1929, -1084, W, H}, {3848, 0, W, H}};
    auto m = gridMonitors(real, 3, 2);
    ok(m.size() == 6, "the real controller's screens are recognised as the 3 x 2 wall");
    ok(m.size() == 6 && m[0].x == 9 && m[1].x == 1929 && m[2].x == 3849 && m[3].x == 0 && m[4].x == 1920 && m[5].x == 3848, "displays 1 to 6 are on the right screens");
    std::vector<GridRect> exact; for (int r = 0; r < 2; ++r) for (int c = 0; c < 3; ++c) exact.push_back({c * W, r * H, W, H});
    ok(gridMonitors(exact, 3, 2).empty(), "screens exactly in line: drawn as before");
    ok(gridMonitors(real, 2, 2).empty(), "another number of displays: drawn as before");
    auto mixed = real; mixed[2].w = 3840; ok(gridMonitors(mixed, 3, 2).empty(), "screens of different sizes: drawn as before");
    auto far = exact; far[5].x += 900; ok(gridMonitors(far, 3, 2).empty(), "a screen far out of place: drawn as before");
    ok(gridMonitors({{0, 0, W, H}}, 1, 1).empty(), "one screen: drawn as before");
    auto neg = gridMonitors({{-1925, 3, W, H}, {0, 0, W, H}}, 2, 1); ok(neg.size() == 2 && neg[0].x == -1925, "screens left of the main one");
    std::printf(fails ? "%d FAILED\n" : "ALL OK\n", fails); return fails ? 1 : 0;
}
