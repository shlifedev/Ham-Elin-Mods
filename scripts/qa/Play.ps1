param([string]$SourceSlot, [string]$GameRoot, [string]$Dll, [string[]]$ExtraMod = @(), [string]$Setup, [string]$Scenario,
      [int]$Width = 0, [int]$Height = 0, [switch]$AllMods, [string[]]$KeepMod = @('elin_language_korean'), [switch]$Keep,
      [switch]$OnlyExtra, [string[]]$AlsoFrom, [string[]]$KeepLocal = @('HamRainGuard'), [switch]$Sound)
# Opens an isolated player in a normal window for hand testing: a second Elin beside the installed one,
# on a copy of the save, with Elin Kit and every mod of this repository that has a built DLL.
# A mod this checkout has not built is taken from the main checkout when this is a worktree, so the
# window also holds the mods other branches are working on. -AlsoFrom names other checkouts to take
# from instead, and -OnlyExtra loads nothing but Elin Kit and the -ExtraMod mods of this checkout.
# Every Workshop mod and every other local mod is off unless -AllMods is given; -KeepMod lists the
# Workshop package ids that stay on (default: the Korean language mod), and -KeepLocal the installed
# local packages that stay on. The default keeps HamRainGuard: without it the game crashes in
# Unity's particle code when rain splashes pile up after a hitch, which ends a hand test at random.
# -Setup is a step file that runs after the save loads, such as zone or call steps. The window then
# stays open until you close it. -Scenario runs a synced JSON preset from mods/<Mod>/scenarios/*.json
# (by full id such as HamAutoExploreWork/farm-repeat or unique file name such as farm-repeat) after
# unlocking writes on the save copy. Nothing is written to the installed game or to the original save.
# The window is as large as the main screen allows at 16:9, which the user asked for: at 1600x900 the
# windows of the mods were too small to judge. -Width and -Height set another size. The game is
# silent unless -Sound is given.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/QaCommon.ps1"
if ($Width -le 0 -or $Height -le 0) {
    $Width = 1600; $Height = 900
    try {
        Add-Type -AssemblyName System.Windows.Forms
        $area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        # Leave room for the title bar and a margin, so the whole window stays on the screen.
        $fit = [Math]::Min(($area.Height - 48) * 0.94, $area.Width * 0.94 * 9 / 16)
        $rows = [int]([Math]::Floor($fit / 90) * 90)
        if ($rows -gt $Height) { $Height = $rows; $Width = [int]($rows * 16 / 9) }
    } catch { }
}
$game = Get-ElinRoot $GameRoot
$source = Resolve-SaveSlot $SourceSlot
$repo = (Resolve-Path -LiteralPath (Get-RepoRoot)).Path
$local = @($ExtraMod | Where-Object { $_ })
$foreign = @()
if (!$OnlyExtra) {
    $checkouts = @($repo)
    if ($AlsoFrom) { $checkouts += @($AlsoFrom | ForEach-Object { (Resolve-Path -LiteralPath $_).Path }) }
    else {
        $main = (& git -C $repo worktree list --porcelain 2>$null | Where-Object { $_ -like 'worktree *' } | Select-Object -First 1) -replace '^worktree ', ''
        if ($main -and (Test-Path -LiteralPath $main)) {
            $main = (Resolve-Path -LiteralPath $main).Path
            if ($main -ne $repo) { $checkouts += $main }
        }
    }
    # Elin Kit is always loaded, from -Dll or this checkout.
    $taken = @{ HamElinKit = $true }
    foreach ($name in $local) { $taken[$name] = $true }
    $unbuilt = @{}
    foreach ($checkout in $checkouts) {
        $folder = Join-Path $checkout 'mods'
        if (!(Test-Path -LiteralPath $folder)) { continue }
        foreach ($dir in Get-ChildItem -LiteralPath $folder -Directory) {
            $meta = Join-Path $dir.FullName 'mod.json'
            if ($taken[$dir.Name] -or !(Test-Path -LiteralPath $meta)) { continue }
            $config = Get-Content -LiteralPath $meta -Raw | ConvertFrom-Json
            $built = Join-Path $checkout "scripts/out/$($config.assembly).dll"
            if (!(Test-Path -LiteralPath $built)) { $unbuilt[$dir.Name] = $true; continue }
            $taken[$dir.Name] = $true
            $unbuilt.Remove($dir.Name)
            if ($checkout -eq $repo) { $local += $dir.Name }
            else {
                $foreign += [pscustomobject]@{ Name = $dir.Name; From = $checkout; Dll = $built; Folder = [string]$config.packageFolder
                    Package = Join-Path $dir.FullName 'package/package.xml'
                    Folders = @($config.packageFolders | Where-Object { $_ } | ForEach-Object { Join-Path $dir.FullName "package/$_" }) }
            }
        }
    }
    foreach ($name in $unbuilt.Keys) { Write-Warning "$name has no built DLL and is not loaded. Run: pwsh scripts/Build.ps1 -Mod $name" }
}
$qa = New-QaPlayer $game $source $Dll 'play' $local (!$AllMods) $Sound.IsPresent
foreach ($mod in $foreign) {
    $target = "$($qa.Player)/Package/$($mod.Folder)"
    # With -AllMods the installed copy of the mod is linked here. Drop the link, never write through it.
    $existing = Get-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue
    if ($existing -and $existing.LinkType -eq 'Junction') { [IO.Directory]::Delete($target, $false) }
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item -LiteralPath $mod.Dll, $mod.Package -Destination $target
    $preview = Join-Path (Split-Path $mod.Package) 'preview.jpg'
    if (Test-Path -LiteralPath $preview) { Copy-Item -LiteralPath $preview -Destination $target }
    foreach ($shipped in $mod.Folders) {
        if (Test-Path -LiteralPath $shipped) { Copy-Item -LiteralPath $shipped -Destination $target -Recurse }
    }
}
$kept = @()
foreach ($name in $KeepLocal) {
    $installed = Join-Path $game "Package/$name"
    $target = "$($qa.Player)/Package/$name"
    if (!(Test-Path -LiteralPath $installed) -or (Test-Path -LiteralPath $target)) { continue }
    New-Item -ItemType Junction -Path $target -Target $installed | Out-Null
    $kept += $name
}
if ($kept) { Write-Output "Installed mods  $($kept -join ', ')" }
Write-Output ("Mods            Elin Kit" + $(if ($local) { ', ' + ($local -join ', ') }) + $(if ($foreign) { ', ' + (($foreign | ForEach-Object { "$($_.Name) (from $($_.From))" }) -join ', ') }))
if (!$AllMods) { Set-QaModFilter $game $qa.Player $KeepMod }
# The copied settings may ask for full screen, which would cover the installed game. Use a window of the requested size.
$settings = "$($qa.Root)/Save/config.txt"
if (Test-Path -LiteralPath $settings) {
    $text = [IO.File]::ReadAllText($settings)
    $text = $text -replace '"fullScreen":\s*true', '"fullScreen": false' -replace '"w":\s*\d+', "`"w`": $Width" -replace '"h":\s*\d+', "`"h`": $Height"
    [IO.File]::WriteAllText($settings, $text)
}
$steps = @('load', 'wait|60')
if ($Scenario) {
    $repoScenarios = Join-Path $qa.Root 'ElinDevTools/scenarios/repo'
    $key = $Scenario.Trim().Replace('\', '/')
    $entries = @()
    if (Test-Path -LiteralPath $repoScenarios) {
        $baseFull = (Resolve-Path -LiteralPath $repoScenarios).Path.TrimEnd('\', '/')
        foreach ($f in Get-ChildItem -LiteralPath $baseFull -Filter '*.json' -File -Recurse) {
            $relId = ($f.FullName.Substring($baseFull.Length + 1).Replace('\', '/')) -replace '\.json$', ''
            $parsed = Get-Content -LiteralPath $f.FullName -Raw -Encoding utf8 | ConvertFrom-Json
            $id = if ($parsed.Id) { [string]$parsed.Id } elseif ($parsed.id) { [string]$parsed.id } else { $relId }
            $scope = if ($parsed.Scope) { ([string]$parsed.Scope).Trim().ToLowerInvariant() } elseif ($parsed.scope) { ([string]$parsed.scope).Trim().ToLowerInvariant() } else { '' }
            $entries += [pscustomobject]@{ Id = $id; Scope = $scope }
        }
    }
    $hit = @($entries | Where-Object { $_.Id -ieq $key })
    if ($hit.Count -eq 0) { $hit = @($entries | Where-Object { $_.Id -ilike "*/$key" }) }
    if ($hit.Count -eq 0) {
        $known = ($entries | Sort-Object Id | ForEach-Object Id) -join ', '
        Remove-QaLinks $qa.Player; Exit-QaLock; if (!$Keep) { Clear-QaRun $qa.Root }
        throw "Unknown scenario '$Scenario'. Available: $known"
    }
    if ($hit.Count -gt 1) {
        $names = ($hit | Sort-Object Id | ForEach-Object Id) -join ', '
        Remove-QaLinks $qa.Player; Exit-QaLock; if (!$Keep) { Clear-QaRun $qa.Root }
        throw "Ambiguous scenario '$Scenario'. Matches: $names"
    }
    $chosen = $hit[0]
    Write-Output "Scenario        $($chosen.Id)$(if ($chosen.Scope) { " [$($chosen.Scope)]" })"
    $zoneStep = switch ($chosen.Scope) { 'base' { 'zone-for-base' } 'field' { 'zone-for-local' } 'local' { 'zone-for-local' } default { '' } }
    if ($zoneStep) { $steps += $zoneStep }
    $steps += @('open', 'wait|15', 'unlock', 'wait|15', "scenario|$($chosen.Id)", 'close', 'wait|15')
}
if ($Setup) { $steps += @(Get-Content -LiteralPath (Resolve-Path -LiteralPath $Setup).Path | Where-Object { $_.Trim() -and $_ -notmatch '^\s*(#|load\s*$)' }) }
Set-Content -LiteralPath "$($qa.Root)/script.txt" -Value ($steps + 'stay') -Encoding utf8
Add-QaFixture $game $qa.Player "$PSScriptRoot/UiFixture.cs" 'ElinLab.UiShots'
$env:ELIN_LAB_UISHOTS = $qa.Root
$env:SteamAppId = '2135150'
$env:SteamGameId = '2135150'
$proc = Start-Process -FilePath "$($qa.Player)/ElinLabPlayer.exe" -WorkingDirectory $qa.Player -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width $Width -screen-height $Height -logFile `"$($qa.Root)/player.log`""
# The step scripts of other checkouts may run while this window is open.
Exit-QaLock
Write-Output "Play directory  $($qa.Root)"
Write-Output "Save copy       $($qa.Root)\Save\fixture  (from $source)"
Write-Output 'Close the game window to end the session.'
$proc.WaitForExit()
Remove-QaLinks $qa.Player
$env:ELIN_LAB_UISHOTS = $null
if (!$Keep) { Clear-QaRun $qa.Root }
Write-Output "Ended. Logs: $($qa.Root)"
