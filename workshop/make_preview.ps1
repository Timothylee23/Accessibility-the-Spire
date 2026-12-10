# Draws the Workshop preview image (workshop\image.png).
# Usage: powershell -ExecutionPolicy Bypass -File workshop\make_preview.ps1
param([string]$OutPath = (Join-Path $PSScriptRoot "image.png"))
Add-Type -AssemblyName System.Drawing

$size = 1024
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

function C([string]$hex) { return [System.Drawing.ColorTranslator]::FromHtml("#" + $hex) }

function RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, 2 * $r, 2 * $r, 180, 90)
    $p.AddArc($x + $w - 2 * $r, $y, 2 * $r, 2 * $r, 270, 90)
    $p.AddArc($x + $w - 2 * $r, $y + $h - 2 * $r, 2 * $r, 2 * $r, 0, 90)
    $p.AddArc($x, $y + $h - 2 * $r, 2 * $r, 2 * $r, 90, 90)
    $p.CloseFigure()
    return $p
}

function CenterText([string]$text, $font, $brush, [float]$y) {
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($text, $font, $brush, ([System.Drawing.RectangleF]::new(0, $y, $size, 400)), $fmt)
}

# Background: dark blue gradient with a gold frame
$bgRect = New-Object System.Drawing.Rectangle 0, 0, $size, $size
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $bgRect, (C "232A40"), (C "0D0F17"), 90
$g.FillRectangle($bg, $bgRect)
$gold = C "EFC851"
$frame = RoundRect 24 24 ($size - 48) ($size - 48) 36
$g.DrawPath((New-Object System.Drawing.Pen $gold, 6), $frame)

# Title
$titleFont = New-Object System.Drawing.Font "Segoe UI Black", 104, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$white = New-Object System.Drawing.SolidBrush (C "F4F1E8")
$goldBrush = New-Object System.Drawing.SolidBrush $gold
CenterText "ACCESSIBILITY" $titleFont $white 70
CenterText "PACK" $titleFont $goldBrush 180

# Palette swatches: good / bad color pairs for each palette
$labelFont = New-Object System.Drawing.Font "Segoe UI Semibold", 34, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$grey = New-Object System.Drawing.SolidBrush (C "B9BCC8")
$palettes = @(
    @{ Name = "Deuteranopia"; Good = "4DB8FF"; Bad = "FF9F1C" },
    @{ Name = "Protanopia"; Good = "4DB8FF"; Bad = "FFC233" },
    @{ Name = "Tritanopia"; Good = "3DFFB0"; Bad = "FF4D6A" }
)
$colW = 300
$startX = ($size - 3 * $colW) / 2
$circleY = 360
$d = 104
for ($i = 0; $i -lt 3; $i++) {
    $p = $palettes[$i]
    $cx = $startX + $i * $colW + $colW / 2
    $outline = New-Object System.Drawing.Pen (C "0D0F17"), 6
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (C $p.Good)), [float]($cx - $d - 6), [float]$circleY, [float]$d, [float]$d)
    $g.DrawEllipse($outline, [float]($cx - $d - 6), [float]$circleY, [float]$d, [float]$d)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (C $p.Bad)), [float]($cx + 6), [float]$circleY, [float]$d, [float]$d)
    $g.DrawEllipse($outline, [float]($cx + 6), [float]$circleY, [float]$d, [float]$d)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($p.Name, $labelFont, $grey, ([System.Drawing.RectangleF]::new([float]($cx - $colW / 2), [float]($circleY + $d + 14), [float]$colW, 60)), $fmt)
}

# Feature chips (2 x 2)
$chipFont = New-Object System.Drawing.Font "Segoe UI Semibold", 44, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$chipFill = New-Object System.Drawing.SolidBrush (C "2C3450")
$chipPen = New-Object System.Drawing.Pen (C "4A5578"), 3
$chips = @("Colorblind colors", "Bigger text", "Extra keys", "Intent labels")
$chipW = 410
$chipH = 96
$gap = 28
$chipX0 = ($size - 2 * $chipW - $gap) / 2
$chipY0 = 640
for ($i = 0; $i -lt 4; $i++) {
    $x = $chipX0 + ($i % 2) * ($chipW + $gap)
    $y = $chipY0 + [math]::Floor($i / 2) * ($chipH + $gap)
    $path = RoundRect $x $y $chipW $chipH 26
    $g.FillPath($chipFill, $path)
    $g.DrawPath($chipPen, $path)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = [System.Drawing.StringAlignment]::Center
    $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
    $g.DrawString($chips[$i], $chipFont, $white, ([System.Drawing.RectangleF]::new([float]$x, [float]$y, [float]$chipW, [float]$chipH)), $fmt)
}

# Footer
$footFont = New-Object System.Drawing.Font "Segoe UI", 34, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
CenterText "A Slay the Spire 2 mod" $footFont $grey 900

$g.Dispose()
$bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"saved {0} ({1:N0} bytes)" -f $OutPath, (Get-Item $OutPath).Length
