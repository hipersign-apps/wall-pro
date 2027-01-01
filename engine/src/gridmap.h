// 1 Jan 2027 (first six-screen, two-card controller): which monitor shows which display of the wall.
// The wall was drawn as one picture over Windows' whole desktop, so a screen a few pixels out of line in Windows showed
// a strip of its neighbour. When the monitors form the wall's grid, only not exactly, each display's part is drawn
// exactly on its own monitor instead. No Windows headers here: tools/gridmap-test.cpp tests this on any PC.
#pragma once
#include <algorithm>
#include <cstdlib>
#include <vector>

struct GridRect { int x = 0, y = 0, w = 0, h = 0; };

// The monitors in display order (row by row). Empty = draw the wall as one picture, as before: the monitors are exactly
// in line already, or they are not this wall's grid (another number, other sizes, or far out of place).
inline std::vector<GridRect> gridMonitors(std::vector<GridRect> m, int cols, int rows) {
    if (cols < 1 || rows < 1 || int(m.size()) != cols * rows || m.size() < 2) return {};
    const int w = m[0].w, h = m[0].h;
    if (w <= 0 || h <= 0) return {};
    for (auto& r : m) if (r.w != w || r.h != h) return {};
    std::sort(m.begin(), m.end(), [](const GridRect& a, const GridRect& b) { return a.y < b.y; });
    for (int r = 0; r < rows; ++r) std::sort(m.begin() + r * cols, m.begin() + (r + 1) * cols, [](const GridRect& a, const GridRect& b) { return a.x < b.x; });
    int x0 = m[0].x, y0 = m[0].y;
    for (auto& r : m) { x0 = std::min(x0, r.x); y0 = std::min(y0, r.y); }
    bool exact = true;
    for (int i = 0; i < int(m.size()); ++i) {
        const int dx = std::abs(m[i].x - (x0 + i % cols * w)), dy = std::abs(m[i].y - (y0 + i / cols * h));
        if (dx > w / 4 || dy > h / 4) return {};
        if (dx || dy) exact = false;
    }
    if (exact) return {};
    return m;
}
