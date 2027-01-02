#pragma once
// Which way of loading pictures onto the graphics cards is faster on this PC (1 Jan 2027).
// Together (several threads, before the drawing) or one by one (during the drawing, as always): it depends on the card,
// its driver and the memory, so both are timed on the wall itself and the faster one is kept. Timed again every 5 minutes
// and only while at least three pictures are loaded per frame; with fewer it makes no difference.
// No Windows or Direct3D here, so that it can be tested on its own (tools/loadpick-test.cpp).
#include <algorithm>

class LoadPick {
public:
    bool together() const { return trial_ ? (block_ % 2 == 1) : together_; }   // what this frame uses; one by one until timed
    bool trying() const { return trial_; }
    // After each frame: seconds spent loading and drawing, seconds of the whole frame, pictures loaded in it.
    // True when a trial has just ended (plainMs() and togetherMs() are the results).
    bool frame(double now, double busy, double whole, int pictures) {
        few_ = pictures >= 3 ? 0 : few_ + 1;
        if (!trial_) {
            if (few_ == 0 && now >= next_) { trial_ = true; block_ = 0; n_ = 0; for (auto& a : sum_) a = 0; for (auto& a : cnt_) a = 0; }
            return false;
        }
        if (few_ > 90) { trial_ = false; next_ = now + 5; return false; }      // the wall changed: try again later
        if (++n_ > kSkip) {                                   // the first frames after a change do not count
            const int k = block_ % 2;
            sum_[k] += busy; sum_[2 + k] += whole; ++cnt_[k];
        }
        if (n_ < kBlock) return false;
        n_ = 0;
        if (++block_ < kBlocks) return false;
        trial_ = false; next_ = now + 300;
        if (cnt_[0] < 20 || cnt_[1] < 20) { next_ = now + 5; return false; }
        plain_ = score(0); tog_ = score(1);
        together_ = tog_ < plain_ * 0.95;                                      // a tie stays with the plain way
        if (tog_ < plain_ * 0.8) next_ = now + 3600;                           // clearly better: timing it again shows on the wall, so only once an hour
        return true;
    }
    double plainMs() const { return plain_ * 1000; }
    double togetherMs() const { return tog_ * 1000; }
private:
    static constexpr int kSkip = 4, kBlock = 24, kBlocks = 8;
    // While a frame fits in the screens' own rhythm (1/60 s) only the busy part tells them apart; beyond it the whole frame counts.
    double score(int k) const { const double busy = sum_[k] / cnt_[k], whole = sum_[2 + k] / cnt_[k]; return whole > 0.0185 ? std::max(busy, whole) : busy; }
    bool trial_ = false, together_ = false; int block_ = 0, n_ = 0, few_ = 0, cnt_[2] = {0, 0}; double next_ = 0, sum_[4] = {0, 0, 0, 0}, plain_ = 0, tog_ = 0;
};
