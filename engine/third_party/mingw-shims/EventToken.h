/* Stand-in for the Windows SDK header, used only by MinGW test builds (MSVC uses the real one). */
#pragma once
#include <stdint.h>
typedef struct EventRegistrationToken { int64_t value; } EventRegistrationToken;
