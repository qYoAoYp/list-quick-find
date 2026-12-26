$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'assets'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$size = 256
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$rect = New-Object System.Drawing.RectangleF 8, 8, 240, 240
$r = 54.0
$d = $r * 2
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
$path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
$path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
$path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
$path.CloseFigure()

$c1 = [System.Drawing.Color]::FromArgb(96, 165, 250)
$c2 = [System.Drawing.Color]::FromArgb(37, 99, 235)
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $c1, $c2, 48
$g.FillPath($bg, $path)

$deco = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(24, 255, 255, 255))
$g.FillEllipse($deco, 120, -80, 220, 220)
$g.FillEllipse($deco, -60, 130, 170, 170)

$borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(95, 255, 255, 255)), 6
$g.DrawPath($borderPen, $path)

$whitePen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 19
$whitePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$whitePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$g.DrawEllipse($whitePen, 67, 61, 98, 98)
$g.DrawLine($whitePen, 149, 145, 197, 193)

$accent = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(250, 204, 21))
$g.FillEllipse($accent, 177, 164, 44, 44)
$accentRing = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 255, 255, 90)), 4
$g.DrawEllipse($accentRing, 177, 164, 44, 44)

$pngPath = Join-Path $outDir 'app.png'
$icoPath = Join-Path $outDir 'app.ico'
$bmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)

# Save a 32-bit icon at several common sizes. A multi-image ICO is assembled manually
# so Explorer and the taskbar can pick a crisp, size-appropriate rendering.
function New-IconPng([int]$s) {
    $scaled = New-Object System.Drawing.Bitmap $s, $s
    $sg = [System.Drawing.Graphics]::FromImage($scaled)
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $sg.DrawImage($bmp, 0, 0, $s, $s)
    $ms = New-Object System.IO.MemoryStream
    $scaled.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $sg.Dispose(); $scaled.Dispose(); $ms.Dispose()
    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = @()
foreach ($s in $sizes) { $images += ,(New-IconPng $s) }
$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$images[$i].Length)
    $bw.Write([uint32]$offset)
    $offset += $images[$i].Length
}
for ($i = 0; $i -lt $sizes.Count; $i++) { $bw.Write($images[$i]) }
$bw.Flush(); $bw.Close(); $fs.Close()

$g.Dispose(); $bmp.Dispose()
Write-Output "Wrote $pngPath and $icoPath"
