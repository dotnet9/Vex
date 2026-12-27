cmake_minimum_required(VERSION 3.16)
project(awaui_ohos LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

set(AWAUI_APP_LIB "${CMAKE_CURRENT_SOURCE_DIR}/../../../libs/${OHOS_ARCH}/libVexApp.so")

add_library(awaui_ohos SHARED awaui_ohos_napi.cpp)

target_link_libraries(awaui_ohos PUBLIC
    libace_napi.z.so
    libace_ndk.z.so
    libnative_window.so
    libnative_vsync.so
    libnative_display_soloist.so
    libohinputmethod.so
    libhilog_ndk.z.so
    libEGL.so
    libGLESv3.so
    libuv.so
    "${AWAUI_APP_LIB}"
)
