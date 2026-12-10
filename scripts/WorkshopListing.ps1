param(
    # Mod folder names. Default: every mod with steamworks/desc/.
    [string[]]$Mod,
    # With one mod: copy this language's description to the clipboard, ready to paste on the item page.
    [string]$Clip,
    # Write the English description into mods/<Mod>/package/package.xml.
    [switch]$UpdatePackage,
    # Read what Steam has, language by language, and say where the title or the description there differs
    # from the repository. With a Steam Web API key in STEAM_WEB_API_KEY that is one request per language
    # for every mod and an exact comparison. Without the key it reads each item's public page, which takes
    # a few seconds per page and compares the lines a reader sees.
    [switch]$Compare,
    # With -Compare: also list the lines that differ.
    [switch]$Detail,
    # With -Compare and no key: seconds to wait between two pages. Steam refuses a run of quick requests.
    [ValidateRange(0, 60)][int]$Delay = 3,
    # With -Compare: a folder for the result. It gets result.json with the state of every mod and, for each
    # mod that differs, <Mod>.md with the differences and the texts to paste. The Check Workshop listings
    # workflow makes its issues from these files.
    [string]$Report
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
if ($Report -and !$Compare) { throw '-Report goes with -Compare.' }

# The languages of a listing. Every mod has these five files and no other. Mark ends the title of that
# language on Steam, and Settings is the way to the mod's page in the settings window, which every
# description names in the same words. Guide is the way to the guide window, which every description of a
# mod with package/Guide names in the same words. When either way changes, change it here: the script
# then names every description that still has the old one. See "Descriptions" in
# scripts/docs/workshop-listing.md. Number is Steam's number of the language, which its Web API takes.
$languages = [ordered]@{
    english  = @{ Number = 0;  Mark = '';             Settings = 'Esc menu → Ham → the first entry → '; Guide = 'Esc menu → Ham → Ham Guide' }
    koreana  = @{ Number = 4;  Mark = '(한글지원)';    Settings = "Esc 메뉴의 Ham → 맨 위 'Ham 설정' → "; Guide = "Esc 메뉴의 Ham → 'Ham 가이드'" }
    japanese = @{ Number = 10; Mark = '(JP Support)'; Settings = 'Escメニューの Ham → いちばん上の項目 → '; Guide = 'Escメニューの Ham → Ham ガイド' }
    schinese = @{ Number = 6;  Mark = '(CN Support)'; Settings = 'Esc 菜单的 Ham → 第一项 → '; Guide = 'Esc 菜单的 Ham → Ham 指南' }
    tchinese = @{ Number = 7;  Mark = '(CN Support)'; Settings = 'Esc 選單的 Ham → 第一項 → '; Guide = 'Esc 選單的 Ham → Ham 指南' }
}
# The name of each language in the issue of the listing check, as Steam's language list shows it in Korean.
# The user reads the issue in Korean, so its body is Korean; its title stays English.
$languages.english.Name = '영어'
$languages.koreana.Name = '한국어'
$languages.japanese.Name = '일본어'
$languages.schinese.Name = '중국어 간체'
$languages.tchinese.Name = '중국어 번체'
# Steam's languages by number, to name a text that Steam holds in a language the repository does not keep.
# A run of the Web API on 2026-12-07 confirmed the five above and german; the others follow Steam's list.
$steamLanguages = @('english', 'german', 'french', 'italian', 'koreana', 'spanish', 'schinese', 'tchinese', 'russian', 'thai',
    'japanese', 'portuguese', 'polish', 'danish', 'dutch', 'finnish', 'norwegian', 'swedish', 'hungarian', 'czech',
    'romanian', 'turkish', 'brazilian', 'bulgarian', 'greek', 'arabic', 'ukrainian', 'latam', 'vietnamese')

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
                # Steam writes the host of a link after it, as "[ko-fi.com]". That is not part of the text.
                $text = $body -replace '<span class="bb_link_host">.*?</span>', '' -replace '<br\s*/?>', "`n" -replace '<li>', "`n" `
                    -replace '</(div|ul|li|h\d)>', "`n" -replace '<[^>]+>', ''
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
# pages Steam allows. Without a key the other languages are only on the pages.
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
                Text = Get-Even ([string]$item.description); Own = $true; Check = 0
                Blocked = $false; Refused = $null
            }
        }
    } catch { Write-Warning "Steam's Web API did not answer, so the English texts are read from the pages: $($_.Exception.Message)" }
    $found
}

# A text without the differences that do not show: line endings, spaces at the end of a line and blank
# lines around the whole.
function Get-Even([string]$text) {
    ((($text -replace "`r", '') -split "`n" | ForEach-Object { $_.TrimEnd() }) -join "`n").Trim()
}

# The title and the description of several items in one language, from the part of Steam's Web API that
# needs a key (STEAM_WEB_API_KEY). One request covers every mod, the description comes back as the BBCode
# that was pasted, and an item whose page is not shown answers too. Steam returns the English text for a
# language that has none and names the language of the text it sent: Own says whether that is the
# language asked for. Check is the result of Steam's automatic check of the item's text.
# Returns $null when Steam did not answer, with the status code in $script:apiStatus. Never write the
# request URL anywhere: it holds the key.
function Get-SteamTexts([string[]]$ids, [int]$number, [switch]$Once) {
    $found = @{}
    $retry = if ($Once) { @{} } else { @{ MaximumRetryCount = 2; RetryIntervalSec = 10 } }
    for ($from = 0; $from -lt $ids.Count; $from += 50) {
        $part = @($ids[$from..([Math]::Min($from + 49, $ids.Count - 1))])
        $query = @("key=$([uri]::EscapeDataString($env:STEAM_WEB_API_KEY))", "language=$number")
        for ($i = 0; $i -lt $part.Count; $i++) { $query += "publishedfileids%5B$i%5D=$($part[$i])" }
        try {
            $answer = Invoke-RestMethod @retry -TimeoutSec 60 -UserAgent 'workshop-listing-check' `
                -Uri ('https://api.steampowered.com/IPublishedFileService/GetDetails/v1/?' + ($query -join '&'))
        } catch {
            $script:apiStatus = [int]$_.Exception.Response.StatusCode
            return $null
        }
        foreach ($item in $answer.response.publishedfiledetails) {
            if ($item.result -ne 1) { continue }
            $found[[string]$item.publishedfileid] = [pscustomobject]@{
                Title = ([string]$item.title).Trim(); Text = Get-Even ([string]$item.file_description)
                Own = ([int]$item.language -eq $number); Check = [int]$item.ban_text_check_result
                Blocked = $false; Refused = $null
            }
        }
    }
    $found
}

# A text as a fenced block for an issue, where it gets a button that copies it. The fence is longer than
# any run of backticks in the text.
function ConvertTo-Fence([string]$text, [string]$kind = '') {
    $longest = ([regex]::Matches($text, '`+') | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum
    $fence = '`' * [Math]::Max(3, [int]$longest + 1)
    "$fence$kind`n$text`n$fence"
}

# The lines of two texts in their order, each with a mark in front: two spaces for a line in both, "- "
# for one only in the first and "+ " for one only in the second (longest common subsequence). A
# description is a hundred lines at most.
function Get-LineDiff([string[]]$old, [string[]]$new) {
    $n = $old.Count
    $m = $new.Count
    $common = [int[, ]]::new($n + 1, $m + 1)
    for ($i = $n - 1; $i -ge 0; $i--) {
        for ($j = $m - 1; $j -ge 0; $j--) {
            $common[$i, $j] = if ($old[$i] -ceq $new[$j]) { $common[($i + 1), ($j + 1)] + 1 }
            else { [Math]::Max($common[($i + 1), $j], $common[$i, ($j + 1)]) }
        }
    }
    $i = 0
    $j = 0
    while ($i -lt $n -or $j -lt $m) {
        if ($i -lt $n -and $j -lt $m -and $old[$i] -ceq $new[$j]) { "  $($old[$i])"; $i++; $j++ }
        elseif ($i -lt $n -and ($j -eq $m -or $common[($i + 1), $j] -ge $common[$i, ($j + 1)])) { "- $($old[$i])"; $i++ }
        else { "+ $($new[$j])"; $j++ }
    }
}

# A diff for an issue: the lines that differ at their place in the text, with the line before and after
# each run of them and "@@" between two runs. Text holds at most $limit lines and More says how many
# were left out.
function ConvertTo-DiffBlock([string[]]$old, [string[]]$new, [int]$limit = 40) {
    $marked = @(Get-LineDiff $old $new)
    $keep = [bool[]]::new($marked.Count)
    for ($i = 0; $i -lt $marked.Count; $i++) {
        if ($marked[$i].StartsWith('  ')) { continue }
        foreach ($near in ($i - 1), $i, ($i + 1)) { if ($near -ge 0 -and $near -lt $marked.Count) { $keep[$near] = $true } }
    }
    $lines = [Collections.Generic.List[string]]::new()
    $last = -1
    for ($i = 0; $i -lt $marked.Count; $i++) {
        if (!$keep[$i]) { continue }
        if ($last -ge 0 -and $i -gt $last + 1) { $lines.Add('@@') }
        $lines.Add($marked[$i])
        $last = $i
    }
    [pscustomobject]@{
        Text = (@($lines | Select-Object -First $limit) -join "`n"); More = [Math]::Max(0, $lines.Count - $limit); Any = $lines.Count -gt 0
        # Counted here and not as lines that the other text lacks: a line such as a rule stands in a text more than once.
        Minus = @($marked | Where-Object { $_.StartsWith('- ') }).Count; Plus = @($marked | Where-Object { $_.StartsWith('+ ') }).Count
    }
}

# The body of the issue for one mod. The user asked for these parts, and for all of them to be open and
# easy to tell apart: per language that differs the lines that differ, what is on the Workshop now and
# what to paste there, and at the end the Korean text of the commit, to read. A red mark stands for what
# is on the Workshop, a green one for what to paste. $korean holds the lines of desc/koreana.md and
# $commit the commit the texts are from. GitHub takes 65,536 characters: $level 1 leaves out what is on
# the Workshop now, 2 the Korean text too.
function ConvertTo-ReportBody($config, [string]$name, $rows, [string[]]$foreign, [int]$check, [string[]]$korean, [string]$commit, [int]$level = 0) {
    $differing = @($rows | Where-Object { $_.State -in 'differs', 'notset' })
    $out = [Collections.Generic.List[string]]::new()
    $out.Add('> [!IMPORTANT]')
    $out.Add("> **$($config.Name)**: 워크숍의 $($rows.Count)개 언어 중 $($differing.Count)개가 저장소와 달라요" + $(if ($commit) { ' (커밋 `' + $commit + '` 기준)' }) + '.')
    $out.Add("> [아이템 페이지](https://steamcommunity.com/sharedfiles/filedetails/?id=$($config.WorkshopItemId))에서 **제목 및 설명 편집**을 누르고, 언어를 고른 다음 🟢 블록을 붙여넣어 주세요.")
    $out.Add('')
    $out.Add('| | 언어 | 제목 | 설명 |')
    $out.Add('|:-:|---|---|---|')
    foreach ($row in $rows) {
        # No links to the sections below: GitHub gives the headings of an issue no anchors, and its page
        # scrolls back to the top after the browser follows a link to an anchor written here.
        $heading = "$($languages[$row.Language].Name) ($($row.Language))"
        $out.Add($(switch ($row.State) {
            'same' { "| ✅ | $heading | 같음 | 같음 |" }
            'notset' { "| ❌ | **$heading** | 없음 | 없음 |" }
            default { "| ❌ | **$heading** | $(if ($row.SameTitle) { '같음' } else { '**다름**' }) | $(if ($row.SameText) { '같음' } else { '**다름**' }) |" }
        }))
    }
    if ($check -ge 50) {
        $out.Add('')
        $out.Add('> [!WARNING]')
        $out.Add("> Steam의 자동 문구 검사 결과가 $($check)예요. 공개로 보이는 아이템은 5예요. Steam이 확인할 때까지 페이지가 공개로 보이지 않을 수 있어요.")
    }
    if ($foreign) {
        $out.Add('')
        $out.Add('> [!NOTE]')
        $out.Add("> 워크숍에는 다음 언어의 문구도 따로 남아 있어요: $($foreign -join ', '). 저장소에서 관리하지 않는 언어라 비교하지 않아요.")
    }
    foreach ($row in $differing) {
        while ($out.Count -and $out[$out.Count - 1] -eq '') { $out.RemoveAt($out.Count - 1) }
        $out.Add('')
        $out.Add('---')
        $out.Add('')
        $out.Add("## $($languages[$row.Language].Name) ($($row.Language))")
        $out.Add('')
        $set = $row.State -ne 'notset'
        if (!$set) {
            $out.Add('> [!NOTE]')
            $out.Add('> 워크숍에 이 언어의 문구가 없어서 영어 문구가 보여요.')
            $out.Add('')
        }
        if (!$row.SameTitle) {
            $out.Add('### 제목')
            $out.Add('')
            if ($set) {
                $out.Add('🔴 **지금 워크숍** (-) 과 바꿔야 할 제목 (+)')
                $out.Add('')
                $out.Add((ConvertTo-Fence "- $($row.SteamTitle)`n+ $($row.Title)" 'diff'))
                $out.Add('')
            }
            $out.Add('🟢 **붙여넣을 제목**')
            $out.Add('')
            $out.Add((ConvertTo-Fence $row.Title))
            $out.Add('')
        }
        if (!$row.SameText) {
            $out.Add('### 설명')
            $out.Add('')
            if ($set) {
                $diff = ConvertTo-DiffBlock $row.There $row.Here
                if ($diff.Any) {
                    $out.Add("🟡 **차이**: 워크숍에만 있는 줄 $($diff.Minus)개 (-), 붙여넣을 문구에만 있는 줄 $($diff.Plus)개 (+)")
                    $out.Add('')
                    $out.Add((ConvertTo-Fence $diff.Text 'diff'))
                    if ($diff.More) { $out.Add(''); $out.Add("외 $($diff.More)줄.") }
                } else {
                    $out.Add('🟡 **차이**: 줄은 같고, 사이의 빈 줄만 달라요.')
                }
                $out.Add('')
                if ($level -ge 1) {
                    $out.Add('🔴 **지금 워크숍에 올라가 있는 것**은 이슈가 너무 길어져서 뺐어요.')
                } else {
                    # A page shows the text without its tags; the Web API returns the BBCode itself.
                    $out.Add("🔴 **지금 워크숍에 올라가 있는 것**$(if ($row.FromPage) { ' (페이지에 보이는 글 기준, 태그 없음)' })")
                    $out.Add('')
                    $out.Add((ConvertTo-Fence $row.SteamText))
                }
                $out.Add('')
            }
            $out.Add('🟢 **붙여넣을 설명** (`' + "mods/$name/steamworks/desc/$($row.Language).bbcode.txt" + '`)')
            $out.Add('')
            $out.Add((ConvertTo-Fence $row.Text))
        }
    }
    if ($korean -and $level -lt 2) {
        while ($out.Count -and $out[$out.Count - 1] -eq '') { $out.RemoveAt($out.Count - 1) }
        $out.Add('')
        $out.Add('---')
        $out.Add('')
        $out.Add('## 한국어 원문')
        $out.Add('')
        # The description as Markdown, which the issue shows as a page: headings two levels down, under the
        # heading above, a rule that cannot turn the line before it into a heading, and no comment line.
        foreach ($line in $korean) {
            if ($line -match '^<!--.*-->\s*$') { continue }
            $out.Add($(if ($line -match '^(#{1,3}) (.+)$') { "##$($Matches[1]) $($Matches[2])" } elseif ($line -match '^-{3,}\s*$') { '***' } else { $line }))
        }
    }
    while ($out.Count -and $out[$out.Count - 1] -eq '') { $out.RemoveAt($out.Count - 1) }
    $out.Add('')
    $out.Add('---')
    $out.Add('')
    $out.Add('<sub>Check Workshop listings 워크플로가 이 이슈를 최신으로 유지하고, 워크숍이 저장소와 같아지면 닫아요.</sub>')
    $out -join "`n"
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
$results = [Collections.Generic.List[object]]::new()
$asked = $false
$blocked = $false
$englishOnSteam = @{}
$steamTexts = @{}
$foreignTexts = @{}
# With a key every language comes from the Web API: one request per language for all mods. Without it
# English comes from the part of the API that needs no key and the other languages from the pages.
$useKey = $Compare -and $env:STEAM_WEB_API_KEY
if ($Compare) {
    $ids = @($Mod | ForEach-Object { (Get-ModConfig $_).WorkshopItemId } | Where-Object { $_ })
    if ($useKey -and $ids) {
        foreach ($language in $languages.Keys) {
            $steamTexts[$language] = Get-SteamTexts $ids $languages[$language].Number
            if ($null -eq $steamTexts[$language]) {
                # Steam answers a key it does not accept with 401 or 403, and the next request would get the same.
                if ($script:apiStatus -in 401, 403) { throw "Steam's Web API refused the key in STEAM_WEB_API_KEY (status $script:apiStatus)." }
                Write-Warning "Steam's Web API did not answer for $language (status $script:apiStatus), so that language is not compared."
            }
        }
        if (!($steamTexts.Values | Where-Object { $null -ne $_ })) { throw "Steam's Web API answered no request (status $script:apiStatus)." }
        # Steam's other languages, to name a text that the repository does not keep. This is a note and
        # not a check, so each gets one try in parallel. Never write the request URL (it holds the key).
        $kept = @($languages.Values | ForEach-Object { $_.Number })
        $otherNumbers = @(0..($steamLanguages.Count - 1) | Where-Object { $_ -notin $kept })
        $apiKey = $env:STEAM_WEB_API_KEY
        $foundForeign = @($otherNumbers | ForEach-Object -Parallel {
            $number = $_
            $idsLocal = $using:ids
            $keyLocal = $using:apiKey
            $owned = [Collections.Generic.List[string]]::new()
            for ($from = 0; $from -lt $idsLocal.Count; $from += 50) {
                $part = @($idsLocal[$from..([Math]::Min($from + 49, $idsLocal.Count - 1))])
                $query = @("key=$([uri]::EscapeDataString($keyLocal))", "language=$number")
                for ($i = 0; $i -lt $part.Count; $i++) { $query += "publishedfileids%5B$i%5D=$($part[$i])" }
                try {
                    $answer = Invoke-RestMethod -TimeoutSec 60 -UserAgent 'workshop-listing-check' `
                        -Uri ('https://api.steampowered.com/IPublishedFileService/GetDetails/v1/?' + ($query -join '&'))
                } catch { continue }
                foreach ($item in $answer.response.publishedfiledetails) {
                    if ($item.result -eq 1 -and [int]$item.language -eq $number) {
                        $owned.Add([string]$item.publishedfileid)
                    }
                }
            }
            if ($owned.Count) { [pscustomobject]@{ Number = $number; Ids = @($owned) } }
        } -ThrottleLimit 6 | Sort-Object Number)
        foreach ($entry in $foundForeign) {
            foreach ($id in $entry.Ids) {
                if (!$foreignTexts.ContainsKey($id)) { $foreignTexts[$id] = [Collections.Generic.List[string]]::new() }
                $foreignTexts[$id].Add($steamLanguages[$entry.Number])
            }
        }
    } elseif (!$useKey) {
        $englishOnSteam = Get-SteamEnglish $ids
    }
    if ($Report) { New-Item -ItemType Directory -Force -Path $Report | Out-Null }
}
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
        if ((Test-Path -LiteralPath (Join-Path $repo "mods/$name/package/Guide/topics.txt")) -and !$listing.Description.Contains($languages[$language].Guide)) {
            Write-Warning "${name}: the mod has a guide, and desc/$language.md does not name the way to it as '$($languages[$language].Guide)'."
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
        $id = $config.WorkshopItemId
        $rows = [Collections.Generic.List[object]]::new()
        $steamEnglish = $null
        $check = 0
        foreach ($language in $made.Keys) {
            if ($useKey) {
                $steam = if ($steamTexts[$language]) { $steamTexts[$language][$id] } else { $null }
            } elseif ($language -eq 'english' -and $englishOnSteam.ContainsKey($id)) {
                $steam = $englishOnSteam[$id]
            } elseif ($blocked) {
                $unread.Add("$name $language")
                continue
            } else {
                if ($asked) { Start-Sleep -Seconds $Delay }
                $asked = $true
                $steam = Get-SteamListing $id $language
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
            $wanted = $made[$language]
            $row = [pscustomobject]@{
                Language = $language; State = 'differs'; SteamTitle = $steam.Title; Title = $wanted.Title; Text = $wanted.Description
                SameTitle = $steam.Title -ceq $wanted.Title; SameText = $false; OnlySteam = @(); OnlyHere = @()
                # What is on the Workshop now, for the report: the BBCode, or the lines of the page.
                SteamText = $(if ($null -ne $steam.Text) { $steam.Text } else { $steam.Lines -join "`n" }); FromPage = $null -eq $steam.Text
                There = @(); Here = @()
            }
            $rows.Add($row)
            if ($null -ne $steam.Text) {
                # The Web API returned the BBCode itself, so the texts are compared as they are and the
                # lines that differ are BBCode lines.
                $here = ConvertTo-Lines $wanted.Description
                $there = ConvertTo-Lines $steam.Text
                $row.SameText = $steam.Text -ceq (Get-Even $wanted.Description)
                # A language without a text of its own gets the English one.
                $notSet = !$steam.Own
                if ($steam.Check) { $check = $steam.Check }
            } else {
                # A page shows the text without its tags.
                $here = ConvertFrom-BBCode $wanted.Description
                $there = $steam.Lines
                $notSet = $language -ne 'english' -and $steamEnglish -and $steam.Title -ceq $steamEnglish.Title -and
                    ($steam.Lines -join "`n") -ceq ($steamEnglish.Lines -join "`n")
            }
            $row.There = @($there)
            $row.Here = @($here)
            $row.OnlySteam = @($there | Where-Object { $_ -cnotin $here })
            $row.OnlyHere = @($here | Where-Object { $_ -cnotin $there })
            if ($null -eq $steam.Text) { $row.SameText = !$row.OnlySteam -and !$row.OnlyHere }
            if ($row.SameTitle -and $row.SameText) {
                $row.State = 'same'
                Write-Output ('    {0,-10} same' -f $language)
                continue
            }
            $toPaste.Add("$name $language")
            if ($notSet) {
                $row.State = 'notset'
                $row.SameTitle = $false
                $row.SameText = $false
                Write-Output ('    {0,-10} NOT SET: Steam shows the English text' -f $language)
                continue
            }
            $parts = @()
            if (!$row.SameTitle) { $parts += "title '$($steam.Title)' should be '$($wanted.Title)'" }
            if (!$row.SameText) {
                $parts += if ($row.OnlySteam -or $row.OnlyHere) { "description: $($row.OnlySteam.Count) lines only on Steam, $($row.OnlyHere.Count) only here" }
                else { 'description: the same lines in another order or with other blank lines' }
            }
            Write-Output ('    {0,-10} DIFFERS  {1}' -f $language, ($parts -join '; '))
            if ($Detail) {
                foreach ($line in $row.OnlySteam) { Write-Output ('        steam: ' + $line.Substring(0, [Math]::Min(140, $line.Length))) }
                foreach ($line in $row.OnlyHere) { Write-Output ('        here:  ' + $line.Substring(0, [Math]::Min(140, $line.Length))) }
            }
        }
        $foreign = @(if ($foreignTexts.ContainsKey($id)) { $foreignTexts[$id] })
        if ($foreign) { Write-Output "    Steam also holds a text of its own in: $($foreign -join ', '). The repository does not keep these languages, so they are not compared." }
        # 5 is what the items with a page that is shown have. A run on 2026-12-07 found 75 on the one item
        # whose page Steam did not show.
        if ($check -ge 50) { Write-Output "    Steam's automatic check of the item's text gave the result $check (shown pages have 5). The page may be hidden from the public." }

        # A mod with a language that was not read keeps the state it had: its issue is left alone.
        $state = if ($rows.Count -lt $made.Count) { 'unread' } elseif ($rows | Where-Object State -ne 'same') { 'differs' } else { 'same' }
        $results.Add([ordered]@{
            mod = $name; name = $config.Name; item = $id; state = $state
            languages = @($rows | Where-Object State -ne 'same' | ForEach-Object Language); foreign = $foreign; check = $check
        })
        if ($Report) {
            $bodyPath = Join-Path $Report "$name.md"
            if ($state -eq 'differs') {
                $korean = @(Get-Content -LiteralPath "$folder/desc/koreana.md" -Encoding utf8 -ErrorAction SilentlyContinue)
                # The commit that last changed these texts, so the issue stays the same until they change.
                # It needs the history: a checkout of one commit names that commit for every path.
                $commit = ''
                try { $commit = [string](git -C $repo log -1 --format=%h -- "mods/$name/steamworks/desc" 'scripts/listing/note' 2>$null) } catch { }
                foreach ($level in 0..2) {
                    $body = ConvertTo-ReportBody $config $name $rows $foreign $check $korean $commit $level
                    if ($body.Length -le 60000) { break }
                }
                Set-Content -LiteralPath $bodyPath -Value $body -Encoding utf8NoBOM
            } elseif (Test-Path -LiteralPath $bodyPath) { Remove-Item -LiteralPath $bodyPath }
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
    if ($Report) {
        # -InputObject keeps a single mod as a one-element JSON array.
        $json = [ordered]@{ source = $(if ($useKey) { 'api' } else { 'pages' }); mods = $results.ToArray() }
        Set-Content -LiteralPath (Join-Path $Report 'result.json') -Value (ConvertTo-Json -InputObject $json -Depth 5) -Encoding utf8NoBOM
        Write-Output "Report: $Report"
    }
}
