param(
    # Mod folder names to check. Default: every mod under mods/.
    [string[]]$Mod = @(),
    # Skip WorkshopListing.ps1 checks.
    [switch]$SkipListing,
    # Fail if WorkshopListing.ps1 had to rewrite any generated file.
    [switch]$StrictGenerated,
    # Optional Markdown file to append a validation and release-plan summary (such as GITHUB_STEP_SUMMARY).
    [string]$Summary
)
# Validates everything that can be checked without an Elin installation or Steam credentials:
# mod.json, package files/folders, XML/JSON syntax, translations, CHANGELOG release notes,
# Guide pages and media links, and Workshop listing files. Also prints the release plan preview.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$repo = Get-RepoRoot
# pwsh -File passes "A,B" as one string.
$Mod = @($Mod | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ })
$names = if ($Mod.Count) { $Mod } else { @(Get-ModNames) }
$pwsh = (Get-Process -Id $PID).Path
$reservedFolders = @('Actor', 'Lang', 'LangMod', 'Map', 'Map Piece', 'Portrait', 'Sound', 'TalkText', 'Texture', 'Texture Replace')
$guideLangs = @('KR', 'JP', 'CN', 'ZHTW')

$errors = [Collections.Generic.List[string]]::new()
$modRows = [Collections.Generic.List[string]]::new()

function Add-CheckError([string]$Scope, [string]$Message) {
    $errors.Add("[$Scope] $Message")
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Output "::error::[$Scope] $Message" }
    else { Write-Output "ERROR [$Scope] $Message" }
}

$warnings = [Collections.Generic.List[string]]::new()

# Something to look at that does not fail the check.
function Add-CheckWarning([string]$Scope, [string]$Message) {
    $warnings.Add("[$Scope] $Message")
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Output "::warning::[$Scope] $Message" }
    else { Write-Output "WARN [$Scope] $Message" }
}

function Parse-GuideTopics([string]$Path) {
    $pages = [Collections.Generic.List[string]]::new()
    foreach ($raw in (Get-Content -LiteralPath $Path -Encoding utf8)) {
        $line = $raw.Trim()
        if (!$line -or $line.StartsWith('#') -or $line.StartsWith('$')) { continue }
        $comma = $line.IndexOf(',')
        if ($comma -le 0) { continue }
        $pages.Add($line.Substring(0, $comma).Trim())
    }
    $pages
}

foreach ($name in $names) {
    $beforeCount = $errors.Count
    Write-Output "::group::$name"
    try {
        try { $config = Get-ModConfig $name }
        catch { Add-CheckError $name $_.Exception.Message; continue }

        # 1. Shared folders
        foreach ($shared in $config.Shared) {
            if (!(Test-Path -LiteralPath (Join-Path $repo "shared/$shared") -PathType Container)) {
                Add-CheckError $name "shared/$shared listed in mod.json does not exist."
            }
        }

        # 2. Package files and folders
        $pkgRoot = Join-Path $config.Root 'package'
        foreach ($file in $config.PackageFiles) {
            $path = Join-Path $pkgRoot $file
            $item = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
            if (!$item -or $item.PSIsContainer) { Add-CheckError $name "package/$file is listed in packageFiles but missing."; continue }
            if ($item.LinkType) { Add-CheckError $name "package/$file must not be a link." }
            if ($item.Length -eq 0) { Add-CheckError $name "package/$file is empty." }
            if ($file -eq 'preview.jpg' -and $item.Length -ge 1MB) {
                Add-CheckError $name "package/preview.jpg is $($item.Length) bytes (Steam limit is under 1 MB)."
            }
            if ($file -eq 'package.xml') {
                try { [void][xml](Get-Content -LiteralPath $path -Raw -Encoding utf8) }
                catch { Add-CheckError $name "package/package.xml is not valid XML: $($_.Exception.Message)" }
            }
        }

        foreach ($folder in $config.PackageFolders) {
            if ($folder -in $reservedFolders) { Add-CheckError $name "packageFolders entry '$folder' uses a game-reserved folder name." }
            $path = Join-Path $pkgRoot $folder
            $dir = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
            if (!$dir -or !$dir.PSIsContainer) { Add-CheckError $name "package/$folder is listed in packageFolders but missing."; continue }
            if ($dir.LinkType) { Add-CheckError $name "package/$folder must not be a link." }
            foreach ($child in Get-ChildItem -LiteralPath $path -Recurse -Force) {
                if ($child.LinkType) { Add-CheckError $name "package/$folder contains a link: $($child.FullName)" }
                elseif (!$child.PSIsContainer -and $child.Length -eq 0) { Add-CheckError $name "package/$folder contains an empty file: $($child.FullName)" }
            }
        }

        # 3. touchpoints.json syntax (optional)
        $touchPath = Join-Path $config.Root 'touchpoints.json'
        if (Test-Path -LiteralPath $touchPath) {
            try {
                $tp = Get-Content -LiteralPath $touchPath -Raw -Encoding utf8 | ConvertFrom-Json
                if ($null -eq $tp.entries) { Add-CheckError $name 'touchpoints.json is missing an entries array.' }
            } catch {
                Add-CheckError $name "touchpoints.json is not valid JSON: $($_.Exception.Message)"
            }
        }

        # 4. Translation catalog check
        $langOut = @(& $pwsh -NoProfile -NonInteractive -File (Join-Path $PSScriptRoot 'CheckLanguages.ps1') -Mod $name 2>&1 | ForEach-Object { "$_" })
        $langOut | Write-Output
        if ($LASTEXITCODE -ne 0) { Add-CheckError $name "CheckLanguages.ps1 failed." }

        # 5. CHANGELOG / release notes check
        try {
            $notes = Get-ReleaseNotes -Mod $name
            Write-Output "Release notes OK ($($notes.Version), hasEntries=$($notes.HasEntries), $($notes.BBCode.Length) chars)"
            # A release without a new CHANGELOG line tells players only "Maintenance update.". Say so
            # while the change can still get its line. Compared with the working tree, so it also
            # speaks before a commit.
            if ($notes.Since -and !$notes.HasEntries) {
                $changed = Invoke-RepoGit diff --name-only $notes.Since -- @(Get-ModInputs $name)
                if ($changed -and $changed.Count) {
                    Add-CheckWarning $name "$($changed.Count) shipped files changed since $($notes.Since) but mods/$name/CHANGELOG.md has no new line. The change note of the next release would say 'Maintenance update.'"
                }
            }
        } catch {
            Add-CheckError $name $_.Exception.Message
        }

        # 6. Guide pages and local asset links
        $guideDir = Join-Path $pkgRoot 'Guide'
        $topicsEn = Join-Path $guideDir 'topics.txt'
        if (Test-Path -LiteralPath $topicsEn) {
            if ('Guide' -notin $config.PackageFolders) {
                Add-CheckError $name 'package/Guide/topics.txt exists, but Guide is not listed in packageFolders of mod.json.'
            }
            $enPages = Parse-GuideTopics $topicsEn
            foreach ($id in $enPages) {
                if (!(Test-Path -LiteralPath (Join-Path $guideDir "$id.md") -PathType Leaf)) {
                    Add-CheckError $name "Guide/topics.txt references missing page '$id.md'."
                }
            }
            foreach ($topicFile in Get-ChildItem -LiteralPath $guideDir -Filter 'topics-*.txt' -File) {
                $code = $topicFile.BaseName.Substring('topics-'.Length)
                foreach ($id in (Parse-GuideTopics $topicFile.FullName)) {
                    if (!(Test-Path -LiteralPath (Join-Path $guideDir "$id.md") -PathType Leaf)) {
                        Add-CheckError $name "Guide/$($topicFile.Name) references page '$id' without base '$id.md'."
                    }
                    if ($config.WorkshopItemId -and !(Test-Path -LiteralPath (Join-Path $guideDir "$id-$code.md") -PathType Leaf)) {
                        Add-CheckError $name "Guide/$($topicFile.Name) references missing localized page '$id-$code.md'."
                    }
                }
            }
            if ($config.WorkshopItemId) {
                foreach ($code in $guideLangs) {
                    if (!(Test-Path -LiteralPath (Join-Path $guideDir "topics-$code.txt") -PathType Leaf)) {
                        Add-CheckError $name "Published guide is missing Guide/topics-$code.txt."
                    }
                }
                foreach ($md in Get-ChildItem -LiteralPath $guideDir -Filter '*.md' -File) {
                    $inFence = $false
                    foreach ($line in (Get-Content -LiteralPath $md.FullName -Encoding utf8)) {
                        if ($line -match '^\s*```') { $inFence = !$inFence; continue }
                        if ($inFence) { continue }
                        foreach ($m in [regex]::Matches($line, '!\[[^\]]*\]\(([^)\s"]+)(?:\s+"[^"]*")?\)')) {
                            $target = $m.Groups[1].Value
                            if ($target -match '^(icon:|https?://)') { continue }
                            $asset = Join-Path $guideDir $target
                            $assetItem = Get-Item -LiteralPath $asset -Force -ErrorAction SilentlyContinue
                            if (!$assetItem -or $assetItem.PSIsContainer -or $assetItem.Length -eq 0) {
                                Add-CheckError $name "Guide/$($md.Name) references missing or empty media '$target'."
                            }
                        }
                    }
                }
            }
        }
    } finally {
        $status = if ($errors.Count -eq $beforeCount) { 'Pass' } else { "**Fail** ($($errors.Count - $beforeCount))" }
        $modRows.Add("| $name | $status |")
        Write-Output '::endgroup::'
    }
}

# 7. Workshop listing check (without -Compare; no Steam requests)
if (!$SkipListing) {
    Write-Output '::group::Workshop listings'
    try {
        $listingArgs = @('-NoProfile', '-NonInteractive', '-File', (Join-Path $PSScriptRoot 'WorkshopListing.ps1'))
        if ($Mod.Count) {
            $listingMods = @($Mod | Where-Object { Test-Path -LiteralPath (Join-Path $repo "mods/$_/steamworks/desc") })
            if ($listingMods.Count) { $listingArgs += '-Mod', ($listingMods -join ',') }
            else { $listingArgs = $null }
        }
        if ($listingArgs) {
            $lines = @(& $pwsh @listingArgs 2>&1 3>&1 | ForEach-Object { "$_" })
            foreach ($line in $lines) {
                Write-Output $line
                # PowerShell words the prefix of a warning in the language of the system.
                if ($line -match '^(?:WARNING|경고):\s*(.+)$') { Add-CheckError 'WorkshopListing' $Matches[1] }
                if ($line -match 'TOO LONG|TOO LARGE') { Add-CheckError 'WorkshopListing' $line.Trim() }
                if ($StrictGenerated -and $line -match 'written again') {
                    Add-CheckError 'WorkshopListing' "Generated listing file is stale (run scripts/WorkshopListing.ps1 and commit): $($line.Trim())"
                }
            }
            if ($LASTEXITCODE -ne 0) { Add-CheckError 'WorkshopListing' "WorkshopListing.ps1 exited with $LASTEXITCODE." }
        }
    } finally {
        Write-Output '::endgroup::'
    }
}

# 8. Release plan preview
$plan = @(Get-ReleasePlan 'changed')
$publishable = @($plan | Where-Object { $_.WorkshopItemId })
$unpublished = @($plan | Where-Object { !$_.WorkshopItemId })

$md = [Collections.Generic.List[string]]::new()
$md.Add('## CI Validation')
$md.Add('')
$md.Add('| Mod | Static checks |')
$md.Add('|---|---|')
foreach ($row in $modRows) { $md.Add($row) }
$md.Add('')
if ($errors.Count) {
    $md.Add("**Failed with $($errors.Count) error(s):**")
    foreach ($err in $errors) { $md.Add("- $err") }
    $md.Add('')
} else {
    $md.Add('All static checks passed.')
    $md.Add('')
}
if ($warnings.Count) {
    $md.Add("**$($warnings.Count) warning(s):**")
    foreach ($warning in $warnings) { $md.Add("- $warning") }
    $md.Add('')
}

$md.Add('## Release Plan Preview (on merge to `main`)')
$md.Add('')
if ($publishable.Count) {
    $md.Add('| Mod | Next Version | Reason |')
    $md.Add('|---|---|---|')
    foreach ($p in $publishable) { $md.Add("| $($p.Name) | ``$($p.Version)`` | $($p.Reason) |") }
    $md.Add('')
    foreach ($p in $publishable) {
        try {
            $note = Get-ReleaseNotes -Mod $p.Mod -Version $p.Version
            $md.Add("<details><summary>Change note preview: $($p.Name) $($p.Version)</summary>")
            $md.Add('')
            $md.Add('```text')
            $md.Add($note.BBCode)
            $md.Add('```')
            $md.Add('</details>')
            $md.Add('')
        } catch { }
    }
} else {
    $md.Add('No published mod changed since its last release. Merging will not publish to Steam Workshop.')
    $md.Add('')
}
if ($unpublished.Count) {
    $md.Add("Unpublished mods without ``workshopItemId`` (skipped on publish): $(($unpublished | ForEach-Object Name) -join ', ').")
    $md.Add('')
}

$summaryText = $md -join "`n"
if ($Summary) { Add-Content -LiteralPath $Summary -Value $summaryText -Encoding utf8NoBOM }

Write-Output ''
if ($errors.Count) {
    Write-Output "CI check failed with $($errors.Count) error(s)."
    exit 1
}
Write-Output 'CI check passed.'
exit 0
