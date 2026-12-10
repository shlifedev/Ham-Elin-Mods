param(
    # Mod folder names. Default: every mod with steamworks/preview/preview.json.
    [string[]]$Mod,
    # Render to scripts/out/preview/ only and leave mods/<Mod>/package/preview.jpg alone.
    [switch]$Draft,
    # Chrome or Edge. Default: the first one found in the usual places.
    [string]$Browser
)
# Renders the Workshop thumbnail of a mod in the house layout: a real capture filling the picture, the
# title on top, a small emblem that tells the mods apart, and feature chips at the bottom.
# Sources are in mods/<Mod>/steamworks/preview/: preview.json, the capture and emblem.svg.
# The result is mods/<Mod>/package/preview.jpg (1024x1024), which the publish workflow uploads.
# See scripts/docs/workshop-listing.md.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
Add-Type -AssemblyName System.Drawing
$repo = (Get-Item -LiteralPath "$PSScriptRoot/..").FullName
# pwsh -File passes "A,B" as one string.
$Mod = @($Mod | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ })
if (!$Mod) {
    $Mod = @(Get-ChildItem -LiteralPath "$repo/mods" -Directory |
        Where-Object { Test-Path -LiteralPath "$($_.FullName)/steamworks/preview/preview.json" } | ForEach-Object Name)
}
if (!$Browser) {
    $Browser = @(
        "$env:ProgramFiles/Google/Chrome/Application/chrome.exe"
        "${env:ProgramFiles(x86)}/Google/Chrome/Application/chrome.exe"
        "$env:LOCALAPPDATA/Google/Chrome/Application/chrome.exe"
        "${env:ProgramFiles(x86)}/Microsoft/Edge/Application/msedge.exe"
        "$env:ProgramFiles/Microsoft/Edge/Application/msedge.exe"
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$Browser) { throw 'Neither Chrome nor Edge was found. Pass -Browser <path>.' }

# The house palette. Emblems use the same four colors.
$gold = '#F3DDA8'; $ring = '#CEB070'; $dark = '#1B1814'
function ConvertTo-Html([string]$text) { [Net.WebUtility]::HtmlEncode($text) }
function Get-FileUrl([string]$path) { [Uri]::new((Get-Item -LiteralPath $path).FullName).AbsoluteUri }

$out = Join-Path $repo 'scripts/out/preview'
New-Item -ItemType Directory -Force $out | Out-Null
$profileDir = Join-Path ([IO.Path]::GetTempPath()) ('workshop-preview-' + [guid]::NewGuid().ToString('N'))
try {
    foreach ($name in $Mod) {
        $source = Join-Path $repo "mods/$name/steamworks/preview"
        $spec = Get-Content -LiteralPath "$source/preview.json" -Raw | ConvertFrom-Json
        $capture = Join-Path $source $spec.capture
        $image = [Drawing.Image]::FromFile($capture)
        try {
            $captureWidth = $image.Width
            $windowCropUrl = $null
            if ($spec.behind -and $spec.behind.windowCrop) {
                $wc = $spec.behind.windowCrop
                $winBmp = $image.Clone([Drawing.Rectangle]::new([int]$wc.x, [int]$wc.y, [int]$wc.width, [int]$wc.height), $image.PixelFormat)
                $winPath = Join-Path $profileDir "$name-window.png"
                New-Item -ItemType Directory -Force $profileDir | Out-Null
                try { $winBmp.Save($winPath, [Drawing.Imaging.ImageFormat]::Png) }
                finally { $winBmp.Dispose() }
                $windowCropUrl = Get-FileUrl $winPath
            }
        } finally { $image.Dispose() }

        # crop: the part of the capture to show, in capture pixels. y may be negative to push the capture down
        # under the title. The part is square and is scaled to 1024.
        $scale = 1024 / $spec.crop.width
        $shot = "background-image:url('$(Get-FileUrl $capture)');background-size:$([Math]::Round($captureWidth * $scale, 1))px auto;" +
            "background-position:$([Math]::Round(-$spec.crop.x * $scale, 1))px $([Math]::Round(-$spec.crop.y * $scale, 1))px;background-repeat:no-repeat;"
        # Optional per-mod border/accent theme when explicitly requested (other mods stay on the house gold palette).
        $f = $spec.frame
        $accent = if ($f) { $f.soft } else { $ring }
        $accentFade = if ($f) { "$($f.color)00" } else { '#CEB07000' }
        $titleShadow = if ($f) { $f.shadow } else { '#3A2A12' }
        $chipBg = if ($f) { $f.chipBg } else { '#1B1814D9' }
        $frameCss = if ($f) {
            "position:absolute;inset:12px;border:8px solid $($f.color);box-shadow:0 0 22px $($f.glow),inset 0 0 14px $($f.soft)55"
        } else {
            "position:absolute;inset:16px;border:3px solid $ring;opacity:.85"
        }
        $chips = ($spec.chips | ForEach-Object { "<span>$(ConvertTo-Html $_)</span>" }) -join ''
        if ($spec.behind) {
            $b = $spec.behind
            $behindUrl = Get-FileUrl (Join-Path $source $b.image)
            $winLeft = [Math]::Round((1024 - [int]$b.windowWidth) / 2)
            $shadowTop = [int]$b.windowTop - 22
            $html = @"
<!doctype html><meta charset="utf-8"><style>
html,body{margin:0;width:1024px;height:1024px;overflow:hidden;background:#0F0A16}
*{box-sizing:border-box}
.shot{position:absolute;inset:0;$shot;filter:brightness(.55)}
.top{position:absolute;left:0;right:0;top:0;height:520px;background:linear-gradient(#0E0914FA 0,#0E0914EE 58%,#0E091400 100%)}
.aura{position:absolute;left:50%;top:268px;transform:translateX(-50%);width:480px;height:280px;background:radial-gradient(ellipse at 50% 68%,$($f.color)66 0,#6B21A822 48%,transparent 74%)}
.behind{position:absolute;left:50%;top:$($b.top)px;transform:translateX(-51%);width:$($b.size)px;height:$($b.size)px;filter:brightness(1.10) contrast(1.06) drop-shadow(0 -2px 14px $($f.color)66)}
.win-shadow{position:absolute;left:${winLeft}px;top:${shadowTop}px;width:$($b.windowWidth)px;height:24px;background:linear-gradient(#0000 0,#000000B8 100%);pointer-events:none}
.win{position:absolute;left:${winLeft}px;top:$($b.windowTop)px;width:$($b.windowWidth)px;display:block;border-radius:2px;box-shadow:0 18px 46px #000F,0 0 0 1px #000}
.bottom{position:absolute;left:0;right:0;bottom:0;height:195px;background:linear-gradient(#0E091400 0,#0E0914E6 62%,#0E0914F8 100%)}
.frame{$frameCss}
h1{position:absolute;left:0;right:0;top:36px;margin:0;text-align:center;font:bold 136px/1 Georgia,serif;color:$gold;text-shadow:0 5px 0 $titleShadow,0 10px 28px #000;white-space:nowrap}
h2{position:absolute;left:0;right:0;top:178px;margin:0;text-align:center;font:bold 72px/1 Georgia,serif;color:$gold;text-shadow:0 4px 0 $titleShadow,0 8px 22px #000}
.rule{position:absolute;top:$($b.ruleTop)px;height:3px;width:$($b.ruleWidth)px}
.rule.l{left:88px;background:linear-gradient(90deg,$accentFade,$accent)}
.rule.r{right:88px;background:linear-gradient(270deg,$accentFade,$accent)}
.chips{position:absolute;left:0;right:0;bottom:40px;display:flex;justify-content:center;gap:16px}
.chips span{font:bold 30px/1 Georgia,serif;color:$gold;padding:13px 24px 15px;border:2px solid $accent;border-radius:40px;background:$chipBg;white-space:nowrap}
</style><body><div class="shot"></div><div class="top"></div><div class="aura"></div>
<div class="rule l"></div><div class="rule r"></div>
<div class="behind"><svg viewBox="0 0 100 100" width="100%" height="100%" style="display:block;overflow:visible"><defs><filter id="softEdge" x="-15%" y="-15%" width="130%" height="130%"><feGaussianBlur stdDeviation="3.4"/></filter><mask id="hamMask"><rect width="100" height="100" fill="black"/><path d="M 55,6 C 72,6 81,18 87,36 C 93,54 95,76 94,108 L 6,108 C 5,76 9,54 20,37 C 28,25 36,6 55,6 Z" fill="white" filter="url(#softEdge)"/></mask></defs><image href="$behindUrl" x="0" y="0" width="100" height="100" preserveAspectRatio="xMidYMid slice" mask="url(#hamMask)"/></svg></div>
<div class="win-shadow"></div><img class="win" src="$windowCropUrl">
<div class="bottom"></div><div class="frame"></div>
<h1>$(ConvertTo-Html $spec.title)</h1><h2>$(ConvertTo-Html $spec.subtitle)</h2>
<div class="chips">$chips</div></body>
"@
        } else {
            # veil: a darker band behind the title, for captures with text or panels in that part.
            $band = if ($spec.veil) { '#0F0C08FA 0,#0F0C08F5 60%,#0F0C0800 100%' } else { '#0F0C08F2 0,#0F0C08D9 46%,#0F0C0800 100%' }
            # figure: a square picture of a character, cut from a capture, for a mod that is about one. It fills a
            # larger medallion in the place of the emblem, and the emblem becomes a badge on the medallion's edge.
            # The rules and the dark band behind the title follow the size of the medallion.
            $medal = if ($spec.figure) { 192 } else { 112 }
            $medalLeft = 512 - $medal / 2
            $emblemUrl = Get-FileUrl "$source/emblem.svg"
            $emblem = if ($spec.figure) {
                $badge = [Math]::Round(512 + $medal / 2 * 0.707 - 32)
                "<div class=`"emblem`" style=`"background-image:url('$(Get-FileUrl (Join-Path $source $spec.figure))')`"></div>" +
                "<div class=`"badge`" style=`"left:${badge}px;top:$($badge - 512 + 278 + $medal / 2)px`"><img src=`"$emblemUrl`"></div>"
            } else { "<div class=`"emblem`"><img src=`"$emblemUrl`"></div>" }
            $html = @"
<!doctype html><meta charset="utf-8"><style>
html,body{margin:0;width:1024px;height:1024px;overflow:hidden;background:#0F0C08}
*{box-sizing:border-box}
.shot{position:absolute;inset:0;$shot}
.top{position:absolute;left:0;right:0;top:0;height:$(358 + $medal)px;background:linear-gradient($band)}
.bottom{position:absolute;left:0;right:0;bottom:0;height:210px;background:linear-gradient(#0F0C0800 0,#0F0C08E6 62%,#0F0C08F5 100%)}
.frame{$frameCss}
h1{position:absolute;left:0;right:0;top:44px;margin:0;text-align:center;font:bold 136px/1 Georgia,serif;color:$gold;text-shadow:0 5px 0 $titleShadow,0 10px 26px #000;white-space:nowrap}
h2{position:absolute;left:0;right:0;top:192px;margin:0;text-align:center;font:bold 72px/1 Georgia,serif;color:$gold;text-shadow:0 4px 0 $titleShadow,0 8px 20px #000}
.rule{position:absolute;top:$(277 + $medal / 2)px;height:3px;width:$($medalLeft - 126)px}
.rule.l{left:112px;background:linear-gradient(90deg,$accentFade,$accent)}
.rule.r{right:112px;background:linear-gradient(270deg,$accentFade,$accent)}
.emblem{position:absolute;left:${medalLeft}px;top:278px;width:${medal}px;height:${medal}px;border-radius:50%;background:$dark center/cover no-repeat;border:4px solid $accent;box-shadow:0 6px 18px #000A}
.emblem img{position:absolute;left:14px;top:14px;width:76px;height:76px}
.badge{position:absolute;width:64px;height:64px;border-radius:50%;background:$dark;border:3px solid $accent;box-shadow:0 4px 12px #000A}
.badge img{position:absolute;left:9px;top:9px;width:40px;height:40px}
.chips{position:absolute;left:0;right:0;bottom:46px;display:flex;justify-content:center;gap:16px}
.chips span{font:bold 30px/1 Georgia,serif;color:$gold;padding:13px 24px 15px;border:2px solid $accent;border-radius:40px;background:$chipBg;white-space:nowrap}
</style><body><div class="shot"></div><div class="top"></div><div class="bottom"></div><div class="frame"></div>
<h1>$(ConvertTo-Html $spec.title)</h1><h2>$(ConvertTo-Html $spec.subtitle)</h2>
<div class="rule l"></div><div class="rule r"></div>
$emblem
<div class="chips">$chips</div></body>
"@
        }
        $page = Join-Path $out "$name.html"
        $png = Join-Path $out "$name.png"
        $jpg = Join-Path $out "$name.jpg"
        Set-Content -LiteralPath $page -Value $html -Encoding utf8NoBOM
        if (Test-Path -LiteralPath $png) { Remove-Item -LiteralPath $png -Force }
        # A profile of its own keeps the headless browser apart from one the developer has open.
        $arguments = '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
            '--window-size=1024,1024', "--user-data-dir=`"$profileDir`"", "--screenshot=`"$png`"", (Get-FileUrl $page)
        $process = Start-Process -FilePath $Browser -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
        if (!(Test-Path -LiteralPath $png)) { throw "${name}: the browser wrote no screenshot (exit $($process.ExitCode))." }

        $bitmap = [Drawing.Image]::FromFile($png)
        try {
            if ($bitmap.Width -ne 1024 -or $bitmap.Height -ne 1024) { throw "${name}: the screenshot is $($bitmap.Width)x$($bitmap.Height), not 1024x1024." }
            $codec = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
            $quality = [Drawing.Imaging.EncoderParameters]::new(1)
            $quality.Param[0] = [Drawing.Imaging.EncoderParameter]::new([Drawing.Imaging.Encoder]::Quality, [long]92)
            $bitmap.Save($jpg, $codec, $quality)
        } finally { $bitmap.Dispose() }
        $size = (Get-Item -LiteralPath $jpg).Length
        # SteamCMD takes a thumbnail under 1 MB.
        if ($size -ge 1MB) { throw "${name}: preview.jpg would be $size bytes. Steam takes a thumbnail under 1 MB." }
        $target = $jpg
        if (!$Draft) {
            $target = Join-Path $repo "mods/$name/package/preview.jpg"
            Copy-Item -LiteralPath $jpg -Destination $target -Force
        }
        Write-Output ('{0,-26} {1,9:N0} bytes  {2}' -f $name, $size, $target)
    }
} finally {
    if (Test-Path -LiteralPath $profileDir) { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction SilentlyContinue }
}
