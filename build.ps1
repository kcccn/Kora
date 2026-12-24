param([switch]$Test)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fw "csc.exe"
$wpf = Join-Path $fw "WPF"
$out = Join-Path $root "Kora.exe"
$iconPath = Join-Path $root "assets\kora.ico"

if (-not (Test-Path $csc)) {
    Write-Error "C# compiler not found at: $csc"
}

$sources = @(Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" -File)
$options = @("/target:winexe")
if ($Test) {
    $bin = Join-Path $root "bin"
    [void][IO.Directory]::CreateDirectory($bin)
    $out = Join-Path $bin "Kora.Tests.exe"
    $sources = @($sources | Where-Object Name -ne "ShellApi.cs")
    $sources += Get-ChildItem -Path (Join-Path $root "tests") -Filter "*.cs" -File
    $options = @("/target:exe", "/main:Kora.Regression")
} elseif (Test-Path $iconPath) {
    $options += "/win32icon:$iconPath"
}

& $csc /nologo /optimize+ /platform:x64 /out:$out @options `
    /r:"$wpf\PresentationFramework.dll" `
    /r:"$wpf\PresentationCore.dll" `
    /r:"$wpf\WindowsBase.dll" `
    /r:"$fw\System.Xaml.dll" `
    /r:"$fw\System.Drawing.dll" `
    /r:"$fw\System.Windows.Forms.dll" `
    /r:"$fw\Microsoft.CSharp.dll" `
    $sources.FullName

if ($LASTEXITCODE -eq 0) {
    $sizeKB = [math]::Round((Get-Item $out).Length / 1KB, 1)
    Write-Host "Build succeeded: $out ($sizeKB KB)"
    if ($Test) {
        & $out
        if ($LASTEXITCODE -ne 0) { throw "Regression tests failed ($LASTEXITCODE)" }
    }
} else {
    Write-Error "Build failed with exit code $LASTEXITCODE"
}
