# Kora

Kora 是用原生 C# / WPF 编写的 Windows 10 / 11 仿 macOS 桌面外壳，**零第三方依赖、零遥测、默认零系统改动（Safe Mode）**，可直接使用 Windows 内置 .NET Framework 4.x 在本地一键编译验证。

## 安装与分发

- **推荐：正式安装包（免管理员权限 / 零 UAC 弹窗）**：从 [GitHub Releases](https://github.com/kcccn/Kora/releases) 下载 `Kora-Setup-<tag>-x64.exe`（基于 Inno Setup 6），默认安装到 `%LOCALAPPDATA%\Programs\Kora`，桌面快捷方式与开机自启均默认不勾选；卸载前自动静默执行 `Kora.exe --restore-taskbar --silent` 还原原生任务栏，并由用户自主决定是否清理 `%LOCALAPPDATA%\Kora` 配置目录。
- **绿色便携版**：从 [GitHub Releases](https://github.com/kcccn/Kora/releases) 下载 `Kora-<tag>-win-x64.zip` 解压即用。
- **Winget（发布至 `microsoft/winget-pkgs` 后可用）**：清单位于 [`packaging/winget/`](packaging/winget/)，收录后可直接执行 `winget install kcccn.Kora`。
- **Microsoft Store / MSIX**：完整 MSIX 清单、多分辨率图标生成脚本与打包脚本位于 [`packaging/msix/`](packaging/msix/)，发布流程详见 [`packaging/DISTRIBUTION.md`](packaging/DISTRIBUTION.md)。

## 安全默认与信任架构

- **首次启动引导（无静默接管）**：首次运行会先弹出引导界面，默认选中 **轻量体验模式（Safe Mode）**——仅展示顶部菜单栏、底部 Dock 与 Spotlight，**不隐藏原生任务栏、不写入注册表、不启动后台守护进程、不接管系统托盘**。点击取消会立即退出且不写入任何文件。
- **实时设置与信任中心 (`SettingsWindow`)**：可随时通过顶部品牌菜单、Dock 右键菜单、托盘菜单或再次双击 `Kora.exe` 打开，包含 4 个标签页：
  - **常规**：语言切换（自动 / 简体中文 / English）、显式可选开机自启（仅写入/移除 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Kora`）、Spotlight 快捷键自定义与实时冲突检测、默认网页搜索引擎（Bing / Google / DuckDuckGo / Baidu）。
  - **外观与 Dock**：菜单栏开关与**全显示器菜单栏 (`MenuBarAllMonitors`)**、顶部工作区预留 (`SHAppBarMessage` `ABE_TOP`)、自适应顶部栏取色（默认关闭）、Dock 开关与**多显示器位置模式（主屏 / 跟随鼠标所在屏幕）**、**Dock 多窗口实时预览开关 (`DockWindowPreviews`)**、智能自动隐藏、悬停放大、图标基准尺寸（36–56 DIPs）及重置默认固定应用。
  - **系统与信任中心**：实时展示主/副屏任务栏、AppBar、托盘代理、全局快捷键、守护进程与本地文件状态；支持一键恢复 Windows 原状、退出并彻底还原、重置全部设置、卸载前一键清理全部本地数据；若检测到异常退出的会话日志，下次启动会自动保持安全模式并展示崩溃恢复横幅。
  - **关于与诊断**：版本与 MIT 协议、手动检查更新（仅在用户点击时访问 GitHub Releases API）、调试日志与托盘提示默认脱敏开关、导出脱敏诊断报告。
- **两种可选任务栏隐藏方式（均需用户显式开启）**：
  - **配合 Windows 原生自动隐藏（推荐，零注册表写入）**：仅在内存中临时隐藏主屏任务栏，不改写系统 `ABM_SETSTATE` / `StuckRects3`。
  - **由 Kora 临时接管并启用守护恢复（显式可选）**：记录 `%LOCALAPPDATA%\Kora\session-journal.json` 与状态快照，启动 `--watchdog` 守护进程，在退出或崩溃后校验恢复主屏任务栏状态。
  - **副屏任务栏保护**：默认绝不隐藏副屏任务栏，除非在信任中心显式勾选。
- **低侵入原生实现**：不向 `explorer.exe` 注入 DLL，不使用 `WScript.Shell`、`Shell.Application` 或全局 `keybd_event` 模拟按键；所有应用索引、媒体控制（`WM_APPCOMMAND`）与硬件控制均采用原生 Win32 / COM / WMI / DDC-CI 接口；自适应屏幕采样与实验性系统托盘代理默认关闭。

## 核心特性

- **多显示器顶部毛玻璃菜单栏与日历弹窗 (`MenuBarWindow` + `CalendarPopupWindow`)**
  - 原生 Win32 `SHAppBarMessage` (`ABE_TOP`) 停靠并支持在全部已连接显示器上独立显示菜单栏（可在设置中随时开关），自动为桌面图标和最大化窗口留出顶部空间
  - 实时显示当前前台应用、CPU / 内存占用胶囊、网络状态、主音量（支持点击静音与滚轮调节）、电量、日期时间与 Kora 品牌菜单
  - **日历弹窗**：点击菜单栏时间弹出月历卡片，支持上/下月切换、快速回到今日与今日高亮
- **多显示器智能自动隐藏 Dock 与多窗口 DWM 预览 (`DockWindow` + `DockPreviewWindow`)**
  - 60fps 抛物线鼠标悬停放大动画、悬浮提示气泡、运行中应用白点指示、点击切换/最小化/恢复窗口
  - **多窗口 DWM 实时预览**：鼠标悬停在运行中应用图标上时，通过原生 Windows DWM Thumbnail API 展示该应用的多个实时窗口缩略图，支持直接点击切换或单独关闭窗口
  - **多显示器支持**：可选择仅在主显示器展示，或自动跟随鼠标移动到当前显示器底边弹出；前台窗口遮挡对应屏幕 Dock 时智能收起
  - 支持右键**固定到 Dock / 取消固定 / 左右排序 / 清空废纸篓（调用系统确认对话框）**，配置持久化保存在 `%LOCALAPPDATA%\Kora\settings.json`（原子写入 + `.bak` 损坏恢复）
- **原生风格控制中心与可选托盘浮窗 (`ControlCenterWindow` + `TrayPopupWindow`)**
  - **屏幕亮度调节**：原生支持笔记本内屏（WMI `WmiMonitorBrightnessMethods`）与外接显示器（Win32 DDC/CI `dxva2.dll`）实时调节
  - **音频输出设备切换与音量条**：通过原生 CoreAudio COM 接口即时切换扬声器/耳机等默认播放设备，配自绘胶囊音量条（缓存 + 节流拖动）
  - **媒体播放控制**：显示当前媒体窗口信息，并通过原生 `WM_APPCOMMAND` 控制播放/暂停与上一曲/下一曲（零 `keybd_event`）
  - 统一深色圆角卡片含网络/蓝牙快捷磁贴、CPU/内存状态与 Kora 设置入口；默认安全模式下不接管原生托盘，仅当用户在信任中心显式启用实验性托盘代理时通过零注入 `WM_COPYDATA` 代理收纳后台图标
- **Spotlight 聚焦搜索 (`SpotlightWindow`)**
  - 默认按 `Alt + Space`（可在设置中更换或关闭）快速搜索已安装应用、本地 MRU 常用项、直接打开网址（`http://` / `https://`）或本地路径、执行内置 Kora 与系统命令（设置、信任与恢复中心、锁屏、睡眠、清空废纸篓），以及通过所选搜索引擎进行网页搜索

## 快捷键与应急恢复

| 快捷键 / 命令 | 功能 |
| :--- | :--- |
| `Alt + Space`（可自定义） | 打开 / 关闭 Spotlight 聚焦搜索 |
| `Ctrl + Alt + Shift + R` | **全局紧急恢复**：立即还原原生任务栏、停止托盘代理与守护进程、切回安全模式并打开信任中心 |
| `Esc` | 关闭当前弹出的搜索框 / 日历 / 控制中心 / 托盘浮窗 / 窗口预览 |
| `Alt + F4` | 隐藏当前获得焦点的 Kora 窗口；完全退出请使用菜单中的“退出 Kora” |
| `.\Kora.exe --restore-taskbar` | **内置命令行一键恢复**：无需 PowerShell 执行策略绕过，直接校验并还原原生任务栏与清理残留会话日志（附加 `--silent` 可用于卸载程序无弹窗静默还原） |
| `.\Kora.exe --safe-mode` | 以安全模式启动（本次不隐藏任务栏、不启用托盘代理与屏幕采样，不覆盖已保存配置） |
| `.\Kora.exe --debug` | 启用本地调试日志（2 MB 自动轮转，默认对第三方托盘提示脱敏） |

如仍需外部脚本应急恢复，仓库同时保留独立脚本：

```powershell
powershell -ExecutionPolicy Bypass -File .\restore-taskbar.ps1
```

## 隐私与可验证发布

- **完整隐私政策**：详见 [PRIVACY.md](PRIVACY.md)（零遥测、零静默联网、本地数据清单与一键清理说明）。
- **安全构建与校验**：CI 使用 `/platform:x64 /highentropyva+`（在编译器支持时附加 `/deterministic`）编译并附带完整 PE 版本信息；GitHub Releases 自动发布 `Kora-Setup-<tag>-x64.exe`、`Kora-<tag>-win-x64.zip`、`Kora-<tag>-x64.msix`、`Kora.exe`、`SHA256SUMS.txt` 以及 `actions/attest-build-provenance` 构建溯源证明。

## 快速构建、打包与运行

需要 Windows 10 / 11（内置 .NET Framework 4.x，无需安装额外 SDK 或 NuGet 包即可编译运行）：

```powershell
# 编译生成 Kora.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 启动（首次运行展示引导界面，默认安全模式）
.\Kora.exe

# 安全模式临时启动
.\Kora.exe --safe-mode

# 本地构建 Inno Setup 安装包（需安装 Inno Setup 6）
iscc /DAppVersion=1.1.0 .\packaging\installer\Kora.iss

# 本地生成商店图标并构建 MSIX 包（需 Windows 10/11 SDK）
powershell -ExecutionPolicy Bypass -File .\packaging\msix\generate-store-assets.ps1
powershell -ExecutionPolicy Bypass -File .\packaging\msix\build-msix.ps1 -Version v1.1.0 -StoreUpload
```

## 运行回归测试

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

测试生成并运行 `bin\Kora.Tests.exe`，不会覆盖 `Kora.exe`。回归测试覆盖配置原子写入 / 损坏隔离 / `.bak` 恢复 / 前向 schema 兼容、多显示器几何计算、日历月历网格与 DWM 缩略图布局、媒体标题解析、本地化切换、安全模式默认值、零注册表与显式任务栏隐藏/恢复、`SessionJournal`、应用索引与启动参数、Spotlight 网页搜索与命令、以及窗口生命周期。

## AI 工具使用说明

本项目的代码编写、代码审查与缺陷修复、SVG 图标设计以及官方网页制作均在人类主导下借助 AI 工具（如 Antigravity / Gemini 等辅助编程与审查工具）协同完成。所有源码完全公开且零第三方依赖，可随时自行审阅并通过 `build.ps1` 在本地编译验证。

## 许可证

MIT License — 详见 [LICENSE](LICENSE)。
