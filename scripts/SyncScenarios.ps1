param([string]$DataDir = (Join-Path $env:USERPROFILE 'AppData/LocalLow/Lafrontier/Elin/ElinDevTools'))
# Mirrors non-shipped developer test scenarios from mods/<Mod>/scenarios/*.json into
# <DataDir>/scenarios/repo/<Mod>/*.json without touching user-created files outside repo/.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$repo = Get-RepoRoot
$destRoot = Join-Path $DataDir 'scenarios/repo'
$stage = Join-Path $DataDir ('scenarios/.repo-stage-' + [guid]::NewGuid().ToString('N'))
$count = 0
$mods = @()
try {
    New-Item -ItemType Directory -Force $stage | Out-Null
    foreach ($mod in Get-ModNames) {
        $srcDir = Join-Path $repo "mods/$mod/scenarios"
        if (!(Test-Path -LiteralPath $srcDir -PathType Container)) { continue }
        $files = @(Get-ChildItem -LiteralPath $srcDir -Filter '*.json' -File -Recurse | Sort-Object FullName)
        if ($files.Count -eq 0) { continue }
        $mods += $mod
        $srcFull = (Resolve-Path -LiteralPath $srcDir).Path.TrimEnd('\', '/')
        foreach ($file in $files) {
            $rel = $file.FullName.Substring($srcFull.Length + 1)
            if ($rel -cmatch '[^\x20-\x7E]') { throw "Scenario path must be ASCII: mods/$mod/scenarios/$rel" }
            try { $null = Get-Content -LiteralPath $file.FullName -Raw -Encoding utf8 | ConvertFrom-Json }
            catch { throw "Invalid scenario JSON: mods/$mod/scenarios/$rel ($($_.Exception.Message))" }
            $target = Join-Path (Join-Path $stage $mod) $rel
            New-Item -ItemType Directory -Force (Split-Path -Parent $target) | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target
            $count++
        }
    }
    if (Test-Path -LiteralPath $destRoot) { Remove-Item -LiteralPath $destRoot -Recurse -Force }
    New-Item -ItemType Directory -Force (Split-Path -Parent $destRoot) | Out-Null
    Move-Item -LiteralPath $stage -Destination $destRoot
    Write-Output "Synced $count scenario(s) from $($mods.Count) mod(s) -> $destRoot"
} finally {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
