// 31 Dec 2026 (first controller with 14 capture inputs): which Windows device is which capture channel.
// After a restart, Windows' Media Foundation listed the four channels of one Magewell card all as "Video (Pro Capture)",
// while DirectShow still had their real names ("Video (01-2 Pro Capture Quad HDMI)"). Inputs are opened by name, so the
// four inputs of that card stayed dark, and five extra inputs appeared. Both lists give the device's path, which
// names the same PCI device, so the real name is taken from DirectShow and the channel is opened by its path.
// No Windows headers here: tools/capdev-test.cpp tests this on any PC.
#pragma once
#include <algorithm>
#include <cctype>
#include <string>
#include <vector>

struct CapDev { std::string name, path; };   // as Windows lists it
struct CapEntry {
    std::string name;     // the channel's name for the wall
    std::string raw;      // the name Media Foundation uses for it now
    std::string path;     // Media Foundation's device path
    bool dshow = false;   // only DirectShow has it
    bool byPath = false;  // the name alone does not find it: open it by its path
};

inline std::string capLower(std::string s) { for (auto& c : s) c = char(std::tolower(static_cast<unsigned char>(c))); return s; }

// "\\?\pci#ven_1cd7&dev_0010&subsys_00120001&rev_01#8&26190054&0&003800400000#{65e8773d-...}\global": the part before
// "#{" is the device; what follows is the kind of access, which differs between the two lists.
inline std::string capInstance(const std::string& path) {
    std::string p = capLower(path);
    const auto at = p.find("#{");
    return at == std::string::npos ? std::string() : p.substr(0, at);
}

inline std::vector<CapEntry> capList(const std::vector<CapDev>& mf, const std::vector<CapDev>& ds) {
    auto count = [](const std::vector<CapDev>& v, const std::string& n) {
        return std::count_if(v.begin(), v.end(), [&](const CapDev& d) { return capLower(d.name) == capLower(n); });
    };
    std::vector<CapEntry> out;
    auto have = [&](const std::string& n) { return std::any_of(out.begin(), out.end(), [&](const CapEntry& e) { return capLower(e.name) == capLower(n); }); };
    for (const CapDev& m : mf) {
        CapEntry e; e.name = e.raw = m.name; e.path = m.path;
        const bool unknown = count(ds, m.name) == 0;             // DirectShow does not know this name
        if (unknown) {
            const std::string inst = capInstance(m.path);
            for (const CapDev& d : ds)
                if (!inst.empty() && !d.name.empty() && capInstance(d.path) == inst) { e.name = d.name; e.byPath = true; break; }
            // Several devices with one name and no way to tell them apart: not an input someone could use.
            if (!e.byPath && !ds.empty() && count(mf, m.name) > 1) continue;
        }
        if (!have(e.name)) out.push_back(e);
    }
    for (const CapDev& d : ds) if (!d.name.empty() && !have(d.name)) { CapEntry e; e.name = d.name; e.path = d.path; e.dshow = true; out.push_back(e); }
    return out;
}

inline const CapEntry* capFind(const std::vector<CapEntry>& list, const std::string& name) {
    for (const CapEntry& e : list) if (capLower(e.name) == capLower(name)) return &e;
    return nullptr;
}
