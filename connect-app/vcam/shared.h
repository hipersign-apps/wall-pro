// Hipersign Room Camera: the frame hand-over between the Room Connect app (writer) and the virtual camera media
// source (reader, loaded by Windows' Frame Server). One NV12 frame in a named section, guarded by a sequence lock.
#pragma once
#include <stdint.h>

#define HRC_SECTION_NAME L"Global\\HipersignRoomCamera"
#define HRC_MAGIC 0x4D435248u            // 'HRCM'
#define HRC_MAX_W 1920
#define HRC_MAX_H 1080
#define HRC_DATA_OFFSET 4096
#define HRC_SECTION_SIZE (HRC_DATA_OFFSET + HRC_MAX_W * HRC_MAX_H * 3 / 2)

// {98FB5781-B349-417D-9077-E6D6499B02EC}
#define HRC_CLSID_STRING L"{98FB5781-B349-417D-9077-E6D6499B02EC}"
#define HRC_FRIENDLY_NAME L"Hipersign Room Camera"

#pragma pack(push, 8)
struct HrcShared {
    uint32_t magic;          // HRC_MAGIC once the camera has created the section
    uint32_t version;        // 1
    volatile int64_t seq;    // odd while the app writes a frame, even when the frame is complete
    uint32_t width, height;  // of the frame in data (NV12, stride = width)
    int64_t writtenAt;       // GetTickCount64() of the last frame written by the app
    volatile int64_t readAt; // GetTickCount64() of the last frame read by the camera (the app only sends frames while someone watches)
    uint32_t wantW, wantH;   // the size the meeting app chose (the app may send that size)
};
#pragma pack(pop)
