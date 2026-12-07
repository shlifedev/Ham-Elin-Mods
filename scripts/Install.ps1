param(
    [string]$Mod = 'HamElinKit', [string]$GameRoot, [string]$Dll, [switch]$PreviewOnly,
    # Removes <game>/Package/<name>, a folder one of these mods was installed in under a former name, and exits.
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*$')][string]$RemovePackage
)
# Copies the built DLL, the package files and the package folders of a mod into <game>/Package/<packageFolder>.
# The game maps the DLL while it runs, so a running game keeps its loaded copy:
# that copy is moved aside and the new build takes effect on the next launch.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$game = Get-ElinRoot $GameRoot
$repo = Get-RepoRoot
if ($RemovePackage) {
    $old = Join-Path $game "Package/$RemovePackage"
    if (!(Test-Path -LiteralPath $old)) { Write-Output "Not installed: $old"; return }
    if (@(Get-ModNames | ForEach-Object { (Get-ModConfig $_).PackageFolder }) -contains $RemovePackage) {
        throw "$RemovePackage is the package folder of a mod in this repository. Remove it by hand if you mean to uninstall the mod."
    }
    # Only a package by an author of this repository's mods is removed.
    $author = { param($file) if (Test-Path -LiteralPath $file) { [regex]::Match([IO.File]::ReadAllText($file), '<author>([^<]*)</author>').Groups[1].Value.Trim() } }
    $ours = @(Get-ModNames | ForEach-Object { & $author (Join-Path (Get-ModConfig $_).Root 'package/package.xml') } | Where-Object { $_ })
    $theirs = & $author (Join-Path $old 'package.xml')
    if (!$theirs -or $ours -notcontains $theirs) { throw "$old is not a package of this repository's mods. Nothing was removed." }
    $backup = Join-Path $env:LOCALAPPDATA 'ElinDevTools/backup'
    foreach ($file in Get-ChildItem -LiteralPath $old -File -Filter '*.dll') {
        try { Remove-Item -LiteralPath $file.FullName -Force }
        catch {
            # The running game still maps this DLL. Moving it lets the folder go now.
            New-Item -ItemType Directory -Force $backup | Out-Null
            $aside = Join-Path $backup ($file.BaseName + '-loaded-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.dll')
            [IO.File]::Move($file.FullName, $aside)
            Write-Output "Moved the DLL in use by the game to $aside"
        }
    }
    Remove-Item -LiteralPath $old -Recurse -Force
    Write-Output "Removed  $old"
    return
}
$config = Get-ModConfig $Mod
$target = Join-Path $game "Package/$($config.PackageFolder)"
if ($PreviewOnly) {
    Copy-Item -LiteralPath (Join-Path $config.Root 'package/preview.jpg') -Destination (Join-Path $target 'preview.jpg') -Force
    return
}
if (!$Dll) { $Dll = Join-Path $repo "scripts/out/$($config.Assembly).dll" }
if (!(Test-Path -LiteralPath $Dll)) { throw "Build output missing: $Dll  (run scripts/Build.ps1 first)" }
New-Item -ItemType Directory -Force $target | Out-Null
$dest = Join-Path $target "$($config.Assembly).dll"
$running = [bool](Get-Process -Name Elin -ErrorAction SilentlyContinue)
try {
    Copy-Item -LiteralPath $Dll -Destination $dest -Force
} catch {
    $backup = Join-Path $env:LOCALAPPDATA 'ElinDevTools/backup'
    New-Item -ItemType Directory -Force $backup | Out-Null
    $aside = Join-Path $backup ("$($config.Assembly)-loaded-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.dll')
    [IO.File]::Move($dest, $aside)
    try { Copy-Item -LiteralPath $Dll -Destination $dest }
    catch { [IO.File]::Move($aside, $dest); throw }
    Write-Output "Moved the DLL in use by the game to $aside"
}
# reserved-keys.txt is this PC's key reservation list. Keep an existing one and never overwrite it.
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $config.Root 'package') -File) {
    if ($file.Name -eq 'reserved-keys.txt' -and (Test-Path -LiteralPath (Join-Path $target $file.Name))) { continue }
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
}
Copy-PackageFolders $config $target
Write-Output "Installed  $dest"
Write-Output ("SHA-256    " + (Get-FileHash -LiteralPath $dest).Hash)
if ($running) { Write-Output 'Restart the running game to load the new build.' }
