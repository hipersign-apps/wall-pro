/* Winsock start-up, kept apart from main.c so winsock2.h never meets the FreeRDP headers. */
#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>

int wallrdp_net_init(void) {
    WSADATA wsa;
    return WSAStartup(MAKEWORD(2, 2), &wsa);
}
