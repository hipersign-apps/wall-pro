// Shared memory between WallEngine.exe and WallRdp.exe. The helper bumps `seq` to an odd number while it
// writes a frame and to the next even number when the frame is complete (a simple seqlock).
#pragma once
#include <stdint.h>

#define RDP_MAX_W 3840
#define RDP_MAX_H 2160
#define RDP_SHM_PIXELS 512
#define RDP_SHM_SIZE ((size_t)RDP_SHM_PIXELS + (size_t)RDP_MAX_W * RDP_MAX_H * 4)

#pragma pack(push, 8)
typedef struct RdpShmHeader {
    uint32_t magic;            /* 'HRDP' */
    uint32_t w, h;             /* frame size; pixels are BGRA, stride w * 4, at RDP_SHM_PIXELS */
    uint32_t reserved;
    volatile uint64_t seq;
    char state[32];            /* connecting, playing, error */
    char detail[224];          /* human readable */
} RdpShmHeader;
#pragma pack(pop)
