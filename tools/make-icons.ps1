# Generates the four tray icons and the application icon for Dark-Light.
# Monochrome sun / moon glyphs, one set tinted for a light notification area and
# one for a dark one. Multi-resolution ICO with PNG-compressed frames (Vista+).

param([Parameter(Mandatory = $true)][string]$OutDir)

Add-Type -AssemblyName System.Drawing

$sizes = @(16, 20, 24, 32, 48, 64)

function New-Glyph {
    param([int]$Size, [string]$Glyph, [System.Drawing.Color]$Color)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $brush = New-Object System.Drawing.SolidBrush($Color)
    $c = $Size / 2.0

    if ($Glyph -eq 'sun') {
        $core = $Size * 0.24
        $g.FillEllipse($brush, [float]($c - $core), [float]($c - $core), [float]($core * 2), [float]($core * 2))

        $penWidth = [Math]::Max(1.4, $Size * 0.10)
        $pen = New-Object System.Drawing.Pen($Color, [float]$penWidth)
        $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

        $inner = $Size * 0.36
        $outer = $Size * 0.46
        for ($i = 0; $i -lt 8; $i++) {
            $a = $i * [Math]::PI / 4.0
            $g.DrawLine($pen,
                [float]($c + [Math]::Cos($a) * $inner), [float]($c + [Math]::Sin($a) * $inner),
                [float]($c + [Math]::Cos($a) * $outer), [float]($c + [Math]::Sin($a) * $outer))
        }
        $pen.Dispose()
    }
    else {
        # Crescent: a full disc with a second, offset disc punched out.
        $r = $Size * 0.44
        $g.FillEllipse($brush, [float]($c - $r), [float]($c - $r), [float]($r * 2), [float]($r * 2))

        $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $hole = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(0, 0, 0, 0))
        $hr = $r * 0.82
        $hx = $c + $r * 0.42
        $hy = $c - $r * 0.26
        $g.FillEllipse($hole, [float]($hx - $hr), [float]($hy - $hr), [float]($hr * 2), [float]($hr * 2))
        $hole.Dispose()
    }

    $brush.Dispose()
    $g.Dispose()
    return $bmp
}

function ConvertTo-IcoFrame {
    # Classic BITMAPINFOHEADER + 32bpp BGRA + AND mask. PNG-compressed frames are legal since
    # Vista but System.Drawing.Icon.ToBitmap() cannot read them, so stick to the portable form.
    param([System.Drawing.Bitmap]$Bitmap)

    $w = $Bitmap.Width
    $h = $Bitmap.Height

    $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $data = $Bitmap.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $pixels = New-Object byte[] ($data.Stride * $h)
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $pixels, 0, $pixels.Length)
    $Bitmap.UnlockBits($data)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    $bw.Write([UInt32]40)                # biSize
    $bw.Write([Int32]$w)                 # biWidth
    $bw.Write([Int32]($h * 2))           # biHeight: XOR image plus AND mask
    $bw.Write([UInt16]1)                 # biPlanes
    $bw.Write([UInt16]32)                # biBitCount
    $bw.Write([UInt32]0)                 # biCompression = BI_RGB
    $bw.Write([UInt32]($w * $h * 4))     # biSizeImage
    $bw.Write([Int32]0); $bw.Write([Int32]0)
    $bw.Write([UInt32]0); $bw.Write([UInt32]0)

    for ($y = $h - 1; $y -ge 0; $y--) {  # bottom-up
        $bw.Write($pixels, ($y * $data.Stride), ($w * 4))
    }

    # 1bpp AND mask, rows padded to 4 bytes. Zeroed: the 32bpp alpha channel does the masking.
    $maskStride = [Math]::Floor((($w + 31) / 32)) * 4
    $maskRow = New-Object byte[] $maskStride
    for ($y = 0; $y -lt $h; $y++) { $bw.Write($maskRow, 0, $maskStride) }

    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Close(); $ms.Dispose()
    return , [byte[]]$bytes   # leading comma keeps PowerShell from unrolling the array
}

function Save-Ico {
    param([string]$Path, [string]$Glyph, [System.Drawing.Color]$Color)

    $frames = @()
    foreach ($s in $sizes) {
        $bmp = New-Glyph -Size $s -Glyph $Glyph -Color $Color
        $frames += , @{ Size = $s; Bytes = (ConvertTo-IcoFrame -Bitmap $bmp) }
        $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($Path)
    $bw = New-Object System.IO.BinaryWriter($fs)

    $bw.Write([UInt16]0)                 # reserved
    $bw.Write([UInt16]1)                 # type: icon
    $bw.Write([UInt16]$frames.Count)

    $offset = 6 + 16 * $frames.Count
    foreach ($f in $frames) {
        $dim = if ($f.Size -ge 256) { 0 } else { $f.Size }
        $bw.Write([byte]$dim)            # width
        $bw.Write([byte]$dim)            # height
        $bw.Write([byte]0)               # palette size
        $bw.Write([byte]0)               # reserved
        $bw.Write([UInt16]1)             # colour planes
        $bw.Write([UInt16]32)            # bits per pixel
        $bw.Write([UInt32]$f.Bytes.Length)
        $bw.Write([UInt32]$offset)
        $offset += $f.Bytes.Length
    }
    foreach ($f in $frames) { $bw.Write([byte[]]$f.Bytes, 0, $f.Bytes.Length) }

    $bw.Flush(); $bw.Close(); $fs.Dispose()
    Write-Output "$Path  ($((Get-Item $Path).Length) bytes)"
}

# Glyph colour is chosen to contrast with the tray background it sits on.
$onLight = [System.Drawing.Color]::FromArgb(255, 26, 26, 26)
$onDark = [System.Drawing.Color]::FromArgb(255, 242, 242, 242)

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Save-Ico -Path (Join-Path $OutDir 'tray-light-sun.ico')  -Glyph 'sun'  -Color $onLight
Save-Ico -Path (Join-Path $OutDir 'tray-light-moon.ico') -Glyph 'moon' -Color $onLight
Save-Ico -Path (Join-Path $OutDir 'tray-dark-sun.ico')   -Glyph 'sun'  -Color $onDark
Save-Ico -Path (Join-Path $OutDir 'tray-dark-moon.ico')  -Glyph 'moon' -Color $onDark
Save-Ico -Path (Join-Path $OutDir 'app.ico')             -Glyph 'moon' -Color ([System.Drawing.Color]::FromArgb(255, 76, 194, 255))
