# Draws the 1400x1400 podcast cover. Podcast directories require square art of at
# least 1400 px; this keeps the church colours and logo and needs no design tool.
# Re-run it after changing the church name or colours:
#   powershell -ExecutionPolicy Bypass -File .\tools\make-podcast-cover.ps1
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$logoPath = Join-Path $root 'wwwroot\images\rccg-logo-circle.png'
$outPath = Join-Path $root 'wwwroot\images\podcast-cover.jpg'

$size = 1400
$bitmap = New-Object System.Drawing.Bitmap($size, $size)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = 'AntiAlias'
$graphics.TextRenderingHint = 'AntiAliasGridFit'
$graphics.InterpolationMode = 'HighQualityBicubic'

# Navy background with a warm glow rising from the bottom, echoing the site.
$background = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 0)),
    (New-Object System.Drawing.Point(0, $size)),
    [System.Drawing.Color]::FromArgb(255, 6, 20, 48),
    [System.Drawing.Color]::FromArgb(255, 16, 49, 110))
$graphics.FillRectangle($background, 0, 0, $size, $size)

$glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$glowPath.AddEllipse(250, 620, 900, 900)
$glow = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
$glow.CenterColor = [System.Drawing.Color]::FromArgb(150, 216, 169, 51)
$glow.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 216, 169, 51))
$graphics.FillPath($glow, $glowPath)

$ring = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(90, 216, 169, 51), 3)
$graphics.DrawEllipse($ring, 90, 90, 1220, 1220)
$graphics.DrawEllipse($ring, 120, 120, 1160, 1160)

if (Test-Path -LiteralPath $logoPath) {
    $logo = [System.Drawing.Image]::FromFile($logoPath)
    $graphics.DrawImage($logo, [int](($size - 300) / 2), 210, 300, 300)
    $logo.Dispose()
}

function Write-Centered {
    param([string]$Text, [System.Drawing.Font]$Font, [System.Drawing.Brush]$Brush, [int]$Top, [int]$Width = 1300)
    $format = New-Object System.Drawing.StringFormat
    $format.Alignment = 'Center'
    $format.LineAlignment = 'Center'
    $rect = New-Object System.Drawing.RectangleF([float](($size - $Width) / 2), [float]$Top, [float]$Width, [float]120)
    $graphics.DrawString($Text, $Font, $Brush, $rect, $format)
}

$white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$gold = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 232, 190, 82))
$soft = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(215, 255, 255, 255))

$titleFont = New-Object System.Drawing.Font('Georgia', 96, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$subFont = New-Object System.Drawing.Font('Georgia', 54, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$smallFont = New-Object System.Drawing.Font('Segoe UI', 34, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)

Write-Centered 'RCCG' $subFont $gold 545
Write-Centered 'JESUS COVENANT' $titleFont $white 610
Write-Centered 'SERMON AUDIO' $subFont $gold 730
Write-Centered 'BODIJA, IBADAN' $smallFont $soft 830

$graphics.Dispose()
$bitmap.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Jpeg)
$bitmap.Dispose()
Write-Host "Wrote $outPath (1400x1400)"
