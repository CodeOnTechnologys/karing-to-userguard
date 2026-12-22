cmake_minimum_required(VERSION 3.16)
project(UserGuardVPN LANGUAGES CXX)
set(R "${CMAKE_CURRENT_SOURCE_DIR}/../runner")
set(W "${ENGINE}/windows-x64/cpp_client_wrapper")
set(E "${ENGINE}/windows-x64-release")
add_executable(UserGuardVPN WIN32
  "${R}/main.cpp" "${R}/flutter_window.cpp" "${R}/win32_window.cpp"
  "${R}/utils.cpp" "${R}/Runner.rc" "${R}/runner.exe.manifest" plugins.cpp
  "${W}/core_implementations.cc" "${W}/standard_codec.cc"
  "${W}/flutter_engine.cc" "${W}/flutter_view_controller.cc")
target_compile_features(UserGuardVPN PRIVATE cxx_std_17)
target_include_directories(UserGuardVPN PRIVATE "${R}" .. "${W}/include" "${E}")
target_compile_definitions(UserGuardVPN PRIVATE NOMINMAX UNICODE _UNICODE
  FLUTTER_VERSION_MAJOR=1 FLUTTER_VERSION_MINOR=2 FLUTTER_VERSION_PATCH=28
  FLUTTER_VERSION_BUILD=3100 FLUTTER_VERSION="1.2.28+3100")
target_link_libraries(UserGuardVPN PRIVATE "${E}/flutter_windows.dll.lib" dwmapi)
# The precompiled Dart app validates the filename on startup.
set_target_properties(UserGuardVPN PROPERTIES OUTPUT_NAME karing)
