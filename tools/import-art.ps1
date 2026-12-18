<#
.SYNOPSIS
    Imports card art into the Godot project: copies and downsizes the images.

.DESCRIPTION
    Reads the source folder (the originals stay there) and writes PNGs to
    src/CardGame.Godot/assets/art/, following the naming convention of the art pack:
      card_{archetype}.png, legend_{a}_{b}.png  -> cards/*.jpg (512x768)
      cardback_{faction}.png                    -> backs/*.jpg (512x768)
      fx_{effect}.png                           -> fx/*.png    (512x512, keeps transparency)
      bg_{name}.png                             -> bg/*.jpg    (1920x1080, cropped to 16:9)
    Unknown file names are reported and skipped. Re-running overwrites the copies.
    After importing, open the project in Godot (or run it with --import) so it imports the PNGs.

.EXAMPLE
    ./tools/import-art.ps1 -Source "D:\Imagens cartas"
#>
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Target = (Join-Path $PSScriptRoot '..\src\CardGame.Godot\assets\art')
)

Add-Type -AssemblyName System.Drawing

function Save-Resized([string]$src, [string]$dst, [int]$w, [int]$h, [bool]$cover, [bool]$jpeg) {
    $img = [System.Drawing.Image]::FromFile($src)
    try {
        # cover: scale to fill w×h and crop the overflow (centered); otherwise fit exactly
        $scale = if ($cover) { [Math]::Max($w / $img.Width, $h / $img.Height) } else { [Math]::Min($w / $img.Width, $h / $img.Height) }
        $sw = [int][Math]::Round($img.Width * $scale); $sh = [int][Math]::Round($img.Height * $scale)
        $bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode  = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode      = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode    = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.DrawImage($img, [int](($w - $sw) / 2), [int](($h - $sh) / 2), $sw, $sh)
        $g.Dispose()
        if ($jpeg) {
            # opaque art: JPEG keeps the repository small (alpha is not needed)
            $enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
            $prm = New-Object System.Drawing.Imaging.EncoderParameters(1)
            $prm.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]90)
            $bmp.Save($dst, $enc, $prm)
        } else {
            $bmp.Save($dst, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        $bmp.Dispose()
    } finally { $img.Dispose() }
}

$rules = @(
    @{ Pattern = '^(card_\w+|legend_\w+)\.png$'; Dir = 'cards'; W = 512;  H = 768;  Cover = $true;  Jpeg = $true },
    @{ Pattern = '^cardback_\w+\.png$';          Dir = 'backs'; W = 512;  H = 768;  Cover = $true;  Jpeg = $true },
    @{ Pattern = '^fx_\w+\.png$';                Dir = 'fx';    W = 512;  H = 512;  Cover = $false; Jpeg = $false },
    @{ Pattern = '^bg_\w+\.png$';                Dir = 'bg';    W = 1920; H = 1080; Cover = $true;  Jpeg = $true }
)

$count = 0
foreach ($file in Get-ChildItem -LiteralPath $Source -File -Filter '*.png') {
    $rule = $rules | Where-Object { $file.Name -match $_.Pattern } | Select-Object -First 1
    if (-not $rule) { Write-Warning "Ignorado (nome fora da convenção): $($file.Name)"; continue }
    $dir = Join-Path $Target $rule.Dir
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $name = $file.BaseName.ToLowerInvariant() + $(if ($rule.Jpeg) { '.jpg' } else { '.png' })
    $dst = Join-Path $dir $name
    Save-Resized $file.FullName $dst $rule.W $rule.H $rule.Cover $rule.Jpeg
    $count++
    "{0,-28} -> {1}/{2} ({3:N0} KB)" -f $file.Name, $rule.Dir, $name, ((Get-Item $dst).Length / 1KB)
}
"$count imagens importadas para $((Resolve-Path $Target).Path)"
