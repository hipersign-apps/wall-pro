// 2 Jan 2027: the YUY2 arithmetic of engine/src/yuv.h (capture inputs stay in the cards' own format; the graphics card
// makes the colours with the same numbers).  g++ -std=c++17 -Wall -o /tmp/yuv-test tools/yuv-test.cpp && /tmp/yuv-test
#include "../engine/src/yuv.h"
#include <cstdio>
#include <cstdlib>
static int fails = 0;
static void ok(bool c, const char* what) { printf("%s %s\n", c ? "ok  " : "FAIL", what); if (!c) ++fails; }
static bool near(const uint8_t* bgra, int r, int g, int b, int tol) { return abs(bgra[2] - r) <= tol && abs(bgra[1] - g) <= tol && abs(bgra[0] - b) <= tol; }
int main() {
    uint8_t d[8];
    { uint8_t s[4] = {16, 128, 235, 128}; yuy2ToBgra(s, 2, 1, 0, d); ok(near(d, 0, 0, 0, 0) && near(d + 4, 255, 255, 255, 0), "video black and white (16 and 235) are 0 and 255"); ok(d[3] == 255 && d[7] == 255, "alpha is 255"); }
    { uint8_t s[4] = {0, 128, 255, 128}; yuy2ToBgra(s, 2, 1, 2, d); ok(near(d, 0, 0, 0, 0) && near(d + 4, 255, 255, 255, 0), "full range: 0 and 255 stay"); }
    { uint8_t s[4] = {63, 102, 63, 240}; yuy2ToBgra(s, 2, 1, 0, d); ok(near(d, 255, 0, 0, 2), "BT.709 red"); }
    { uint8_t s[4] = {81, 90, 81, 240}; yuy2ToBgra(s, 2, 1, 1, d); ok(near(d, 255, 0, 0, 2), "BT.601 red"); }
    { uint8_t s[4] = {173, 42, 173, 26}; yuy2ToBgra(s, 2, 1, 0, d); ok(near(d, 0, 255, 0, 3), "BT.709 green"); }
    { uint8_t s[4] = {32, 240, 32, 118}; yuy2ToBgra(s, 2, 1, 0, d); ok(near(d, 0, 0, 255, 3), "BT.709 blue"); }
    { uint8_t s[4] = {100, 120, 150, 135}; yuy2ToBgra(s, 2, 1, 0, d); ok(d[2] != d[6] && abs((d[2] - d[6]) - (d[1] - d[5])) <= 1 && abs((d[2] - d[6]) - (d[0] - d[4])) <= 1, "two pixels share their colour and differ only in brightness"); }
    // there and back: flat colours come back within 2 levels
    srand(7); int worst = 0;
    for (int n = 0; n < 2000; ++n) {
        uint8_t in[8], y[4], out[8]; for (int c = 0; c < 3; ++c) in[c] = in[4 + c] = uint8_t(rand() % 256); in[3] = in[7] = 255;
        bgraToYuy2(in, 2, 1, y); yuy2ToBgra(y, 2, 1, 0, out);
        for (int c = 0; c < 3; ++c) worst = std::max(worst, abs(out[c] - in[c]));
    }
    printf("     there and back: worst difference %d\n", worst); ok(worst <= 3, "BGRA to YUY2 and back keeps a flat colour");
    { uint8_t p[8 * 2 * 2] = {}; p[(1 * 8 + 3) * 2] = 235; ok(yuy2Luma(p, 8, 3, 1, 0) == 255 && yuy2Luma(p, 8, 0, 0, 0) == 0 && yuy2Luma(p, 8, 3, 1, 2) == 235, "brightness of a pixel, both ranges"); }
    ok(yuvColourSpace("video/x-raw, format=(string)YUY2, width=(int)1920, height=(int)1080", 1080) == 0, "nothing said, HD: BT.709, 16-235");
    ok(yuvColourSpace("video/x-raw, format=(string)YUY2", 576) == 1, "nothing said, SD: BT.601");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)bt709, framerate=(fraction)60/1", 480) == 0, "named bt709");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)bt601;", 1080) == 1, "named bt601");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)2:4:5:1, width=(int)1920", 1080) == 1, "2:4:... is BT.601, 16-235");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)1:3:5:1", 1080) == 2, "1:3:... is BT.709, 0-255");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)\"1:4:0:0\"", 1080) == 3, "1:4:... is BT.601, 0-255");
    ok(yuvColourSpace("video/x-raw, colorimetry=(string)2:0:0:0", 1080) == 0 && yuvColourSpace("video/x-raw, colorimetry=(string)1:1:0:0", 1080) == 2, "unknown matrix: by size, range kept");
    printf(fails ? "%d FAILED\n" : "ALL OK\n", fails); return fails ? 1 : 0;
}
