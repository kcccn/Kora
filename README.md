# Kora

Kora 是用原生 C# / WPF 编写的 Windows 11 仿 macOS 桌面外壳，无第三方依赖，含默认图标的可执行文件约 139 KB。

## 核心特性

- **顶部毛玻璃菜单栏 (`MenuBarWindow`)**
  - 原生 Win32 `SHAppBarMessage` (`ABE_TOP`) 停靠，自动为桌面图标和最大化窗口留出 30px 空间（不遮挡、底部无缝隙）
  - 实时显示当前前台应用、CPU / 内存占用胶囊、网络状态、主音量（支持点击静音与滚轮调节）、电量与时间
- **底部智能自动隐藏 Dock (`DockWindow`)**
  - 60fps 抛物线鼠标悬停放大动画、悬浮提示气泡、运行中应用白点指示、点击切换/最小化/恢复窗口
  - 前台窗口遮挡主屏 Dock 时自动收起，鼠标移到主屏底边时弹出。副屏窗口和主屏两侧未遮挡 Dock 的窗口不会触发隐藏。
- **零注入系统托盘拦截 (`TrayInterceptor` + `TrayPopupWindow`)**
  - 参考 `ManagedShell` / `RetroBar` 原理，通过 `Shell_TrayWnd` + `WM_COPYDATA` 捕获真实托盘图标与提示，不注入 `explorer.exe`
  - 图标按 5 列排列，遵循应用的显示和隐藏请求。应用用同一 GUID 重新注册后，点击事件会发往新窗口。
  - 打开原生托盘时通过 `Win+B` 请求焦点。只有确认焦点属于 Explorer 任务栏，才会向该窗口发送回车。焦点切换较慢时可能需要手动点击任务栏上的展开按钮。
- **原生风格控制中心 (`ControlCenterWindow`)**
  - 统一深色圆角卡片：网络/蓝牙快捷磁贴、CPU/内存状态、自绘 macOS 胶囊音量条（CoreAudio 缓存 + 25ms 节流拖动）
- **Spotlight 聚焦搜索 (`SpotlightWindow`)**
  - 按 `Alt + Space` 搜索开始菜单和桌面应用，输入“计算器”可打开 Windows 原生计算器，也支持网页搜索
- **安全与无痕恢复 (`--watchdog`)**
  - 首次启动时把当前用户原本的任务栏状态快照保存在 `%LOCALAPPDATA%\Kora\original-taskbar-state.txt`
  - 仅在快照可用且守护进程正在运行时隐藏任务栏。快照无法读写或内容无效时，保留现有文件和原生任务栏。
  - 守护进程意外退出后，主程序会尝试恢复任务栏。若 Explorer 暂时不可用，主程序每 500 毫秒重试一次。主程序退出后，守护进程最多尝试 10 次，间隔 400 毫秒。
  - 恢复时检查主副屏任务栏是否可见、是否启用，并回读自动隐藏设置。校验成功后才清除快照。

## 快速构建与运行

需要 Windows 10 / 11（内置 .NET Framework 4.x，无需安装额外 SDK）：

```powershell
# 编译生成 Kora.exe（约 1 秒）
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 启动
.\Kora.exe

# 可选，日志写入 %LOCALAPPDATA%\Kora 下的 kora-debug.log 和 tray-debug.log
.\Kora.exe --debug
```

## 运行回归测试

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

测试生成并运行 `bin\Kora.Tests.exe`，不会覆盖 `Kora.exe`。测试用临时快照和屏幕外的 WPF 窗口检查任务栏恢复、窗口重开、焦点切换、托盘图标状态和多屏边界。系统任务栏操作和按键均由 `tests/FakeShell.cs` 模拟。

## 应急恢复原生任务栏

如果主程序和守护进程同时被结束，或 Explorer 重启后任务栏仍未恢复，请先退出 Kora，等 Explorer 启动后再运行以下命令。

```powershell
powershell -ExecutionPolicy Bypass -File .\restore-taskbar.ps1
```

脚本会优先使用已有快照。文件被锁定或内容无效时，脚本会报错并保留文件。没有快照时，脚本会关闭自动隐藏并显示任务栏。

## 快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `Alt + Space` | 打开 / 关闭 Spotlight 聚焦搜索 |
| `Esc` | 关闭当前弹出的搜索框 / 控制中心 / 托盘浮窗 |
| `Alt + F4` | 隐藏当前获得焦点的 Kora 窗口。完全退出请使用菜单中的“退出 Kora” |

## AI 工具使用说明

本项目的代码编写、代码审查与缺陷修复、SVG 图标设计以及官方网页制作均在人类主导下借助 AI 工具（如 Antigravity / Gemini 等辅助编程与审查工具）协同完成。所有源码完全公开且零第三方依赖，可随时自行审阅并通过 `build.ps1` 在本地编译验证。

## 许可证

MIT License — 详见 [LICENSE](LICENSE)。
