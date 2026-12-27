param(
    [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutFile) {
    $OutFile = Join-Path $root 'bin\app.ico'
}
Add-Type -AssemblyName System.Drawing

$sizes = @(16, 20, 24, 32, 48, 64, 128, 256)
$images = @()
foreach ($size in $sizes) {
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.Clear([System.Drawing.Color]::Transparent)
        $s = [double]$size / 32.0
        $fill = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(169, 113, 69))
        $g.FillEllipse($fill, [float](2 * $s), [float](2 * $s), [float](28 * $s), [float](28 * $s))
        $fill.Dispose()
        $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, [float](2.2 * $s))
        $g.DrawArc($pen, [float](8 * $s), [float](8 * $s), [float](16 * $s), [float](16 * $s), [float]0, [float]280)
        $g.DrawLine($pen, [float](16 * $s), [float](16 * $s), [float](16 * $s), [float](10 * $s))
        $pen.Dispose()
        $ms = [System.IO.MemoryStream]::new()
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $images += ,$ms.ToArray()
        $ms.Dispose()
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
    }
}

$outDir = Split-Path -Parent $OutFile
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}
$fs = [System.IO.File]::Create($OutFile)
$bw = [System.IO.BinaryWriter]::new($fs)
try {
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $size = $sizes[$i]
        $data = $images[$i]
        $dim = if ($size -ge 256) { 0 } else { $size }
        $bw.Write([byte]$dim)
        $bw.Write([byte]$dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$data.Length)
        $bw.Write([uint32]$offset)
        $offset += $data.Length
    }
    foreach ($data in $images) {
        $bw.Write($data)
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}
Write-Output "Built icon: $OutFile"
