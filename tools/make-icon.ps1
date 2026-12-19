# Regenerates assets/kjan-gamma.ico (a dark-to-light circle with a blue ring).
# Run from Windows PowerShell:  powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
param([string]$OutFile = (Join-Path $PSScriptRoot '..\assets\kjan-gamma.ico'))

Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$frames = @()
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $ring = [Math]::Max(1.25, $s * 0.08)
    $pad = $ring / 2 + 0.5
    $rect = New-Object System.Drawing.RectangleF $pad, $pad, ($s - 2 * $pad), ($s - 2 * $pad)

    $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(18, 18, 22)), ([System.Drawing.Color]::FromArgb(250, 250, 250)), ([single]0)
    $g.FillEllipse($fill, $rect)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(79, 163, 255)), ([single]$ring)
    $g.DrawEllipse($pen, $rect)

    $fill.Dispose(); $pen.Dispose(); $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $frames += , @($s, $ms.ToArray())
}

# ICO file: header, one directory entry per frame, then the PNG data of each frame.
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = if ($f[0] -ge 256) { 0 } else { $f[0] }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$f[1].Length); $w.Write([uint32]$offset)
    $offset += $f[1].Length
}
foreach ($f in $frames) { $w.Write([byte[]]$f[1]) }
$w.Flush()

$full = [System.IO.Path]::GetFullPath($OutFile)
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($full)) | Out-Null
[System.IO.File]::WriteAllBytes($full, $out.ToArray())
Write-Host "Wrote $full"
