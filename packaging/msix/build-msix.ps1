<#
.SYNOPSIS
    Builds an x64 MSIX package for Kora (sideloading or Microsoft Store submission).
.DESCRIPTION
    Stages Kora.exe, AppxManifest.xml, Assets\*, and documentation, generates a PRI
    resource index when makepri.exe is available (for .scale-200 PNG assets), packs
    dist\Kora-<version>-x64.msix with Windows SDK makeappx.exe, and optionally signs
    the package with signtool.exe.
.EXAMPLE
    .\packaging\msix\build-msix.ps1 -Version v1.1.0 -StoreUpload
.EXAMPLE
    .\packaging\msix\build-msix.ps1 -Version v1.1.0 -CertPfx .\dev-cert.pfx
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$OutDir = "",
    [string]$IdentityName = "",
    [string]$Publisher = "",
    [string]$CertPfx = "",
    [string]$CertPassword = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com",
    [switch]$StoreUpload
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)

function Find-WindowsSdkTool {
    param([Parameter(Mandatory = $true)][string]$ToolName)

    $onPath = Get-Command $ToolName -ErrorAction SilentlyContinue
    if ($onPath) {
        return $onPath.Source
    }

    $kitsRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    if (Test-Path -LiteralPath $kitsRoot) {
        $candidates = Get-ChildItem -Path $kitsRoot -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
            Sort-Object { [version]$_.Name } -Descending

        foreach ($verDir in $candidates) {
            $exe = Join-Path $verDir.FullName ("x64\" + $ToolName)
            if (Test-Path -LiteralPath $exe) {
                return $exe
            }
        }

        $fallback = Join-Path $kitsRoot ("x64\" + $ToolName)
        if (Test-Path -LiteralPath $fallback) {
            return $fallback
        }
    }

    return $null
}

function Resolve-VersionInfo {
    param([string]$InputVersion, [string]$RootPath)

    $displayVer = $InputVersion.Trim()
    if ([string]::IsNullOrWhiteSpace($displayVer)) {
        $asmInfo = Join-Path $RootPath "src\AssemblyInfo.cs"
        if (Test-Path -LiteralPath $asmInfo) {
            $match = Select-String -Path $asmInfo -Pattern 'AssemblyInformationalVersion\("([^"]+)"\)'
            if ($match -and $match.Matches.Count -gt 0) {
                $displayVer = "v" + $match.Matches[0].Groups[1].Value
            }
        }
        if ([string]::IsNullOrWhiteSpace($displayVer)) {
            $displayVer = "v1.1.0"
        }
    }

    $clean = $displayVer.TrimStart('v', 'V')
    $basePart = ($clean -split '-')[0]
    $parts = $basePart -split '\.'
    if ($parts.Count -lt 3 -or ($parts | Where-Object { $_ -notmatch '^\d+$' }).Count -gt 0) {
        throw "Unable to derive a 4-part numeric MSIX Identity Version from '$displayVer'."
    }
    while ($parts.Count -lt 4) {
        $parts += "0"
    }
    $numericVer = ($parts[0..3] -join ".")

    return @{
        FileTag        = $displayVer
        NumericVersion = $numericVer
    }
}

$makeappx = Find-WindowsSdkTool -ToolName "makeappx.exe"
if (-not $makeappx) {
    Write-Host ""
    Write-Host "ERROR: Windows SDK 'makeappx.exe' was not found on this machine." -ForegroundColor Red
    Write-Host "Install the Windows 10/11 SDK to build MSIX packages:" -ForegroundColor Yellow
    Write-Host "  Option 1 (Winget):  winget install Microsoft.WindowsSDK.10.0.26100"
    Write-Host "  Option 2 (VS):      Visual Studio Installer -> Individual Components -> Windows 11 SDK"
    Write-Host "  Option 3 (Web):     https://developer.microsoft.com/windows/downloads/windows-sdk/"
    exit 1
}

$exePath = Join-Path $repoRoot "Kora.exe"
if (-not (Test-Path -LiteralPath $exePath)) {
    throw "Kora.exe not found at '$exePath'. Run 'powershell -ExecutionPolicy Bypass -File .\build.ps1' first."
}

$manifestTemplate = Join-Path $scriptDir "AppxManifest.xml"
if (-not (Test-Path -LiteralPath $manifestTemplate)) {
    throw "AppxManifest.xml not found at '$manifestTemplate'."
}

$assetsDir = Join-Path $scriptDir "Assets"
$requiredAssets = @(
    "Square44x44Logo.png",
    "Square44x44Logo.scale-200.png",
    "Square150x150Logo.png",
    "Square150x150Logo.scale-200.png",
    "Wide310x150Logo.png",
    "StoreLogo.png",
    "StoreLogo.scale-200.png"
)

$missingAssets = @($requiredAssets | Where-Object { -not (Test-Path -LiteralPath (Join-Path $assetsDir $_)) })
if ($missingAssets.Count -gt 0) {
    Write-Host "Missing Store PNG assets ($($missingAssets -join ', ')); running generate-store-assets.ps1..."
    & (Join-Path $scriptDir "generate-store-assets.ps1")
}

$verInfo = Resolve-VersionInfo -InputVersion $Version -RootPath $repoRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "dist"
}
[void][System.IO.Directory]::CreateDirectory($OutDir)

$msixFileName = "Kora-$($verInfo.FileTag)-x64.msix"
$msixPath = Join-Path $OutDir $msixFileName

$stageDir = Join-Path ([System.IO.Path]::GetTempPath()) ("kora-msix-stage-" + [Guid]::NewGuid().ToString("N"))
$priDir = Join-Path ([System.IO.Path]::GetTempPath()) ("kora-msix-pri-" + [Guid]::NewGuid().ToString("N"))
[void][System.IO.Directory]::CreateDirectory($stageDir)
[void][System.IO.Directory]::CreateDirectory($priDir)

try {
    # Stage application payload and documentation
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $stageDir "Kora.exe") -Force
    foreach ($doc in @("README.md", "PRIVACY.md", "LICENSE", "restore-taskbar.ps1")) {
        $docSrc = Join-Path $repoRoot $doc
        if (Test-Path -LiteralPath $docSrc) {
            Copy-Item -LiteralPath $docSrc -Destination (Join-Path $stageDir $doc) -Force
        }
    }

    $stageAssets = Join-Path $stageDir "Assets"
    [void][System.IO.Directory]::CreateDirectory($stageAssets)
    Copy-Item -Path (Join-Path $assetsDir "*.png") -Destination $stageAssets -Force

    # Load and update AppxManifest.xml cleanly via XML DOM
    [xml]$xml = Get-Content -LiteralPath $manifestTemplate -Encoding UTF8
    $nsMgr = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
    $nsMgr.AddNamespace("m", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
    $identityNode = $xml.SelectSingleNode("/m:Package/m:Identity", $nsMgr)
    if ($null -eq $identityNode) {
        throw "Invalid AppxManifest.xml: missing <Identity> element."
    }

    $identityNode.SetAttribute("Version", $verInfo.NumericVersion)
    if (-not [string]::IsNullOrWhiteSpace($IdentityName)) {
        $identityNode.SetAttribute("Name", $IdentityName)
    }
    if (-not [string]::IsNullOrWhiteSpace($Publisher)) {
        $identityNode.SetAttribute("Publisher", $Publisher)
    }

    $stagedManifest = Join-Path $stageDir "AppxManifest.xml"
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $xmlSettings = New-Object System.Xml.XmlWriterSettings
    $xmlSettings.Indent = $true
    $xmlSettings.Encoding = $utf8NoBom
    $writer = [System.Xml.XmlWriter]::Create($stagedManifest, $xmlSettings)
    try {
        $xml.Save($writer)
    }
    finally {
        $writer.Dispose()
    }

    # Generate a single unified resources.pri when makepri.exe is available so .scale-200 PNG variants are indexed cleanly
    $makepri = Find-WindowsSdkTool -ToolName "makepri.exe"
    if ($makepri) {
        $priConfig = Join-Path $priDir "priconfig.xml"
        $priOut = Join-Path $priDir "resources.pri"
        & $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "makepri createconfig failed with exit code $LASTEXITCODE"
        }

        # Remove <packaging> autoResourcePackage splitting so a standalone .msix holds a single resources.pri
        [xml]$priCfgXml = Get-Content -LiteralPath $priConfig -Encoding UTF8
        $packagingNode = $priCfgXml.SelectSingleNode("/resources/packaging")
        if ($null -ne $packagingNode) {
            [void]$packagingNode.ParentNode.RemoveChild($packagingNode)
            $priCfgXml.Save($priConfig)
        }

        & $makepri new /pr $stageDir /cf $priConfig /mn $stagedManifest /of $priOut /o | Out-Host
        if ($LASTEXITCODE -ne 0) {
            throw "makepri new failed with exit code $LASTEXITCODE"
        }
        Copy-Item -LiteralPath $priOut -Destination (Join-Path $stageDir "resources.pri") -Force
    }

    Write-Host "Packing MSIX using: $makeappx"
    & $makeappx pack /v /o /d $stageDir /p $msixPath
    if ($LASTEXITCODE -ne 0) {
        throw "makeappx pack failed with exit code $LASTEXITCODE"
    }

    $sizeKB = [Math]::Round((Get-Item -LiteralPath $msixPath).Length / 1KB, 1)
    Write-Host "MSIX package created: $msixPath ($sizeKB KB)" -ForegroundColor Green

    if ($StoreUpload) {
        $effectivePub = $identityNode.GetAttribute("Publisher")
        Write-Host "StoreUpload mode: skipping local signing (Microsoft Store signs uploaded MSIX packages)." -ForegroundColor Cyan
        if ($effectivePub -eq "CN=KoraContributors") {
            Write-Host "Note: Identity/@Publisher is still placeholder 'CN=KoraContributors'. Pass -IdentityName and -Publisher from Partner Center before uploading to Microsoft Store." -ForegroundColor Yellow
        }
    }
    elseif (-not [string]::IsNullOrWhiteSpace($CertPfx)) {
        if (-not (Test-Path -LiteralPath $CertPfx)) {
            throw "Certificate PFX not found: $CertPfx"
        }
        $signtool = Find-WindowsSdkTool -ToolName "signtool.exe"
        if (-not $signtool) {
            throw "Windows SDK 'signtool.exe' not found; cannot sign MSIX."
        }

        $effectivePwd = $CertPassword
        if ([string]::IsNullOrWhiteSpace($effectivePwd) -and -not [string]::IsNullOrWhiteSpace($env:MSIX_CERT_PASSWORD)) {
            $effectivePwd = $env:MSIX_CERT_PASSWORD
        }

        $signArgs = @("sign", "/fd", "SHA256", "/f", $CertPfx)
        if (-not [string]::IsNullOrWhiteSpace($effectivePwd)) {
            $signArgs += @("/p", $effectivePwd)
        }
        if (-not [string]::IsNullOrWhiteSpace($TimestampUrl)) {
            $signArgs += @("/tr", $TimestampUrl, "/td", "SHA256")
        }
        $signArgs += $msixPath

        Write-Host "Signing MSIX using: $signtool"
        & $signtool @signArgs
        if ($LASTEXITCODE -ne 0) {
            throw "signtool failed with exit code $LASTEXITCODE"
        }
        Write-Host "MSIX signed successfully: $msixPath" -ForegroundColor Green
    }
    else {
        Write-Host "Package is unsigned. Pass -CertPfx <path.pfx> to sign for sideloading, or -StoreUpload for Microsoft Store submission." -ForegroundColor Yellow
    }
}
finally {
    if (Test-Path -LiteralPath $stageDir) {
        Remove-Item -LiteralPath $stageDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path -LiteralPath $priDir) {
        Remove-Item -LiteralPath $priDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
