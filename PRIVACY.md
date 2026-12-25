# Kora Privacy Policy

**Last updated:** 2026-04  
**Applies to:** Kora for Windows (`Kora.exe`, open-source MIT-licensed desktop shell)

Kora is designed from the ground up to be **local-first, transparent, and zero-telemetry**. You can inspect every line of source code and build the executable yourself using the built-in Windows .NET Framework 4.x compiler.

---

## 1. Zero Telemetry & Zero Data Collection

Kora does **not** collect, track, sell, or transmit any personal data, usage analytics, crash reports, device identifiers, keystrokes, search history, window titles, or screenshots.

- **No analytics SDKs or third-party libraries** (zero NuGet packages).
- **No background network traffic** on startup or during normal operation.
- **No account required.**

---

## 2. User-Initiated Network Requests Only

Kora only touches the network when you explicitly trigger one of these actions:

1. **Spotlight Web Search:** When you choose a web search result in Spotlight, Kora opens your default web browser to the search engine you configured (`Bing`, `Google`, `DuckDuckGo`, or `Baidu`) with your query.
2. **Manual Update Check:** Only when you explicitly click **Check for Updates** in **Settings → About & Diagnostics**, Kora sends a single unauthenticated HTTPS `GET` request to the public GitHub Releases API (`https://api.github.com/repos/kcccn/Kora/releases/latest`) to check the latest version tag. No user or machine identifier is attached.
3. **Documentation & Repository Links:** Clicking links to GitHub, the project website, or this privacy policy opens your default browser.

---

## 3. Safe by Default — System & Screen Access

On first launch, Kora shows an interactive onboarding dialog and defaults to **Safe Mode (Zero System Changes)**:

- **Native Taskbar:** Untouched by default. Hiding the primary taskbar is explicit opt-in; secondary monitor taskbars are never hidden unless you explicitly enable that option.
- **System Tray Proxy (`TrayProxyEnabled`):** **OFF by default.** Kora does not intercept or proxy system tray icons unless you explicitly opt in. Kora never injects DLLs into `explorer.exe` and never synthesizes global keyboard input (`keybd_event`).
- **Adaptive Top-Bar Color Sampling (`AdaptiveColorSampling`):** **OFF by default.** If you explicitly enable it in Settings, Kora samples a 1-pixel horizontal strip below the menu bar of the active maximized window purely in RAM to compute a single median tint color. Sampled pixels are discarded immediately and are never saved, logged, or transmitted.
- **Debug Log Redaction (`RedactTrayTooltips`):** **ON by default.** When debug logging is enabled, third-party tray tooltip text (which may contain message previews or account names) is redacted to length metadata only. Debug logs are stored locally and rotated automatically at 2 MB (at most one `.1` backup).

---

## 4. Local Files & Registry Footprint

If you cancel the first-run onboarding dialog, Kora exits immediately **without writing any files or registry values**.

When running normally, Kora stores all local state exclusively inside `%LOCALAPPDATA%\Kora\`:

| File | Purpose | When Created |
| :--- | :--- | :--- |
| `settings.json` / `settings.json.bak` | Your preferences, pinned Dock apps, and local Spotlight MRU list | When you confirm onboarding or change settings |
| `session-journal.json` | Records active taskbar-hiding session for verified crash recovery | Only when taskbar hiding is enabled |
| `original-taskbar-state.txt` | Legacy/backup snapshot of Windows taskbar state before hiding | Only when Kora-managed auto-hide is enabled |
| `kora-debug.log` / `tray-debug.log` (and `.1`) | Local diagnostic logs (rotated at 2 MB) | Only when you enable Debug Logging or run `--debug` |

**Windows Registry:**
- **Default Safe Mode:** Zero registry writes.
- **Launch at Windows Login (Opt-in):** Only when explicitly enabled in Settings, Kora adds a single string value named `Kora` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Disabling it (or purging local data) removes this value immediately.
- **Taskbar Hiding (Opt-in):** Both taskbar-hiding modes (**Lightweight Hide** and **Guarded Mode**) hide the taskbar purely via RAM-only `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)` with **zero** `ABS_AUTOHIDE` / `StuckRects3` registry writes and **zero** `EnableWindow(..., false)` calls (keeping the Windows 11 `Win` key working). On exit, panic restore (`Ctrl + Alt + Shift + R`), `Kora.exe --restore-taskbar [--silent]`, or `restore-taskbar.ps1`, Kora restores taskbar visibility and `WorkArea.bottom` cleanly.

---

## 5. Your Control, Diagnostics & Clean Removal

- **Live Trust Center:** Open **Settings → System & Trust Center** at any time (or relaunch `Kora.exe`) to inspect every active integration, restore Windows defaults immediately, or export a local redacted diagnostics report.
- **Instant Panic Restore:** Press `Ctrl + Alt + Shift + R` at any time, or run `Kora.exe --restore-taskbar`, to revert to native Windows defaults immediately.
- **Complete Removal:** Click **Purge Local Data before Uninstall** in **Settings → System & Trust Center** to delete all local settings, journals, logs, and the optional autostart registry entry, then delete `Kora.exe`.

---

## 6. Contact & Verification

- Source code & issue tracker: <https://github.com/kcccn/Kora>
- Official releases include `SHA256SUMS.txt` and GitHub build provenance attestations (`actions/attest-build-provenance`).

---

## 隐私声明（简体中文摘要）

- **零遥测、零追踪**：Kora 不收集、不上传任何使用统计、崩溃日志、搜索记录、窗口标题或屏幕内容，无任何第三方依赖与后台联网请求。
- **仅在用户主动操作时联网**：仅在您于 Spotlight 主动发起网页搜索、在设置页手动点击“检查更新”（访问 GitHub Releases 公开接口）或点击外部链接时才发起网络访问。
- **默认安全模式（零系统改动）**：首次启动需经引导确认；取消引导不写入任何文件。默认不隐藏原生任务栏、不启用托盘代理、不启用屏幕颜色采样，不向 `explorer.exe` 注入任何代码。
- **默认日志脱敏与本地存储**：所有配置和可选日志仅保存在 `%LOCALAPPDATA%\Kora\`；开启调试日志时默认对第三方托盘提示文案脱敏（仅记录长度）并在 2 MB 自动轮转。
- **随时一键还原与彻底清理**：随时可按 `Ctrl + Alt + Shift + R` 或运行 `Kora.exe --restore-taskbar` 还原原生任务栏；可在“设置与信任中心”一键清理全部本地数据与可选开机自启项。
