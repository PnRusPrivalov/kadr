# Generates assets\kadr.ico — a multi-resolution icon (PNG-compressed frames).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-icon.ps1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'assets'
$outFile = Join-Path $outDir 'kadr.ico'
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }

function New-RoundedRectPath([System.Drawing.RectangleF]$rect, [single]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [single]$size
    $margin = $s * 0.035
    $rect = New-Object System.Drawing.RectangleF($margin, $margin, ($s - 2 * $margin), ($s - 2 * $margin))
    $bgPath = New-RoundedRectPath $rect ($s * 0.225)

    # Blue-violet gradient background
    $p1 = New-Object System.Drawing.PointF(0, 0)
    $p2 = New-Object System.Drawing.PointF($s, $s)
    $c1 = [System.Drawing.Color]::FromArgb(255, 0x6C, 0x8B, 0xFF)
    $c2 = [System.Drawing.Color]::FromArgb(255, 0x9D, 0x6B, 0xFF)
    $c3 = [System.Drawing.Color]::FromArgb(255, 0xB0, 0x6C, 0xF4)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush($p1, $p2, $c1, $c2)
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend(3)
    $blend.Colors = @($c1, $c2, $c3)
    $blend.Positions = @([single]0.0, [single]0.55, [single]1.0)
    $grad.InterpolationColors = $blend
    $g.FillPath($grad, $bgPath)
    $grad.Dispose()

    # Subtle top gloss
    $glossRect = New-Object System.Drawing.RectangleF($rect.X, $rect.Y, $rect.Width, ($rect.Height * 0.55))
    $glossPath = New-RoundedRectPath $glossRect ($s * 0.225)
    $glossBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)),
        (New-Object System.Drawing.PointF(0, $glossRect.Height)),
        [System.Drawing.Color]::FromArgb(46, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255))
    $g.SetClip($bgPath)
    $g.FillPath($glossBrush, $glossPath)
    $g.ResetClip()
    $glossBrush.Dispose()
    $glossPath.Dispose()

    # White pictogram: rounded photo frame + sun + mountains
    $white = [System.Drawing.Color]::FromArgb(255, 255, 255, 255)
    $line = [single]($s * 0.068)
    $pen = New-Object System.Drawing.Pen($white, $line)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $frame = New-Object System.Drawing.RectangleF(($s * 0.245), ($s * 0.275), ($s * 0.51), ($s * 0.45))
    $framePath = New-RoundedRectPath $frame ($s * 0.075)
    $g.DrawPath($pen, $framePath)
    $framePath.Dispose()

    # Sun
    $sunBrush = New-Object System.Drawing.SolidBrush($white)
    $sunR = $s * 0.048
    $g.FillEllipse($sunBrush, ($s * 0.345 - $sunR), ($s * 0.385 - $sunR), (2 * $sunR), (2 * $sunR))
    $sunBrush.Dispose()

    # Mountains
    $pts = @(
        (New-Object System.Drawing.PointF(($s * 0.265), ($s * 0.675))),
        (New-Object System.Drawing.PointF(($s * 0.405), ($s * 0.520))),
        (New-Object System.Drawing.PointF(($s * 0.495), ($s * 0.600))),
        (New-Object System.Drawing.PointF(($s * 0.585), ($s * 0.515))),
        (New-Object System.Drawing.PointF(($s * 0.735), ($s * 0.660)))
    )
    $g.DrawLines($pen, [System.Drawing.PointF[]]$pts)

    $pen.Dispose()
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $bytes = $ms.ToArray()
    $ms.Dispose()
    return ,$bytes
}

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = @()
foreach ($sz in $sizes) {
    $frames += ,(New-IconPng $sz)
    Write-Host ("  frame {0}x{0}: {1} bytes" -f $sz, $frames[$frames.Count - 1].Length)
}

$fs = [System.IO.File]::Create($outFile)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    $bw.Write([uint16]0)                 # reserved
    $bw.Write([uint16]1)                 # type: icon
    $bw.Write([uint16]$sizes.Count)      # count

    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $data = $frames[$i]
        $dim = [byte]0
        if ($sz -lt 256) { $dim = [byte]$sz }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)               # palette colors
        $bw.Write([byte]0)               # reserved
        $bw.Write([uint16]1)             # color planes
        $bw.Write([uint16]32)            # bits per pixel
        $bw.Write([uint32]$data.Length)  # size in bytes
        $bw.Write([uint32]$offset)       # offset
        $offset += $data.Length
    }
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $bw.Write($frames[$i])
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Host ("Icon written: {0} ({1} bytes)" -f $outFile, (Get-Item $outFile).Length)
