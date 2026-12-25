; Kora Simplified Chinese language overrides for Inno Setup 6
; Loaded after compiler:Default.isl when compiler:Languages\ChineseSimplified.isl
; is not pre-installed (e.g. GitHub Actions windows-latest).

[LangOptions]
LanguageName=简体中文
LanguageID=$0804
LanguageCodePage=936
DialogFontName=Microsoft YaHei UI
DialogFontSize=9
WelcomeFontName=Microsoft YaHei UI
WelcomeFontSize=12
TitleFontName=Microsoft YaHei UI
TitleFontSize=29
CopyrightFontName=Microsoft YaHei UI
CopyrightFontSize=9

[Messages]
SetupAppTitle=安装程序
SetupWindowTitle=安装 - %1
UninstallAppTitle=卸载
UninstallAppFullTitle=%1 卸载程序
ButtonBack=< 上一步(&B)
ButtonNext=下一步(&N) >
ButtonInstall=安装(&I)
ButtonOK=确定
ButtonCancel=取消
ButtonYes=是(&Y)
ButtonYesToAll=全是(&A)
ButtonNo=否(&N)
ButtonNoToAll=全否(&O)
ButtonFinish=完成(&F)
ButtonBrowse=浏览(&R)...
ButtonWizardBrowse=浏览(&R)...
ButtonNewFolder=新建文件夹(&M)
SelectLanguageTitle=选择安装语言
SelectLanguageLabel=请选择安装过程中使用的语言：
WelcomeLabel1=欢迎使用 [name] 安装向导
WelcomeLabel2=本程序将在您的计算机上安装 [name/ver]。%n%nKora 默认采用安全模式（零系统改动、零遥测、无需管理员权限），可随时一键还原 Windows 原生任务栏。%n%n建议您在继续之前关闭所有其他正在运行的应用程序。
WizardLicense=许可协议
LicenseLabel=在继续之前，请阅读以下重要信息。
LicenseLabel3=请阅读以下许可协议。在继续安装之前，您必须接受此协议的条款。
LicenseAccepted=我接受协议(&A)
LicenseNotAccepted=我不接受协议(&D)
WizardSelectDir=选择目标位置
SelectDirDesc=您想将 [name] 安装到哪里？
SelectDirLabel3=安装程序将把 [name] 安装到以下文件夹中。
SelectDirBrowseLabel=若要继续，请单击“下一步”。如果您想选择其他文件夹，请单击“浏览”。
WizardSelectTasks=选择附加任务
SelectTasksDesc=应执行哪些附加任务？
SelectTasksLabel2=请选择您希望安装程序在安装 [name] 时执行的附加任务，然后单击“下一步”。
WizardReady=准备安装
ReadyLabel1=安装程序现已准备好在您的计算机上安装 [name]。
ReadyLabel2a=单击“安装”以继续安装，或者如果您想查看或更改任何设置，请单击“上一步”。
WizardInstalling=正在安装
InstallingLabel=正在您的计算机上安装 [name]，请稍候。
FinishedHeadingLabel=正在完成 [name] 安装向导
FinishedLabelNoIcons=安装程序已在您的计算机上完成 [name] 的安装。
FinishedLabel=安装程序已在您的计算机上完成 [name] 的安装。可通过选择已安装的快捷方式来启动此应用程序。
ClickFinish=单击“完成”退出安装程序。
UninstallStatusLabel=正在从您的计算机中卸载 %1，并确保 Windows 原生任务栏保持恢复状态，请稍候...
ConfirmUninstall=您确定要完全卸载 %1 及其所有组件吗？%n%n卸载前将自动还原 Windows 原生任务栏状态。
UninstalledAll=%1 已成功从您的计算机中移除。
UninstalledMost=%1 卸载已完成。%n%n部分文件或文件夹无法自动移除，您可手动删除它们。
ExitSetupTitle=退出安装程序
ExitSetupMessage=安装尚未完成。如果现在退出，程序将不会被安装。%n%n您以后可以再次运行安装程序以完成安装。%n%n要退出安装程序吗？
AboutSetupMenuItem=关于安装程序(&A)...
AboutSetupTitle=关于安装程序
