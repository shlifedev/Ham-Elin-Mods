param([Parameter(Mandatory)][string]$Run, [Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string]$Out,
      [int]$Width = 0, [double]$Start = 0, [double]$Duration = 0, [int]$Crf = 16, [string]$Bitrate = '700k', [double]$Speed = 1)
# Turns frames that a record step of UiShots.ps1 captured (<Run>/<Name>.rgb and .txt) into a silent
# WebM video with VP8, which Unity's video player decodes on every platform. Used for the clips of
# the guide pages (package/Guide). -Width scales the clip down (the height follows), -Start and
# -Duration cut it in seconds of the clip, -Speed plays it faster (2 is double speed), and -Bitrate is the
# ceiling of the bit rate, which sets the size of the file with -Crf as the quality to aim at.
# Needs ffmpeg on PATH or from winget (Gyan.FFmpeg).
$ErrorActionPreference = 'Stop'
$meta = Join-Path $Run "$Name.txt"
$raw = Join-Path $Run "$Name.rgb"
if (!(Test-Path -LiteralPath $meta) -or !(Test-Path -LiteralPath $raw)) { throw "No recording $Name in $Run" }
$w, $h, $fps, $frames = (Get-Content -LiteralPath $meta -Raw).Trim() -split ' '
if ([int]$frames -lt 2) { throw "Recording $Name has $frames frames" }

$ffmpeg = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (!$ffmpeg) {
    $ffmpeg = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Microsoft/WinGet/Packages') -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (!$ffmpeg) { throw 'ffmpeg not found. Install it, for example with: winget install Gyan.FFmpeg' }

$filters = @('vflip')
if ($Speed -ne 1) { $filters += "setpts=PTS/$Speed" }
if ($Width -gt 0) { $filters += "scale=${Width}:-2:flags=area" }
$cut = @()
if ($Start -gt 0) { $cut += @('-ss', "$Start") }
if ($Duration -gt 0) { $cut += @('-t', "$Duration") }
$dir = Split-Path -Parent ([IO.Path]::GetFullPath($Out))
if (!(Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
& $ffmpeg -hide_banner -loglevel error -y -f rawvideo -pix_fmt rgb24 -s "${w}x${h}" -framerate $fps -i $raw @cut `
    -vf ($filters -join ',') -r $fps -c:v libvpx -pix_fmt yuv420p -crf $Crf -b:v $Bitrate -g ([int]([double]$fps * 2)) -auto-alt-ref 0 -an $Out
if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed with $LASTEXITCODE" }
$size = (Get-Item -LiteralPath $Out).Length
Write-Host ("{0}  {1}x{2}, {3} frames at {4} fps -> {5:N0} KB" -f $Out, $w, $h, $frames, $fps, ($size / 1KB))
