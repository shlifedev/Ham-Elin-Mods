param(
    # Mod folder names. Default: every mod with steamworks/desc/.
    [string[]]$Mod,
    # With one mod: copy this language's description to the clipboard, ready to paste on the item page.
    [string]$Clip,
    # Write the English description into mods/<Mod>/package/package.xml.
    [switch]$UpdatePackage,
    # Read each item's public page on Steam, language by language, and say where the title or the
    # description there differs from the repository. Takes a few seconds per page.
    [switch]$Compare,
    # With -Compare: also list the lines that differ.
    [switch]$Detail,
    # With -Compare: seconds to wait between two pages. Steam refuses a run of quick requests.
    [ValidateRange(0, 60)][int]$Delay = 3
)
# Converts the Workshop descriptions in mods/<Mod>/steamworks/desc/<language>.md to Steam BBCode beside
# them, as <language>.bbcode.txt, writes the titles to titles.txt in the same folder, and lists each
# title, the size and the gallery images. The BBCode files are kept in the repository, so the text to
# paste is where the description is: run this script after every change to a description, and it marks
# the files it had to write again. It warns about a language that is missing, a title without its mark
# and a description that names the way to the settings in other words.
# Nothing is uploaded: paste the text on the item page. -Compare then tells which pages on Steam still
# differ from the repository. See scripts/docs/workshop-listing.md.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Common.ps1"
$repo = (Get-Item -LiteralPath "$PSScriptRoot/..").FullName
# pwsh -File passes "A,B" as one string.
$Mod = @($Mod | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ })
if (!$Mod) {
    $Mod = @(Get-ChildItem -LiteralPath "$repo/mods" -Directory |
        Where-Object { Test-Path -LiteralPath "$($_.FullName)/steamworks/desc" } | ForEach-Object Name)
}
if ($Clip -and $Mod.Count -ne 1) { throw '-Clip needs one mod: -Mod <Name> -Clip <language>.' }

# The languages of a listing. Every mod has these five files and no other. Mark ends the title of that
# language on Steam, and Settings is the way to the mod's page in the settings window, which every
# description names in the same words. When the way to the settings changes, change it here: the script
# then names every description that still has the old one. See "Descriptions" in
# scripts/docs/workshop-listing.md.
$languages = [ordered]@{
    english  = @{ Mark = '';             Settings = 'Esc menu → Ham → the first entry → ' }
    koreana  = @{ Mark = '(한글지원)';    Settings = "Esc 메뉴의 Ham → 맨 위 'Ham 설정' → " }
    japanese = @{ Mark = '(JP Support)'; Settings = 'Escメニューの Ham → いちばん上の項目 → ' }
    schinese = @{ Mark = '(CN Support)'; Settings = 'Esc 菜单的 Ham → 第一项 → ' }
    tchinese = @{ Mark = '(CN Support)'; Settings = 'Esc 選單的 Ham → 第一項 → ' }
}

# Writes a generated text file and says whether its text changed. Line endings do not count: Git may
# have checked the file out with other ones.
function Set-Generated([string]$path, [string]$text) {
    $old = if (Test-Path -LiteralPath $path) { (Get-Content -LiteralPath $path -Raw -Encoding utf8) -replace "`r`n", "`n" } else { $null }
    if ($null -ne $old -and $old.TrimEnd("`n") -eq $text.TrimEnd("`n")) { return $false }
    Set-Content -LiteralPath $path -Value $text -Encoding utf8NoBOM
    $true
}

# The inner HTML of the first <div> whose opening tag holds the marker, found by counting <div> tags.
function Get-InnerHtml([string]$html, [string]$marker) {
    $start = $html.IndexOf($marker)
    if ($start -lt 0) { return $null }
    $open = $html.IndexOf('>', $start) + 1
    $depth = 1
    $at = $open
    while ($depth -gt 0) {
        $nextOpen = $html.IndexOf('<div', $at)
        $nextClose = $html.IndexOf('</div>', $at)
        if ($nextClose -lt 0) { return $null }
        if ($nextOpen -ge 0 -and $nextOpen -lt $nextClose) { $depth++; $at = $nextOpen + 4 } else { $depth--; $at = $nextClose + 6 }
    }
    $html.Substring($open, $at - 6 - $open)
}

# The lines of a text that say something, with their spaces evened out, for a comparison that does not
# mind how Steam or Markdown breaks and spaces a line.
function ConvertTo-Lines([string]$text) {
    @($text -split "`n" | ForEach-Object { ($_ -replace '\s+', ' ').Trim() } | Where-Object { $_ })
}

# The title and the lines of the description that the public page of an item shows in one language.
# The request carries the item ID and nothing else. Two answers are not a text:
# - Blocked: Steam answered 429. It allows a few dozen pages in some minutes and then refuses every page
#   for a while, so the caller stops asking.
# - Refused: Steam does not show the item to the public and sends an error page with status 200; the
#   value is Steam's reason. That happens for a hidden item, and for a while after its text was changed,
#   while Steam checks the new text.
function Get-SteamListing([string]$id, [string]$language) {
    foreach ($try in 1..2) {
        try {
            $response = Invoke-WebRequest -Uri "https://steamcommunity.com/sharedfiles/filedetails/?id=$id&l=$language" `
                -UserAgent 'Mozilla/5.0 workshop-listing-check' -SkipHttpErrorCheck -TimeoutSec 30
            $page = $response.Content
            if ($response.StatusCode -eq 429) { return [pscustomobject]@{ Blocked = $true; Refused = $null } }
            if ($response.StatusCode -eq 200 -and $page.Contains('class="workshopItemDescription"')) {
                $body = Get-InnerHtml $page 'class="workshopItemDescription"'
                $text = $body -replace '<br\s*/?>', "`n" -replace '<li>', "`n" -replace '</(div|ul|li|h\d)>', "`n" -replace '<[^>]+>', ''
                return [pscustomobject]@{
                    Title = [Net.WebUtility]::HtmlDecode((Get-InnerHtml $page 'class="workshopItemTitle"')).Trim()
                    Lines = ConvertTo-Lines ([Net.WebUtility]::HtmlDecode($text))
                    Blocked = $false; Refused = $null
                }
            }
            if ($response.StatusCode -eq 200 -and $page.Contains('class="error_ctn"')) {
                $reason = [regex]::Match($page.Substring($page.IndexOf('class="error_ctn"')), '(?s)<h3>(.*?)</h3>').Groups[1].Value
                return [pscustomobject]@{ Blocked = $false; Refused = [Net.WebUtility]::HtmlDecode($reason).Trim() }
            }
        } catch { }
        if ($try -lt 2) { Start-Sleep -Seconds 5 }
    }
    $null
}

# The lines of a description in BBCode without its tags, to compare with the lines of a page.
function ConvertFrom-BBCode([string]$text) {
    ConvertTo-Lines ($text -replace '\[url=[^\]]*\]', '' -replace '\[/?(h\d|list|b|i|u|hr|url|\*)\]', '')
}

# The English title and description of several items in one request, from the part of Steam's Web API
# that needs no key. It answers for an item whose page is not shown, and it does not count against the
# pages Steam allows. Other languages are only on the pages.
function Get-SteamEnglish([string[]]$ids) {
    $found = @{}
    if (!$ids) { return $found }
    $body = @{ itemcount = $ids.Count }
    for ($i = 0; $i -lt $ids.Count; $i++) { $body["publishedfileids[$i]"] = $ids[$i] }
    try {
        $answer = Invoke-RestMethod -Method Post -Uri 'https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/' `
            -Body $body -UserAgent 'workshop-listing-check' -TimeoutSec 30
        foreach ($item in $answer.response.publishedfiledetails) {
            if ($item.result -ne 1) { continue }
            $found[[string]$item.publishedfileid] = [pscustomobject]@{
                Title = ([string]$item.title).Trim(); Lines = ConvertFrom-BBCode ([string]$item.description)
                Blocked = $false; Refused = $null
            }
        }
    } catch { Write-Warning "Steam's Web API did not answer, so the English texts are read from the pages: $($_.Exception.Message)" }
    $found
}

function ConvertTo-Inline([string]$text) {
    $text = [regex]::Replace($text, '\*\*(.+?)\*\*', '[b]$1[/b]')
    $text = [regex]::Replace($text, '\[([^\]\[]+)\]\((https?://[^)\s]+)\)', '[url=$2]$1[/url]')
    $text -replace '`', ''
}

# Markdown lines as Steam BBCode: paragraphs, "## " and "### " headings, "- " lists, "---" and **bold**.
# A line that ends with a backslash keeps its line break in Markdown; Steam keeps every line break.
function ConvertTo-BBCode([string[]]$lines, [string]$path) {
    $out = [Collections.Generic.List[string]]::new()
    $inList = $false
    $swallow = $true    # drop blank lines here: at the start and after a rule
    foreach ($raw in $lines) {
        $line = ($raw.TrimEnd() -replace '\s*\\$', '')
        if ($line -match '^- (.+)$') {
            $item = $Matches[1]
            # A list sits directly under its heading.
            while ($out.Count -and $out[$out.Count - 1] -eq '' -and $out.Count -ge 2 -and $out[$out.Count - 2] -match '^\[h[23]\]') { $out.RemoveAt($out.Count - 1) }
            if (!$inList) { $out.Add('[list]'); $inList = $true }
            $out.Add('[*]' + (ConvertTo-Inline $item))
            $swallow = $false
            continue
        }
        if ($inList) { $out.Add('[/list]'); $inList = $false }
        if ($line -eq '') {
            if (!$swallow -and $out.Count -and $out[$out.Count - 1] -ne '') { $out.Add('') }
            continue
        }
        $swallow = $false
        if ($line -match '^### (.+)$') { $out.Add("[h3]$(ConvertTo-Inline $Matches[1])[/h3]") }
        elseif ($line -match '^## (.+)$') { $out.Add("[h2]$(ConvertTo-Inline $Matches[1])[/h2]") }
        elseif ($line -match '^#') { throw "${path}: only '## ' and '### ' headings are supported below the title: $line" }
        elseif ($line -match '^-{3,}$') { $out.Add('[hr][/hr]'); $swallow = $true }
        else { $out.Add((ConvertTo-Inline $line)) }
    }
    if ($inList) { $out.Add('[/list]') }
    while ($out.Count -and $out[$out.Count - 1] -eq '') { $out.RemoveAt($out.Count - 1) }
    $out -join "`n"
}

# The line of a description file under which the author's note stands. This script writes everything
# below it from scripts/listing/note/<language>.md, so the file shows the whole text of the page while
# the wording of the note has one place.
$noteMark = "<!-- The author's note below comes from scripts/listing/note/ and is written by scripts/WorkshopListing.ps1. Edit it there. -->"

# The mod's own part of a description file: its lines above the mark, without blank lines at the end.
function Get-OwnLines([string[]]$lines) {
    $end = $lines.Count
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^<!--.*scripts/listing/note/.*-->\s*$') { $end = $i; break } }
    while ($end -gt 0 -and $lines[$end - 1].Trim() -eq '') { $end-- }
    if ($end -eq 0) { return @() }
    @($lines[0..($end - 1)])
}

# Puts the author's note at the end of a description file, under the mark. Says whether the file changed.
function Set-Note([string]$path, [string[]]$note) {
    $lines = @(Get-Content -LiteralPath $path -Encoding utf8)
    $wanted = @(Get-OwnLines $lines) + '' + $noteMark + '' + $note
    if (($lines -join "`n").TrimEnd() -eq ($wanted -join "`n").TrimEnd()) { return $false }
    Set-Content -LiteralPath $path -Value $wanted -Encoding utf8NoBOM
    $true
}

# A description file: "# title", then the mod's description. The author's note under the mark is not
# part of it.
function ConvertTo-Listing([string]$path) {
    $lines = @(Get-OwnLines @(Get-Content -LiteralPath $path -Encoding utf8))
    if ($lines.Count -lt 2 -or $lines[0] -notmatch '^# (.+)$') { throw "$path must start with '# <title>'." }
    [pscustomobject]@{ Title = $Matches[1].Trim(); Description = ConvertTo-BBCode $lines[1..($lines.Count - 1)] $path }
}

# The author's note that ends every description on Steam, with the link to support the mods: one file
# per language in scripts/listing/note/, the same for every mod. The script writes it at the end of each
# desc/<language>.md and of each <language>.bbcode.txt. It is not part of the mod's own description, so it
# stays out of package.xml and of the game's mod list.
$notes = @{}
$noteLines = @{}
foreach ($language in $languages.Keys) {
    $path = Join-Path $PSScriptRoot "listing/note/$language.md"
    if (!(Test-Path -LiteralPath $path)) { continue }
    $text = @(Get-Content -LiteralPath $path -Encoding utf8)
    while ($text.Count -and $text[$text.Count - 1].Trim() -eq '') { $text = @($text[0..($text.Count - 2)]) }
    if (!$text.Count) { continue }
    $noteLines[$language] = $text
    $notes[$language] = ConvertTo-BBCode $text $path
}
if ($notes.Count -and $notes.Count -ne $languages.Count) {
    Write-Warning "scripts/listing/note/ has no note for: $(($languages.Keys | Where-Object { !$notes.ContainsKey($_) }) -join ', '). Those descriptions end without it."
}

$toPaste = [Collections.Generic.List[string]]::new()
$unread = [Collections.Generic.List[string]]::new()
$asked = $false
$blocked = $false
$englishOnSteam = @{}
if ($Compare) { $englishOnSteam = Get-SteamEnglish @($Mod | ForEach-Object { (Get-ModConfig $_).WorkshopItemId } | Where-Object { $_ }) }
foreach ($name in $Mod) {
    $config = Get-ModConfig $name
    $folder = Join-Path $repo "mods/$name/steamworks"
    $target = Join-Path $folder 'desc'
    Write-Output "$name  (Workshop item $($config.WorkshopItemId))"
    foreach ($extra in Get-ChildItem -LiteralPath "$folder/desc" -Filter *.md | Where-Object { !$languages.Contains($_.BaseName) }) {
        Write-Warning "${name}: desc/$($extra.Name) is not a listing language ($($languages.Keys -join ', ')) and is left out."
    }
    $english = $null
    $titles = [Collections.Generic.List[string]]::new()
    $made = [ordered]@{}
    foreach ($language in $languages.Keys) {
        $file = Get-Item -LiteralPath "$folder/desc/$language.md" -ErrorAction SilentlyContinue
        if (!$file) { Write-Warning "${name}: desc/$language.md is missing. A listing has all of: $($languages.Keys -join ', ')."; continue }
        if ($noteLines[$language] -and (Set-Note $file.FullName $noteLines[$language])) {
            Write-Output "  $language.md: the author's note at its end was written again"
        }
        $listing = ConvertTo-Listing $file.FullName
        # What goes on Steam is the description with the author's note under it. package.xml gets the
        # description alone.
        $onSteam = if ($notes[$language]) { $listing.Description + "`n`n" + $notes[$language] } else { $listing.Description }
        $made[$language] = [pscustomobject]@{ Title = $listing.Title; Description = $onSteam }
        $written = Set-Generated (Join-Path $target "$language.bbcode.txt") $onSteam
        $titles.Add(('{0,-10} {1}' -f $language, $listing.Title))
        # Steam limits: 128 characters for a title, 8,000 for a description.
        $flag = if ($onSteam.Length -gt 8000 -or $listing.Title.Length -gt 128) { '  TOO LONG' } else { '' }
        if ($written) { $flag += '  (BBCode written again: paste it on Steam)' }
        Write-Output ('  {0,-10} {1,5} chars  {2}{3}' -f $file.BaseName, $onSteam.Length, $listing.Title, $flag)
        if ($Clip -eq $file.BaseName) { Set-Clipboard -Value $onSteam; Write-Output "             copied to the clipboard" }
        if ($language -eq 'english') { $english = $listing.Title }
        $wanted = "$english $($languages[$language].Mark)".Trim()
        if ($english -and $listing.Title -ne $wanted) {
            Write-Warning "${name}: the title in desc/$language.md is '$($listing.Title)'. It should be '$wanted'."
        }
        if (!$listing.Description.Contains($languages[$language].Settings)) {
            Write-Warning "${name}: desc/$language.md does not name the way to the settings as '$($languages[$language].Settings)<the mod's page>'."
        }
        if ($file.BaseName -eq 'english') {
            $packagePath = Join-Path $repo "mods/$name/package/package.xml"
            $xml = Get-Content -LiteralPath $packagePath -Raw -Encoding utf8
            $pattern = '(?s)(<description>)(.*?)(</description>)'
            $current = [Net.WebUtility]::HtmlDecode([regex]::Match($xml, $pattern).Groups[2].Value)
            if (($current -replace '\s+', ' ').Trim() -ne ($listing.Description -replace '\s+', ' ').Trim()) {
                if ($UpdatePackage) {
                    $escaped = $listing.Description.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;')
                    if ($xml.Contains("`r`n")) { $escaped = $escaped.Replace("`n", "`r`n") }
                    $xml = [regex]::Replace($xml, $pattern, { param($m) $m.Groups[1].Value + $escaped + $m.Groups[3].Value })
                    Set-Content -LiteralPath $packagePath -Value $xml -NoNewline -Encoding utf8NoBOM
                    Write-Output '             package.xml description updated'
                } else {
                    Write-Warning "${name}: the description in package/package.xml differs from desc/english.md. Run with -UpdatePackage."
                }
            }
        }
    }
    if (Set-Generated (Join-Path $target 'titles.txt') ($titles -join "`n")) { Write-Output '  titles.txt written again' }
    if ($Clip -and !(Test-Path -LiteralPath "$folder/desc/$Clip.md")) { throw "mods/$name/steamworks/desc/$Clip.md does not exist." }
    # Steam refuses listing images of 2 MB or more.
    foreach ($image in Get-ChildItem -LiteralPath "$folder/images" -File -ErrorAction SilentlyContinue | Sort-Object Name) {
        Write-Output ('  {0,-24} {1,9:N0} bytes{2}' -f "images/$($image.Name)", $image.Length, $(if ($image.Length -ge 2MB) { '  TOO LARGE' } else { '' }))
    }
    Write-Output "  -> mods/$name/steamworks/desc/  (<language>.bbcode.txt, titles.txt)"

    if ($Compare -and !$config.WorkshopItemId) { Write-Output '  on Steam: the mod has no Workshop item' }
    elseif ($Compare) {
        Write-Output '  on Steam:'
        $steamEnglish = $null
        foreach ($language in $made.Keys) {
            if ($language -eq 'english' -and $englishOnSteam.ContainsKey($config.WorkshopItemId)) {
                $steam = $englishOnSteam[$config.WorkshopItemId]
            } elseif ($blocked) {
                $unread.Add("$name $language")
                continue
            } else {
                if ($asked) { Start-Sleep -Seconds $Delay }
                $asked = $true
                $steam = Get-SteamListing $config.WorkshopItemId $language
            }
            if (!$steam) {
                Write-Output ('    {0,-10} could not be read' -f $language)
                $unread.Add("$name $language")
                continue
            }
            if ($steam.Blocked) {
                $blocked = $true
                Write-Output '    Steam refuses more pages for now (429). The other languages were not read: run this again in a few minutes.'
                $unread.Add("$name $language")
                continue
            }
            if ($steam.Refused) {
                # The same for every language of the item, so the others are not asked for.
                Write-Output "    The page is NOT SHOWN to the public, so the other languages cannot be read. Steam says: $($steam.Refused)"
                Write-Output '    The item is hidden, or Steam is still checking a text that was just changed. Try again later.'
                $unread.Add("$name (page not shown)")
                break
            }
            if ($language -eq 'english') { $steamEnglish = $steam }
            $here = ConvertFrom-BBCode $made[$language].Description
            $onlySteam = @($steam.Lines | Where-Object { $_ -notin $here })
            $onlyHere = @($here | Where-Object { $_ -notin $steam.Lines })
            $sameTitle = $steam.Title -eq $made[$language].Title
            if ($sameTitle -and !$onlySteam -and !$onlyHere) { Write-Output ('    {0,-10} same' -f $language); continue }
            $toPaste.Add("$name $language")
            # A language without a text of its own shows the English one.
            if ($language -ne 'english' -and $steamEnglish -and $steam.Title -eq $steamEnglish.Title -and
                ($steam.Lines -join "`n") -eq ($steamEnglish.Lines -join "`n")) {
                Write-Output ('    {0,-10} NOT SET: Steam shows the English text' -f $language)
                continue
            }
            $parts = @()
            if (!$sameTitle) { $parts += "title '$($steam.Title)' should be '$($made[$language].Title)'" }
            if ($onlySteam -or $onlyHere) { $parts += "description: $($onlySteam.Count) lines only on Steam, $($onlyHere.Count) only here" }
            Write-Output ('    {0,-10} DIFFERS  {1}' -f $language, ($parts -join '; '))
            if ($Detail) {
                foreach ($line in $onlySteam) { Write-Output ('        steam: ' + $line.Substring(0, [Math]::Min(140, $line.Length))) }
                foreach ($line in $onlyHere) { Write-Output ('        here:  ' + $line.Substring(0, [Math]::Min(140, $line.Length))) }
            }
        }
    }
}

if ($Compare) {
    Write-Output ''
    if ($toPaste.Count) {
        Write-Output "To paste on Steam ($($toPaste.Count)):"
        foreach ($group in $toPaste | Group-Object { ($_ -split ' ')[0] }) {
            Write-Output ('  {0,-24} {1}' -f $group.Name, (($group.Group | ForEach-Object { ($_ -split ' ')[1] }) -join ', '))
        }
    } elseif (!$unread.Count) { Write-Output 'Every page on Steam shows what the repository has.' }
    if ($unread.Count) {
        Write-Output 'Not read, run again later with -Mod <Name> -Compare:'
        foreach ($group in $unread | Group-Object { ($_ -split ' ', 2)[0] }) {
            Write-Output ('  {0,-24} {1}' -f $group.Name, (($group.Group | ForEach-Object { ($_ -split ' ', 2)[1] }) -join ', '))
        }
    }
}
