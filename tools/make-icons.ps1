# DPI Pilot ikonlarını üretir: resources/icons/app.ico (16–256, PNG sıkıştırmalı) ve logo.png (512).
# Tasarım: mavi→camgöbeği gradyanlı yuvarlak kare, beyaz kalkan, kalkanın içinden geçen ok ("engeli aşan bağlantı").
# Kullanım: powershell -ExecutionPolicy Bypass -File tools/make-icons.ps1
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$outDir = Join-Path $PSScriptRoot '..\resources\icons'
New-Item -ItemType Directory -Force $outDir | Out-Null

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

function Draw-Logo([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([System.Drawing.Color]::Transparent)
    $k = $s / 256.0

    $bg = New-RoundRect (8*$k) (8*$k) (240*$k) (240*$k) (56*$k)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.PointF]::new(0,0)), ([System.Drawing.PointF]::new($s,$s)), ([System.Drawing.Color]::FromArgb(255,37,99,235)), ([System.Drawing.Color]::FromArgb(255,6,182,212))
    $g.FillPath($grad, $bg)

    # Kalkan
    $sh = New-Object System.Drawing.Drawing2D.GraphicsPath
    $sh.AddBezier(128*$k,44*$k, 104*$k,58*$k, 82*$k,64*$k, 60*$k,64*$k)
    $sh.AddLine(60*$k,64*$k, 60*$k,124*$k)
    $sh.AddBezier(60*$k,124*$k, 60*$k,172*$k, 92*$k,198*$k, 128*$k,214*$k)
    $sh.AddBezier(128*$k,214*$k, 164*$k,198*$k, 196*$k,172*$k, 196*$k,124*$k)
    $sh.AddLine(196*$k,124*$k, 196*$k,64*$k)
    $sh.AddBezier(196*$k,64*$k, 174*$k,64*$k, 152*$k,58*$k, 128*$k,44*$k)
    $sh.CloseFigure()
    $fill = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(48,255,255,255))
    $g.FillPath($fill, $sh)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, 14*$k))
    $pen.LineJoin = 'Round'
    $g.DrawPath($pen, $sh)

    # Kalkanın içinden geçen ok
    $arrow = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, 18*$k))
    $arrow.StartCap = 'Round'; $arrow.EndCap = 'Round'; $arrow.LineJoin = 'Round'
    $g.DrawLine($arrow, 30*$k, 132*$k, 170*$k, 132*$k)
    $g.DrawLines($arrow, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(140*$k,100*$k), [System.Drawing.PointF]::new(174*$k,132*$k), [System.Drawing.PointF]::new(140*$k,164*$k)))
    $g.Dispose(); return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $b = Draw-Logo $s; $ms = New-Object System.IO.MemoryStream
    $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); ,$ms.ToArray()
}
$fs = [System.IO.File]::Create((Join-Path $outDir 'app.ico'))
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$len); $w.Write([UInt32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()

$logo = Draw-Logo 512
$logo.Save((Join-Path $outDir 'logo.png'), [System.Drawing.Imaging.ImageFormat]::Png); $logo.Dispose()
Get-ChildItem $outDir | Select-Object Name, Length
