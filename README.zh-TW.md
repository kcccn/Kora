<div align="center">

<img src="assets/kora.svg" width="92" alt="Kora Logo" />

# Kora

**輕盈、透明、預設零系統更動的 Windows 11 仿 macOS 桌面外殼**

[![Release](https://img.shields.io/badge/release-v1.1.1--prerelease-0A84FF?style=flat-square)](https://github.com/kcccn/Kora/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-green?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D6?style=flat-square)](https://github.com/kcccn/Kora/releases)
[![CI](https://github.com/kcccn/Kora/actions/workflows/ci-release.yml/badge.svg)](https://github.com/kcccn/Kora/actions/workflows/ci-release.yml)
[![PRs Welcome](https://img.shields.io/badge/PRs-welcome-brightgreen?style=flat-square)](CONTRIBUTING.md)

[简体中文](README.md) · **繁體中文** · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[官方網站](https://kcccn.github.io/Kora/) · [立即下載](https://github.com/kcccn/Kora/releases/tag/v1.1.1) · [更新日誌](CHANGELOG.md) · [隱私權政策](PRIVACY.md) · [安全性政策](SECURITY.md) · [參與貢獻](CONTRIBUTING.md)

</div>

<p align="center">
  <img src="assets/after.png" alt="Kora Desktop Preview" width="920" />
</p>

> 想看啟用前後的實際對比？歡迎前往[官方網站](https://kcccn.github.io/Kora/)體驗互動式 Before / After 滑桿。

---

## 為什麼選擇 Kora

市面上多數桌面美化工具不是過度依賴龐大的執行環境、就是默默改寫系統登錄檔或注入 `explorer.exe`。Kora 採取截然不同的做法：

- **預設安全模式（Safe Mode）**：首次啟動顯示引導精靈，預設**不隱藏原生工作列、不修改登錄檔、不接管系統匣、不啟動背景守護程序**。取消引導即立刻結束，不寫入任何檔案。
- **零第三方依賴與零遙測**：原生 C# / WPF（.NET Framework 4.x），零 NuGet 套件、零 DLL 注入、零靜默連網，也不使用 `WScript.Shell`、`Shell.Application` 或全域 `keybd_event`。
- **隨時可還原、崩潰也安全**：內建 `Ctrl + Alt + Shift + R` 全域緊急還原、獨立 `--watchdog` 守護程序、`session-journal.json` 狀態日誌與 `--restore-taskbar` 命令列修復工具。
- **可驗證的品質**：全專案通過 `/warn:4 /warnaserror+` 嚴格編譯，並隨附 **505 / 505** 項自動化回歸測試。

---

## 核心體驗

| 模組 | 亮點 |
| :--- | :--- |
| **頂部選單列與月曆** | 原生 `SHAppBarMessage`（`ABE_TOP`）停靠，支援**所有螢幕獨立顯示選單列**；即時顯示前景應用程式、CPU / 記憶體膠囊、網路、音量、電量與時間，點擊時間開啟簡潔的 **月曆彈出視窗**（支援上/下月切換、快速回到今日與系統日期設定）。 |
| **智慧 Dock 與視窗預覽** | 60fps 拋物線懸停放大、執行中白點、**多螢幕主螢幕／跟隨滑鼠**切換與智慧自動隱藏；懸停執行中圖示時透過 **Windows DWM Thumbnail API** 呈現多視窗即時縮圖預覽（點擊切換或單獨關閉視窗）；支援右鍵固定、取消固定、排序與清空資源回收筒（呼叫系統確認對話框）。 |
| **控制中心（Control Center）** | 深色 macOS Sequoia 圓角卡片：整合**螢幕亮度滑桿**（支援筆電 WMI 與外接螢幕 DDC/CI `dxva2.dll`）、**CoreAudio 音訊輸出裝置切換**與非同步防卡頓音量條、以及透過原生 `WM_APPCOMMAND` 驅動的**媒體播放控制卡片**（顯示目前媒體視窗資訊，零 `keybd_event`）。 |
| **Spotlight 搜尋** | 預設 `Alt + Space`（可自訂或關閉），快速搜尋已安裝應用程式、本機常用紀錄（MRU）、網址與本機路徑、系統／Kora 指令與網頁搜尋。**不包含內嵌計算機功能**。 |
| **選用實驗性系統匣代理** | 預設關閉，保留 Windows 原生系統匣；僅在使用者於信任中心明確開啟後，透過零注入 `WM_COPYDATA` 收納背景圖示，並支援左鍵智慧喚醒（含 `Weixin.exe` 等雙擊型系統匣程式相容）。 |

---

## 下載與安裝

| 發行方式 | 檔案 / 指令 | 適用情境 |
| :--- | :--- | :--- |
| **推薦：安裝程式（免系統管理員）** | `Kora-Setup-v1.1.1-x64.exe` | 基於 Inno Setup 6，安裝至 `%LOCALAPPDATA%\Programs\Kora`（零 UAC 視窗）；桌面捷徑與開機自動啟動預設皆不勾選。解除安裝前會自動執行 `--restore-taskbar --silent` 還原原生工作列。 |
| **免安裝可攜版** | `Kora-v1.1.1-win-x64.zip` | 解壓縮後直接執行 `Kora.exe`，適合隨身攜帶或快速試用。 |
| **Winget（規劃中）** | `winget install kcccn.Kora` | 套件清單已置於 [`packaging/winget/`](packaging/winget/)，待收錄至 `microsoft/winget-pkgs` 後即可直接安裝。 |
| **Microsoft Store / MSIX（規劃中）** | `Kora-v1.1.1-x64.msix` | 完整 MSIX 清單與打包腳本位於 [`packaging/msix/`](packaging/msix/)，發行流程詳見 [`packaging/DISTRIBUTION.md`](packaging/DISTRIBUTION.md)。 |

> **SmartScreen 與防誤報透明說明**：Kora 為個人開源專案，尚未購買商業 EV 程式碼簽章憑證，下載或執行時 Windows Defender SmartScreen 可能顯示「未知發行者」提示。所有 Release 資產皆隨附 `SHA256SUMS.txt` 與 **GitHub Artifact Attestation** 建置溯源證明；你也可以檢視完整原始碼後，使用 Windows 內建工具透過 `build.ps1` 在本機自行編譯。

---

## 工作列隱藏與還原機制

Kora 的工作列處理以「不傷害系統設定」為最高原則：

- **安全模式（預設）**：不對 Windows 原生工作列做任何隱藏或修改。
- **輕量隱藏（`Lightweight`）**：僅在記憶體中執行 `SW_HIDE` 並以 `SPI_SETWORKAREA(fWinIni = 0)` 收回底部工作區空間；**完全不改寫 `ABS_AUTOHIDE` 或 `StuckRects3` 登錄檔**，也**不呼叫 `EnableWindow(false)`**（完整保留 `Win` 鍵與開始功能表，並徹底消除 Windows 11 Chromium/Electron 最大化視窗底部的 2px 灰色縫隙）。
- **守護接管（`Guarded`）**：採用同樣乾淨的記憶體隱藏機制，並額外寫入 `%LOCALAPPDATA%\Kora\session-journal.json` 狀態快照與啟動獨立 `--watchdog` 守護程序；即使發生強制結束或當機，重啟或守護程序偵測後也會立即還原工作列可見性與即時 `WorkArea.bottom`（支援跨解析度／DPI 變更安全校驗）。
- **副螢幕保護**：除非使用者在「系統與復原」中明確勾選，否則副螢幕工作列一律保持原狀。

---

## 常用快速鍵與命令列參數

| 快速鍵 / 指令 | 功能 |
| :--- | :--- |
| `Alt + Space`（可自訂） | 開啟／關閉 Spotlight 搜尋 |
| `Ctrl + Alt + Shift + R` | **全域緊急還原**：立刻顯示原生工作列、停止托盤代理與守護程序、切回安全模式並開啟設定視窗 |
| `Esc` | 關閉目前開啟的 Spotlight、月曆、控制中心、系統匣浮窗或視窗預覽 |
| `Alt + F4` | 隱藏目前取得焦點的 Kora 視窗（完整結束請點選選單中的「結束 Kora」） |
| `.\Kora.exe --restore-taskbar` | 內建命令列一鍵還原原生工作列與清理殘留日誌 |
| `.\Kora.exe --restore-taskbar --silent` | 無對話框靜默還原（供解除安裝程式與自動化腳本使用） |
| `.\Kora.exe --safe-mode` | 以安全模式暫時啟動（本次不隱藏工作列、不啟用托盤代理與取色，不覆蓋已儲存設定） |
| `.\Kora.exe --debug` | 啟用本機偵錯日誌（2 MB 自動輪替，預設對第三方托盤提示文字脫敏） |
| `restore-taskbar.ps1` | 獨立 PowerShell 緊急還原腳本（含底部 `WorkArea` 修復） |

---

## 本機建置與測試

需求：Windows 10 / 11（內建 .NET Framework 4.x，無需額外 SDK 或 NuGet 套件）：

```powershell
# 編譯產生 Kora.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 執行自動化回歸測試（505 / 505 項檢查，不覆蓋 Kora.exe）
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test

# 選擇性：建置 Inno Setup 6 安裝程式
iscc /DAppVersion=1.1.1 .\packaging\installer\Kora.iss

# 選擇性：產生商店圖示並打包 MSIX（需 Windows 10/11 SDK）
powershell -ExecutionPolicy Bypass -File .\packaging\msix\generate-store-assets.ps1
powershell -ExecutionPolicy Bypass -File .\packaging\msix\build-msix.ps1 -Version v1.1.1 -StoreUpload
```

---

## 常見問題（FAQ）

**為什麼 Windows SmartScreen 會跳出警告？**
因為發布檔尚未套用付費 EV 程式碼簽章憑證。你可以核對 Release 附帶的 `SHA256SUMS.txt`、透過 `gh attestation verify` 驗證 GitHub 建置溯源，或直接執行 `build.ps1` 在本機從原始碼編譯。

**隱藏工作列後，`Win` 鍵或最大化視窗會有問題嗎？**
不會。Kora 不再停用 `Shell_TrayWnd`（不呼叫 `EnableWindow(false)`），也不會切換 Windows 的 `ABS_AUTOHIDE`，因此 `Win` 鍵與開始功能表可正常運作，最大化視窗也會緊貼螢幕底部，不留 2px 灰邊縫隙。

**解除安裝時會留下系統改動或設定檔嗎？**
安裝程式會在刪除檔案前自動執行 `Kora.exe --restore-taskbar --silent` 確保原生工作列已還原，並僅在符合自身執行檔路徑時移除開機自啟項目；互動式解除安裝最後也會詢問是否一併刪除 `%LOCALAPPDATA%\Kora` 內的設定與日誌。

**支援雙螢幕與混用不同 DPI 縮放嗎？**
支援。頂部選單列可在所有螢幕獨立顯示並自動對齊各螢幕 DPI，Dock 可設定固定於主螢幕或跟隨滑鼠移動，月曆、控制中心、系統匣浮窗與 Spotlight 皆會正確錨定在目前螢幕範圍內。

**為什麼選擇 .NET Framework 4.x 而不是 .NET 8/9 或 Electron？**
Windows 10 / 11 已內建 .NET Framework 4.x，這讓 Kora 能保持約 **537 KB** 的極小單一執行檔、零額外執行階段安裝與極低的背景記憶體佔用，同時直接呼叫原生 Win32 / COM / DWM API。

---

## AI 協作說明

本專案的程式撰寫、程式碼審查、問題修復、SVG 圖示與官方網站皆在人類主導下搭配 AI 工具（例如 Antigravity / Gemini）協作完成。所有原始碼完全公開且零第三方依賴，歡迎檢視並自行編譯驗證。

## 參與貢獻與社群

歡迎透過 [GitHub Issues](https://github.com/kcccn/Kora/issues) 回報問題或提出建議，提交 Pull Request 前請先閱讀 [CONTRIBUTING.md](CONTRIBUTING.md) 與 [SECURITY.md](SECURITY.md)。

## 授權條款

[MIT License](LICENSE)
