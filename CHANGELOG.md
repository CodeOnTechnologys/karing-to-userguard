# UserGuard VPN for Windows

## 0.0.02 · 2026-12-24

- Added modern My Profiles cards with enabled status, node counts, expandable server lists and subscription details when available.

- Kept the modern dashboard visible during page transitions and added a matching dark Select Server page with search, flags, protocol labels and live latency badges.

- Updated the Windows x64 payload from Karing 1.2.28+3100 to 1.2.29+3211. The [upstream release](https://github.com/KaringX/karing/releases/tag/v1.2.29.3211) includes dark-mode autocomplete and Persian translation changes.
- Matched Flutter 3.50.4, updated protocol forwarding and plugin registrations, and included Hive compression support. Corrected the ZIP's stale Flutter build number during staging.
- Preserved the dashboard, app ID, profile location and branding. The launcher and installer display 0.0.02. Windows numeric version is 0.0.2.0.
- Added SHA-256 checks for downloads and staged files. The [Windows build](windows/local_runner/README.md) produces a separate runnable pair in `build\package` and Setup in `build\installer`.
- Included the GPL text, Flutter engine and wrapper notices, and the upstream Flutter asset notices. Redistribution review remains open for the private VPN service, other native binaries, corresponding source and upstream naming terms.

### Rollback

Exit UserGuard from the tray and save a private copy of the current profile. Run the previous launcher beside its complete matching runtime, or uninstall the new version and run the previous installer. Restore the pre-upgrade profile only if necessary, with the app closed. Never combine DLLs from different releases.
