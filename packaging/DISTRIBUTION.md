# Kora Distribution & Release Playbook

This guide covers all official distribution, signing, and reputation channels for Kora (`v1.1.1+`):

- **GitHub Releases (Automated via `.github/workflows/ci-release.yml`)**: `Kora-Setup-<tag>-x64.exe` (Inno Setup 6 per-user installer), `Kora-<tag>-win-x64.zip` (portable archive), `Kora-<tag>-x64.msix` (Microsoft Store / MSIX package), standalone `Kora.exe`, `SHA256SUMS.txt`, and `actions/attest-build-provenance` attestations.
- **Microsoft Store** (MSIX upload — Store signs packages automatically, eliminating SmartScreen warnings).
- **Windows Package Manager (`winget`)** (`microsoft/winget-pkgs`).
- **SignPath Foundation** (free Authenticode code signing for open-source releases).
- **Antivirus False-Positive Submission** (Microsoft Defender WDSI, 360 Security, Huorong).

---

## 1. Microsoft Store ($0 Individual Developer Account & MSIX Upload)

Microsoft eliminated the one-time individual developer registration fee for Microsoft Store in eligible regions, allowing free publication of signed desktop MSIX apps.

### Step-by-Step

1. **Create a Partner Center Account & Reserve App Name**
   - Register an individual developer account at <https://partner.microsoft.com/dashboard/windows>.
   - Create a new app and reserve the name **Kora** (or your reserved Store display name).
   - Open **Product management -> Product identity** and copy the exact values assigned by Partner Center:
     - `Package/Identity/Name` (e.g. `12345Publisher.Kora`)
     - `Package/Identity/Publisher` (e.g. `CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX`)
2. **Build the Store-Ready MSIX Locally or in CI**
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   powershell -ExecutionPolicy Bypass -File .\packaging\msix\generate-store-assets.ps1
   powershell -ExecutionPolicy Bypass -File .\packaging\msix\build-msix.ps1 `
     -Version v1.1.1 `
     -IdentityName "<PartnerCenter-Package-Identity-Name>" `
     -Publisher "<PartnerCenter-Package-Identity-Publisher>" `
     -StoreUpload
   ```
   - Output: `dist\Kora-v1.1.1-x64.msix`.
   - Leave `-CertPfx` unset when using `-StoreUpload`: Microsoft Store applies its own trusted signature during ingestion.
3. **Configure Submission Metadata in Partner Center**
   - **Privacy Policy URL**: `https://github.com/kcccn/Kora/blob/main/PRIVACY.md`
   - **Packages**: Upload `Kora-v1.1.1-x64.msix` (Windows 10/11 x64).
   - **Notes for Certification (required for `runFullTrust`)**:
     > Kora is a lightweight MIT-licensed Win32/WPF desktop shell (Menu Bar, Dock, Control Center, Spotlight). `runFullTrust` is required for standard Win32 desktop shell APIs (`SHAppBarMessage`, DWM window thumbnails, CoreAudio, WMI/DDC-CI display brightness, and user-opt-in taskbar visibility). Kora starts in Safe Mode by default (zero taskbar or registry changes without explicit user consent), performs zero DLL injection into `explorer.exe`, collects zero telemetry, and ships full source code at https://github.com/kcccn/Kora.
4. **Local Sideload Verification (Optional)**
   - Before Store upload, test the MSIX locally with a self-signed dev `.pfx`:
     ```powershell
     .\packaging\msix\build-msix.ps1 -Version v1.1.1 -CertPfx .\dev-cert.pfx
     ```

---

## 2. Winget (`microsoft/winget-pkgs`) Submission

Manifests targeting Winget schema `1.9.0` live in [`packaging/winget/`](winget/):
- `kcccn.Kora.yaml` (version manifest)
- `kcccn.Kora.installer.yaml` (Inno Setup per-user `x64` installer + portable `zip` metadata)
- `kcccn.Kora.locale.en-US.yaml` (default English locale)
- `kcccn.Kora.locale.zh-CN.yaml` (Simplified Chinese locale)

### First Submission (`v1.1.1`)

1. Publish the GitHub Release `v1.1.1` (pushing tag `v1.1.1` triggers `.github/workflows/ci-release.yml` automatically).
2. Download `SHA256SUMS.txt` from the release and update the version/URLs and replace both `<REPLACE_WITH_SHA256>` placeholders in `packaging/winget/kcccn.Kora.installer.yaml` with the exact 64-character hex SHA256 hashes of `Kora-Setup-v1.1.1-x64.exe` and `Kora-v1.1.1-win-x64.zip`.
3. Validate locally on Windows:
   ```powershell
   winget validate --manifest .\packaging\winget
   ```
4. Submit to `microsoft/winget-pkgs` via `wingetcreate`:
   ```powershell
   winget install Microsoft.WingetCreate
   wingetcreate submit .\packaging\winget
   ```
   *(Or manually fork `microsoft/winget-pkgs`, copy the 4 YAML files into `manifests/k/kcccn/Kora/1.1.0/`, and open a Pull Request.)*

### Subsequent Releases

Once merged, update future tags in one command:
```powershell
wingetcreate update kcccn.Kora --version 1.2.0 --urls `
  "https://github.com/kcccn/Kora/releases/download/v1.2.0/Kora-Setup-v1.2.0-x64.exe" `
  "https://github.com/kcccn/Kora/releases/download/v1.2.0/Kora-v1.2.0-win-x64.zip" `
  --submit
```

---

## 3. SignPath Foundation Free OSS Code Signing

Unsigned GitHub Release `.exe` binaries can trigger Windows Defender SmartScreen warnings until reputation builds. [SignPath Foundation](https://signpath.org/) provides free Authenticode signing for qualifying open-source projects.

### Application Checklist

Verify all items before applying at <https://signpath.org/apply/>:
- [x] OSI-approved open-source license (`MIT` in `LICENSE`).
- [x] Deterministic, publicly auditable CI build via GitHub Actions (`.github/workflows/ci-release.yml`).
- [x] Clear privacy policy (`PRIVACY.md`) and zero telemetry / zero bundled adware.
- [ ] Code signing policy section in `README.md` or `SECURITY.md` stating who approves releases and citing SignPath Foundation as required by SignPath's OSS terms.
- [ ] Branch protection on `main` (recommended so signing only occurs on reviewed commits/tags).

### CI Integration Point

Once approved, configure `SIGNPATH_API_TOKEN`, `SIGNPATH_ORG_ID`, `SIGNPATH_PROJECT_SLUG`, and `SIGNPATH_SIGNING_POLICY_SLUG` as GitHub Environment secrets and insert `signpath/github-action-submit-signing-request` into `.github/workflows/ci-release.yml`:
1. Sign `Kora.exe` **before** running Inno Setup (`ISCC.exe`) and ZIP packaging.
2. Sign `release/Kora-Setup-<tag>-x64.exe` **after** `ISCC.exe` completes and **before** computing `SHA256SUMS.txt` and `actions/attest-build-provenance`.

---

## 4. Antivirus False-Positive Submission (Defender WDSI, 360, Huorong)

Because desktop shells interact with Win32 window/taskbar APIs, newly released binaries (especially before Authenticode reputation matures) can occasionally trigger heuristic alerts. Always submit official release binaries immediately after publishing a tag.

### Pre-Submission Checklist
- Download the exact GitHub Release artifact (`Kora-Setup-<tag>-x64.exe` and `Kora.exe`) and verify its hash against `SHA256SUMS.txt`.
- Include the public source link (`https://github.com/kcccn/Kora`), release tag URL, `PRIVACY.md` link, and note that the binary is built reproducibly from pure C#/WPF via `build.ps1` with zero third-party dependencies and zero DLL injection.

### Vendor Portals

| Vendor | Submission Channel | Recommended Notes |
| :--- | :--- | :--- |
| **Microsoft Defender (WDSI)** | <https://www.microsoft.com/en-us/wdsi/filesubmission> | Choose **Software developer**, upload `Kora-Setup-<tag>-x64.exe` and `Kora.exe`, select **Incorrectly detected as malware/PUA**, and link the GitHub Release + `SHA256SUMS.txt`. |
| **360 Security (360安全中心)** | Software certification: <https://open.soft.360.cn/><br>False-positive appeal: <https://fuwu.360.cn/shensu/putong> | Register via 360 Open Platform for whitelisting (`Kora.exe` & Setup `.exe`), or submit SHA256 + GitHub Release URL via the appeal portal. |
| **Huorong Security (火绒安全)** | Forum feedback: <https://bbs.huorong.cn/> (误报反馈)<br>Email: `support@huorong.cn` | Attach a password-protected zip (`infected`) or share the official GitHub Release link + SHA256, specifying the exact detection rule name and Huorong virus database version. |
