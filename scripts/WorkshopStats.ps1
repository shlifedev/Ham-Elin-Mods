# Records the public Steam Workshop numbers of every mod that has a workshopItemId and appends one row per
# mod to a CSV file. An item page shows only the current numbers, so the rows build the history.
#
#   pwsh scripts/WorkshopStats.ps1 -Out work/workshop-stats/workshop-stats.csv
#
# Unique visitors, subscribers and favorites come from ISteamRemoteStorage/GetPublishedFileDetails, which needs
# no key. Ratings, followers and comments come from IPublishedFileService/GetDetails, which needs a Steam Web
# API key in the STEAM_WEB_API_KEY environment variable; without the key those columns stay empty.
# The Record Workshop stats workflow runs this hourly, when GitHub starts the schedule, and commits the file to the
# workshop-stats-data branch, where scripts/stats/index.html shows it as a dashboard on GitHub Pages.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Out
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Common.ps1')

$mods = @(Get-ModNames | ForEach-Object { Get-ModConfig $_ } | Where-Object WorkshopItemId)
if ($mods.Count -eq 0) { throw 'No mod has a workshopItemId in its mod.json.' }
$retry = @{ TimeoutSec = 60; MaximumRetryCount = 3; RetryIntervalSec = 15 }

$form = @{ itemcount = $mods.Count }
for ($i = 0; $i -lt $mods.Count; $i++) { $form["publishedfileids[$i]"] = $mods[$i].WorkshopItemId }
$response = Invoke-RestMethod @retry -Method Post -Body $form -Uri 'https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/'
$public = @{}
foreach ($item in $response.response.publishedfiledetails) { $public[[string]$item.publishedfileid] = $item }

$detailed = @{}
if ($env:STEAM_WEB_API_KEY) {
    $query = @("key=$([uri]::EscapeDataString($env:STEAM_WEB_API_KEY))", 'includevotes=true', 'short_description=true')
    for ($i = 0; $i -lt $mods.Count; $i++) { $query += "publishedfileids%5B$i%5D=$($mods[$i].WorkshopItemId)" }
    try {
        $response = Invoke-RestMethod @retry -Uri ('https://api.steampowered.com/IPublishedFileService/GetDetails/v1/?' + ($query -join '&'))
        foreach ($item in $response.response.publishedfiledetails) { $detailed[[string]$item.publishedfileid] = $item }
    } catch {
        # Keep the numbers that need no key. The message leaves out the request URL, which holds the key.
        $msg = "IPublishedFileService/GetDetails failed, so ratings are not recorded this time: $($_.Exception.Response.StatusCode)"
        if ($env:GITHUB_ACTIONS -eq 'true') { Write-Output "::warning::$msg" } else { Write-Warning $msg }
    }
} else {
    $msg = 'STEAM_WEB_API_KEY is not set, so ratings, followers and comments are not recorded.'
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Output "::warning::$msg" } else { Write-Warning $msg }
}

$now = [DateTime]::UtcNow
$format = "yyyy-MM-dd'T'HH:mm:ss'Z'"
$rows = @(foreach ($mod in $mods) {
    $id = $mod.WorkshopItemId
    $item = $public[$id]
    if (!$item -or $item.result -ne 1) {
        Write-Warning "Steam returned no details for $($mod.Mod) ($id), result $($item.result)."
        continue
    }
    $more = $detailed[$id]
    if ($more -and $more.result -ne 1) { $more = $null }
    [pscustomobject]@{
        time_utc             = $now.ToString($format, [cultureinfo]::InvariantCulture)
        mod                  = $mod.Mod
        item_id              = $id
        visitors             = $item.views
        subscribers          = $item.subscriptions
        subscribers_lifetime = $item.lifetime_subscriptions
        favorites            = $item.favorited
        favorites_lifetime   = $item.lifetime_favorited
        followers            = $more.followers
        followers_lifetime   = $more.lifetime_followers
        votes_up             = $more.vote_data.votes_up
        votes_down           = $more.vote_data.votes_down
        score                = $more.vote_data.score
        comments             = $more.num_comments_public
    }
})
if ($rows.Count -eq 0) { throw 'Steam returned no details for any mod.' }

# Reads only the trailing window of a growing CSV so 24-hour lookup stays O(1) as the file grows.
# Falls back to reading the whole file when the file is small or the tail has no row older than 12 hours.
function Read-RecentCsv([string]$Path, [int]$TailBytes = 524288) {
    if (!(Test-Path -LiteralPath $Path)) { return @() }
    $file = Get-Item -LiteralPath $Path
    if ($file.Length -le $TailBytes) { return @(Import-Csv -LiteralPath $Path) }
    $stream = [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try {
        $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::UTF8, $true)
        $header = $reader.ReadLine()
        if ([string]::IsNullOrWhiteSpace($header)) { return @() }
        [void]$stream.Seek(-$TailBytes, 'End')
        $reader.DiscardBufferedData()
        [void]$reader.ReadLine() # discard partial line at seek boundary
        $lines = [Collections.Generic.List[string]]::new()
        $lines.Add($header)
        while ($null -ne ($line = $reader.ReadLine())) {
            if ($line) { $lines.Add($line) }
        }
        return @($lines | ConvertFrom-Csv)
    } finally { $stream.Dispose() }
}

# The change over a day compares with the earlier row nearest to 24 hours ago, at least 12 hours old,
# so scheduled runs that start late still find their row from the day before.
$history = @(Read-RecentCsv $Out)
$dayAgo = $now.AddHours(-24)
$cutoff = $now.AddHours(-12)
$history | ForEach-Object {
    $time = [DateTime]::ParseExact($_.time_utc, $format, [cultureinfo]::InvariantCulture, 'AdjustToUniversal, AssumeUniversal')
    $_ | Add-Member -NotePropertyName Distance -NotePropertyValue ([math]::Abs(($time - $dayAgo).TotalMinutes))
    $_ | Add-Member -NotePropertyName Recent -NotePropertyValue ($time -gt $cutoff)
}
if ($history.Count -and !($history | Where-Object { !$_.Recent } | Select-Object -First 1) -and (Get-Item -LiteralPath $Out).Length -gt 524288) {
    $history = @(Import-Csv -LiteralPath $Out)
    $history | ForEach-Object {
        $time = [DateTime]::ParseExact($_.time_utc, $format, [cultureinfo]::InvariantCulture, 'AdjustToUniversal, AssumeUniversal')
        $_ | Add-Member -NotePropertyName Distance -NotePropertyValue ([math]::Abs(($time - $dayAgo).TotalMinutes))
        $_ | Add-Member -NotePropertyName Recent -NotePropertyValue ($time -gt $cutoff)
    }
}
function Format-Count($row, $before, [string]$column) {
    if ([string]::IsNullOrEmpty([string]$row.$column)) { return '-' }
    $text = [string]$row.$column
    if ($before -and ![string]::IsNullOrEmpty([string]$before.$column)) {
        $change = [long]$row.$column - [long]$before.$column
        if ($change) { $text += ' ({0:+#;-#})' -f $change }
    }
    $text
}
$summary = @('| Mod | Unique visitors | Subscribers | Favorites | Ratings (up / down) |', '|---|---:|---:|---:|---:|')
foreach ($row in $rows) {
    $before = $history | Where-Object { $_.item_id -eq $row.item_id -and !$_.Recent } | Sort-Object Distance | Select-Object -First 1
    $name = ($mods | Where-Object WorkshopItemId -eq $row.item_id).Name
    $ratings = if ([string]::IsNullOrEmpty([string]$row.votes_up)) { '-' } else { "$(Format-Count $row $before votes_up) / $(Format-Count $row $before votes_down)" }
    $summary += "| $name | $(Format-Count $row $before visitors) | $(Format-Count $row $before subscribers) | $(Format-Count $row $before favorites) | $ratings |"
}
$summary += '', 'Numbers in parentheses are the change over the last 24 hours.'

$folder = Split-Path -Parent ([IO.Path]::GetFullPath($Out, (Get-Location).Path))
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$rows | Export-Csv -LiteralPath $Out -Append -Encoding utf8NoBOM -UseQuotes AsNeeded

if ($env:GITHUB_STEP_SUMMARY) { $summary -join "`n" | Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8NoBOM }
$summary | Write-Output
