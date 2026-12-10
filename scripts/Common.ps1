# Shared helpers for the build, install and QA scripts. Dot-source this file.
# Nothing here writes to the game folder.

function Get-RepoRoot { Split-Path $PSScriptRoot }

# Each mod lives in mods/<Name>/ with mod.json, src/, package/, CHANGELOG.md and touchpoints.json.
# The build, QA and packaging scripts in scripts/ are shared and take -Mod <Name> (default HamElinKit).
function Get-ModRoot([string]$Mod = 'HamElinKit') { Join-Path (Get-RepoRoot) "mods/$Mod" }

function Get-ModNames {
    Get-ChildItem -LiteralPath (Join-Path (Get-RepoRoot) 'mods') -Directory |
        Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'mod.json') } |
        ForEach-Object Name
}

# Reads mods/<Name>/mod.json. "version" holds only <major>.<minor>; each release adds the patch number.
function Get-ModConfig([string]$Mod = 'HamElinKit') {
    if ($Mod -notmatch '^[A-Za-z][A-Za-z0-9]*$') { throw "Invalid mod name: $Mod" }
    $root = Get-ModRoot $Mod
    $path = Join-Path $root 'mod.json'
    if (!(Test-Path -LiteralPath $path)) { throw "Unknown mod '$Mod'. Expected $path." }
    $config = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    foreach ($key in 'name', 'version', 'assembly', 'namespace', 'resourcePrefix', 'packageFolder') {
        if ([string]::IsNullOrWhiteSpace($config.$key)) { throw "mods/$Mod/mod.json is missing '$key'." }
    }
    # One naming rule for every mod: its C# namespace and the prefix of its embedded resources are the
    # name of its folder. The assembly and the package folder can differ, because players have them.
    foreach ($key in 'namespace', 'resourcePrefix') {
        if ($config.$key -cne $Mod) { throw "mods/$Mod/mod.json: '$key' must be the folder name, $Mod." }
    }
    if ($config.version -notmatch '^[0-9]+\.[0-9]+$') {
        throw "mods/$Mod/mod.json version must be <major>.<minor>, such as 2.1. Releases assign the patch number."
    }
    if ($config.workshopItemId -and $config.workshopItemId -notmatch '^[1-9][0-9]*$') { throw "mods/$Mod/mod.json has an invalid workshopItemId." }
    $files = @($config.packageFiles | Where-Object { $_ })
    if ($files.Count -eq 0) { throw "mods/$Mod/mod.json must list packageFiles." }
    # Folders of package/ that ship whole, with everything under them, such as the guide pages in Guide.
    $folders = @($config.packageFolders | Where-Object { $_ } | ForEach-Object { [string]$_ })
    foreach ($name in $folders) {
        if ($name -notmatch '^[A-Za-z][A-Za-z0-9_-]*$' -or $name -in $files) { throw "mods/$Mod/mod.json has an invalid entry in packageFolders: $name" }
    }
    # The names the folder had at earlier releases. Their release tags and CHANGELOG are this mod's.
    $former = @($config.formerNames | Where-Object { $_ } | ForEach-Object { [string]$_ })
    foreach ($old in $former) {
        if ($old -notmatch '^[A-Za-z][A-Za-z0-9]*$' -or $old -eq $Mod) { throw "mods/$Mod/mod.json has an invalid entry in formerNames: $old" }
    }
    [pscustomobject]@{
        Mod            = $Mod
        Former         = $former
        Root           = $root
        Name           = [string]$config.name
        Series         = [string]$config.version
        Assembly       = [string]$config.assembly
        Namespace      = [string]$config.namespace
        ResourcePrefix = [string]$config.resourcePrefix
        PackageFolder  = [string]$config.packageFolder
        PackageFiles   = $files
        PackageFolders = $folders
        WorkshopItemId = [string]$config.workshopItemId
        Shared         = @($config.shared | Where-Object { $_ })
    }
}

# Copies the folders a mod ships whole (packageFolders in mod.json) from its package/ into a target folder.
# What the target had under those names is replaced, so a file removed from the repository leaves it too.
# A link in the target is removed as a link, never written through.
function Copy-PackageFolders($Config, [string]$Target) {
    foreach ($name in $Config.PackageFolders) {
        $source = Join-Path $Config.Root "package/$name"
        if (!(Test-Path -LiteralPath $source -PathType Container)) { throw "mods/$($Config.Mod)/package/$name is in packageFolders but missing." }
        $dest = Join-Path $Target $name
        $existing = Get-Item -LiteralPath $dest -Force -ErrorAction SilentlyContinue
        if ($existing -and $existing.LinkType) { [IO.Directory]::Delete($dest, $false) }
        elseif ($existing) { Remove-Item -LiteralPath $dest -Recurse -Force }
        Copy-Item -LiteralPath $source -Destination $Target -Recurse
    }
}

# Returns the top entries of a mod's Workshop payload, and throws unless it holds exactly the DLL, the
# packageFiles and the packageFolders of mod.json, with no empty file and no link anywhere in it.
# Pack.ps1 makes the payload from scratch: never publish a checkout or a game installation.
function Assert-WorkshopPayload($Config, [string]$Folder) {
    $expected = @("$($Config.Assembly).dll") + @($Config.PackageFiles) + @($Config.PackageFolders)
    $top = @(Get-ChildItem -LiteralPath $Folder -Force)
    $bad = @($top | Where-Object { $_.LinkType -or ($_.PSIsContainer -ne ($_.Name -in $Config.PackageFolders)) -or (!$_.PSIsContainer -and $_.Length -eq 0) })
    foreach ($dir in @($top | Where-Object { $_.PSIsContainer -and !$_.LinkType })) {
        $bad += @(Get-ChildItem -LiteralPath $dir.FullName -Recurse -Force | Where-Object { $_.LinkType -or (!$_.PSIsContainer -and $_.Length -eq 0) })
    }
    if ((Compare-Object $expected @($top.Name)) -or $bad) { throw 'Unexpected Workshop payload. Run scripts/Pack.ps1 before publishing.' }
    $top
}

# Runs git in the repository and returns its output lines decoded as UTF-8. Returns $null when git fails.
function Invoke-RepoGit {
    $encoding = [Console]::OutputEncoding
    try {
        [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
        $output = & git -C (Get-RepoRoot) @args 2>$null
        if ($LASTEXITCODE) { return $null }
        return , @($output)
    } catch {
        return $null
    } finally {
        [Console]::OutputEncoding = $encoding
    }
}

# Published releases are tagged <Mod>/v<major>.<minor>.<patch> on the published commit, oldest first.
# A mod whose folder was renamed keeps its releases: the tags made under the names in "formerNames" of
# its mod.json count too, so its patch numbers go on and its next release is compared with the last one.
function Get-ReleaseTags([string]$Mod) {
    $found = foreach ($name in @($Mod) + @((Get-ModConfig $Mod).Former)) {
        $pattern = '^' + [regex]::Escape($name) + '/v([0-9]+)\.([0-9]+)\.([0-9]+)$'
        $tags = Invoke-RepoGit tag --list "$name/v*"
        $tags | Where-Object { $_ } | ForEach-Object {
            if ($_ -match $pattern) {
                [pscustomobject]@{ Tag = $_; Version = [version]"$($Matches[1]).$($Matches[2]).$($Matches[3])" }
            }
        }
    }
    @($found | Sort-Object Version)
}

function Get-LastRelease([string]$Mod) { Get-ReleaseTags $Mod | Select-Object -Last 1 }

# The version of the next release: <major>.<minor> from mod.json and the patch after the last release
# of that series. A new series starts at patch 0.
function Get-NextVersion([string]$Mod = 'HamElinKit') {
    $series = [version](Get-ModConfig $Mod).Series
    $same = @(Get-ReleaseTags $Mod | Where-Object { $_.Version.Major -eq $series.Major -and $_.Version.Minor -eq $series.Minor })
    $patch = if ($same.Count) { $same[-1].Version.Build + 1 } else { 0 }
    "$($series.Major).$($series.Minor).$patch"
}

# Repository paths (git pathspecs) whose changes require a new release of the mod. mods/<Mod>/steamworks/
# holds the Workshop listing material: descriptions, gallery images and thumbnail sources. None of it is
# shipped, so a change there alone publishes nothing. The same holds for the files of a mod that only
# contributors and the checks read: its instructions, its touchpoints and its CHANGELOG, whose lines
# reach players as the change note of a release that something else caused.
function Get-ModInputs([string]$Mod) {
    @("mods/$Mod/", 'scripts/Build.ps1') + @((Get-ModConfig $Mod).Shared | ForEach-Object { "shared/$_/" }) +
        @('steamworks/', 'AGENTS.md', 'CLAUDE.md', 'touchpoints.json', 'CHANGELOG.md' | ForEach-Object { ":(exclude)mods/$Mod/$_" })
}

# The release plan and the change notes are read from git. Without a repository every git call returns
# nothing, which would read as "no release yet": every mod at patch 0 with its whole CHANGELOG as the note.
function Assert-RepoGit {
    if ($null -eq (Invoke-RepoGit rev-parse --git-dir)) { throw "git cannot read the repository at $(Get-RepoRoot). The release plan and the change notes need its tags." }
}

# The mods to publish. 'changed' selects mods without a release tag and mods whose inputs changed
# since their last release tag. 'all' selects every mod. Anything else is a comma-separated list of names.
function Get-ReleasePlan([string]$Selection = 'changed') {
    Assert-RepoGit
    $names =if ($Selection -in 'changed', 'all') { @(Get-ModNames) } else { @($Selection -split '[,\s]+' | Where-Object { $_ }) }
    foreach ($name in $names) {
        $config = Get-ModConfig $name
        $last = Get-LastRelease $name
        $reason = $null
        if ($Selection -ne 'changed') { $reason = 'requested' }
        elseif (!$last) { $reason = 'first release' }
        else {
            $changed = Invoke-RepoGit diff --name-only $last.Tag HEAD -- @(Get-ModInputs $name)
            if ($null -eq $changed) { throw "git diff $($last.Tag)..HEAD failed for $name." }
            if ($changed.Count) { $reason = "$($changed.Count) files changed since $($last.Tag)" }
        }
        if (!$reason) { continue }
        [pscustomobject]@{
            Mod            = $name
            Name           = $config.Name
            Version        = Get-NextVersion $name
            Previous       = if ($last) { $last.Tag } else { '' }
            WorkshopItemId = $config.WorkshopItemId
            Reason         = $reason
        }
    }
}

# One CHANGELOG line as Steam BBCode. SteamCMD reads the note from a quoted VDF value.
function ConvertTo-SteamText([string]$Text) {
    $text = $Text.Trim().Replace('"', "'").Replace('\', '/')
    $text = [regex]::Replace($text, '\*\*(.+?)\*\*', '[b]$1[/b]')
    [regex]::Replace($text, '`([^`]+)`', '$1')
}

# The change note of a release as Steam BBCode, for the Workshop "Change Notes" tab.
# The newest section of mods/<Mod>/CHANGELOG.md is "## <major>.<minor>" and must match mod.json.
# The note lists the entries of that section that were not in the CHANGELOG at the previous release
# tag, under their "### " subheadings. Without a previous release it lists the whole section.
# Supported markup: "- " bullets with indented continuation lines, "### " subheadings, **bold** and `code`.
function Get-ReleaseNotes([string]$Mod = 'HamElinKit', [string]$Version, [string]$Since) {
    Assert-RepoGit
    $config = Get-ModConfig $Mod
    if (!$Version) { $Version = Get-NextVersion $Mod }
    if (!$Version.StartsWith("$($config.Series).")) { throw "Version $Version is outside the $($config.Series) series in mods/$Mod/mod.json." }
    if (!$PSBoundParameters.ContainsKey('Since')) {
        $last = Get-LastRelease $Mod
        $Since = if ($last) { $last.Tag } else { '' }
    }
    $path = Join-Path $config.Root 'CHANGELOG.md'
    if (!(Test-Path -LiteralPath $path)) { throw "mods/$Mod/CHANGELOG.md is missing." }
    $lines = [IO.File]::ReadAllText($path) -split '\r?\n'
    $start = -1
    for ($i = 0; $i -lt $lines.Length; $i++) { if ($lines[$i] -match '^## ') { $start = $i; break } }
    $head = if ($start -ge 0) { [regex]::Match($lines[$start], '^## +([0-9]+\.[0-9]+) *$') }
    if (!$head -or !$head.Success) { throw "The newest section of mods/$Mod/CHANGELOG.md must be headed '## $($config.Series)'." }
    if ($head.Groups[1].Value -ne $config.Series) {
        throw "The newest section of mods/$Mod/CHANGELOG.md is $($head.Groups[1].Value) but mod.json declares $($config.Series). Start a '## $($config.Series)' section."
    }

    # Lines already published with the previous release.
    $known = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    if ($Since) {
        $old = Invoke-RepoGit show "${Since}:mods/$Mod/CHANGELOG.md"
        # A release from before the folder was renamed has the CHANGELOG under the earlier name.
        foreach ($name in $config.Former) {
            if ($null -eq $old) { $old = Invoke-RepoGit show "${Since}:mods/$name/CHANGELOG.md" }
        }
        # Releases from before the mods/ layout kept the only mod's CHANGELOG at the repository root.
        if ($null -eq $old) { $old = Invoke-RepoGit show "${Since}:CHANGELOG.md" }
        # A release without a CHANGELOG is possible, a tag that is not there is not: with a shallow clone
        # or a mistyped tag every line would count as new and be announced again.
        if ($null -eq $old -and $null -eq (Invoke-RepoGit rev-parse --verify --quiet "${Since}^{commit}")) {
            throw "Release notes for ${Mod}: '$Since' is not a commit in this repository. Fetch the tags (git fetch --tags) or pass an existing tag."
        }
        foreach ($line in @($old)) { if ($line) { [void]$known.Add($line.Trim()) } }
    }

    $items = [Collections.Generic.List[object]]::new()
    $heading = ''
    $current = $null
    for ($i = $start + 1; $i -lt $lines.Length -and $lines[$i] -notmatch '^## '; $i++) {
        $line = $lines[$i].TrimEnd()
        if ($line -match '^### +(.+)$') { $heading = $Matches[1]; $current = $null; continue }
        if ($line -eq '') { $current = $null; continue }
        if ($current -and $line -match '^ +\S') { $current.Text += ' ' + $line.Trim(); continue }
        $current = [pscustomobject]@{ Heading = $heading; Bullet = $line -match '^- +'; Key = $line.Trim(); Text = $line -replace '^- +', '' }
        $items.Add($current)
    }

    $body = [Collections.Generic.List[string]]::new()
    $group = $null
    $inList = $false
    foreach ($item in $items) {
        if ($known.Contains($item.Key)) { continue }
        if ($item.Heading -ne $group) {
            if ($inList) { $body.Add('[/list]'); $inList = $false }
            if ($item.Heading) { $body.Add('[b]' + (ConvertTo-SteamText $item.Heading) + '[/b]') }
            $group = $item.Heading
        }
        if ($item.Bullet) {
            if (!$inList) { $body.Add('[list]'); $inList = $true }
            $body.Add('[*]' + (ConvertTo-SteamText $item.Text))
        } else {
            if ($inList) { $body.Add('[/list]'); $inList = $false }
            $body.Add((ConvertTo-SteamText $item.Text))
        }
    }
    if ($inList) { $body.Add('[/list]') }
    $hasEntries = $body.Count -gt 0
    if (!$hasEntries) { $body.Add('Maintenance update.') }
    $bbcode = "[b]$(ConvertTo-SteamText $config.Name) $Version[/b]`n" + ($body -join "`n")
    # Steam limits Workshop text fields to 8000 characters; leave room for the build line.
    if ($bbcode.Length -gt 7500) { throw "Release notes for $Mod $Version are $($bbcode.Length) characters. Keep them under 7500." }
    [pscustomobject]@{ Version = $Version; Since = $Since; HasEntries = $hasEntries; BBCode = $bbcode }
}

# Finds the Elin install. Order: explicit argument, ELIN_ROOT, elin.local.json, Steam libraries.
function Get-ElinRoot([string]$GameRoot) {
    $candidates = [System.Collections.Generic.List[string]]::new()
    if ($GameRoot) { $candidates.Add($GameRoot) }
    if ($env:ELIN_ROOT) { $candidates.Add($env:ELIN_ROOT) }
    $local = Join-Path (Get-RepoRoot) 'elin.local.json'
    if (Test-Path -LiteralPath $local) {
        $config = Get-Content -LiteralPath $local -Raw | ConvertFrom-Json
        if ($config.gameRoot) { $candidates.Add($config.gameRoot) }
    }
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam') {
        $steam = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        $path = if ($steam.SteamPath) { $steam.SteamPath } else { $steam.InstallPath }
        if (!$path) { continue }
        $libraries = @($path)
        $vdf = Join-Path $path 'steamapps/libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            $libraries += [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"') |
                ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' }
        }
        foreach ($library in $libraries) { $candidates.Add((Join-Path $library 'steamapps/common/Elin')) }
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath (Join-Path $candidate 'Elin_Data/Managed/Elin.dll'))) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
    }
    throw 'Elin installation not found. Set -GameRoot, ELIN_ROOT, or elin.local.json in the repository root ({"gameRoot":"..."}).'
}

function Get-Csc {
    $sdk = (& dotnet --list-sdks | Select-Object -Last 1)
    if ($sdk -notmatch '^([^ ]+) \[(.+)\]') { throw '.NET SDK required. https://dotnet.microsoft.com/download' }
    $csc = Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
    if (!(Test-Path -LiteralPath $csc)) { throw "Could not find csc.dll at $csc" }
    return $csc
}

function Get-GameReferences([string]$Game) {
    @(Get-ChildItem "$Game/Elin_Data/Managed/*.dll") + @(Get-ChildItem "$Game/BepInEx/core/*.dll")
}

function Import-Cecil([string]$Game) {
    if (!('Mono.Cecil.ModuleDefinition' -as [type])) { Add-Type -Path (Join-Path $Game 'BepInEx/core/Mono.Cecil.dll') }
}

# Version facts of the installed game. The MVID of Elin.dll changes with every game build,
# so it is the fingerprint the mod compares at run time.
function Get-GameInfo([string]$Game) {
    $version = Get-Content -LiteralPath (Join-Path $Game 'version.json') -Raw | ConvertFrom-Json
    Import-Cecil $Game
    $module = [Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $Game 'Elin_Data/Managed/Elin.dll'))
    try { $mvid = $module.Mvid.ToString() } finally { $module.Dispose() }
    [pscustomobject]@{
        Version     = [string]$version.version
        VersionText = [string]$version.versionText
        Channel     = [string]$version.channel
        Unity       = [string]$version.unityVersion
        BuildDate   = [string]$version.buildDate
        Mvid        = $mvid
    }
}

function Get-AnalysisDir([string]$Version) {
    Join-Path $env:LOCALAPPDATA "ElinDevTools/analysis-$Version"
}
