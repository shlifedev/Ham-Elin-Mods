param([string]$GameRoot, [string[]]$PublishedRoot = @(), [string[]]$Mod = @(), [string]$Report)
# Checks every mod against the installed game, as steps 1, 3 and 4 of scripts/docs/game-update.md do by hand:
#  1. The DLL players have now: ApiCheck.ps1 on the Workshop copy of each mod.
#  2. The current source: Build.ps1, then ApiCheck.ps1 on the new build.
# -PublishedRoot names folders that hold one subfolder per Workshop item ID with the published files,
# such as SteamCMD's steamapps/workshop/content/2135150. The first folder with the item wins. Without it,
# only the source is checked. Builds go to scripts/out/compat/. -Report writes the summary as Markdown,
# which the CI workflow .github/workflows/elin-update.yml posts on an issue.
# Exit code 0 means every check passed.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$game = Get-ElinRoot $GameRoot
$repo = Get-RepoRoot
$names = if ($Mod.Count) { $Mod } else { @(Get-ModNames) }
$pwsh = (Get-Process -Id $PID).Path
# Long ApiCheck tables are cut so the report fits in an issue (65,536 characters).
$maxLines = 120

# Runs a script in its own PowerShell, so a throw or exit inside it only ends that check.
function Invoke-Check([string]$Script, [string[]]$Arguments) {
    $lines = @(& $pwsh -NoProfile -NonInteractive -File (Join-Path $PSScriptRoot $Script) @Arguments 2>&1 | ForEach-Object { "$_" })
    [pscustomobject]@{ Code = $LASTEXITCODE; Lines = $lines }
}

# ApiCheck ends with "Result      No issues" or "Result      <n> issues".
function Get-Verdict($run) {
    if ($run.Code -eq 0) { return 'Pass' }
    $result = $run.Lines | Where-Object { $_ -match '^Result\s+([0-9]+) issues' } | Select-Object -Last 1
    if ($result -and $result -match '([0-9]+) issues') { return "**Fail**: $($Matches[1]) issues" }
    '**Fail**: the check stopped'
}

$info = Get-GameInfo $game
# SteamCMD keeps the manifest in <game>/steamapps when it installs with force_install_dir; the Steam
# client keeps it in the library's steamapps folder, two levels above the game.
$steamBuild = ''
foreach ($manifest in (Join-Path $game 'steamapps/appmanifest_2135150.acf'), (Join-Path (Split-Path (Split-Path $game)) 'appmanifest_2135150.acf')) {
    if ((Test-Path -LiteralPath $manifest) -and (Get-Content -LiteralPath $manifest -Raw) -match '"buildid"\s+"([0-9]+)"') { $steamBuild = $Matches[1]; break }
}
$built = try { ([datetime]$info.BuildDate).ToString('yyyy-MM-dd') } catch { $info.BuildDate }
$revision = Invoke-RepoGit rev-parse --short HEAD
$revision = if ($revision) { "``$($revision[0])``" } else { 'working tree' }
if ((Invoke-RepoGit status --porcelain -- mods shared scripts).Count) { $revision += ' with local changes' }
$procedure = 'scripts/docs/game-update.md'
$procedure = if ($env:GITHUB_REPOSITORY) { "[the update procedure]($env:GITHUB_SERVER_URL/$env:GITHUB_REPOSITORY/blob/main/$procedure#update-procedure)" } else { "the update procedure in ``$procedure``" }

$rows = [Collections.Generic.List[string]]::new()
$details = [Collections.Generic.List[string]]::new()
$failed = $false
foreach ($name in $names) {
    $config = Get-ModConfig $name
    Write-Output "::group::$($config.Name)"
    try {
        # 1. The Workshop copy players have now.
        $published = '-'
        if ($PublishedRoot.Count -and $config.WorkshopItemId) {
            $dll = $PublishedRoot | ForEach-Object { Join-Path $_ "$($config.WorkshopItemId)/$($config.Assembly).dll" } |
                Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
            if ($dll) {
                $run = Invoke-Check 'ApiCheck.ps1' @('-Mod', $name, '-GameRoot', $game, '-Dll', $dll)
                $published = Get-Verdict $run
                $details.Add("<details><summary>$($config.Name): Workshop DLL, $published</summary>`n`n``````text`n$(($run.Lines | Select-Object -First $maxLines) -join "`n")`n```````n</details>")
                $run.Lines | Write-Output
            } else {
                $published = "**Not found**: Workshop item $($config.WorkshopItemId) was not downloaded"
                Write-Output "Workshop item $($config.WorkshopItemId) has no $($config.Assembly).dll under: $($PublishedRoot -join ', ')"
            }
            if ($published -ne 'Pass') { $failed = $true }
        }

        # 2. The current source, built against this game.
        $out = Join-Path $repo "scripts/out/compat/$name/$($config.Assembly).dll"
        $build = Invoke-Check 'Build.ps1' @('-Mod', $name, '-GameRoot', $game, '-OutputPath', $out)
        $build.Lines | Write-Output
        if ($build.Code -eq 0) {
            $run = Invoke-Check 'ApiCheck.ps1' @('-Mod', $name, '-GameRoot', $game, '-Dll', $out)
            $source = Get-Verdict $run
            $lines = $run.Lines
            $run.Lines | Write-Output
        } else {
            $source = '**Fail**: does not build'
            # Compiler errors come before the PowerShell error that ends the build.
            $lines = $build.Lines | Where-Object { $_ -match 'error|failed' }
            if (!$lines) { $lines = $build.Lines }
        }
        if ($source -ne 'Pass') { $failed = $true }
        $details.Add("<details><summary>$($config.Name): source, $source</summary>`n`n``````text`n$(($lines | Select-Object -First $maxLines) -join "`n")`n```````n</details>")
        $rows.Add("| $($config.Name) | $published | $source |")
    } finally {
        Write-Output '::endgroup::'
    }
}

$summary = @(
    "**Elin $($info.VersionText)** ($($info.Version), $($info.Channel)) · Steam build $(if ($steamBuild) { $steamBuild } else { 'unknown' }) · built $built · Unity $($info.Unity) · ``Elin.dll`` MVID ``$($info.Mvid)``"
    ''
    "| Mod | Workshop DLL (what players have now) | Source at $revision |"
    '|---|---|---|'
) + $rows + @(
    ''
    $(if ($failed) {
        "Something needs attention. Follow ${procedure}: a failing Workshop DLL means players are affected now, a failing source means the code needs repair before the next release."
    } else {
        'Every mod still matches the game''s code.'
    })
    ''
    'These checks cover compiled references and named targets (A and B in `scripts/docs/game-update.md`). Data, save-format and UI changes need the isolated-player checks (`scripts/qa/Verify.ps1`, `scripts/qa/UiShots.ps1`) on a PC with the game.'
    ''
) + $details
$text = $summary -join "`n"
if ($Report) {
    $reportText = $text
    if ($reportText.Length -gt 60000) {
        $reportText = $reportText.Substring(0, 59500) + "`n`n...`n*(Report truncated to fit GitHub's issue length limit.)*"
    }
    Set-Content -LiteralPath $Report -Value $reportText -Encoding utf8NoBOM
}
Write-Output ''
Write-Output $text
if ($failed) { exit 1 }
exit 0
