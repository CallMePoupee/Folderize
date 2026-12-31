param(
    [Parameter(Mandatory = $true)][string]$Png,
    [Parameter(Mandatory = $true)][string]$Ico
)
Add-Type -AssemblyName System.Drawing
$sizes = @(16, 20, 24, 32, 40, 48, 64, 256)
$src = [System.Drawing.Bitmap]::FromFile($Png)
$images = New-Object System.Collections.Generic.List[byte[]]
try {
    foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.DrawImage($src, 0, 0, $size, $size)
        $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $images.Add($ms.ToArray())
        $ms.Dispose()
    }
}
finally {
    $src.Dispose()
}

$count = $images.Count
$header = 6 + (16 * $count)
$offset = $header
$fs = [System.IO.File]::Create($Ico)
$bw = New-Object System.IO.BinaryWriter $fs
try {
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$count)
    for ($i = 0; $i -lt $count; $i++) {
        $dim = $sizes[$i]
        $widthByte = if ($dim -ge 256) { [byte]0 } else { [byte]$dim }
        $bw.Write($widthByte)
        $bw.Write($widthByte)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$images[$i].Length)
        $bw.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    for ($i = 0; $i -lt $count; $i++) {
        $bw.Write($images[$i])
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}
