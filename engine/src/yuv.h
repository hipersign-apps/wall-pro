// 2 Jan 2027 (V-Server: six Full HD capture inputs held the wall at 34 pictures a second; the limit was the amount of
// picture data moved through memory and to the graphics cards). A capture card's own format is YUY2: two bytes a pixel
// instead of four. The pictures now stay in YUY2 from the card to the graphics card, which turns them into colours.
// This file is the arithmetic, kept free of Windows so that tools/yuv-test.cpp can test it anywhere.
//
// YUY2: the bytes of two neighbouring pixels are Y0 U Y1 V. Rows are width * 2 bytes; the width is even.
// cs (colour space): bit 0 = BT.601 (else BT.709), bit 1 = full range 0-255 (else 16-235, as HDMI video is sent).
#pragma once
#include <cstdint>
#include <cstddef>
#include <string>
#include <algorithm>

enum { kFmtBgra = 0, kFmtYuy2 = 1 };

// Three rows: red, green, blue = row . (Y, U, V, 1), all in 0..1.
inline void yuvRows(int cs, float rows[3][4]) {
    const bool b601 = cs & 1, full = cs & 2;
    const double kr = b601 ? 0.299 : 0.2126, kb = b601 ? 0.114 : 0.0722, kg = 1 - kr - kb;
    const double ys = full ? 1.0 : 255.0 / 219.0, cs2 = full ? 1.0 : 255.0 / 224.0, y0 = full ? 0.0 : 16.0 / 255.0;
    const double rv = 2 * (1 - kr) * cs2, bu = 2 * (1 - kb) * cs2;
    const double gu = -2 * (1 - kb) * kb / kg * cs2, gv = -2 * (1 - kr) * kr / kg * cs2;
    const double m[3][3] = {{ys, 0, rv}, {ys, gu, gv}, {ys, bu, 0}};
    for (int i = 0; i < 3; ++i) {
        rows[i][0] = float(m[i][0]); rows[i][1] = float(m[i][1]); rows[i][2] = float(m[i][2]);
        rows[i][3] = float(-m[i][0] * y0 - (m[i][1] + m[i][2]) * 128.0 / 255.0);   // no colour is U = V = 128
    }
}

inline uint8_t yuvClamp(float v) { return uint8_t(std::max(0.f, std::min(255.f, v * 255.f + 0.5f))); }

// The same picture in BGRA (4 bytes a pixel, alpha 255). dst holds w * h * 4 bytes.
inline void yuy2ToBgra(const uint8_t* src, int w, int h, int cs, uint8_t* dst) {
    float r[3][4]; yuvRows(cs, r);
    for (int y = 0; y < h; ++y) {
        const uint8_t* s = src + size_t(y) * w * 2; uint8_t* d = dst + size_t(y) * w * 4;
        for (int x = 0; x + 1 < w; x += 2, s += 4, d += 8) {
            const float u = s[1] / 255.f, v = s[3] / 255.f;
            for (int k = 0; k < 2; ++k) {
                const float Y = s[k * 2] / 255.f;
                d[k * 4 + 2] = yuvClamp(r[0][0] * Y + r[0][1] * u + r[0][2] * v + r[0][3]);
                d[k * 4 + 1] = yuvClamp(r[1][0] * Y + r[1][1] * u + r[1][2] * v + r[1][3]);
                d[k * 4 + 0] = yuvClamp(r[2][0] * Y + r[2][1] * u + r[2][2] * v + r[2][3]);
                d[k * 4 + 3] = 255;
            }
        }
    }
}

// For tests only: BGRA to YUY2 (BT.709, 16-235). w is even. dst holds w * h * 2 bytes.
inline void bgraToYuy2(const uint8_t* src, int w, int h, uint8_t* dst) {
    for (int y = 0; y < h; ++y) {
        const uint8_t* s = src + size_t(y) * w * 4; uint8_t* d = dst + size_t(y) * w * 2;
        for (int x = 0; x + 1 < w; x += 2, s += 8, d += 4) {
            float Y[2], cb = 0, cr = 0;
            for (int k = 0; k < 2; ++k) {
                const float R = s[k * 4 + 2] / 255.f, G = s[k * 4 + 1] / 255.f, B = s[k * 4] / 255.f;
                Y[k] = 0.2126f * R + 0.7152f * G + 0.0722f * B;
                cb += (B - Y[k]) / 1.8556f / 2; cr += (R - Y[k]) / 1.5748f / 2;
            }
            d[0] = uint8_t(16.5f + 219 * Y[0]); d[2] = uint8_t(16.5f + 219 * Y[1]);
            d[1] = uint8_t(128.5f + 224 * cb); d[3] = uint8_t(128.5f + 224 * cr);
        }
    }
}

// The brightness of one pixel as 0..255, whatever the range (for "no signal", "black" and "still" checks).
inline int yuy2Luma(const uint8_t* p, int w, int x, int y, int cs) {
    const int Y = p[(size_t(y) * w + x) * 2];
    return (cs & 2) ? Y : std::max(0, std::min(255, (Y - 16) * 255 / 219));
}

// The colour space from the caps text GStreamer gives for a YUV picture, e.g. "colorimetry=(string)bt709" or
// "colorimetry=(string)2:4:5:1" (range:matrix:transfer:primaries). Nothing said: HD is BT.709, smaller is BT.601, 16-235.
inline int yuvColourSpace(const std::string& caps, int height) {
    int cs = height >= 720 ? 0 : 1;
    const std::string key = "colorimetry=(string)";
    size_t i = caps.find(key);
    if (i == std::string::npos) return cs;
    std::string v = caps.substr(i + key.size(), 24);
    if (!v.empty() && v[0] == '"') v.erase(0, 1);
    v = v.substr(0, v.find_first_of(",;\" "));
    if (v.size() >= 3 && v[1] == ':' && (v[0] == '1' || v[0] == '2')) {   // range:matrix:...
        const char m = v[2];
        if (m == '4') cs = 1; else if (m == '3' || m == '5' || m == '6') cs = 0;   // 1 = RGB, 2 = FCC: keep the guess by size
        if (v[0] == '1') cs |= 2;
        return cs;
    }
    if (v.find("601") != std::string::npos || v.find("170m") != std::string::npos) return 1;
    if (v.find("709") != std::string::npos || v.find("240m") != std::string::npos || v.find("2020") != std::string::npos) return 0;
    return cs;
}
