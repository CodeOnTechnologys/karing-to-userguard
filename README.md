<p align="center">
  <img src="./assets/images/userguard.png" alt="UserGuard shield" width="96">
</p>

# UserGuard VPN for Windows

**Version 0.0.02 · Windows x64** · [Run locally](#run-the-project-locally) · [Build instructions](#build-on-windows) · [Privacy notice](./windows/launcher/privacy.html) · [License](./LICENSE.md)

UserGuard VPN is a Windows client based on [Karing](https://github.com/KaringX/karing). Choose a server by country and ping, or let **Auto Select** pick one. The dashboard shows the active server, connection time, transfer speeds and traffic totals.

<p align="center">
  <img src="./README_assets/demo/userguard-home.png" width="42%" alt="Disconnected dashboard with Auto Select and the power button">
  &nbsp;
  <img src="./README_assets/demo/userguard-connected.png" width="42%" alt="Connected dashboard with a Japanese server, traffic counters and a sample provider announcement">
</p>

<p align="center"><em>Dashboard previews use sample data.</em></p>

## Run the project locally

Run the generated pair in `build\package`. Exit any running copy of UserGuard VPN or Karing from the tray first. An existing window or an older root-level launcher may still show 0.0.01.

Double-click **UserGuard VPN.exe** in `build\package`, or open PowerShell in the folder containing `pubspec.yaml` and run

```powershell
Start-Process -FilePath '.\build\package\UserGuard VPN.exe' -Verb RunAs
```

Approve the Windows administrator prompt for TUN mode. The UserGuard VPN dashboard should open. To connect, follow steps 3 and 4 under [Install and connect](#install-and-connect).

If you cloned the repository, the generated launcher and runtime are excluded from Git. Follow [Build on Windows](#build-on-windows) first. The usual `flutter run -d windows` command requires the private `../vpn-service/` dependency, which is missing from this checkout.

## Install and connect

You need a Windows x64 PC and a VPN subscription or server profile. The installer includes no subscription credentials.

1. To install on another Windows x64 PC, copy only `build\installer\UserGuard-VPN-Setup.exe` to that PC. You can also check **Releases** for a published installer or [build one](#build-on-windows). Version 0.0.02 is unsigned, so Windows may show an unknown publisher warning.
2. Exit any running copy of Karing or UserGuard VPN from the system tray. Run Setup and open **UserGuard VPN** from the Start menu. The launcher requests administrator access for TUN mode.
3. Select **Add profile → Add Profile Link**, paste your subscription URL and review **X-HWID** before saving. The launcher enables it by default on this form. Turn it off if you do not want to send a device identifier to your provider.
4. Open **Current server** to compare ping times or keep **Auto Select**. Press the power button and wait for **Connected**.

## Dashboard controls

| Control | What it does |
| --- | --- |
| **Current server** | Opens Select Server. The total counts nodes in enabled profiles and stays visible while you search or scroll. Choose Auto Select or pick a server manually. Click a ping badge to retest latency. Flags are inferred from labels and may differ from the physical location. |
| **My profiles** | The home card shows the saved expiry date for the selected server’s profile, or the only enabled profile with nodes. If the date is unavailable or the match is ambiguous, the card omits it. Open the card to review profiles, choose **Show nodes**, or access **Classic tools** for editing and sharing. |
| **Rule / Global** | Uses your routing rules or sends proxied traffic through the selected server. |
| **Info** | Shows a supported UserGuard subscription announcement when available. Select the card to read the full message. |
| **Notices** | Opens the app inbox, including announcements from a linked provider. |
| **Classic view** | Opens the original controls for TUN, DNS and advanced routing. Select **Modern** to return. |

If the dashboard is missing, launch `UserGuard VPN.exe` and use the English interface. The launcher relies on Windows accessibility labels in the matching Flutter runtime. Running the internal `karing.exe` directly bypasses the dashboard.

## Privacy and local data

Keep subscription URLs, credentials, private keys and profile exports out of public issues and commits. Redact them from logs and screenshots before sharing.

The dashboard checks the first supported, enabled UserGuard subscription for announcements using an HTTPS HEAD request. It can do this while disconnected, normally every 30 minutes. This check uses the private subscription URL and omits X-HWID. Disable or remove the matching profile to stop checks for that link.

- Review **Application Improvement Data** under **Settings → About** to control diagnostic reporting.
- Uninstall through **Windows Settings → Apps**. Profiles and backups remain in `%APPDATA%\UserGuard\UserGuard VPN`.
- Read the [Windows privacy notice](./windows/launcher/privacy.html) for details about DNS, routing, diagnostics and data removal.

## Build on Windows

**This repository supports rebuilding the Windows runner, launcher and installer.** A full Flutter build requires private dependencies absent from this source tree. The Windows build reuses the compiled Flutter payload, plugins and VPN service from Karing `1.2.29+3211`. Editing Dart files alone will not change that payload.

### First build from a fresh checkout

Install the following dependencies on the build PC.

- Windows PowerShell, curl.exe and tar.exe to fetch the official Karing ZIP and Flutter 3.50.4 Windows build artifacts
- Visual Studio 2026 Build Tools with the C++ desktop workload, Windows SDK and CMake
- The .NET Framework 4.x C# compiler and Inno Setup 6

Exit UserGuard VPN from the system tray. Run these commands in PowerShell from the repository root.

```powershell
.\windows\local_runner\build.ps1
.\windows\launcher\build.cmd
if ($LASTEXITCODE) { throw 'Launcher build failed' }
.\windows\packaging\exe\build-userguard.ps1
Get-FileHash .\build\installer\UserGuard-VPN-Setup.exe -Algorithm SHA256
```

Keep `UserGuard VPN.exe` beside the generated `UserGuard VPN\` directory when testing locally. The installer is written to `build\installer\UserGuard-VPN-Setup.exe`. See the [Windows build notes](./windows/local_runner/README.md) for packaging tests and runtime details.

### Rebuild after editing the launcher

If the generated `UserGuard VPN` runtime folder is already present, you can test changes to the C# dashboard and launcher without reinstalling Karing. Exit the app from the tray, then run these commands from the project root in PowerShell.

```powershell
.\windows\launcher\build.cmd
if ($LASTEXITCODE) { throw 'Launcher build failed' }
Start-Process -FilePath '.\build\package\UserGuard VPN.exe' -Verb RunAs
```

To distribute the changes, exit the app and run `.\windows\packaging\exe\build-userguard.ps1` again.

### Troubleshooting startup

- **Invalid version** — The launcher and installer display `0.0.02`. The internal `UserGuard VPN\karing.exe` must report `1.2.29+3211`, and `UserGuard VPN\data\flutter_assets\version.json` must contain version `1.2.29` and build number `3211`. Rebuild with the matching Karing release or reinstall the corrected package.
- **Runtime missing** — Keep the generated folder beside the launcher. If you only have the installer, run Setup and use the Start menu shortcut.
- **Runtime file changed** — Exit UserGuard and repeat all three build commands. The installer checks staged files against `build\runtime-sha256.json`.

## Distribution status

This unsigned build is for local validation. Before distribution, confirm rights for the VPN service, native plugins and Microsoft runtime files, and provide corresponding source as required. Retain the upstream notices and naming restriction. See the [upgrade notes](./CHANGELOG.md).

## Credits and license

UserGuard VPN builds on [Karing](https://github.com/KaringX/karing), [Flutter](https://flutter.dev/) and [sing-box](https://github.com/KaringX/sing-box). The original Karing source is copyright © 2024 nebula and is licensed under the [GNU GPL version 3 or later](./LICENSE.md). Third-party components retain their respective licenses.
