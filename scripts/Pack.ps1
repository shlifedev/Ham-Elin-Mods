param([string]$Mod = 'HamElinKit', [string]$GameRoot, [string]$Dll, [string]$Version)
# Builds a mod's Workshop content folder dist/<packageFolder>/ and a separate zip for manual installation.
# Without -Version the package gets the version its next release would get.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$game = Get-ElinRoot $GameRoot
$repo = Get-RepoRoot
$config = Get-ModConfig $Mod
if (!$Version) { $Version = Get-NextVersion $Mod }
$out = Join-Path $PSScriptRoot 'out'
$work = Join-Path $out $Mod
$dist = Join-Path $repo 'dist'
New-Item -ItemType Directory -Force $out, $work, $dist | Out-Null
$stage = Join-Path $out ("pack-" + [guid]::NewGuid().ToString('N'))
$payload = Join-Path $stage $config.PackageFolder
$folder = Join-Path $dist $config.PackageFolder
$previous = Join-Path $stage 'previous'
$published = $false
# Fail before building when the change notes cannot be made.
$notes = Get-ReleaseNotes -Mod $Mod -Version $Version

# Serialize replacements and keep the last complete package if preparation fails.
$lock = [IO.File]::Open((Join-Path $out 'pack.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
try {
    New-Item -ItemType Directory -Path $payload -Force | Out-Null
    $binary = Join-Path $payload "$($config.Assembly).dll"
    if ($Dll) {
        Copy-Item -LiteralPath $Dll -Destination $binary
    } else {
        & "$PSScriptRoot/Build.ps1" -Mod $Mod -GameRoot $game -Version $Version -OutputPath $binary
    }
    & "$PSScriptRoot/ApiCheck.ps1" -Mod $Mod -GameRoot $game -Dll $binary
    if ($LASTEXITCODE) { throw 'Compatibility check failed. Packaging stopped.' }

    foreach ($name in $config.PackageFiles) {
        Copy-Item -LiteralPath (Join-Path $config.Root "package/$name") -Destination $payload
    }
    Copy-PackageFolders $config $payload
    $gameVersion = (Get-GameInfo $game).Version
    $zip = Join-Path $out "$($config.PackageFolder)-$Version-for-$gameVersion.zip"
    $archive = Join-Path $stage 'package.zip'
    Compress-Archive -LiteralPath $payload -DestinationPath $archive

    if (Test-Path -LiteralPath $folder) { [IO.Directory]::Move($folder, $previous) }
    try {
        [IO.Directory]::Move($payload, $folder)
        try { [IO.File]::Move($archive, $zip, $true) }
        catch {
            [IO.Directory]::Move($folder, $payload)
            throw
        }
    } catch {
        if (Test-Path -LiteralPath $previous) { [IO.Directory]::Move($previous, $folder) }
        throw
    }
    $published = $true
    $preview = Join-Path $work 'changenote.txt'
    Set-Content -LiteralPath $preview -Value $notes.BBCode -Encoding utf8NoBOM
    Write-Output "Workshop content  $folder"
    Write-Output "Manual-install ZIP       $zip"
    $since = if ($notes.Since) { "since $($notes.Since)" } else { 'first release' }
    Write-Output "Change note ($($config.Name) $Version, $since)  $preview"
    if (!$notes.HasEntries) { Write-Warning "mods/$Mod/CHANGELOG.md has no new entries since $($notes.Since). The change note says 'Maintenance update.'" }
} finally {
    $lock.Dispose()
    if ((Test-Path -LiteralPath $stage) -and ($published -or !(Test-Path -LiteralPath $previous))) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
