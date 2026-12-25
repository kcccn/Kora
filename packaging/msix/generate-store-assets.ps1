<#
.SYNOPSIS
    Generates crisp Microsoft Store / MSIX PNG visual assets from assets\kora.png.
.DESCRIPTION
    Uses built-in .NET System.Drawing (zero external dependencies) with HighQualityBicubic
    resampling and TileFlipXY edge clamping to render all required MSIX logo sizes into
    packaging\msix\Assets\.
#>
[CmdletBinding()]
param(
    [string]$SourcePng = "",
    [string]$OutputDir = ""
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)

if ([string]::IsNullOrWhiteSpace($SourcePng)) {
    $SourcePng = Join-Path $repoRoot "assets\kora.png"
}
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $scriptDir "Assets"
}

if (-not (Test-Path -LiteralPath $SourcePng)) {
    throw "Source PNG not found: $SourcePng"
}

[void][System.IO.Directory]::CreateDirectory($OutputDir)

function Render-IconAsset {
    param(
        [System.Drawing.Image]$SourceImage,
        [int]$Width,
        [int]$Height,
        [double]$IconScale,
        [string]$DestinationPath
    )

    $bmp = New-Object System.Drawing.Bitmap($Width, $Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $gfx = $null
    $attrs = $null
    try {
        $bmp.SetResolution(96, 96)
        $gfx = [System.Drawing.Graphics]::FromImage($bmp)
        $gfx.Clear([System.Drawing.Color]::Transparent)
        $gfx.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
        $gfx.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $gfx.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $gfx.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $gfx.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

        $attrs = New-Object System.Drawing.Imaging.ImageAttributes
        $attrs.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)

        $minDim = [Math]::Min($Width, $Height)
        $drawSize = [int][Math]::Round($minDim * $IconScale)
        if ($drawSize -lt 1) { $drawSize = 1 }
        $offsetX = [int][Math]::Floor(($Width - $drawSize) / 2.0)
        $offsetY = [int][Math]::Floor(($Height - $drawSize) / 2.0)

        $destRect = New-Object System.Drawing.Rectangle($offsetX, $offsetY, $drawSize, $drawSize)
        $gfx.DrawImage(
            $SourceImage,
            $destRect,
            0, 0, $SourceImage.Width, $SourceImage.Height,
            [System.Drawing.GraphicsUnit]::Pixel,
            $attrs
        )

        $bmp.Save($DestinationPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        if ($null -ne $attrs) { $attrs.Dispose() }
        if ($null -ne $gfx) { $gfx.Dispose() }
        if ($null -ne $bmp) { $bmp.Dispose() }
    }
}

$assets = @(
    @{ Name = "Square44x44Logo.png";             Width = 44;  Height = 44;  Scale = 0.92 }
    @{ Name = "Square44x44Logo.scale-200.png";   Width = 88;  Height = 88;  Scale = 0.92 }
    @{ Name = "Square150x150Logo.png";           Width = 150; Height = 150; Scale = 0.72 }
    @{ Name = "Square150x150Logo.scale-200.png"; Width = 300; Height = 300; Scale = 0.72 }
    @{ Name = "Wide310x150Logo.png";             Width = 310; Height = 150; Scale = 0.72 }
    @{ Name = "StoreLogo.png";                   Width = 50;  Height = 50;  Scale = 0.92 }
    @{ Name = "StoreLogo.scale-200.png";         Width = 100; Height = 100; Scale = 0.92 }
)

$sourceImg = [System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $SourcePng).Path)
try {
    foreach ($spec in $assets) {
        $dest = Join-Path $OutputDir $spec.Name
        Render-IconAsset -SourceImage $sourceImg -Width $spec.Width -Height $spec.Height -IconScale $spec.Scale -DestinationPath $dest
        $len = (Get-Item -LiteralPath $dest).Length
        Write-Host ("Generated {0} ({1}x{2}, {3} bytes)" -f $spec.Name, $spec.Width, $spec.Height, $len)
    }
}
finally {
    if ($null -ne $sourceImg) { $sourceImg.Dispose() }
}
