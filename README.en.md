<div align="center">
  <img src="assets/kora.svg" width="92" alt="Kora Logo" />
  <h1>Kora</h1>
  <p>A lightweight, zero-dependency, macOS-inspired desktop shell for Windows 11 — safe by default.</p>

  <p>
    <a href="https://github.com/kcccn/Kora/releases"><img src="https://img.shields.io/badge/release-v1.1.1--prerelease-0A84FF?style=flat-square" alt="Release v1.1.1-prerelease" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-30D158?style=flat-square" alt="License MIT" /></a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-5E5CE6?style=flat-square" alt="Platform Windows 10 / 11 x64" />
    <a href="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml"><img src="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml/badge.svg" alt="CI Build & Test" /></a>
    <a href="CONTRIBUTING.md"><img src="https://img.shields.io/badge/PRs-welcome-FF9F0A?style=flat-square" alt="PRs Welcome" /></a>
  </p>

  <p>
    <a href="README.md">简体中文</a> ·
    <a href="README.zh-TW.md">繁體中文</a> ·
    <strong>English</strong> ·
    <a href="README.ja.md">日本語</a> ·
    <a href="README.ko.md">한국어</a>
  </p>

  <p>
    <a href="https://kcccn.github.io/Kora/">Website</a> ·
    <a href="https://github.com/kcccn/Kora/releases/tag/v1.1.1">Download v1.1.1</a> ·
    <a href="CHANGELOG.md">Changelog</a> ·
    <a href="PRIVACY.md">Privacy</a> ·
    <a href="SECURITY.md">Security</a> ·
    <a href="CONTRIBUTING.md">Contributing</a>
  </p>
</div>

<p align="center">
  <img src="assets/after.png" alt="Kora Desktop Preview" width="100%" />
</p>
<p align="center">
  <sub>Interactive before/after comparison available on the <a href="https://kcccn.github.io/Kora/">project website</a>.</sub>
</p>

---

## Why Kora?

Most Windows desktop shells modify registry keys, inject DLLs into `explorer.exe`, or pull in heavy web runtimes. Kora takes the opposite approach:

- **Safe Mode by default** — First launch requires explicit consent; Kora touches zero taskbar settings, writes zero files, and starts zero background processes until you choose to enable them.
- **Zero registry & Win-key breakage** — Never mutates `ABS_AUTOHIDE` / `StuckRects3`, never calls `EnableWindow(false)` on the taskbar (so the `Win` key and Start menu stay intact), and eliminates the Windows 11 Chromium 2px bottom seam.
- **Zero DLL injection & zero NuGet** — Compiled directly from source against inbox `.NET Framework 4.x` (`csc.exe`, `/platform:x64`, `/highentropyva+`).
- **Instant recovery** — Press `Ctrl+Alt+Shift+R` anytime to restore the native taskbar immediately, or run `Kora.exe --restore-taskbar`.
- **Verified locally** — Builds cleanly at `/warn:4 /warnaserror+` with **505/505** regression checks passing.
- **Private & offline** — Zero telemetry, zero analytics, zero cloud sync.

---

## Core Experience

| Component | Highlights |
| --- | --- |
| **Menu Bar & Calendar** | Top bar with active app name, CPU/RAM indicators, battery, network, volume, clock, and monochrome Kora Shell emblem with a streamlined Apple-style menu. Multi-monitor support with per-monitor `ABE_TOP` work-area reservation and a month calendar popover. |
| **Smart Dock** | Pinned and running apps with hover magnification, smart auto-hide, multi-monitor `primary` / `followCursor` placement, and live **DWM multi-window thumbnail previews** (up to 5 windows horizontally per app, with minimize/close actions). |
| **Control Center** | Opaque macOS Sequoia-style dark glass panel featuring hardware **screen brightness** (WMI for laptops, DDC/CI for external monitors), **CoreAudio output device switching**, capsule volume scrubber, and a **now-playing media card** (`WM_APPCOMMAND`, zero keyboard synthesis). |
| **Spotlight Search** | Instant app & system-tool launcher triggered by `Alt+Space`, with CJK IME support, MRU ranking, direct URL/path opening, and customizable hotkeys/search engine. *(Focused strictly on search & launch — no inline calculator.)* |
| **Tray Proxy *(optional)*** | Experimental opt-in `WM_COPYDATA` tray icon capture inside the Menu Bar (disabled by default; zero DLL injection). Supports V4 and legacy V0–V3 click delivery with automatic double-click fallback for apps like WeChat. |

---

## Download & Install

| Option | File / Command | Notes |
| --- | --- | --- |
| **Installer (Recommended)** | `Kora-Setup-v1.1.1-x64.exe` | Per-user Inno Setup 6 installer (`%LOCALAPPDATA%\Programs\Kora`), no UAC prompt, safe uninstaller restores the taskbar before removing files. |
| **Portable ZIP** | `Kora-v1.1.1-win-x64.zip` | Unzip and run `Kora.exe` anywhere. Includes `restore-taskbar.ps1`. |
| **Winget** | Manifests in `packaging/winget/` | Ready for `microsoft/winget-pkgs` submission (schema 1.9). |
| **MSIX / Microsoft Store** | Scaffold in `packaging/msix/` | `AppxManifest.xml`, generated Store PNG assets, and `build-msix.ps1` roadmap package. |

> **SmartScreen & Antivirus Transparency**
> Because v1.1.1 is an unsigned indie open-source release, Windows SmartScreen may show a "Windows protected your PC" warning on first run.
> Every release publishes `SHA256SUMS.txt` and GitHub Actions **build provenance attestation** (`actions/attest-build-provenance`). You can verify the hash, inspect the full source, or compile `Kora.exe` locally in seconds with zero external dependencies.

---

## Taskbar Hiding & Recovery

Kora never modifies `ABS_AUTOHIDE` (`ABM_SETSTATE` / `StuckRects3`) and never disables `Shell_TrayWnd` (`EnableWindow(false)`):

| Mode | Behavior | Registry Writes | Recovery |
| --- | --- | --- | --- |
| **Safe Mode *(default)*** | Native Windows taskbar stays visible and untouched. | None | Not needed |
| **Lightweight Hide** | RAM-only `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)` reclaims bottom space (1–160px) while preserving the `Win` key and eliminating the 2px Chromium bottom seam. | None | Instant restore on exit, toggle, or `Ctrl+Alt+Shift+R` |
| **Guarded Mode** | Same clean RAM-only hide, paired with `session-journal.json`, a `--watchdog` helper process, and live `WorkArea.bottom` recovery across resolution/DPI changes or force-kills. | None | Automatic on exit, force-kill, or next startup |

Secondary monitor taskbars are left completely untouched unless you explicitly opt in to hiding them.

---

## Shortcuts & CLI

| Shortcut / Flag | Action |
| --- | --- |
| `Alt+Space` | Open / close Spotlight (customizable in Settings) |
| `Ctrl+Alt+Shift+R` | Emergency restore native Windows taskbar & return to Safe Mode |
| `Esc` | Dismiss active popover, Spotlight, or Settings window |
| `Alt+F4` | Close active window |
| `Kora.exe --restore-taskbar` | Verify and restore the native Windows taskbar (GUI confirmation) |
| `Kora.exe --restore-taskbar --silent` | Silent verified restore (exit `0` on success, `1` on failure; preserves native `ABS_AUTOHIDE` when no Kora journal exists) |
| `Kora.exe --safe-mode` | Launch with taskbar hiding and tray proxy disabled for this session |
| `Kora.exe --debug` | Enable rotating local debug logs under `%LOCALAPPDATA%\Kora\` |
| `powershell -File restore-taskbar.ps1` | Standalone fallback recovery script (no `Kora.exe` required) |

---

## Build & Test Locally

Requires only Windows 10/11 and the built-in `.NET Framework 4.x` compiler (`csc.exe`):

```powershell
# Build Kora.exe (x64, deterministic, zero NuGet)
powershell -ExecutionPolicy Bypass -File build.ps1

# Compile and run all 505 regression checks
powershell -ExecutionPolicy Bypass -File build.ps1 -Test

# Optional: build Inno Setup 6 installer
iscc /DAppVersion=1.1.1 packaging\installer\Kora.iss

# Optional: build MSIX package (requires Windows SDK makeappx.exe)
powershell -ExecutionPolicy Bypass -File packaging\msix\build-msix.ps1 -Version 1.1.1
```

---

## FAQ

**Why does Windows SmartScreen warn when I open `Kora.exe`?**
New unsigned open-source binaries have no commercial EV certificate reputation yet. Verify `SHA256SUMS.txt`, check the GitHub build attestation, or build directly from source with `build.ps1`.

**Will hiding the taskbar break my `Win` key or leave my desktop stuck if Kora crashes?**
No. Kora keeps `Shell_TrayWnd` enabled so the `Win` key and Start menu continue working, never writes `ABS_AUTOHIDE` to the registry, and pairs Guarded Mode with a `--watchdog` process plus automatic startup recovery from `session-journal.json`.

**How do I uninstall Kora cleanly?**
The Inno Setup uninstaller runs `Kora.exe --restore-taskbar --silent` before deleting application files and asks before removing `%LOCALAPPDATA%\Kora`. For portable use, press `Ctrl+Alt+Shift+R`, quit Kora, and delete the folder.

**Does Kora support multiple monitors and mixed DPI?**
Yes. Menu Bars can appear on all displays with per-monitor work-area reservation, the Dock supports `primary` or `followCursor` placement, and popovers clamp in physical pixels across mixed-DPI displays.

**Why `.NET Framework 4.x` instead of Electron, Tauri, or .NET 8?**
Because `.NET Framework 4.x` ships inbox on Windows 10 and 11. That keeps Kora at a single **~537 KB** executable with near-zero memory footprint and zero bundled runtimes.

---

## AI Collaboration Note

Kora is developed with human-directed architecture, review, and manual verification alongside AI coding assistants for implementation, refactoring, and automated audit passes. Every change is compiled strictly at `/warn:4 /warnaserror+` and verified against the regression suite and real Windows 11 desktop behavior before release.

## Contributing & Community

Contributions, bug reports, and translations are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md) before opening a PR or disclosing a security issue.

## License

Released under the [MIT License](LICENSE).
