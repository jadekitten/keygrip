# Able-Ware brand kit generator.
# Copyright (C) 2026 Sara Drew (jadekitten). SPDX-License-Identifier: GPL-3.0-or-later
#
# Draws the Able-Ware mark (the International Symbol of Access - white wheelchair figure on sign blue)
# and the "Able-Ware" wordmark as vector geometry with WPF, then writes SVG, PNG and ICO files.
# Text is converted to outlines, so the SVGs look the same without the font installed.
#   pwsh -File make-brand.ps1 -Out <folder>
param([string]$Out = (Join-Path $PSScriptRoot 'out'))

Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
$ErrorActionPreference = 'Stop'
$inv = [Globalization.CultureInfo]::InvariantCulture
New-Item -ItemType Directory -Force $Out | Out-Null

# ---- palette ----
$Blue  = '#0057B8'   # sign blue (accessibility signs)
$Navy  = '#0B2545'   # wordmark ink on light backgrounds
$Sky   = '#7DB4FF'   # "-Ware" on dark backgrounds
$White = '#FFFFFF'
function Brush($hex) { [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($hex)) }

# ---- the mark, in a 100 x 100 box ----
function Stroke([Windows.Media.Geometry]$g, [double]$w) {
    $pen = [Windows.Media.Pen]::new([Windows.Media.Brushes]::Black, $w)
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $g.GetWidenedPathGeometry($pen)
}
function Poly([double[]]$pts) {
    $f = [Windows.Media.PathFigure]::new(); $f.StartPoint = [Windows.Point]::new($pts[0], $pts[1]); $f.IsClosed = $false
    for ($i = 2; $i -lt $pts.Count; $i += 2) { $f.Segments.Add([Windows.Media.LineSegment]::new([Windows.Point]::new($pts[$i], $pts[$i+1]), $true)) }
    $g = [Windows.Media.PathGeometry]::new(); $g.Figures.Add($f); $g
}
function Arc([double]$cx, [double]$cy, [double]$r, [double]$fromDeg, [double]$sweepDeg) {
    $a0 = $fromDeg * [Math]::PI / 180; $a1 = ($fromDeg + $sweepDeg) * [Math]::PI / 180
    $f = [Windows.Media.PathFigure]::new(); $f.StartPoint = [Windows.Point]::new($cx + $r*[Math]::Cos($a0), $cy + $r*[Math]::Sin($a0)); $f.IsClosed = $false
    $f.Segments.Add([Windows.Media.ArcSegment]::new([Windows.Point]::new($cx + $r*[Math]::Cos($a1), $cy + $r*[Math]::Sin($a1)),
        [Windows.Size]::new($r, $r), 0, ([Math]::Abs($sweepDeg) -gt 180), 'Clockwise', $true))
    $g = [Windows.Media.PathGeometry]::new(); $g.Figures.Add($f); $g
}
function Union($a, $b) { [Windows.Media.Geometry]::Combine($a, $b, 'Union', $null) }

# Figure faces right: head, torso, arm forward, seat, lower leg to the footrest, and the big open wheel.
$fig = [Windows.Media.EllipseGeometry]::new([Windows.Point]::new(40, 14), 9.6, 9.6)
$fig = Union $fig (Stroke (Poly @(40,31.5, 40,56, 63,56, 71,78, 81,78)) 11.5)
$fig = Union $fig (Stroke (Poly @(40,40.5, 59,40.5)) 10)
$fig = Union $fig (Stroke (Arc 43 68 23 42 177) 10.5)
$figure = [Windows.Media.PathGeometry]::CreateFromGeometry($fig)

# Badge: rounded square (sign shape) with the figure inset.
$badge = [Windows.Media.RectangleGeometry]::new([Windows.Rect]::new(0, 0, 100, 100), 20, 20)
function FigureIn([double]$inset) {
    # Scale the figure to fit the inset box and centre it optically (a hair high).
    $b = $figure.Bounds
    $s = (100 - 2*$inset) / [Math]::Max($b.Width, $b.Height)
    $t = [Windows.Media.TransformGroup]::new()
    $t.Children.Add([Windows.Media.TranslateTransform]::new(-$b.X - $b.Width/2, -$b.Y - $b.Height/2))
    $t.Children.Add([Windows.Media.ScaleTransform]::new($s, $s)); $t.Children.Add([Windows.Media.TranslateTransform]::new(50, 49.5))
    $g = $figure.Clone(); $g.Transform = $t; [Windows.Media.PathGeometry]::CreateFromGeometry($g)
}
$markFigure = FigureIn 15     # normal sizes
$iconFigure = FigureIn 9      # tiny icons: bigger figure

# ---- wordmark as outlines ----
$face = [Windows.Media.Typeface]::new([Windows.Media.FontFamily]::new('Segoe UI'), 'Normal', 'Bold', 'Normal')
function TextGeo([string]$s, [double]$size, [double]$x, [double]$y) {
    $ft = [Windows.Media.FormattedText]::new($s, $inv, 'LeftToRight', $face, $size, [Windows.Media.Brushes]::Black, 1.0)
    [Windows.Media.PathGeometry]::CreateFromGeometry($ft.BuildGeometry([Windows.Point]::new($x, $y)))
}
function TextWidth([string]$s, [double]$size) { [Windows.Media.FormattedText]::new($s, $inv, 'LeftToRight', $face, $size, [Windows.Media.Brushes]::Black, 1.0).WidthIncludingTrailingWhitespace }

# Horizontal lockup: badge 100 high, then the wordmark.
$size = 64; $gap = 26
$able = TextGeo 'Able' $size (100 + $gap) -4
$ware = TextGeo '-Ware' $size (100 + $gap + (TextWidth 'Able' $size) - 1) -4
$wordRight = [Math]::Ceiling([Windows.Media.Geometry]::Combine($able, $ware, 'Union', $null).Bounds.Right) + 4
$tagSize = 15.5
$tag = TextGeo 'ACCESSIBLE SOFTWARE' $tagSize (100 + $gap + 4) 72
$tagFace = $face

# ---- writers ----
function D($geo) { $geo.ToString($inv) -replace '^F[01]\s*', '' }
function Svg($file, $w, $h, [string[]]$parts) {
    $body = $parts -join "`n  "
    $svg = "<svg xmlns=""http://www.w3.org/2000/svg"" viewBox=""0 0 $w $h"" width=""$w"" height=""$h"" role=""img"" aria-label=""Able-Ware"">`n  <title>Able-Ware</title>`n  $body`n</svg>`n"
    [IO.File]::WriteAllText((Join-Path $Out $file), $svg, [Text.UTF8Encoding]::new($false))
}
function P($geo, $fill) { "<path fill=""$fill"" fill-rule=""nonzero"" d=""$(D $geo)""/>" }
$badgeD = '<rect width="100" height="100" rx="20" fill="' + $Blue + '"/>'

Svg 'able-ware-mark.svg' 100 100 @($badgeD, (P $markFigure $White))
$lightTag = P $tag '#4A5A70'; $darkTag = P $tag '#A9B8CC'
Svg 'able-ware-logo.svg' $wordRight 100 @($badgeD, (P $markFigure $White), (P $able $Navy), (P $ware $Blue), $lightTag)
Svg 'able-ware-logo-dark.svg' $wordRight 100 @($badgeD, (P $markFigure $White), (P $able $White), (P $ware $Sky), $darkTag)
Svg 'able-ware-symbol.svg' 100 100 @((P $figure $Blue))

function Render([int]$w, [int]$h, [double]$scale, [scriptblock]$draw, $file, $bg = $null) {
    $dv = [Windows.Media.DrawingVisual]::new(); $dc = $dv.RenderOpen()
    if ($bg) { $dc.DrawRectangle((Brush $bg), $null, [Windows.Rect]::new(0, 0, $w, $h)) }
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($scale, $scale)); & $draw $dc; $dc.Pop(); $dc.Close()
    $rtb = [Windows.Media.Imaging.RenderTargetBitmap]::new($w, $h, 96, 96, [Windows.Media.PixelFormats]::Pbgra32); $rtb.Render($dv)
    $enc = [Windows.Media.Imaging.PngBitmapEncoder]::new(); $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = [IO.MemoryStream]::new(); $enc.Save($ms); $bytes = $ms.ToArray()
    if ($file) { [IO.File]::WriteAllBytes((Join-Path $Out $file), $bytes) }
    $bytes
}
$drawMark = { param($dc) $dc.DrawGeometry((Brush $Blue), $null, $badge); $dc.DrawGeometry((Brush $White), $null, $markFigure) }
$drawIcon = { param($dc) $dc.DrawGeometry((Brush $Blue), $null, $badge); $dc.DrawGeometry((Brush $White), $null, $iconFigure) }
$drawLight = { param($dc) & $drawMark $dc; $dc.DrawGeometry((Brush $Navy), $null, $able); $dc.DrawGeometry((Brush $Blue), $null, $ware); $dc.DrawGeometry((Brush '#4A5A70'), $null, $tag) }
$drawDark  = { param($dc) & $drawMark $dc; $dc.DrawGeometry((Brush $White), $null, $able); $dc.DrawGeometry((Brush $Sky), $null, $ware); $dc.DrawGeometry((Brush '#A9B8CC'), $null, $tag) }

foreach ($px in 64, 128, 256, 512) { Render $px $px ($px / 100) $drawMark "able-ware-mark-$px.png" | Out-Null }
foreach ($hgt in 64, 128) {
    $w = [int][Math]::Ceiling($wordRight * $hgt / 100)
    Render $w $hgt ($hgt / 100) $drawLight "able-ware-logo-$hgt.png" | Out-Null
    Render $w $hgt ($hgt / 100) $drawDark "able-ware-logo-dark-$hgt.png" | Out-Null
}

# Multi-size .ico (PNG-compressed entries), tiny sizes use the larger figure.
$entries = [Collections.Generic.List[object]]::new()
foreach ($px in 16, 24, 32, 48, 64, 128, 256) { [byte[]]$png = Render $px $px ($px / 100) $(if ($px -le 32) { $drawIcon } else { $drawMark }) $null; $entries.Add([pscustomobject]@{ Px = $px; Png = $png }) }
$ms = [IO.MemoryStream]::new(); $bw = [IO.BinaryWriter]::new($ms)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) { $px = $e.Px; $len = $e.Png.Length
    $bw.Write([byte]($px % 256)); $bw.Write([byte]($px % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$len); $bw.Write([uint32]$offset); $offset += $len }
foreach ($e in $entries) { $bw.Write($e.Png) }
[IO.File]::WriteAllBytes((Join-Path $Out 'able-ware.ico'), $ms.ToArray())

# Preview sheet for review.
$sheetW = 1200; $sheetH = 700
Render $sheetW $sheetH 1 {
    param($dc)
    $dc.DrawRectangle((Brush '#F4F6FA'), $null, [Windows.Rect]::new(0, 0, $sheetW, 350))
    $dc.DrawRectangle((Brush '#0E1014'), $null, [Windows.Rect]::new(0, 350, $sheetW, 350))
    $dc.PushTransform([Windows.Media.TranslateTransform]::new(60, 60)); $dc.PushTransform([Windows.Media.ScaleTransform]::new(1.6, 1.6)); & $drawLight $dc; $dc.Pop(); $dc.Pop()
    $dc.PushTransform([Windows.Media.TranslateTransform]::new(60, 410)); $dc.PushTransform([Windows.Media.ScaleTransform]::new(1.6, 1.6)); & $drawDark $dc; $dc.Pop(); $dc.Pop()
    $x = 900; foreach ($px in 96, 48, 32, 16) {
        $dc.PushTransform([Windows.Media.TranslateTransform]::new($x, 270 - $px)); $dc.PushTransform([Windows.Media.ScaleTransform]::new($px/100, $px/100)); & $(if ($px -le 32) { $drawIcon } else { $drawMark }) $dc; $dc.Pop(); $dc.Pop(); $x += $px + 18 }
} 'preview.png' | Out-Null
Get-ChildItem $Out | Select-Object Name, Length
