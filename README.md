<div align="center">

<img src="assets/kora.svg" alt="Kora Logo" width="92" height="92" />

# Kora

**轻盈、透明、默认零系统改动的 Windows 11 仿 macOS 桌面外壳**

<p>
  <a href="https://github.com/kcccn/Kora/releases"><img src="https://img.shields.io/badge/release-v1.1.1--prerelease-0A84FF?style=flat-square" alt="Release v1.1.1-prerelease" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-30D158?style=flat-square" alt="MIT License" /></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-5E5CE6?style=flat-square" alt="Windows 10 / 11 x64" />
  <a href="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml"><img src="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml/badge.svg" alt="CI Build" /></a>
  <a href="CONTRIBUTING.md"><img src="https://img.shields.io/badge/PRs-welcome-FF9F0A?style=flat-square" alt="PRs Welcome" /></a>
</p>

**简体中文** · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[官方网站](https://kcccn.github.io/Kora/) · [立即下载](https://github.com/kcccn/Kora/releases/tag/v1.1.1) · [更新日志](CHANGELOG.md) · [隐私政策](PRIVACY.md) · [安全策略](SECURITY.md) · [参与贡献](CONTRIBUTING.md)

</div>

<p align="center">
  <img src="assets/after.png" alt="Kora Desktop Preview" width="100%" />
  <br />
  <sub>真实 Windows 11 桌面运行效果 — 访问<a href="https://kcccn.github.io/Kora/">官方网站</a>体验 Before / After 交互对比。</sub>
</p>

---

## 为什么选择 Kora

Windows 上有不少仿 macOS 桌面美化工具，但它们往往让人犹豫：**会改坏任务栏吗？会注入系统进程吗？会有后台遥测吗？**

Kora 用最克制的工程方式回答这些问题：

- **默认安全模式（Safe Mode）**：首次运行只呈现菜单栏、Dock 与 Spotlight，不隐藏任务栏、不改注册表、不启动守护进程。点击取消立即退出，不落盘任何文件。
- **零注册表 / 零 `ABS_AUTOHIDE` / 零 `EnableWindow(false)`**：即使你主动开启任务栏隐藏，也只使用内存态 `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)`——**不破坏 `Win` 键，不留 Windows 11 最大化窗口底部的 2px 缝隙**。
- **零注入、零第三方依赖**：纯原生 C# / WPF（`.NET Framework 4.x`），无 NuGet 包、无 DLL 注入、无 `WScript.Shell` / `Shell.Application` / `keybd_event`。
- **随时一键还原**：任何时候按 `Ctrl + Alt + Shift + R` 或运行 `Kora.exe --restore-taskbar`，即可立即恢复 Windows 原生任务栏并切回安全模式。
- **工程可验证**：严格 `/warn:4 /warnaserror+` 编译，自带 **505/505 项自动化回归测试**，Release 附带 `SHA256SUMS.txt` 与 GitHub 构建溯源证明。

---

## 核心体验

| 模块 | 亮点 |
| :--- | :--- |
| **顶部菜单栏 & 日历** | 原生 `SHAppBarMessage` (`ABE_TOP`) 停靠，支持**全显示器独立菜单栏**；实时显示前台应用、CPU / 内存胶囊、网络、音量（点击静音 / 滚轮调节）、电量与单色 Kora Shell 品牌菜单；点击时间弹出 macOS 风格**月历卡片**。 |
| **智能 Dock & 实时预览** | 60fps 抛物线悬停放大、运行中白点指示、右键固定/排序/清空废纸篓（调用系统确认框）；悬停运行中的应用通过原生 **DWM Thumbnail API** 展示**多窗口实时缩略图**，支持直接切换或单独关闭；支持**主屏 / 跟随鼠标所在显示器**。 |
| **控制中心 & 可选托盘** | 原生 **WMI / DDC-CI 屏幕亮度调节**（笔记本内屏 + 外接显示器）；原生 **CoreAudio 输出设备即时切换**与异步合并防卡顿胶囊音量条；通过 `WM_APPCOMMAND` 实现的**媒体播放控制卡片**；默认不接管原生托盘，可在设置中显式开启实验性零注入托盘代理。 |
| **Spotlight 聚焦搜索** | 默认 `Alt + Space` 呼出，快速搜索已安装应用与常用历史、直达网址/本地路径、执行 Kora 与系统命令，并支持 Bing / Google / DuckDuckGo / Baidu 网页搜索（**刻意不内置计算器**，保持启动与检索纯粹敏捷）。 |
| **设置与信任中心** | 四标签页深色界面（常规 / 桌面与程序坞 / 系统与恢复 / 关于），实时展示任务栏、AppBar、快捷键、守护进程与本地文件状态，支持一键恢复、重置与导出脱敏诊断报告。 |

---

## 下载与安装

| 渠道 | 文件 / 命令 | 说明 |
| :--- | :--- | :--- |
| **正式安装包（推荐）** | `Kora-Setup-v1.1.1-x64.exe` | 基于 Inno Setup 6，安装至 `%LOCALAPPDATA%\Programs\Kora`，**免管理员权限 / 零 UAC**；桌面图标与开机自启默认不勾选；卸载前自动静默执行 `--restore-taskbar --silent` 还原任务栏。 |
| **绿色便携版** | `Kora-v1.1.1-win-x64.zip` | 解压即可运行，适合先在安全模式下体验或自行存放目录。 |
| **Winget（清单就绪）** | `winget install kcccn.Kora` | 清单位于 [`packaging/winget/`](packaging/winget/)，待 `microsoft/winget-pkgs` 收录后可直接安装。 |
| **Microsoft Store / MSIX** | [`packaging/msix/`](packaging/msix/) | 已内置 `AppxManifest.xml`、图标生成脚本与打包脚本，发布路线见 [`packaging/DISTRIBUTION.md`](packaging/DISTRIBUTION.md)。 |

> **关于 SmartScreen 与杀毒软件误报的透明说明**
>
> Kora 目前为个人开源项目，尚未购置商业 EV 代码签名证书，因此在首次下载或运行时，Windows SmartScreen 或部分安全软件可能会出现“未知发布者”提示。你可以通过以下任一方式自行核验：
> 1. 核对 [GitHub Releases](https://github.com/kcccn/Kora/releases/tag/v1.1.1) 随附的 `SHA256SUMS.txt` 与 `actions/attest-build-provenance` 构建溯源证明；
> 2. 阅读全部公开源码（零第三方依赖），使用下方的 `build.ps1` 在自己电脑上一键重新编译出 `Kora.exe`。

---

## 任务栏隐藏与恢复机制

Kora 对 Windows 原生任务栏的所有行为都遵守“**默认不动、按需可选、异常必恢复**”原则：

| 模式 | 注册表 / `ABS_AUTOHIDE` | `EnableWindow(false)` | 实现与恢复保障 |
| :--- | :---: | :---: | :--- |
| **安全模式（默认）** | 否 | 否 | 完全不触碰主/副屏任务栏，只叠加菜单栏、Dock 与 Spotlight。 |
| **轻量隐藏 (`Lightweight`)** | **否** | **否** | 纯内存态 `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)`；不写状态快照，退出或强杀由轻量守护进程自动恢复可见性与工作区。 |
| **守护接管 (`Guarded`)** | **否** | **否** | 同样采用纯内存态无接缝隐藏（**保留 `Win` 键，消除 Windows 11 底部 2px 缝隙**）；额外记录 `session-journal.json` 与状态快照，启动 `--watchdog` 在崩溃、Explorer 重启或分辨率/DPI 变化后校验恢复 `WorkArea.bottom`。 |

- **副屏保护**：默认绝不隐藏副屏任务栏，除非在设置中显式开启。
- **启动自动自愈**：若检测到上次异常退出遗留的崩溃日志，下次启动会自动立即恢复原生任务栏并保持安全模式，不会静默重新隐藏。

---

## 常用快捷键与命令行参数

| 快捷键 / 参数 | 作用 |
| :--- | :--- |
| `Alt + Space` | 打开 / 关闭 Spotlight 聚焦搜索（可在设置中修改或禁用） |
| `Ctrl + Alt + Shift + R` | **全局紧急恢复**：立即还原原生任务栏、停止托盘代理与守护进程并切回安全模式 |
| `Esc` | 关闭当前弹出的搜索框 / 日历 / 控制中心 / 托盘浮窗 / 窗口预览 |
| `Alt + F4` | 隐藏当前获得焦点的 Kora 窗口（完全退出请使用菜单中的“退出 Kora”） |
| `Kora.exe --restore-taskbar` | 内置命令行一键校验并还原原生任务栏与清理残留会话日志（加 `--silent` 为无弹窗静默模式，供卸载器调用） |
| `Kora.exe --safe-mode` | 以安全模式临时启动（不覆盖已保存配置） |
| `Kora.exe --debug` | 开启本地 2 MB 轮转调试日志（默认对第三方托盘提示脱敏） |

如需完全脱离主程序应急恢复，也可运行仓库根目录下的独立脚本：

```powershell
powershell -ExecutionPolicy Bypass -File .\restore-taskbar.ps1
```

---

## 本地构建与测试

无需安装 Visual Studio 或下载 NuGet 包——Windows 10 / 11 自带的 `.NET Framework 4.x` 即可完成编译与回归测试：

```powershell
# 1. 编译生成 Kora.exe（严格 /warn:4 /warnaserror+）
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. 运行全部回归测试（505/505 checks，不会覆盖 Kora.exe）
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test

# 3. 本地构建 Inno Setup 安装包（需安装 Inno Setup 6）
iscc /DAppVersion=1.1.1 .\packaging\installer\Kora.iss

# 4. 生成商店图标并构建 MSIX 包（需 Windows 10/11 SDK）
powershell -ExecutionPolicy Bypass -File .\packaging\msix\generate-store-assets.ps1
powershell -ExecutionPolicy Bypass -File .\packaging\msix\build-msix.ps1 -Version v1.1.1 -StoreUpload
```

---

## 常见问题 (FAQ)

**Q：为什么没有使用 WinUI 3 / Electron，而是 .NET Framework 4.x WPF？**  
A：因为 Windows 10 / 11 出厂即自带 `.NET Framework 4.x`，最终单文件仅约 `536 KB`，无需捆绑上百 MB 运行时，启动快、内存占用低，而且任何用户都可以零依赖在本地一键复现构建。

**Q：隐藏任务栏后，`Win` 键或 `Win + X` 还能用吗？**  
A：可以。v1.1.1 移除了对 `Shell_TrayWnd` 的 `EnableWindow(false)` 与 `ABS_AUTOHIDE` 改写，`Win` 键与系统开始菜单派发保持完全正常。

**Q：强行结束 `Kora.exe` 或卸载后，桌面工作区会留白吗？**  
A：不会。`--watchdog`、`Kora.exe --restore-taskbar` 与 `restore-taskbar.ps1` 均会在恢复任务栏后按实时任务栏高度校验并修复 `WorkArea.bottom`（跨分辨率 / DPI 切换同样有效）；卸载前会自动静默执行还原，并由你自主决定是否删除 `%LOCALAPPDATA%\Kora` 配置目录。

**Q：支持多显示器吗？**  
A：支持。菜单栏可选择在全部已连接显示器独立显示，Dock 支持固定在主屏或跟随鼠标所在显示器弹出，并针对混合 DPI 做了物理像素定位与 `WM_DPICHANGED` 处理。

**Q：会收集我的数据或后台联网吗？**  
A：不会。零遥测、零统计、零静默联网；仅在你手动点击“检查更新”时请求一次 GitHub Releases API。详见 [PRIVACY.md](PRIVACY.md)。

---

## AI 协同说明

Kora 的代码编写、缺陷审计、SVG 图标设计与文档撰写均在人类主导下借助 AI 工具协同完成。所有源码完全开源、零第三方依赖，欢迎审阅并自行通过 `build.ps1` 验证。

## 参与贡献与社区

欢迎提交 Issue、建议或 Pull Request！提交前请先阅读 [CONTRIBUTING.md](CONTRIBUTING.md) 并确保 `build.ps1 -Test` 全部通过。安全漏洞请参考 [SECURITY.md](SECURITY.md) 私密上报。

## 许可证

基于 [MIT License](LICENSE) 开源。
