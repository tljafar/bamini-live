$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$assetsDir = Join-Path $root 'Assets'
if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
$icoPath = Join-Path $assetsDir 'BaminiLive.ico'
$previewPath = Join-Path $assetsDir 'BaminiLive-preview.png'

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $d = $r * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-IconBitmap([int]$targetSize) {
    # Render at 2x supersampling for crisp antialiasing
    $s = [Math]::Max(128, $targetSize * 2)
    $hi = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($hi)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]($s * 0.055)
    $w = [float]($s - $pad * 2)
    $radius = [float]($w * 0.24)
    $squircle = New-RoundedRectPath $pad $pad $w $w $radius

    # 1. Deep studio dark-teal base gradient (pairs with Adobe Illustrator dark icon style)
    $bgRect = New-Object System.Drawing.RectangleF($pad, $pad, $w, $w)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $bgRect,
        [System.Drawing.Color]::FromArgb(255, 16, 46, 48),
        [System.Drawing.Color]::FromArgb(255, 11, 18, 28),
        52.0
    )
    $g.FillPath($bgBrush, $squircle)

    # 2. Luminous emerald-teal ambient glow inside squircle
    $g.SetClip($squircle)
    $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $glowSize = [float]($s * 1.15)
    $glowPath.AddEllipse([float](-$s * 0.2), [float](-$s * 0.25), $glowSize, $glowSize)
    $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
    $glowBrush.CenterColor = [System.Drawing.Color]::FromArgb(140, 20, 200, 170)
    $glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 20, 184, 154))
    $g.FillPath($glowBrush, $glowPath)

    # Subtle full-height top sheen (zero horizontal seam)
    $glossBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $bgRect,
        [System.Drawing.Color]::FromArgb(34, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
        90.0
    )
    $g.FillPath($glossBrush, $squircle)
    $g.ResetClip()

    # 3. Crisp gradient border rim
    $rimWidth = [float]([Math]::Max(3.0, $s * 0.042))
    $rimInset = $pad + ($rimWidth * 0.5)
    $rimPath = New-RoundedRectPath $rimInset $rimInset ($w - $rimWidth) ($w - $rimWidth) ($radius - ($rimWidth * 0.4))
    $rimBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $bgRect,
        [System.Drawing.Color]::FromArgb(255, 45, 226, 195),
        [System.Drawing.Color]::FromArgb(255, 16, 128, 115),
        45.0
    )
    $rimPen = New-Object System.Drawing.Pen($rimBrush, $rimWidth)
    $g.DrawPath($rimPen, $rimPath)

    # 4. Crisp Tamil 'த' glyph optically centered (compensating for Nirmala UI Tamil ascender space)
    $fontSize = [float]($s * 0.56)
    $font = New-Object System.Drawing.Font('Nirmala UI', $fontSize, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center

    $glyph = [string][char]0x0BA4
    $yShift = [float](-$s * 0.095)
    $shadowOffset = [float]($s * 0.024)
    $shadowRect = New-Object System.Drawing.RectangleF(0, ($yShift + $shadowOffset), $s, $s)
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(155, 4, 12, 18))
    $g.DrawString($glyph, $font, $shadowBrush, $shadowRect, $sf)

    $textRect = New-Object System.Drawing.RectangleF(0, $yShift, $s, $s)
    $textGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $bgRect,
        [System.Drawing.Color]::FromArgb(255, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(255, 175, 248, 232),
        90.0
    )
    $g.DrawString($glyph, $font, $textGrad, $textRect, $sf)

    # 5. Sleek glowing live-indicator dot (top-right corner, soft radial halo) for >= 32px
    if ($targetSize -ge 32) {
        $dotSize = [float]($s * 0.11)
        $dotX = [float]($pad + $w - $dotSize - ($s * 0.11))
        $dotY = [float]($pad + ($s * 0.11))

        $haloSize = [float]($dotSize * 2.4)
        $haloPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $haloPath.AddEllipse(($dotX - ($haloSize - $dotSize) * 0.5), ($dotY - ($haloSize - $dotSize) * 0.5), $haloSize, $haloSize)
        $haloBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($haloPath)
        $haloBrush.CenterColor = [System.Drawing.Color]::FromArgb(150, 72, 250, 212)
        $haloBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 72, 250, 212))
        $g.FillPath($haloBrush, $haloPath)

        $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 95, 255, 220))
        $g.FillEllipse($dotBrush, $dotX, $dotY, $dotSize, $dotSize)
        $haloBrush.Dispose(); $haloPath.Dispose(); $dotBrush.Dispose()
    }

    # Downsample to target size cleanly
    $dst = New-Object System.Drawing.Bitmap($targetSize, $targetSize, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $dg = [System.Drawing.Graphics]::FromImage($dst)
    $dg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $dg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $dg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $dg.DrawImage($hi, 0, 0, $targetSize, $targetSize)

    # Cleanup
    $dg.Dispose(); $textGrad.Dispose(); $shadowBrush.Dispose(); $sf.Dispose(); $font.Dispose()
    $rimPen.Dispose(); $rimBrush.Dispose(); $rimPath.Dispose()
    $glossBrush.Dispose(); $glowBrush.Dispose(); $glowPath.Dispose()
    $bgBrush.Dispose(); $squircle.Dispose(); $g.Dispose(); $hi.Dispose()

    return $dst
}

$sizes = @(16, 32, 48, 64, 128, 256)
$pngBuffers = @()

foreach ($sz in $sizes) {
    $bmp = Render-IconBitmap $sz
    if ($sz -eq 256) {
        $bmp.Save($previewPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBuffers += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

# Write multi-resolution PNG-in-ICO
$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($out)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $bytes = $pngBuffers[$i]
    $bDim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($bDim)
    $bw.Write($bDim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$bytes.Length)
    $bw.Write([UInt32]$offset)
    $offset += $bytes.Length
}

for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngBuffers[$i])
}

[System.IO.File]::WriteAllBytes($icoPath, $out.ToArray())
$bw.Dispose(); $out.Dispose()
Write-Host "Generated enhanced icon: $icoPath (preview: $previewPath)" -ForegroundColor Green
