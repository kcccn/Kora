# Security Policy / 安全策略

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

## Supported Versions

| Version | Supported | Notes |
| :--- | :---: | :--- |
| `v1.1.x` (Pre-release) | Yes | Current active line (`v1.1.1`) |
| `v1.0.x` | No | Please upgrade to `v1.1.1+` |

---

## Reporting a Vulnerability

If you discover a security vulnerability, privilege escalation, unsafe registry/taskbar state mutation, or privacy leak in Kora:

1. **Preferred (Private Disclosure):** Open a private report via **GitHub Security Advisories** at  
   <https://github.com/kcccn/Kora/security/advisories/new>
2. **Do not** post exploitable details, personal tokens, account names, or unredacted diagnostic logs in public Issues.
3. Include:
   - Kora version / commit SHA and Windows version
   - Steps to reproduce and expected vs. actual behavior
   - Impact assessment (if known)

We aim to acknowledge reports within **72 hours** and coordinate a fix before public disclosure.

---

## Security & Trust Commitments

Kora is engineered to be auditable and safe by default:

- **Zero DLL Injection:** Never injects code or hooks into `explorer.exe` or third-party processes.
- **Zero Telemetry & Zero Background Network Traffic:** Network access only happens when explicitly triggered by the user (Spotlight web search, manual **Check for Updates**, or clicking external links). See [PRIVACY.md](PRIVACY.md).
- **Zero Third-Party Dependencies:** Built purely from open-source C# / WPF against Windows inbox .NET Framework 4.x (`build.ps1`), with no NuGet packages or bundled binaries.
- **Zero Banned Shell/Input APIs:** No `WScript.Shell`, `Shell.Application`, `keybd_event`, `dynamic`, or `Microsoft.CSharp.dll`.
- **Safe Mode by Default:** First-run onboarding keeps the native taskbar, registry, tray proxy, and screen sampling completely untouched until explicitly enabled.
- **Zero `ABS_AUTOHIDE` / `EnableWindow(false)` Taskbar Mutations:** Hiding the taskbar uses RAM-only `SW_HIDE` + `SPI_SETWORKAREA(fWinIni=0)`, preserving the Windows 11 `Win` key and restoring cleanly via `Ctrl + Alt + Shift + R`, `Kora.exe --restore-taskbar [--silent]`, or `restore-taskbar.ps1`.
- **Verifiable Releases:** Official GitHub Releases include:
  - `SHA256SUMS.txt` covering `Kora.exe`, `Kora-Setup-<tag>-x64.exe`, `Kora-<tag>-win-x64.zip`, and `Kora-<tag>-x64.msix` (when built with Windows SDK)
  - GitHub build provenance attestations (`actions/attest-build-provenance@v2`) verifiable with `gh attestation verify`

```powershell
# Verify downloaded file SHA256 hash against SHA256SUMS.txt
Get-FileHash .\Kora-Setup-v1.1.1-x64.exe -Algorithm SHA256
```

---

## SmartScreen & Antivirus False-Positive Guidance

Because Kora is an independent open-source desktop shell that does not yet carry a paid EV Authenticode certificate, Windows Defender SmartScreen or third-party antivirus software may occasionally display an "Unknown publisher" prompt or heuristic warning on newly published releases.

- **Always download only from** <https://github.com/kcccn/Kora/releases> and verify against `SHA256SUMS.txt`.
- **Build locally if preferred:** Every line of source is public; run `powershell -ExecutionPolicy Bypass -File .\build.ps1` to produce `Kora.exe` directly on your machine.
- **Report false positives:** If your antivirus flags an official release binary, please open an Issue with the vendor name, detection rule name, database version, and file SHA256. Maintainers submit official releases to Microsoft Defender WDSI, 360 Security, and Huorong — see [packaging/DISTRIBUTION.md](packaging/DISTRIBUTION.md).

---

## 安全策略（简体中文摘要）

- **私密漏洞反馈**：请通过 [GitHub Security Advisories](https://github.com/kcccn/Kora/security/advisories/new) 私密提交安全漏洞或隐私问题，勿在公开 Issue 中粘贴敏感信息或未脱敏日志。
- **核心承诺**：零 DLL 注入、零遥测、零后台联网、零第三方依赖、默认安全模式、零 `ABS_AUTOHIDE`/`StuckRects3` 写入、零 `EnableWindow(false)`（保留 `Win` 键），并支持随时通过 `Ctrl + Alt + Shift + R` 或 `Kora.exe --restore-taskbar` 一键还原。
- **发布校验与防误报**：官方 Release 附带 `SHA256SUMS.txt` 与 GitHub 构建溯源证明；如遇 SmartScreen“未知发布者”或杀软误报，请核对哈希后放心使用，或直接使用 `build.ps1` 本地从源码编译。
