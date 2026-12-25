; Kora — Inno Setup 6 Per-User Installer & Safe Uninstaller
;
; Build from repository root:
;   iscc /DAppVersion=1.1.0 packaging\installer\Kora.iss
;
; Optional preprocessor overrides:
;   /DAppVersion=1.1.0            SemVer string displayed in Apps & Features
;   /DAppTag=v1.1.0               Release tag used in OutputBaseFilename
;   /DAppNumericVersion=1.1.0.0   4-part numeric version for PE VersionInfo
;   /DOutputDir=..\..\release     Output directory for the compiled setup .exe

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif

#ifndef AppTag
  #define AppTag "v" + AppVersion
#endif

#ifndef AppNumericVersion
  #define _DashPos Pos("-", AppVersion)
  #if _DashPos > 0
    #define _BaseVer Copy(AppVersion, 1, _DashPos - 1)
  #else
    #define _BaseVer AppVersion
  #endif
  #define AppNumericVersion _BaseVer + ".0"
#endif

#ifndef OutputDir
  #define OutputDir "..\..\dist"
#endif

#ifndef OutputBaseName
  #define OutputBaseName "Kora-Setup-" + AppTag + "-x64"
#endif

#define AppName "Kora"
#define AppPublisher "Kora Contributors"
#define AppURL "https://github.com/kcccn/Kora"
#define AppExeName "Kora.exe"

[Setup]
; Stable GUID so upgrades replace prior per-user installs cleanly and match Winget ProductCode
AppId={{B8E4C7A2-6D1F-4E93-9A55-2F7C8E1D4B3A}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
VersionInfoVersion={#AppNumericVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppNumericVersion}

; Strictly per-user install in %LOCALAPPDATA%\Programs\Kora — zero UAC prompt
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Kora
DefaultGroupName={#AppName}
AllowNoIcons=yes
DisableProgramGroupPage=auto

; x64 (native x64 + ARM64 x64 emulation on Inno Setup 6.3+)
#if Ver >= 0x06030000
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#else
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
#endif

; Assets, compression, and modern UI
SetupIconFile=..\..\assets\kora.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
LicenseFile=..\..\LICENSE
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; Detect running Kora instance via its single-instance mutex
AppMutex=Kora_SingleInstance_Mutex
CloseApplications=yes
CloseApplicationsFilter=*.exe
RestartApplications=no

OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
#if FileExists(CompilerPath + "Languages\ChineseSimplified.isl")
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
#else
Name: "chinesesimplified"; MessagesFile: "compiler:Default.isl,ChineseSimplified.isl"
#endif

[CustomMessages]
english.AdditionalIcons=Additional shortcuts (optional):
chinesesimplified.AdditionalIcons=附加快捷方式（可选）：
english.CreateDesktopIcon=Create a &Desktop shortcut
chinesesimplified.CreateDesktopIcon=创建桌面快捷方式(&D)
english.StartupTasks=Startup options (optional — Safe Mode keeps startup untouched by default):
chinesesimplified.StartupTasks=开机启动选项（可选，默认不写入任何自启项）：
english.LaunchAtLogin=Launch Kora automatically at Windows &login (HKCU Run)
chinesesimplified.LaunchAtLogin=登录 Windows 时自动启动 Kora（仅当前用户）(&L)
english.KoraShortcutComment=Lightweight macOS-inspired desktop shell for Windows
chinesesimplified.KoraShortcutComment=轻量级 Windows 仿 macOS 桌面外壳
english.RestoreTaskbarShortcut=Restore Windows Taskbar
chinesesimplified.RestoreTaskbarShortcut=恢复 Windows 任务栏
english.RestoreTaskbarComment=Immediately restore the native Windows taskbar and reset Kora session state
chinesesimplified.RestoreTaskbarComment=立即还原 Windows 原生任务栏并清理残留会话状态
english.UninstallKora=Uninstall Kora
chinesesimplified.UninstallKora=卸载 Kora
english.LaunchKora=Launch Kora (Safe Mode onboarding on first run)
chinesesimplified.LaunchKora=立即启动 Kora（首次启动进入安全模式引导）
english.RemoveUserDataPrompt=Do you also want to remove your Kora user settings and diagnostic logs?%n%nFolder: %1%n%nChoose "No" if you plan to reinstall or upgrade Kora later.
chinesesimplified.RemoveUserDataPrompt=是否同时删除 Kora 的个人配置文件与本地诊断日志？%n%n目录：%1%n%n如果计划稍后重新安装或升级，建议选择“否”以保留设置。

[Tasks]
; Both tasks are explicitly unchecked by default for user trust
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "autostart"; Description: "{cm:LaunchAtLogin}"; GroupDescription: "{cm:StartupTasks}"; Flags: unchecked

[Files]
Source: "..\..\Kora.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\PRIVACY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\restore-taskbar.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\assets\kora.ico"; DestDir: "{app}\assets"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\assets\kora.ico"; Comment: "{cm:KoraShortcutComment}"
Name: "{group}\{cm:RestoreTaskbarShortcut}"; Filename: "{app}\{#AppExeName}"; Parameters: "--restore-taskbar"; IconFilename: "{app}\assets\kora.ico"; Comment: "{cm:RestoreTaskbarComment}"
Name: "{group}\{cm:UninstallKora}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\assets\kora.ico"; Tasks: desktopicon; Comment: "{cm:KoraShortcutComment}"

[Registry]
; Only written when the user explicitly opts into the unchecked "autostart" task
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Kora"; ValueData: """{app}\{#AppExeName}"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchKora}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Guaranteed clean uninstaller: restore the native Windows taskbar silently BEFORE deleting app files
Filename: "{app}\{#AppExeName}"; Parameters: "--restore-taskbar --silent"; RunOnceId: "RestoreTaskbar"; Flags: runhidden waituntilterminated

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: string;
  RunVal: string;
  RunExe: string;
  AppExe: string;
  EndQuote: Integer;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // Remove HKCU Run entry only if it resolves to this exact installed executable path
    if RegQueryStringValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Kora', RunVal) then
    begin
      RunVal := Trim(RunVal);
      if (Length(RunVal) >= 2) and (RunVal[1] = '"') then
      begin
        EndQuote := Pos('"', Copy(RunVal, 2, Length(RunVal) - 1));
        if EndQuote > 0 then
          RunExe := Copy(RunVal, 2, EndQuote - 1)
        else
          RunExe := RemoveQuotes(RunVal);
      end
      else
      begin
        RunExe := RemoveQuotes(RunVal);
      end;

      AppExe := ExpandConstant('{app}\{#AppExeName}');
      if CompareText(Trim(RunExe), AppExe) = 0 then
      begin
        RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Kora');
      end;
    end;

    // In interactive uninstall, ask cleanly whether to delete %LOCALAPPDATA%\Kora (default: No)
    DataDir := ExpandConstant('{localappdata}\Kora');
    if DirExists(DataDir) and (not UninstallSilent) then
    begin
      if MsgBox(
        FmtMessage(CustomMessage('RemoveUserDataPrompt'), [DataDir]),
        mbConfirmation,
        MB_YESNO or MB_DEFBUTTON2
      ) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;
