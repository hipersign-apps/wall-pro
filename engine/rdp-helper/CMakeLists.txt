# WallRdp.exe: built in CI with vcpkg (freerdp[core]:x64-windows-static). Optional: the engine works
# without it and shows "RDP helper not installed" on RDP windows.
cmake_minimum_required(VERSION 3.20)
project(WallRdp C)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded")

find_package(FreeRDP3 CONFIG QUIET)
if(NOT FreeRDP3_FOUND)
  find_package(FreeRDP CONFIG REQUIRED)
endif()
find_package(WinPR3 CONFIG QUIET)
if(NOT WinPR3_FOUND)
  find_package(WinPR CONFIG REQUIRED)
endif()

add_executable(WallRdp main.c net.c)
target_link_libraries(WallRdp PRIVATE freerdp winpr ws2_32)
target_compile_definitions(WallRdp PRIVATE _CRT_SECURE_NO_WARNINGS)
if(MSVC)
  target_compile_options(WallRdp PRIVATE /W3 /utf-8)
endif()
