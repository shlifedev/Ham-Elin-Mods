param(
    [Parameter(Mandatory)][string]$SteamCmd,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9_.@-]*$')][string]$Account,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$Revision,
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*$')][string]$Mod = 'HamElinKit',
    # The version Pack.ps1 built. Defaults to the version of the mod's next release.
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')][string]$Version,
    # Defaults to workshopItemId in mods/<Mod>/mod.json.
    [ValidatePattern('^[1-9][0-9]*$')][string]$ItemId
)
# Uploads dist/<packageFolder>/ of a mod to its Steam Workshop item with the release's change note.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$config = Get-ModConfig $Mod
if (!$Version) { $Version = Get-NextVersion $Mod }
if (!$ItemId) { $ItemId = $config.WorkshopItemId }
if (!$ItemId) { throw "mods/$Mod/mod.json has no workshopItemId. Create the Workshop item first and record its ID there." }
$client = (Get-Item -LiteralPath $SteamCmd).FullName
$folder = (Get-Item -LiteralPath "$PSScriptRoot/../dist/$($config.PackageFolder)").FullName.Replace('\', '/')
[uint64]$number = 0
if (![uint64]::TryParse($ItemId, [ref]$number)) { throw 'Invalid Steam Workshop item ID.' }

# Pack.ps1 creates this directory from scratch. Never publish a checkout or a local game installation.
$files = Assert-WorkshopPayload $config $folder

# The CHANGELOG entries added since the previous release become the entry on the item's Change Notes tab.
$notes = Get-ReleaseNotes -Mod $Mod -Version $Version
$changeNote = $notes.BBCode + "`n`nBuild " + $Revision.Substring(0, 7)

# A shipped preview.jpg becomes the item's thumbnail, so the listing shows the picture of the release.
# Steam refuses a preview of 1 MB or more.
$previewLine = ''
$preview = $files | Where-Object Name -eq 'preview.jpg'
if ($preview) {
    if ($preview.Length -ge 1MB) { throw "preview.jpg is $($preview.Length) bytes. Steam takes a thumbnail under 1 MB." }
    $previewLine = "`n    `"previewfile`"     `"$($preview.FullName.Replace('\', '/'))`""
}

# Omitted Workshop fields retain their current values, including the title, description, visibility and
# Elin's ID tag.
$manifest = Join-Path ([IO.Path]::GetTempPath()) ("elin-workshop-" + [guid]::NewGuid().ToString('N') + '.vdf')
try {
    @"
"workshopitem"
{
    "appid"           "2135150"
    "publishedfileid" "$ItemId"
    "contentfolder"   "$folder"$previewLine
    "changenote"      "$changeNote"
}
"@ | Set-Content -LiteralPath $manifest -Encoding utf8NoBOM

    # Steam appends to this log. Only the lines this upload adds count as its result.
    $workshopLog = Join-Path (Split-Path $client) 'logs/workshop_log.txt'
    $logStart = if (Test-Path -LiteralPath $workshopLog) { (Get-Item -LiteralPath $workshopLog).Length } else { 0 }
    Push-Location -LiteralPath (Split-Path $client)
    try {
        $output = & $client +@ShutdownOnFailedCommand 1 +@NoPromptForPassword 1 +login $Account +workshop_build_item $manifest +quit 2>&1 | Out-String
        $code = $LASTEXITCODE
    } finally { Pop-Location }
    # A redirected SteamCMD on Windows can drop its last lines, among them "Success.". Steam's own
    # log of this upload is the second witness: the content was uploaded and not reverted.
    $said = $output -match '(?im)(?:^|\.\.\.)\s*Success\.(?:\s|$)'
    $logged = $false
    if (Test-Path -LiteralPath $workshopLog) {
        $stream = [IO.File]::Open($workshopLog, 'Open', 'Read', 'ReadWrite')
        try {
            [void]$stream.Seek([Math]::Min($logStart, $stream.Length), 'Begin')
            $added = [IO.StreamReader]::new($stream).ReadToEnd()
        } finally { $stream.Dispose() }
        $logged = $added -match 'Uploaded new content' -and $added -match 'Upload finished for workshop item' -and
            $added -notmatch 'Reverting to previous content'
        if ($logged -and !$said) { Write-Output 'SteamCMD printed no "Success." line; Steam''s workshop log confirms the upload.' }
    }
    if ($code -ne 0 -or $output -match '(?im)^\s*ERROR!' -or !($said -or $logged)) {
        # Steam's logs may contain account details and signed URLs. Report only known stage names.
        $progress = [regex]::Matches($output, 'Preparing update|Preparing content|Uploading content|Uploading preview image|Committing update').Value
        if ($progress) { Write-Output ("SteamCMD progress: " + (($progress | Select-Object -Unique) -join ', ')) }
        $steamRoot = Split-Path $client
        $stages = 'Upload starting for workshop item|Failed to initialize depotID \d+ build|Building file listing|Uploading new manifest|Success! New manifestID|Uploaded new content|Reverting to previous content|Upload finished for workshop item'
        foreach ($log in 'workshopbuilds/depot_build_2135150.log', 'logs/workshop_log.txt') {
            $path = Join-Path $steamRoot $log
            if (Test-Path -LiteralPath $path) {
                $events = Select-String -LiteralPath $path -Pattern $stages -AllMatches
                foreach ($stage in ($events.Matches.Value | Select-Object -Unique)) {
                    if ($stage) { Write-Output "Steam ($log): $stage" }
                }
            }
        }
        $reason = [regex]::Match($output, '(?im)ERROR! Failed to update workshop item \(([A-Za-z0-9 _-]+)\)').Groups[1].Value
        throw "SteamCMD did not confirm the Workshop update (exit $code). $reason"
    }
    Write-Output "Updated Workshop item $ItemId ($($config.Name) $Version) to $Revision."
} finally {
    if (Test-Path -LiteralPath $manifest) { Remove-Item -LiteralPath $manifest -Force }
}
