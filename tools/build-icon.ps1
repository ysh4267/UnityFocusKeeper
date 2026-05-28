Add-Type -AssemblyName System.Drawing

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$outPath = Join-Path $PSScriptRoot '..\app.ico'
$outPath = [System.IO.Path]::GetFullPath($outPath)

$pngBytes = New-Object 'System.Collections.Generic.List[byte[]]'

foreach ($size in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(34, 34, 34))
    $g.FillRectangle($bg, 0, 0, $size, $size)
    $bg.Dispose()

    $penWidth = [Math]::Max(1, [int]($size / 16))
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(0, 180, 220)), $penWidth
    $inset = [Math]::Max(1, [int]($size / 32))
    $g.DrawRectangle($pen, $inset, $inset, $size - 2 * $inset - 1, $size - 2 * $inset - 1)
    $pen.Dispose()

    $fontSize = [int]($size * 0.55)
    $font = New-Object System.Drawing.Font 'Segoe UI', $fontSize, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $g.DrawString('U', $font, [System.Drawing.Brushes]::White, $rect, $sf)
    $font.Dispose()
    $sf.Dispose()
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBytes.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter $fs

$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Length)

$offset = 6 + 16 * $sizes.Length
for ($i = 0; $i -lt $sizes.Length; $i++) {
    $size = $sizes[$i]
    if ($size -ge 256) { $w = 0; $h = 0 } else { $w = $size; $h = $size }
    $bw.Write([byte]$w)
    $bw.Write([byte]$h)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$pngBytes[$i].Length)
    $bw.Write([UInt32]$offset)
    $offset += $pngBytes[$i].Length
}

foreach ($png in $pngBytes) {
    $bw.Write($png)
}

$bw.Close()
$fs.Close()

Write-Output ("Created {0} ({1} sizes: {2})" -f $outPath, $sizes.Length, ($sizes -join ', '))
