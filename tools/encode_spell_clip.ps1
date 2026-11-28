param(
    [Parameter(Mandatory=$true)][Alias('Input')][string]$InputPath,
    [Parameter(Mandatory=$true)][Alias('Output')][string]$OutputPath,
    [double]$TrimStart = 0.5,
    [ValidateSet('STANDARD','LEGENDARY')][string]$SizeClass = 'STANDARD'
)

$ErrorActionPreference = 'Stop'
$ffmpeg = 'C:\Users\zihan\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg.Shared_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-9.0.2-full_build-shared\bin\ffmpeg.exe'
if (!(Test-Path -LiteralPath $InputPath)) { throw "Input not found: $InputPath" }
if (!(Test-Path -LiteralPath $ffmpeg)) { throw "ffmpeg not found: $ffmpeg" }
$parent = Split-Path -Parent $OutputPath
if ($parent) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }

if ($SizeClass -eq 'LEGENDARY') {
    $scale = '1920:1080'
    $fps = '30'
    $bitrate = '2200k'
    $maxrate = '2200k'
    $bufsize = '4400k'
} else {
    $scale = '1280:720'
    $fps = '24'
    $bitrate = '650k'
    $maxrate = '650k'
    $bufsize = '1300k'
}

& $ffmpeg -hide_banner -loglevel error -ss $TrimStart -i $InputPath -t 3 -vf "scale=${scale}:flags=lanczos" -r $fps -an -c:v libx264 -profile:v main -preset slow -pix_fmt yuv420p -b:v $bitrate -maxrate $maxrate -bufsize $bufsize -movflags +faststart -y $OutputPath
if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed: $InputPath" }
Get-Item -LiteralPath $OutputPath | Select-Object FullName,Length
