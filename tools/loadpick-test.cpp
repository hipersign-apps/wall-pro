// 1 Jan 2027: the choice between loading pictures together or one by one (engine/src/loadpick.h).
#include "../engine/src/loadpick.h"
#include <cstdio>
static int fails = 0;
static void ok(bool c, const char* w) { std::printf("%s %s\n", c ? "ok  " : "FAIL", w); if (!c) ++fails; }
// plain / tog: busy seconds per frame; the rest of a frame waits for the screens
static int play(LoadPick& p, double& t, int frames, double plain, double tog, int pics) {
    int ended = 0;
    for (int i = 0; i < frames; ++i) { const double b = p.together() ? tog : plain, w = b > 1 / 60. ? b : 1 / 60.; t += w; ended += p.frame(t, b, w, pics); }
    return ended;
}
int main() {
    { LoadPick p; double t = 10; ok(!p.together(), "one by one until timed"); ok(play(p, t, 400, 0.045, 0.012, 6) == 1 && p.together(), "45 ms against 12 ms: together"); ok(p.plainMs() > 44 && p.togetherMs() < 18, "the results are kept"); 
      play(p, t, 1000, 0.010, 0.030, 6); ok(p.together(), "clearly better: not timed again within the hour"); play(p, t, 200000, 0.010, 0.030, 6); ok(!p.together(), "timed again later: now one by one is faster"); }
    { LoadPick p; double t = 10; play(p, t, 400, 0.060, 0.085, 6); ok(!p.together(), "together is slower here: one by one stays"); }
    { LoadPick p; double t = 10; play(p, t, 400, 0.008, 0.004, 6); ok(p.together(), "both fit in a frame: the one with less work"); }
    { LoadPick p; double t = 10; play(p, t, 400, 0.010, 0.0099, 6); ok(!p.together(), "a tie stays one by one"); }
    { LoadPick p; double t = 10; ok(play(p, t, 2000, 0.045, 0.012, 2) == 0 && !p.trying(), "two pictures: not timed"); }
    { LoadPick p; double t = 10; play(p, t, 60, 0.045, 0.012, 6); ok(p.trying(), "timing"); play(p, t, 200, 0.001, 0.001, 0); ok(!p.trying() && !p.together(), "the wall is cleared meanwhile: given up, nothing changes"); play(p, t, 800, 0.045, 0.012, 6); ok(p.together(), "and timed when pictures are back"); }
    std::printf(fails ? "%d FAILED\n" : "ALL OK\n", fails); return fails ? 1 : 0;
}
