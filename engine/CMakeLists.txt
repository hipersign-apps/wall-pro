cmake_minimum_required(VERSION 3.20)
project(WallEngine VERSION 0.6.0 LANGUAGES CXX RC)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

add_executable(WallEngine WIN32
  src/main.cpp src/render.cpp src/gst.cpp src/link.cpp src/vnc.cpp src/web.cpp src/rdp.cpp src/kvm.cpp src/wingrab.cpp src/miracast.cpp src/engine.rc)
target_compile_definitions(WallEngine PRIVATE UNICODE _UNICODE NOMINMAX WIN32_LEAN_AND_MEAN _WIN32_WINNT=0x0A00)
set(WALL_ENGINE_VERSION "dev" CACHE STRING "Version the engine reports (the build passes the release version)")
target_compile_definitions(WallEngine PRIVATE WALL_ENGINE_VERSION="${WALL_ENGINE_VERSION}")
target_link_libraries(WallEngine PRIVATE d3d11 dxgi d2d1 dwrite windowscodecs ws2_32 ole32 shell32 user32 gdi32 winmm mfplat mf mfuuid uuid bcrypt ole32 oleaut32 propsys strmiids dbghelp version psapi)
if(MSVC)
  target_compile_options(WallEngine PRIVATE /W3 /utf-8 /EHsc /O2 /bigobj)
  set_property(TARGET WallEngine PROPERTY MSVC_RUNTIME_LIBRARY "MultiThreaded")  # no VC++ redistributable needed
else()
  target_include_directories(WallEngine PRIVATE third_party/mingw-shims)
  target_compile_options(WallEngine PRIVATE -O2 -Wall -Wno-unknown-pragmas)
  target_link_options(WallEngine PRIVATE -static -static-libgcc -static-libstdc++)
endif()
