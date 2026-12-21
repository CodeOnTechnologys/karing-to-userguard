#include "flutter/generated_plugin_registrant.h"
#include <windows.h>
#include <flutter_plugin_registrar.h>
#include <cstdlib>

// Use the matching release's Flutter plugin DLLs alongside the runner.
void RegisterPlugins(flutter::PluginRegistry* registry) {
  using Register = void (*)(FlutterDesktopPluginRegistrarRef);
  auto add = [&](const wchar_t* dll, const char* symbol, const char* name) {
    HMODULE plugin = LoadLibraryExW(dll, nullptr,
        LOAD_LIBRARY_SEARCH_APPLICATION_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    auto entry = plugin ? reinterpret_cast<Register>(GetProcAddress(plugin, symbol)) : nullptr;
    if (!entry) {
      MessageBoxW(nullptr, dll, L"UserGuard VPN - missing Windows plugin", MB_ICONERROR);
      std::exit(EXIT_FAILURE);
    }
    entry(registry->GetRegistrarForPlugin(name));
  };
#define PLUGIN(dll, name) add(L##dll L".dll", #name "RegisterWithRegistrar", #name)
  PLUGIN("build_info_windows_plugin", BuildInfoWindowsPluginCApi);
  PLUGIN("connectivity_plus_plugin", ConnectivityPlusWindowsPlugin);
  PLUGIN("file_selector_windows_plugin", FileSelectorWindows);
  PLUGIN("flutter_inappwebview_windows_plugin", FlutterInappwebviewWindowsPluginCApi);
  PLUGIN("flutter_secure_storage_windows_plugin", FlutterSecureStorageWindowsPlugin);
  PLUGIN("open_dir_windows_plugin", OpenDirWindowsPluginCApi);
  PLUGIN("permission_handler_windows_plugin", PermissionHandlerWindowsPlugin);
  PLUGIN("protocol_handler_plugin", ProtocolHandlerPlugin);
  PLUGIN("screen_capturer_windows_plugin", ScreenCapturerWindowsPluginCApi);
  PLUGIN("screen_retriever_windows_plugin", ScreenRetrieverWindowsPluginCApi);
  PLUGIN("share_plus_plugin", SharePlusWindowsPluginCApi);
  PLUGIN("url_launcher_windows_plugin", UrlLauncherWindows);
  PLUGIN("vpn_service_plugin", VpnServicePlugin);
  PLUGIN("window_manager_plugin", WindowManagerPlugin);
}
