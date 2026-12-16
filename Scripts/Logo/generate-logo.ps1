param(
    [string]$OutDir,
    [string]$Svg = (Join-Path $PSScriptRoot '..\..\Images\X-Client.svg')
)
# Renders the X-Client logo set from Images/X-Client.svg: app icon (.ico), square PNG,
# README banners (dark/light).
#   - The icon and square PNG use only the emblem: every <path> without class="text".
#   - The banners use the whole wordmark. The light-mode banner draws the class="text" paths
#     (the lettering) in $LIGHT_MODE_TEXT so they stay readable on white.
# Supports the subset of SVG the logo uses: <path> with absolute M/L/H/V/C/Z, solid fills,
# fill-rule, transform="translate(x y)", and userSpaceOnUse linear gradients.
# Usage: powershell -File generate-logo.ps1 -OutDir <folder> [-Svg <file>]
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutDir | Out-Null

$SS = 4               # supersampling factor
$LIGHT_MODE_TEXT = '#141416'

$inv = [Globalization.CultureInfo]::InvariantCulture
function Get-Num([string]$s) { return [single]::Parse($s, $inv) }
function Get-Attr([string]$s) { if ($s) { return Get-Num $s } else { return [single]0 } }

function Get-Color([string]$c) {
    $c = $c.Trim()
    if ($c -eq 'white') { return [Drawing.Color]::White }
    if ($c -eq 'black') { return [Drawing.Color]::Black }
    $h = $c.TrimStart('#')
    if ($h.Length -eq 3) { $h = "$($h[0])$($h[0])$($h[1])$($h[1])$($h[2])$($h[2])" }
    return [Drawing.Color]::FromArgb(255, [Convert]::ToInt32($h.Substring(0, 2), 16), [Convert]::ToInt32($h.Substring(2, 2), 16), [Convert]::ToInt32($h.Substring(4, 2), 16))
}

# ---- SVG parsing
function ConvertFrom-PathData([string]$d, [bool]$evenOdd) {
    $mode = if ($evenOdd) { [Drawing.Drawing2D.FillMode]::Alternate } else { [Drawing.Drawing2D.FillMode]::Winding }
    $p = New-Object Drawing.Drawing2D.GraphicsPath($mode)
    $tokens = [regex]::Matches($d, '[A-Za-z]|-?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?') | ForEach-Object { $_.Value }
    $i = 0; $cmd = ''; $x = 0; $y = 0
    while ($i -lt $tokens.Count) {
        if ($tokens[$i] -match '^[A-Za-z]$') { $cmd = $tokens[$i]; $i++ }
        switch -CaseSensitive ($cmd) {
            'M' { $x = Get-Num $tokens[$i]; $y = Get-Num $tokens[$i + 1]; $i += 2; $p.StartFigure(); $cmd = 'L' ; $start = $true }
            'L' { $nx = Get-Num $tokens[$i]; $ny = Get-Num $tokens[$i + 1]; $i += 2; $p.AddLine($x, $y, $nx, $ny); $x = $nx; $y = $ny }
            'H' { $nx = Get-Num $tokens[$i]; $i += 1; $p.AddLine($x, $y, $nx, $y); $x = $nx }
            'V' { $ny = Get-Num $tokens[$i]; $i += 1; $p.AddLine($x, $y, $x, $ny); $y = $ny }
            'C' {
                $v = 0..5 | ForEach-Object { Get-Num $tokens[$i + $_] }; $i += 6
                $p.AddBezier($x, $y, $v[0], $v[1], $v[2], $v[3], $v[4], $v[5]); $x = $v[4]; $y = $v[5]
            }
            'Z' { $p.CloseFigure() }
            default { throw "Unsupported path command '$cmd'" }
        }
    }
    return $p
}

[xml]$doc = Get-Content -Raw $Svg
$gradients = @{}
foreach ($lg in $doc.svg.defs.linearGradient) {
    $stops = @($lg.stop | ForEach-Object {
        $off = if ($_.offset) { Get-Num $_.offset } else { 0 }
        , @($off, $_.'stop-color')
    })
    $gradients[$lg.id] = @{
        Start = (New-Object Drawing.PointF((Get-Attr $lg.x1), (Get-Attr $lg.y1)))
        End = (New-Object Drawing.PointF((Get-Attr $lg.x2), (Get-Attr $lg.y2)))
        Stops = $stops
    }
}
$shapes = @($doc.svg.path | ForEach-Object {
    $p = ConvertFrom-PathData $_.d ($_.'fill-rule' -eq 'evenodd')
    if ($_.transform -match '^translate\(\s*([-\d.]+)[\s,]+([-\d.]+)\s*\)$') {
        $t = New-Object Drawing.Drawing2D.Matrix
        $t.Translate((Get-Num $Matches[1]), (Get-Num $Matches[2]))
        $p.Transform($t)
    }
    @{ Path = $p; Fill = $_.fill; IsText = ($_.class -eq 'text') }
})

function Get-Bounds($list) {
    $r = $list[0].Path.GetBounds()
    foreach ($s in $list) { $r = [Drawing.RectangleF]::Union($r, $s.Path.GetBounds()) }
    return $r
}

# A gradient's endpoints are in SVG units; $m maps SVG units to canvas pixels.
function New-FillBrush([string]$fill, [Drawing.Drawing2D.Matrix]$m) {
    if ($fill -notmatch '^url\(#(.+)\)$') { return New-Object Drawing.SolidBrush((Get-Color $fill)) }
    $gr = $gradients[$Matches[1]]
    $pts = [Drawing.PointF[]]@($gr.Start, $gr.End)
    $m.TransformPoints($pts)
    $b = New-Object Drawing.Drawing2D.LinearGradientBrush($pts[0], $pts[1], [Drawing.Color]::White, [Drawing.Color]::Black)
    $stops = $gr.Stops
    $blend = New-Object Drawing.Drawing2D.ColorBlend($stops.Count)
    $blend.Positions = [single[]]($stops | ForEach-Object { $_[0] })
    $blend.Colors = [Drawing.Color[]]($stops | ForEach-Object { Get-Color $_[1] })
    $b.InterpolationColors = $blend
    $b.WrapMode = [Drawing.Drawing2D.WrapMode]::TileFlipXY
    return $b
}

# Draws $list scaled to fit (with $pad fraction of margin) and centred in a $w x $h canvas.
function Draw-Shapes($g, $list, [float]$w, [float]$h, [float]$pad, [bool]$lightMode) {
    $r = Get-Bounds $list
    $k = [Math]::Min($w * (1 - 2 * $pad) / $r.Width, $h * (1 - 2 * $pad) / $r.Height)
    $m = New-Object Drawing.Drawing2D.Matrix
    $m.Translate(($w - $r.Width * $k) / 2, ($h - $r.Height * $k) / 2)
    $m.Scale($k, $k)
    $m.Translate(-$r.X, -$r.Y)
    for ($n = 0; $n -lt $list.Count; $n++) {
        $s = $list[$n]
        $p = $s.Path.Clone(); $p.Transform($m)
        $fill = if ($lightMode -and $s.IsText) { $LIGHT_MODE_TEXT } else { $s.Fill }
        $g.FillPath((New-FillBrush $fill $m), $p)
    }
}
$emblem = @($shapes | Where-Object { -not $_.IsText })

function New-Canvas([int]$w, [int]$h) {
    $bmp = New-Object Drawing.Bitmap(($w * $SS), ($h * $SS), [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([Drawing.Color]::Transparent)
    return @($bmp, $g)
}

function Get-Downscaled($big, [int]$w, [int]$h) {
    $out = New-Object Drawing.Bitmap($w, $h, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [Drawing.Drawing2D.CompositingQuality]::HighQuality
    $attrs = New-Object Drawing.Imaging.ImageAttributes
    $attrs.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
    $g.DrawImage($big, (New-Object Drawing.Rectangle(0, 0, $w, $h)), 0, 0, $big.Width, $big.Height, [Drawing.GraphicsUnit]::Pixel, $attrs)
    $g.Dispose()
    return $out
}

function Render($list, [int]$w, [int]$h, [float]$pad, [bool]$lightMode) {
    $c = New-Canvas $w $h
    Draw-Shapes $c[1] $list ($w * $SS) ($h * $SS) $pad $lightMode
    $c[1].Dispose()
    $small = Get-Downscaled $c[0] $w $h
    $c[0].Dispose()
    return $small
}

function Get-PngBytes($bmp) {
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    return $ms.ToArray()
}

function Get-DibBytes($bmp) {
    $n = $bmp.Width
    $rect = New-Object Drawing.Rectangle(0, 0, $n, $n)
    $data = $bmp.LockBits($rect, [Drawing.Imaging.ImageLockMode]::ReadOnly, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $px = New-Object byte[] ($data.Stride * $n)
    [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $px, 0, $px.Length)
    $bmp.UnlockBits($data)
    $maskStride = [int]([Math]::Ceiling($n / 32.0) * 4)
    $ms = New-Object IO.MemoryStream
    $bw = New-Object IO.BinaryWriter($ms)
    $bw.Write([int]40); $bw.Write([int]$n); $bw.Write([int]($n * 2)); $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]0); $bw.Write([int]($n * $n * 4 + $maskStride * $n)); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)
    for ($row = $n - 1; $row -ge 0; $row--) { $bw.Write($px, $row * $data.Stride, $n * 4) }
    for ($row = $n - 1; $row -ge 0; $row--) {
        $mask = New-Object byte[] $maskStride
        for ($col = 0; $col -lt $n; $col++) { if ($px[$row * $data.Stride + $col * 4 + 3] -eq 0) { $mask[[int][Math]::Floor($col / 8)] = $mask[[int][Math]::Floor($col / 8)] -bor (0x80 -shr ($col % 8)) } }
        $bw.Write($mask)
    }
    $bw.Flush()
    return $ms.ToArray()
}

# ---- ICO (32-bit DIB frames, PNG for 256)
$sizes = 16, 24, 32, 48, 64, 72, 80, 96, 128, 256
$images = @()
foreach ($size in $sizes) {
    $bmp = Render $emblem $size $size 0.01 $false
    if ($size -eq 256) { $bytes = Get-PngBytes $bmp } else { $bytes = Get-DibBytes $bmp }
    if ($size -in 32, 256) { $bmp.Save((Join-Path $OutDir "preview-$size.png"), [Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
    $images += , @($size, $bytes)
}
$ico = New-Object IO.MemoryStream
$iw = New-Object IO.BinaryWriter($ico)
$iw.Write([int16]0); $iw.Write([int16]1); $iw.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($im in $images) {
    $dim = if ($im[0] -ge 256) { 0 } else { $im[0] }
    $iw.Write([byte]$dim); $iw.Write([byte]$dim); $iw.Write([byte]0); $iw.Write([byte]0)
    $iw.Write([int16]1); $iw.Write([int16]32); $iw.Write([int]$im[1].Length); $iw.Write([int]$offset)
    $offset += $im[1].Length
}
foreach ($im in $images) { $iw.Write([byte[]]$im[1]) }
$iw.Flush()
[IO.File]::WriteAllBytes((Join-Path $OutDir 'X-Client.ico'), $ico.ToArray())

# ---- Square PNG (919x919)
$sq = Render $emblem 919 919 0.03 $false
$sq.Save((Join-Path $OutDir 'X-Client.png'), [Drawing.Imaging.ImageFormat]::Png)
$sq.Dispose()

# ---- Banners (768x213), transparent background
$b = Render $shapes 768 213 0.06 $false
$b.Save((Join-Path $OutDir 'X-Client-Dark.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
$b = Render $shapes 768 213 0.06 $true
$b.Save((Join-Path $OutDir 'X-Client-Light.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()

"done: $OutDir"
