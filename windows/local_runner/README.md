# UserGuard VPN for Windows

Use the UserGuard VPN desktop or Start menu shortcut and approve the Windows administrator prompt for TUN. Keep UserGuard VPN.exe beside the UserGuard VPN folder. The original Karing shortcut opens a different installation. Exit via the tray menu before switching apps.

This build combines the UserGuard runner and launcher with the compiled Dart app, service, DLLs and data from [Karing 1.2.29.3211](https://github.com/KaringX/karing/releases/tag/v1.2.29.3211). Keep the internal filename karing.exe. The network adapter and internal settings can still say Karing. The upstream updater does not build this custom runner.

Settings and profiles live in %APPDATA%\UserGuard\UserGuard VPN. They were copied from the original profile once. Future edits are separate. Do not distribute the profile directory.

## Rebuild

Exit the app from the tray. Use Windows x64 with curl.exe, tar.exe, Visual Studio 2026 C++ Build Tools, CMake, Windows SDK, .NET Framework 4.x and Inno Setup 6. Run in PowerShell from the repository root.

    .\windows\local_runner\build.ps1
    .\windows\launcher\build.cmd
    if ($LASTEXITCODE) { throw 'Launcher failed' }
    .\windows\packaging\exe\build-userguard.ps1
    Get-FileHash .\build\installer\UserGuard-VPN-Setup.exe -Algorithm SHA256
    Start-Process '.\build\package\UserGuard VPN.exe' -Verb RunAs

The runner checks SHA-256 digests for build\3211.zip, build\wrapper.zip and build\flutter-release.zip. It downloads missing archives and verifies the Flutter 3.50.4 release DLL against Karing before compiling. The official ZIP has build 3210 in version.json. Staging sets it to 3211 to agree with the executable and tagged pubspec. The runner uses 12 plugin registrations and the protocol handler C API. The new Hive native asset requires hive_ce_zlib.dll.

Each build replaces the generated runtime in build\package from a fresh extraction. Keep personal files outside that directory. Setup checks build\runtime-sha256.json and excludes the separate crash reporting directory. The installer's application ID remains B6900AE9-3975-4BFA-82DE-D2D728ECC2A6.

The local build uses the compiled Flutter payload. Editing Dart files requires the unavailable private source dependencies and a full Flutter build. See LICENSE.md for the upstream license.

## New subscriptions

Open the app with the UserGuard VPN launcher. It stays running with the app and uses Windows accessibility to enable X-HWID once per Add Profile Link form. The switch can be turned off for an individual provider. Wait for the green switch before saving. Existing profile edits retain their saved settings. Imports that skip the form, direct launches of the internal karing.exe, and other Karing versions may not get this default. The launcher does not submit the form or read link values.

## Settings links

The Windows Dart source omits the external links and Notice groups from Settings. New version alerts remain available. The installed Dart runtime still includes Notice. When starting the local app, the launcher clears the eight optional external URLs, including Follow Us and Contact Us, in the UserGuard profile's remote_config.json. This also removes those links from Add Profile and can affect FAQ and Tutorial links elsewhere. The first copy of the original configuration is retained as remote_config.json.before-link-removal in the same directory. The current Windows profile pauses remote configuration refreshes by setting latest_check to 2099-01-01. The compiled app compares this field to the current time. Provider defaults and ruleset locations will stay fixed. App updates and subscription checks have separate schedules. To resume remote configuration, exit UserGuard VPN from the tray, restore remote_config.before-pause.json as remote_config.json in the same profile directory, and reopen the app. A refresh can then restore the links during a session.

## Windows About name

The local Windows launcher displays UserGuard VPN over the original name value in the About page. It uses the accessible heading and name row to locate the value. The precompiled Flutter payload still supplies Karing to accessibility readers and internal APIs. The display label is only active while this app is in the foreground. Build the launcher with windows\launcher\build.cmd and start via UserGuard VPN.exe.
## Modern Windows dashboard

Start UserGuard VPN.exe to show the modern home screen. Choose Classic view for the original controls, including DNS and diversion. Select Modern to return. Restarting the launcher defaults to the modern home screen.

The launcher draws an owned Windows Forms window over the English Flutter home page. It reads connection and traffic labels through Windows accessibility and reads proxy_all from the local settings file. Actions use the underlying Flutter controls. If the launcher cannot identify the home page, the original interface stays available. A runtime update or a language change may affect detection. Rebuild with windows\launcher\build.cmd from the project root after exiting the app.

## Windows setup

After building the launcher and runtime, run .\windows\packaging\exe\build-userguard.ps1 with Inno Setup 6 installed. The output is build\installer\UserGuard-VPN-Setup.exe. Exit UserGuard VPN from the tray before installing or upgrading. Setup installs under Program Files and creates a Start menu shortcut and an optional desktop shortcut for all users. Older per-user shortcuts pointing to the development folder are independent and can take precedence. Check the shortcut target before opening the app.

Uninstall through Windows Settings under Apps. The uninstaller leaves user profiles in AppData. The package excludes the development profile and crash reports. The build script does not sign the installer.

For an isolated packaging check, use -TestInstall and run the resulting TestSetup.exe with /DIR pointing to an empty temporary directory. This variant has a separate per-user uninstall entry and redirects shortcuts to TestMenu and TestDesktop inside that directory. Run unins000.exe in the test directory afterward.

## Select Server

The modern English dashboard and Select Server page share one overlay. ServerPicker.cs reads the visible Flutter rows, protocol and latency cells through Windows accessibility. Flutter still handles search, scrolling and selection. The launcher rechecks each row before forwarding a click because latency tests can reorder results. Use Classic view from the dashboard for the original list and advanced profile controls.

Flags come from country names, emoji and codes in the server labels. Unknown locations use a globe. No location lookup is sent to a network service.

The launcher embeds windows/launcher/Flags.png. To regenerate it from the bundled dash_flags country SVGs, run node windows/launcher/flags.cjs from the project root with Microsoft Edge installed, then rebuild the launcher and installer.

## Home page notices

The Notices shortcut opens the existing Notice page through Settings on the English Windows runtime. Press Back twice to return home. The app supplies messages and read status. Provider messages require a bound provider with a matching subscription. If the launcher cannot locate the Notice row, it leaves Settings open.

## Subscription Info on Home

The launcher checks the first enabled subscription on vpn.userguard.net with a matching /s/ path. While the modern dashboard is running, it reads the announce header using an HTTPS HEAD request with TLS 1.2 and redirects disabled. The launcher checks again after 30 minutes, retries after three minutes on network errors, and keeps the last successful message in memory during a temporary outage. The URL comes from the local profile. No profile is bundled. Select Info to read the full announcement. The separate Notices button opens the original app inbox.


## Windows privacy notice

The launcher sets privacy_policy to a local file URI for data/privacy.html before starting the runtime. The About page and first-run policy link use that setting. The launcher reapplies it at each full launch. A remote configuration refresh during a session can replace the link if refreshes are enabled. New profiles use the current timestamp for their initial configuration check. Existing refresh settings are preserved.

Edit windows/launcher/privacy.html and the English and Chinese summaries in assets/txts before rebuilding. The installer includes the notice through the runtime data folder. The notice describes client behavior only. Verify server retention and reporting arrangements with the operator before making any public commitments.

## Windows release version

The UserGuard VPN launcher and installer display 0.0.02. Their numeric Windows version is 0.0.2.0. Keep the internal karing.exe and Flutter version.json at 1.2.29+3211 to pass the compiled app's startup check. The launcher displays the UserGuard release in the About version row. The upstream updater remains independent.
