<div align="center">
  <img src="assets/kora.svg" alt="Kora Logo" width="92" height="92" />

  <h1>Kora</h1>

  <p>가볍고 투명하며, 기본적으로 시스템을 변경하지 않는 Windows 11용 macOS 스타일 데스크톱 셸</p>

  <p>
    <a href="https://github.com/kcccn/Kora/releases"><img src="https://img.shields.io/badge/release-v1.1.1--prerelease-0A84FF?style=flat-square" alt="Release v1.1.1-prerelease" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-30D158?style=flat-square" alt="License MIT" /></a>
    <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-0078D4?style=flat-square" alt="Platform Windows 10 / 11 x64" />
    <a href="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml"><img src="https://github.com/kcccn/Kora/actions/workflows/ci-release.yml/badge.svg" alt="CI" /></a>
    <a href="CONTRIBUTING.md"><img src="https://img.shields.io/badge/PRs-welcome-5E5CE6?style=flat-square" alt="PRs Welcome" /></a>
  </p>

  <p>
    <a href="README.md">简体中文</a> · <a href="README.zh-TW.md">繁體中文</a> · <a href="README.en.md">English</a> · <a href="README.ja.md">日本語</a> · <strong>한국어</strong>
  </p>

  <p>
    <a href="https://kcccn.github.io/Kora/">공식 웹사이트</a> ·
    <a href="https://github.com/kcccn/Kora/releases/tag/v1.1.1">다운로드</a> ·
    <a href="CHANGELOG.md">변경 로그</a> ·
    <a href="PRIVACY.md">개인정보 처리방침</a> ·
    <a href="SECURITY.md">보안 정책</a> ·
    <a href="CONTRIBUTING.md">기여 가이드</a>
  </p>
</div>

<p align="center">
  <img src="assets/after.png" alt="Kora Desktop Preview" width="100%" />
</p>
<p align="center">
  <sub>실제 데스크톱 스크린샷 · 공식 웹사이트에서 적용 전/후 비교 슬라이더를 확인할 수 있습니다.</sub>
</p>

---

## 왜 Kora인가요?

- **기본 안전 모드(Safe Mode)**: 첫 실행 시 Windows 기본 작업 표시줄을 전혀 건드리지 않습니다. 모든 시스템 연동 옵션은 사용자가 직접 활성화할 때만 동작합니다.
- **제로 레지스트리 · 제로 DLL 인젝션**: `ABS_AUTOHIDE` / `StuckRects3` 레지스트리 수정, `EnableWindow(false)` 호출, DLL 인젝션, `WScript.Shell`, `keybd_event`, 외부 NuGet 패키지를 일절 사용하지 않습니다.
- **로컬 전용 · 텔레메트리 없음**: 모든 설정과 로그는 `%LOCALAPPDATA%\Kora`에만 저장되며 외부로 데이터를 전송하지 않습니다.
- **언제든 즉시 복원**: 비상 단축키 `Ctrl+Alt+Shift+R`, `Kora.exe --restore-taskbar`, `restore-taskbar.ps1`로 Windows 기본 작업 표시줄과 작업 영역을 바로 복원할 수 있습니다.
- **엄격한 검증**: `/warn:4 /warnaserror+` 경고 0개 빌드와 **505/505** 회귀 테스트를 통과합니다.

---

## 핵심 기능

- **상단 메뉴 막대 & 캘린더**:
  - 단색 **Kora Shell 벡터 엠블럼**과 간결한 macOS 스타일 브랜드 메뉴, CPU/RAM 상태 알약, 네트워크/볼륨/배터리 표시를 제공합니다.
  - 활성 창 제목 표시줄 색상에 맞춘 적응형 배경과 명암 전환을 지원합니다.
  - 시계 클릭 시 멀티 모니터와 혼합 DPI를 지원하는 월간 캘린더 팝오버가 열립니다.
- **스마트 Dock & 창 미리보기**:
  - 스프링 기반 자동 숨김, 아이콘 확대 효과, 실행 중 앱 점 표시, 고정/해제/순서 변경, 우클릭 메뉴를 지원합니다.
  - 마우스를 올리면 **DWM 실시간 창 미리보기**(최대 5개)를 표시하며, 주 모니터 고정 또는 **커서 따라가기(`followCursor`)** 멀티 모니터 배치를 지원합니다.
  - 기본 작업 표시줄 표시/숨김 상태를 자동으로 감지해 작업 영역에 딱 맞게 정렬됩니다.
- **제어 센터 (Control Center)**:
  - 네트워크/블루투스 상태, 실시간 CPU/RAM/배터리 모니터링, **WMI + DDC/CI 실제 디스플레이 밝기 조절**을 지원합니다.
  - **CoreAudio 오디오 출력 장치 전환**과 **논블로킹 비동기 볼륨/음소거 제어**(UI 스레드 멈춤 없음), `WM_APPCOMMAND` 기반 미디어 재생 카드를 제공합니다.
- **Spotlight 검색 (`Alt+Space`)**:
  - 시작 메뉴, 바탕 화면, UWP/MSIX, 레지스트리 앱 경로를 색인하고 한글/영문/초성/다중 키워드 검색과 최근 실행(MRU) 정렬을 지원합니다.
  - 직접 URL 열기, 로컬 경로 열기, 기본 웹 검색, 내장 시스템 명령을 지원합니다. *(인라인 계산기 기능은 포함하지 않습니다.)*
- **시스템 트레이 프록시 *(선택 · 실험적)***:
  - 기본값은 **꺼짐(Off)**이며, 필요 시 신뢰 센터에서 켜서 상단 메뉴 막대에 기존 트레이 아이콘을 모아서 볼 수 있습니다. (단일 클릭이 반응하지 않는 레거시 트레이 앱을 위한 `WM_LBUTTONDBLCLK` 폴백 지원)

---

## 다운로드 및 설치

| 방식 | 파일 / 경로 | 특징 |
| :--- | :--- | :--- |
| **설치 프로그램 (Inno Setup)** | `Kora-Setup-v1.1.1-x64.exe` | 표준 설치 마법사, 시작 메뉴 등록, 제거 시 작업 표시줄 자동 복원 |
| **포터블 (Portable)** | `Kora-v1.1.1-win-x64.zip` | 압축 해제 후 즉시 실행, 별도 설치 불필요 |
| **Winget** | `packaging/winget/` | 매니페스트 포함 *(공식 저장소 등록 준비 중)* |
| **MSIX / Store** | `packaging/msix/` | 로컬 패키징 스크립트 제공 *(로드맵 진행 중)* |

> **SmartScreen / 백신 오탐 안내**
>
> Kora는 개인 오픈소스 프로젝트로 아직 상용 코드 서명 인증서를 적용하지 않았습니다. 따라서 Windows SmartScreen 경고가 표시될 수 있습니다. 모든 릴리스는 **`SHA256SUMS.txt`** 체크섬과 **GitHub Build Provenance Attestation**을 함께 제공하며, 신뢰할 수 없는 경우 아래 명령으로 소스에서 직접 빌드해 사용할 수 있습니다.

---

## 작업 표시줄 숨김 및 복원 메커니즘

Kora `v1.1.1`은 Windows 11에서 `Win` 키가 먹통이 되거나 최대화 창 하단에 2px 회색 틈이 생기는 문제를 근본적으로 피하도록 설계되었습니다.

| 모드 | 동작 방식 | 레지스트리 / `ABS_AUTOHIDE` | `EnableWindow(false)` | 복원 보장 |
| :--- | :--- | :---: | :---: | :--- |
| **안전 모드 (기본값)** | 기본 작업 표시줄을 전혀 건드리지 않음 | ❌ 미변경 | ❌ 미사용 | 변경 사항 없음 |
| **경량 숨김 (`Lightweight`)** | 메모리에서만 `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)` 적용 | ❌ 미변경 | ❌ 미사용 | 종료·비상 단축키 시 즉시 복원 |
| **보호 관리 (`Guarded`)** | 동일한 메모리 기반 숨김 + `session-journal.json` + `--watchdog` 감시 프로세스 | ❌ 미변경 | ❌ 미사용 | 강제 종료·크래시·해상도/DPI 변경 시 자동 복원 |

- **`Win` 키 완전 보존**: `Shell_TrayWnd`를 비활성화(`EnableWindow(false)`)하지 않으므로 `Win` 키와 시작 메뉴 호출이 정상 동작합니다.
- **하단 2px 틈 제거**: `ABS_AUTOHIDE` / `StuckRects3`를 수정하지 않으므로 Windows 11 Chromium/Electron 앱을 최대화해도 화면 하단 끝까지 빈틈없이 표시됩니다.
- **보조 모니터 기본 보호**: 사용자가 **보조 모니터 작업 표시줄 숨기기**를 직접 켜지 않는 한 보조 모니터 작업 표시줄은 건드리지 않습니다.

---

## 단축키 및 명령줄 옵션

| 단축키 / 명령 | 설명 |
| :--- | :--- |
| `Alt+Space` | Spotlight 검색 열기 / 닫기 (설정에서 변경 가능) |
| `Ctrl+Alt+Shift+R` | 비상 복원: Windows 기본 작업 표시줄 및 작업 영역 즉시 복원 |
| `Esc` | 열려 있는 팝오버 / Spotlight / 제어 센터 닫기 |
| `Alt+F4` | 현재 Kora 셸 창 숨기기 (종료하지 않음) |
| `Kora.exe --restore-taskbar [--silent]` | 작업 표시줄 및 작업 영역을 복원한 뒤 종료 (`--silent`: 알림 생략) |
| `Kora.exe --safe-mode` | 작업 표시줄을 숨기지 않고 안전 모드로 시작 |
| `Kora.exe --debug` | 디버그 로그 활성화 (`%LOCALAPPDATA%\Kora`) |
| `powershell -File .\restore-taskbar.ps1` | Kora 실행 파일 없이도 작업 표시줄과 하단 작업 영역을 즉시 복원 |

---

## 로컬 빌드 및 테스트

Windows 10 / 11에 기본 내장된 **.NET Framework 4.x**만 있으면 추가 SDK 설치 없이 바로 빌드할 수 있습니다.

```powershell
# 프로덕션 빌드 (/warn:4 /warnaserror+) -> Kora.exe
.\build.ps1

# 회귀 테스트 실행 (505/505 통과)
.\build.ps1 -Test

# Inno Setup 설치 프로그램 빌드 (v1.1.1)
iscc packaging\installer\Kora.iss

# MSIX 패키지 빌드 (v1.1.1)
.\packaging\msix\build-msix.ps1
```

---

## 자주 묻는 질문 (FAQ)

**Q. 실행할 때 Windows SmartScreen 경고가 뜹니다.**
A. 상용 코드 서명 인증서가 없는 오픈소스 빌드이기 때문입니다. 릴리스 페이지의 `SHA256SUMS.txt` 및 GitHub Attestation으로 무결성을 검증하거나 `.\build.ps1`로 소스에서 직접 빌드할 수 있습니다.

**Q. 작업 표시줄을 숨기면 `Win` 키가 안 되거나, 강제 종료 시 복구가 안 되지 않나요?**
A. 아닙니다. `v1.1.1`은 `EnableWindow(false)`를 사용하지 않아 `Win` 키가 그대로 동작하며, **보호 관리(`Guarded`)** 모드에서는 `--watchdog` 프로세스와 `session-journal.json`이 비정상 종료를 감지해 작업 표시줄과 `WorkArea.bottom`을 자동으로 복원합니다.

**Q. 깔끔하게 제거하려면 어떻게 하나요?**
A. 설정의 **시스템 및 복원**에서 **종료하고 모두 복원** 또는 **로컬 데이터 지우기**를 실행한 뒤 제거하세요. Inno Setup 제거 프로그램도 제거 시 작업 표시줄을 자동으로 복원합니다.

**Q. 멀티 모니터와 혼합 DPI 환경을 지원하나요?**
A. 네. 모든 모니터 상단 메뉴 막대 표시, Dock 주 모니터 고정 또는 커서 따라가기, DWM 창 미리보기, 캘린더, 제어 센터, 트레이 팝오버, Spotlight 모두 모니터별 물리 좌표와 혼합 DPI를 기준으로 배치됩니다.

**Q. 왜 .NET 8 대신 .NET Framework 4.x를 사용하나요?**
A. Windows 10 / 11에 이미 기본 탑재되어 있어 별도 런타임 설치나 수십 MB의 번들 없이 약 **536 KB** 단일 실행 파일로 빠르고 가볍게 동작하기 때문입니다.

---

## AI 협업 안내

Kora는 사람이 제품 방향·설계 원칙·보안 검증 기준을 주도하고, AI 코딩 도구를 구현·리팩터링·감사·테스트 보조로 활용해 개발되었습니다. 모든 변경 사항은 `/warn:4 /warnaserror+` 빌드, 회귀 테스트(505/505), 실제 데스크톱 검증을 거쳐 반영됩니다.

## 기여 및 커뮤니티

버그 제보, 기능 제안, 번역 개선, PR을 환영합니다. 시작하기 전에 [CONTRIBUTING.md](CONTRIBUTING.md)의 엄격한 C# 5 규칙과 금지 API 정책을 확인해 주세요.

- 보안 취약점 제보: [SECURITY.md](SECURITY.md)
- 개인정보 및 로컬 저장 원칙: [PRIVACY.md](PRIVACY.md)
- 릴리스 변경 내역: [CHANGELOG.md](CHANGELOG.md)

## 라이선스

[MIT License](LICENSE)
