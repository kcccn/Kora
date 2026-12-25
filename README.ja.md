<div align="center">

<img src="assets/kora.svg" width="92" alt="Kora logo" />

# Kora

**軽量・透明・デフォルトでシステムを変更しない、Windows 11 向け macOS 風デスクトップシェル**

[![Release](https://img.shields.io/badge/release-v1.1.1--prerelease-0A84FF?style=flat-square)](https://github.com/kcccn/Kora/releases)
[![License](https://img.shields.io/badge/license-MIT-30D158?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D4?style=flat-square)](#ダウンロードとインストール)
[![CI](https://img.shields.io/github/actions/workflow/status/kcccn/Kora/ci-release.yml?branch=main&style=flat-square&label=CI)](https://github.com/kcccn/Kora/actions/workflows/ci-release.yml)
[![PRs Welcome](https://img.shields.io/badge/PRs-welcome-5E5CE6?style=flat-square)](CONTRIBUTING.md)

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · **日本語** · [한국어](README.ko.md)

[公式サイト](https://kcccn.github.io/Kora/) · [ダウンロード](https://github.com/kcccn/Kora/releases/tag/v1.1.1) · [変更履歴](CHANGELOG.md) · [プライバシー](PRIVACY.md) · [セキュリティ](SECURITY.md) · [コントリビュート](CONTRIBUTING.md)

</div>

<p align="center">
  <img src="assets/after.png" width="100%" alt="Kora デスクトッププレビュー" />
  <br />
  <sub>Windows 11 上で動作する Kora の実機スクリーンショット（比較スライダーは<a href="https://kcccn.github.io/Kora/">公式サイト</a>で確認できます）。</sub>
</p>

---

## なぜ Kora なのか

デスクトップのカスタマイズツールで最も多い不安は、「システム設定やタスクバーが壊れて元に戻らないのでは」という点です。Kora は**安全性と透明性を最優先**に設計された、ネイティブ C# / WPF 製デスクトップシェルです。

- **デフォルトでセーフモード（Safe Mode）**：初回起動時は案内シートを表示し、**ネイティブタスクバーを隠さない・レジストリを書き換えない・常駐ウォッチドッグを起動しない・トレイを乗っ取らない**状態で動作します。キャンセルした場合はファイルを一切書き込まず終了します。
- **レジストリ改変・DLL インジェクション・テレメトリすべてゼロ**：`explorer.exe` への DLL 注入や `WScript.Shell` / `Shell.Application` / `keybd_event` は一切使用しません。外部 NuGet パッケージもゼロで、Windows 標準の .NET Framework 4.x だけでビルドできます。
- **いつでも即座に復元**：`Ctrl + Alt + Shift + R` の緊急復元ホットキー、または `Kora.exe --restore-taskbar` でネイティブタスクバーを瞬時に元の状態へ戻せます。
- **検証済みリリース**：**505 / 505 件**の回帰テストと `/warn:4 /warnaserror+` の厳格なビルド検査をパスしています。

## 主な機能

| 機能 | 概要 |
| :--- | :--- |
| **メニューバー & カレンダー** | Win32 `SHAppBarMessage`（`ABE_TOP`）で画面上部に常駐し、**マルチモニターの全画面表示**に対応。アクティブアプリ名、CPU/メモリ、ネットワーク、音量、バッテリー、時計、モノクロ Kora ブランドメニューを表示。時計をクリックすると月送り・今日ハイライト対応のカレンダーポップオーバーが開きます。 |
| **スマート Dock & DWM プレビュー** | 60fps の滑らかな拡大アニメーション、スマート自動非表示、**メイン画面固定 / マウス追従のマルチモニター切り替え**に対応。起動中アイコンにホバーすると、ネイティブ DWM Thumbnail API による**複数ウィンドウのリアルタイムプレビュー**を表示し、クリックで切り替え・`×` で個別クローズできます。 |
| **コントロールセンター** | ネットワーク / Bluetooth の状態タイル、CPU・メモリ表示に加え、**画面輝度調整**（ノート PC 内蔵パネルは WMI、外部モニターは DDC/CI）、**オーディオ出力デバイスの即時切り替え**（CoreAudio COM）、**メディア操作**（`WM_APPCOMMAND` 経由・`keybd_event` 不使用）を 1 枚に統合しています。 |
| **Spotlight 検索** | `Alt + Space`（変更・無効化可）でインストール済みアプリ、最近使った項目（MRU）、URL（`http://` / `https://`）、ローカルパス、内蔵システムコマンド（設定・復元センター・ロック・スリープ・ゴミ箱を空にする）、Web 検索を高速に呼び出せます。<sup>※インライン計算機は搭載していません。</sup> |
| **設定 & トラストセンター** | 言語（自動 / 简体中文 / English）、ログイン時自動起動（任意・オフが既定）、ホットキー衝突検出、各モニターのタスクバー / AppBar / 復元状態の確認、ワンクリック復元・設定リセット・ローカルデータ消去、手動アップデート確認、匿名化診断レポート出力をまとめて管理できます。 |
| **実験的トレイプロキシ（既定オフ）** | 既定では Windows 標準の通知領域を一切触りません。トラストセンターで明示的に有効化した場合のみ、DLL 注入なしの `WM_COPYDATA` プロキシでバックグラウンドアイコンをメニューバーに収納します。 |

## ダウンロードとインストール

| 配布形式 | ファイル / コマンド | 特徴 |
| :--- | :--- | :--- |
| **インストーラー（推奨）** | `Kora-Setup-v1.1.1-x64.exe` | Inno Setup 6 製。ユーザー単位（`%LOCALAPPDATA%\Programs\Kora`）に配置され、**管理者権限 / UAC プロンプト不要**。デスクトップアイコン・自動起動は既定オフ。アンインストール時は先に `Kora.exe --restore-taskbar --silent` を実行してタスクバーを復元します。 |
| **ポータブル版** | `Kora-v1.1.1-win-x64.zip` | 展開して `Kora.exe` を実行するだけで使える ZIP 版。 |
| **Winget（準備中）** | `winget install kcccn.Kora` | 清書済みマニフェストを [`packaging/winget/`](packaging/winget/) に収録。`microsoft/winget-pkgs` 登録後に利用可能になります。 |
| **Microsoft Store / MSIX** | [`packaging/msix/`](packaging/msix/) | MSIX マニフェスト、アイコン生成スクリプト、ビルドスクリプトを同梱。手順は [`packaging/DISTRIBUTION.md`](packaging/DISTRIBUTION.md) を参照してください。 |

> **SmartScreen / セキュリティソフトの誤検知について**
>
> Kora は現時点で無署名の個人・OSS ビルドのため、初回起動時に Windows SmartScreen の警告（「Windows によって PC が保護されました」）が表示される場合があります。各リリースには `SHA256SUMS.txt` と GitHub Actions のビルド来歴証明（`actions/attest-build-provenance`）を添付しています。不安な場合は、下記の手順でソースコードからローカルビルドしてご利用いただけます。

## タスクバーの非表示と復元メカニズム

Kora は **Windows の自動非表示フラグ（`ABS_AUTOHIDE` / `StuckRects3`）を変更せず、`EnableWindow(false)` も一切呼び出しません**。

| モード | 実際の動作 |
| :--- | :--- |
| **セーフモード（既定）** | ネイティブタスクバーを一切変更しません。メニューバー、Dock、Spotlight のみを利用できます。 |
| **軽量非表示（`Lightweight`）** | メモリ上のみで `SW_HIDE` と `SPI_SETWORKAREA(fWinIni=0)` を実行してタスクバー領域を回収します。`ABS_AUTOHIDE` と `EnableWindow(false)` を使わないため、**`Win` キーとスタートメニューが正常に動作**し、Windows 11 で Chromium/Electron ウィンドウ最大化時に発生しやすい**下部 2px の隙間も解消**されます。 |
| **ガード管理（`Guarded`）** | 上記と同じクリーンなメモリ上での非表示に加え、`session-journal.json` と `--watchdog` プロセスを起動します。異常終了・強制終了後の復旧、および解像度・DPI 変更後のライブ `WorkArea.bottom` 復元に完全対応しています。 |

- **サブモニター保護**：トラストセンターで明示的に有効化しない限り、セカンダリモニターのタスクバーには一切触れません。
- **解像度・DPI 変更時の安全設計**：保持した作業領域のモニター境界を検証し、接続構成が変わった場合は実測のタスクバー矩形（`GetWindowRect`）から安全に `WorkArea.bottom` を復元します。

## ショートカットとコマンドライン

| ショートカット / コマンド | 動作 |
| :--- | :--- |
| `Alt + Space`（変更可） | Spotlight 検索を開く / 閉じる |
| `Ctrl + Alt + Shift + R` | **緊急復元**：タスクバーを即座に復元し、プロキシと監視を停止してトラストセンターを開く |
| `Esc` | 表示中の検索・カレンダー・コントロールセンター・トレイ・プレビューを閉じる |
| `Alt + F4` | フォーカス中の Kora ウィンドウを隠す（完全終了はメニューの「Kora を終了」） |
| `.\Kora.exe --restore-taskbar` | 内蔵 CLI でネイティブタスクバーを復元・検証し、残留ログを整理（`--silent` でダイアログなし・終了コード返却） |
| `.\Kora.exe --safe-mode` | 保存済み設定を上書きせず、一時的にセーフモードで起動 |
| `.\Kora.exe --debug` | ローカルデバッグログを有効化（2 MB ローテーション、サードパーティ製トレイヒントは既定でマスク） |

PowerShell の独立復旧スクリプトも同梱されています：

```powershell
powershell -ExecutionPolicy Bypass -File .\restore-taskbar.ps1
```

## ローカルビルドとテスト

Windows 10 / 11 の標準 .NET Framework 4.x のみでビルドできます（追加 SDK や NuGet は不要）：

```powershell
# Kora.exe をビルド
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 回帰テストを実行（bin\Kora.Tests.exe — 505 / 505 項目）
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test

# 起動（初回はセーフモードの案内シートを表示）
.\Kora.exe

# Inno Setup インストーラーをビルド（Inno Setup 6 が必要）
iscc /DAppVersion=1.1.1 .\packaging\installer\Kora.iss

# ストア用 PNG 生成と MSIX パッケージング（Windows 10/11 SDK が必要）
powershell -ExecutionPolicy Bypass -File .\packaging\msix\generate-store-assets.ps1
powershell -ExecutionPolicy Bypass -File .\packaging\msix\build-msix.ps1 -Version v1.1.1 -StoreUpload
```

回帰テストは設定のアトミック保存・破損隔離・`.bak` 復元・マルチモニター幾何計算・カレンダー格子・DWM サムネイル配置・メディアタイトル解析・`WorkArea` 復元境界・セーフモード既定値・ウィンドウライフサイクルなどを検証します。

## よくある質問（FAQ）

**Q. SmartScreen の警告が出ますが安全ですか？**
無署名ビルドのため表示されます。ソースコードはすべて MIT ライセンスで公開されており、外部依存もゼロです。`SHA256SUMS.txt` とビルド来歴証明でハッシュを確認するか、`build.ps1` でローカルビルドしてください。

**Q. タスクバーを隠すと `Win` キーが効かなくなりませんか？**
いいえ。`EnableWindow(false)` を使わず `SW_HIDE` + メモリ上の `SPI_SETWORKAREA` のみで隠すため、`Win` キー・スタートメニュー・`Win + X` はそのまま動作します。

**Q. アンインストールするとタスクバーは確実に元に戻りますか？**
はい。Inno Setup アンインストーラーがファイル削除前に `Kora.exe --restore-taskbar --silent` を実行してタスクバーを復元します。`%LOCALAPPDATA%\Kora` の設定・ログ削除は対話形式で確認され、既定は「残す（いいえ）」です。

**Q. マルチモニター環境で使えますか？**
はい。メニューバーの全モニター表示、Dock のメイン画面固定／マウス追従切り替え、各モニターの DPI 差を考慮したポップオーバー配置に対応しています。

**Q. なぜ .NET 8/9 ではなく .NET Framework 4.x なのですか？**
追加ランタイムのインストールを不要にし、約 500 KB の単一バイナリでどの Windows 10/11 環境でも即起動・ローカルビルドできるようにするためです。

## AI ツールの活用について

本プロジェクトの実装、コードレビュー・不具合修正、SVG アイコン、公式サイトおよびドキュメントの整備は、人間の主導のもと AI ツール（Antigravity / Gemini 等）と協調して行っています。すべてのソースコードは公開されており、いつでも確認・ローカルビルドできます。

## コントリビュートとライセンス

Issue 報告、翻訳の改善、PR を歓迎します。詳細は [CONTRIBUTING.md](CONTRIBUTING.md) と [SECURITY.md](SECURITY.md) をご覧ください。

Licensed under the [MIT License](LICENSE).
