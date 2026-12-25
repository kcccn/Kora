# Contributing to Kora / 参与贡献

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

Thank you for helping make Kora safer, cleaner, and faster for Windows desktop users!  
感谢你参与 Kora 的开发与反馈——让更多 Windows 用户拥有轻盈、透明、可随时还原的桌面体验。

---

## Quick Start (English)

### Prerequisites
- Windows 10 or Windows 11 (x64)
- Built-in **.NET Framework 4.x** (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) — **zero NuGet packages or Visual Studio SDK required**

### Build & Verify
```powershell
# Compile Kora.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Run full regression test suite (505/505 checks in bin\Kora.Tests.exe)
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

### Coding & Safety Rules (Required for PRs)
1. **Strict C# 5 syntax only**: Kora compiles with the inbox .NET Framework 4.x `csc.exe`. Do **not** use C# 6+ syntax (`$"..."`, `?.`, `nameof`, expression-bodied members, `out var`, pattern matching, tuples, local functions).
2. **Forbidden APIs & dependencies**: Never introduce `WScript.Shell`, `Shell.Application`, `keybd_event`, `dynamic`, `Microsoft.CSharp.dll`, third-party NuGet dependencies, or DLL injection into `explorer.exe`.
3. **Zero unintended OS mutations**: Safe Mode must stay untouched by default. Never mutate `ABS_AUTOHIDE` / `StuckRects3` or call `EnableWindow(..., false)` on `Shell_TrayWnd` (which breaks the Windows 11 `Win` key and introduces a 2px bottom seam on maximized Chromium/Electron windows). Always keep `Kora.exe --restore-taskbar` working cleanly.
4. **Taskbar safety during testing**: Never blindly `Stop-Process -Force` a running `Kora.exe` that has hidden the taskbar without restoring it first. Always run:
   ```powershell
   Start-Process .\Kora.exe -ArgumentList "--restore-taskbar","--silent" -Wait
   ```
   (Or use `restore-taskbar.ps1` if `Kora.exe` has already been removed.)
5. **Strict warnings & tests**: Verify your changes compile cleanly at `/warn:4 /warnaserror+` and pass `build.ps1 -Test` with 100% green checks.
6. **Spotlight scope**: Keep Spotlight focused on apps, commands, paths, URLs, and web search — do **not** add an inline math calculator.

### Pull Request Checklist
- [ ] Focused diff addressing a single bug, feature, or doc improvement
- [ ] Strict C# 5, zero forbidden APIs, zero third-party dependencies
- [ ] `build.ps1` succeeds with 0 errors and 0 warnings
- [ ] `build.ps1 -Test` passes (add tests in `tests/Regression.cs` for new logic or bug fixes)
- [ ] Bilingual `zh-CN` / `en-US` UI strings updated when changing user-facing text
- [ ] Native Explorer taskbar verified visible and enabled after any live manual testing

---

## 贡献指南（简体中文摘要）

1. **零额外开发环境**：仅需 Windows 10 / 11 自带的 .NET Framework 4.x 编译器，无需安装 Visual Studio 或 NuGet 包。
2. **严格 C# 5 语法**：禁止使用 C# 6+ 语法（如字符串插值 `$"..."`、`?.`、`nameof`、`out var` 等），以保证任何人都能通过 `build.ps1` 一键编译。
3. **安全红线**：禁止引入 `WScript.Shell`、`Shell.Application`、`keybd_event`、`dynamic`、`Microsoft.CSharp.dll` 或任何对 `explorer.exe` 的注入；禁止写入 `ABS_AUTOHIDE` / `StuckRects3` 或对任务栏调用 `EnableWindow(..., false)`（避免破坏 `Win` 键与引发 2px 底部缝隙）。
4. **测试前安全恢复任务栏**：调试或重编前若 `Kora.exe` 正在运行，请先执行 `.\Kora.exe --restore-taskbar --silent`，不要盲目强杀进程。
5. **提交前必跑**：确保 `powershell -ExecutionPolicy Bypass -File .\build.ps1` 与 `powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test`（505/505）全部通过，且新增逻辑附带回归测试。
6. **问题反馈（Issues）**：提交 Bug 时请附带 Windows 版本、显示器分辨率/缩放比例、重现步骤，以及在“设置 → 关于与诊断”中导出的**脱敏诊断报告**（请勿上传个人敏感信息）。
