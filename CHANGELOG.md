# Changelog / 更新日志

All notable changes to Kora are documented in this file.  
Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

---

## [1.1.1] - 2026-12-25 *(Pre-release)*

### Fixed
- **Zero `ABS_AUTOHIDE` / zero 2px bottom seam**: Removed `ABM_SETSTATE` (`ABS_AUTOHIDE`) mutation from `TryHideTaskbar`. Both taskbar-hiding modes now hide via `SW_HIDE` + RAM-only `SPI_SETWORKAREA(fWinIni=0)` reclaiming the full taskbar height (`1..160px`) while preserving `MenuBarWindow`'s top AppBar and avoiding the Windows 11 Chromium/Electron 2px gray bottom seam.
- **Preserved Windows `Win` key**: Removed `EnableWindow(..., false)` from `TryHideTaskbar` and `EnsureTaskbarHidden` so Explorer's `Shell_TrayWnd` stays `Enabled=True` for Start menu and `Win` key shortcuts (restore paths still re-enable any taskbar disabled by older builds).
- **Crash, CLI & resolution-change `WorkArea` recovery**: Tracked `_savedWorkAreaBounds` alongside `_savedWorkArea` to prevent stale `WorkArea.bottom` values across resolution/DPI/monitor hot-plugs, and added live bottom-docked taskbar `WorkArea.bottom` recovery (`1..160px` height guard) to both `NativeMethods.Taskbar.cs` and `restore-taskbar.ps1` for fresh-process restores.
- **WeChat & legacy tray single-click reliability**: Improved `TrayInterceptor` left-click fallback scheduling so legacy V0–V3 tray icons activate reliably without losing clicks.
- **Dock fullscreen activation**: Fixed Dock window activation edge cases when bringing fullscreen/occluded windows to the foreground.
- **Dock & AppIndexer polish**: Ensured `RefreshActiveMonitorWorkArea()` runs unconditionally on the periodic sync tick in `DockWindow.cs`, and fixed the `"Windows PowerShell"` builtin guard in `AppIndexer.cs`.
- **UI copy alignment**: Removed misleading `"enable Windows Auto-Hide"` links/tooltips from `OnboardingWindow.cs` and `SettingsWindow.cs`, aligning both segmented options to accurately reflect **Lightweight Hide (`轻量隐藏`)** vs. **Guarded Mode (`守护接管`)**; cleaned up dead code left from the removed links.

### Changed
- **Brand Menu Shell emblem**: Polished the Kora Brand menu icon styling in the Menu Bar.
- **Non-blocking Control Center audio writes**: Moved CoreAudio volume/mute reads and writes off the WPF UI thread into a single ordered, coalesced `ThreadPool` worker (`_pendingVolOps` + `_volumeWriteGen`) with instant optimistic UI updates.
- **Community & multilingual docs**: Added 5-language READMEs (`zh-CN`, `zh-TW`, `en`, `ja`, `ko`), `CONTRIBUTING.md`, `SECURITY.md`, and `CHANGELOG.md`.

### Tests
- Expanded regression suite (`build.ps1 -Test`) to **505/505 passing checks** at strict `/warn:4 /warnaserror+`, including `RectsEqual`, `TryComputeRestoredBottomWorkArea`, and static safety assertions.

---

## [1.1.0] - 2026-12-25 *(Pre-release)*

### Added
- **Multi-monitor support**: Optional Menu Bar across all connected displays (`MenuBarAllMonitors`) and Primary / Follow-Cursor Dock placement (`DockMonitorMode`), plus mixed-DPI `SetWindowPos` and `WM_DPICHANGED` handling across all popovers and Spotlight.
- **Menu Bar Calendar popover (`CalendarPopupWindow`)**: Clicking the Menu Bar clock opens a dark Sequoia month calendar with prev/next navigation, Today pill, keyboard navigation (`PageUp`/`PageDown`/`Home`), and `Date & Time…` shortcut.
- **Dock multi-window live DWM previews (`DockPreviewWindow`)**: Hovering a running app shows up to 5 live DWM window thumbnail cards with one-click activation and close buttons, minimized placeholders, and zero thumbnail handle leaks.
- **Upgraded Control Center**: Added native display brightness control (laptop WMI + external monitor DDC/CI keyed per physical monitor), inline CoreAudio output device switcher, and native `WM_APPCOMMAND` media playback controls (zero `keybd_event`).
- **Distribution & CI release pipeline**: Added per-user Inno Setup 6 installer & safe uninstaller (`packaging/installer/Kora.iss`, bilingual `en-US`/`zh-CN`, `--restore-taskbar --silent` pre-uninstall hook, exact-path `HKCU\Run\Kora` cleanup), Microsoft Store MSIX scaffold & Store PNG asset generator (`packaging/msix/`), Winget 1.9.0 manifests (`packaging/winget/`), `packaging/DISTRIBUTION.md`, and upgraded `.github/workflows/ci-release.yml` with `SHA256SUMS.txt` and `actions/attest-build-provenance@v2`.

### Fixed
- **Safe-Mode silent uninstall**: `--restore-taskbar --silent` preserves user-enabled Windows Auto-Hide when no Kora journal or backup exists.
- **CLI restore mutex race**: `RunCliRestoreTaskbar` retries single-instance mutex acquisition and only removes recovery journals when holding the mutex.
- **Spotlight cursor monitor targeting**: `ShowCentered()` opens on the monitor under the user's cursor.

### Tests
- Expanded regression suite to **493/493 passing checks** at `/warn:4 /warnaserror+`.

---

## [1.0.0] - 2026-12-24

### Added
- Initial public release of Kora — lightweight, zero-dependency, zero-telemetry native C# / WPF macOS-inspired desktop shell for Windows 10 / 11.
- First-run onboarding gate defaulting to **Safe Mode** (zero system changes on start or cancel).
- Translucent top **Menu Bar** (`SHAppBarMessage` `ABE_TOP`), 60fps auto-hiding **Dock**, **Control Center**, **Spotlight** search (apps, MRU, URLs, paths, system commands, web search — no inline calculator), optional opt-in **Tray Proxy**, and **Settings & Trust Center**.
- Instant recovery via `Ctrl + Alt + Shift + R`, `Kora.exe --restore-taskbar`, and standalone `restore-taskbar.ps1`.
- Complete `PRIVACY.md` policy and single-command local build via `build.ps1`.
