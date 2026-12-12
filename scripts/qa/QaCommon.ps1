# Shared setup for the QA scripts: an isolated copy of the player that loads the build under test.
# Everything is created under %LOCALAPPDATA%/ElinDevTools/<prefix>-*; the real save is only read.
. "$PSScriptRoot/../Common.ps1"

function Resolve-SaveSlot([string]$SourceSlot) {
    if (!$SourceSlot) {
        $root = Join-Path $env:USERPROFILE 'AppData/LocalLow/Lafrontier/Elin/Save'
        # Default: the most recently written ordinary slot. Experiment clones and _Temp are skipped.
        $slot = Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -ne '_Temp' -and $_.Name -notlike 'elinlab_*' -and (Test-Path (Join-Path $_.FullName 'game.txt')) } |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (!$slot) { throw "No save found under $root. Specify -SourceSlot <save folder>." }
        $SourceSlot = $slot.FullName
    }
    $source = (Resolve-Path -LiteralPath $SourceSlot).Path
    if (!(Test-Path -LiteralPath "$source/game.txt") -or !(Test-Path -LiteralPath "$source/index.txt")) { throw 'An uncompressed local save folder is required.' }
    return $source
}

# Runs one isolated player at a time. Several checkouts or agents can start QA on the same machine;
# later runs wait here. The lock is held until the calling script's process exits.
function Enter-QaLock {
    if ($script:QaLock) { return }
    $mutex = [Threading.Mutex]::new($false, 'ElinDevToolsQaPlayer')
    try {
        if (!$mutex.WaitOne(0)) {
            Write-Host 'Waiting for another QA run to finish...'
            if (!$mutex.WaitOne([TimeSpan]::FromMinutes(45))) { throw 'Another QA run has held the isolated player for 45 minutes.' }
        }
    } catch [Threading.AbandonedMutexException] { }
    $script:QaLock = $mutex
}

# Lets other QA runs start while a hand-test player stays open (scripts/qa/Play.ps1).
function Exit-QaLock {
    if (!$script:QaLock) { return }
    try { $script:QaLock.ReleaseMutex() } catch { }
    $script:QaLock = $null
}

# Switches off every Workshop mod in the isolated player except the package ids in $Keep.
# The copy reads its own loadorder.txt (path,0|1,id per line). The installed game's file is only read by the game itself.
function Set-QaModFilter([string]$Game, [string]$Player, [string[]]$Keep = @()) {
    $workshop = Join-Path $Game '../../workshop/content/2135150'
    $lines = @()
    if (Test-Path -LiteralPath $workshop) {
        foreach ($dir in Get-ChildItem -LiteralPath (Resolve-Path -LiteralPath $workshop).Path -Directory) {
            $id = ''
            $meta = Join-Path $dir.FullName 'package.xml'
            if (Test-Path -LiteralPath $meta) { try { $id = ([string]([xml](Get-Content -Raw -LiteralPath $meta)).Meta.id).Trim() } catch { } }
            $on = if ($id -and $id -in $Keep) { 1 } else { 0 }
            $lines += "$($dir.FullName),$on,$id"
        }
    }
    Set-Content -LiteralPath "$Player/loadorder.txt" -Value $lines -Encoding utf8
}

# Builds the disposable player folder and returns its paths.
# -OnlyRepoMods leaves out local packages that are neither built into the game nor under test.
# The player is silent unless $Sound is set: the user asked for test runs without sound, which would
# otherwise play over whatever they are doing, also from the off-screen window of a step script.
function New-QaPlayer([string]$Game, [string]$Source, [string]$Dll, [string]$Prefix, [string[]]$ExtraMods = @(), [bool]$OnlyRepoMods = $false, [bool]$Sound = $false) {
    Enter-QaLock
    $repo = Get-RepoRoot
    if (!$Dll) {
        $Dll = Join-Path $repo 'scripts/out/ElinDevTools.dll'
        if (!(Test-Path -LiteralPath $Dll)) { $Dll = Join-Path $Game 'Package/ElinDevTools/ElinDevTools.dll' }
    }
    if (!(Test-Path -LiteralPath $Dll)) { throw "DLL to check was not found: $Dll" }
    $q = Join-Path $env:LOCALAPPDATA ("ElinDevTools/$Prefix-" + (Get-Date -Format 'MMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 6))
    $player = Join-Path $q 'Player'
    New-Item -ItemType Directory -Force "$q/Save", "$player/ElinLabPlayer_Data", "$player/BepInEx", "$player/Package/ElinDevTools" | Out-Null
    Set-Content "$q/qa.marker" 'Isolated test'
    Copy-Item -LiteralPath $Source -Destination "$q/Save/fixture" -Recurse
    foreach ($file in 'config.txt', 'elin.ini', 'version.txt') {
        $p = Join-Path (Split-Path $Source) $file
        if (Test-Path -LiteralPath $p) { Copy-Item -LiteralPath $p -Destination "$q/Save" }
    }
    # Mute the copy of the settings. The installed game's settings are only read.
    $settings = "$q/Save/config.txt"
    if (!$Sound -and (Test-Path -LiteralPath $settings)) {
        $text = [IO.File]::ReadAllText($settings) -replace '"(volume(?:Master|BGM|SFX|AMB))":\s*[-+\d.eE]+', '"$1": 0.0'
        [IO.File]::WriteAllText($settings, $text)
    }
    Copy-Item -LiteralPath "$Game/Elin.exe" -Destination "$player/ElinLabPlayer.exe"
    foreach ($n in 'version.json', 'doorstop_config.ini', 'winhttp.dll', 'UnityPlayer.dll') { Copy-Item -LiteralPath "$Game/$n" -Destination $player }
    foreach ($n in 'User', 'Custom', 'MonoBleedingEdge', 'BepInEx/core', 'BepInEx/patchers') {
        New-Item -ItemType Junction -Path "$player/$n" -Target "$Game/$n" | Out-Null
    }
    # Packages are linked one by one so the build under test can replace the installed one.
    # Other mods of this repository under test: their freshly built DLL, package.xml and package folders are copied in.
    $extras = @($ExtraMods | Where-Object { $_ } | ForEach-Object { Get-ModConfig $_ })
    $replaced = @('ElinDevTools') + @($extras | ForEach-Object PackageFolder)
    $builtin = '_Elona', '_Lang_Chinese', '_ModdingKit', 'Mod_Slot'
    Get-ChildItem -LiteralPath "$Game/Package" -Directory | Where-Object { $_.Name -notin $replaced -and (!$OnlyRepoMods -or $_.Name -in $builtin) } | ForEach-Object {
        New-Item -ItemType Junction -Path "$player/Package/$($_.Name)" -Target $_.FullName | Out-Null
    }
    foreach ($extra in $extras) {
        $built = Join-Path $repo "scripts/out/$($extra.Assembly).dll"
        if (!(Test-Path -LiteralPath $built)) { throw "Build $($extra.Mod) first: $built was not found." }
        $target = "$player/Package/$($extra.PackageFolder)"
        New-Item -ItemType Directory -Force $target | Out-Null
        Copy-Item -LiteralPath $built -Destination $target
        Copy-Item -LiteralPath (Join-Path $extra.Root 'package/package.xml') -Destination $target
        # Its Workshop thumbnail, which the guide window shows on the mod's card, and the folders it
        # ships, such as its guide pages, go with it.
        $preview = Join-Path $extra.Root 'package/preview.jpg'
        if (Test-Path -LiteralPath $preview) { Copy-Item -LiteralPath $preview -Destination $target }
        Copy-PackageFolders $extra $target
    }
    Get-ChildItem -LiteralPath "$Game/Package" -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination "$player/Package" }
    Copy-Item -LiteralPath $Dll -Destination "$player/Package/ElinDevTools/ElinDevTools.dll"
    Copy-Item -LiteralPath (Join-Path (Get-ModRoot) 'package/package.xml') -Destination "$player/Package/ElinDevTools"
    # Elin Kit's thumbnail and guide pages, as for the other mods above.
    $kit = Get-ModConfig 'HamElinKit'
    $kitPreview = Join-Path $kit.Root 'package/preview.jpg'
    if (Test-Path -LiteralPath $kitPreview) { Copy-Item -LiteralPath $kitPreview -Destination "$player/Package/ElinDevTools" }
    Copy-PackageFolders $kit "$player/Package/ElinDevTools"
    $reserved = Join-Path $Game 'Package/ElinDevTools/reserved-keys.txt'
    if (Test-Path -LiteralPath $reserved) { Copy-Item -LiteralPath $reserved -Destination "$player/Package/ElinDevTools" }
    Copy-Item -LiteralPath "$Game/BepInEx/config", "$Game/BepInEx/plugins" -Destination "$player/BepInEx" -Recurse
    Get-ChildItem "$Game/Elin_Data" | Where-Object Name -notin 'boot.config', 'app.info' | ForEach-Object {
        $target = "$player/ElinLabPlayer_Data/$($_.Name)"
        if ($_.PSIsContainer) { New-Item -ItemType Junction -Path $target -Target $_.FullName | Out-Null }
        else { New-Item -ItemType HardLink -Path $target -Target $_.FullName | Out-Null }
    }
    Get-Content "$Game/Elin_Data/boot.config" | Where-Object { $_ -notmatch 'single-instance' } | Set-Content -Encoding ascii "$player/ElinLabPlayer_Data/boot.config"
    Copy-Item -LiteralPath "$Game/Elin_Data/app.info" -Destination "$player/ElinLabPlayer_Data/app.info"
    & "$PSScriptRoot/../SyncScenarios.ps1" -DataDir "$q/ElinDevTools" | Out-Null
    [pscustomobject]@{ Root = $q; Player = $player; Dll = $Dll }
}

# Compiles one QA plugin from its own source and QaGuard.cs, the code every plugin shares to keep a
# run off the real saves. Each plugin DLL gets its own copy of that class.
function Add-QaFixture([string]$Game, [string]$Player, [string]$Source, [string]$Name) {
    $csc = Get-Csc
    $refs = Get-GameReferences $Game
    & dotnet $csc -nologo -target:library -nostdlib+ -langversion:latest "-out:$Player/BepInEx/plugins/$Name.dll" @($refs | ForEach-Object { "-r:$($_.FullName)" }) $Source "$PSScriptRoot/QaGuard.cs"
    if ($LASTEXITCODE) { throw 'Could not build the QA plugin.' }
}

# Detach every link into the game install before the disposable folder is left on disk or deleted.
# Never delete a QA folder recursively while junctions are still attached.
function Remove-QaLinks([string]$Player) {
    $mounts = @(Get-ChildItem -LiteralPath $Player -Directory) + @(Get-ChildItem -LiteralPath "$Player/BepInEx" -Directory) +
        @(Get-ChildItem -LiteralPath "$Player/ElinLabPlayer_Data" -Directory) + @(Get-ChildItem -LiteralPath "$Player/Package" -Directory)
    foreach ($mount in $mounts) {
        if ($mount.LinkType -eq 'Junction') { [IO.Directory]::Delete($mount.FullName, $false) }
    }
}

# Removes the heavy parts (player copy, save copy) of a finished run and keeps logs and screenshots.
function Clear-QaRun([string]$Root) {
    $left = @(Get-ChildItem -LiteralPath $Root -Recurse -Force -Attributes ReparsePoint -ErrorAction SilentlyContinue)
    if ($left.Count -gt 0) { Write-Warning "Links remain, skipping cleanup of $Root"; return }
    foreach ($name in 'Player', 'Save') {
        $path = Join-Path $Root $name
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }
}

if (!('ElinLabQa.Win' -as [type])) {
    Add-Type -Namespace ElinLabQa -Name Win -MemberDefinition @'
public delegate bool EnumProc(System.IntPtr hwnd, System.IntPtr lParam);
[DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc callback, System.IntPtr lParam);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr hwnd, out uint pid);
[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(System.IntPtr hwnd, System.Text.StringBuilder name, int max);
[DllImport("user32.dll")] public static extern bool SetWindowPos(System.IntPtr hwnd, System.IntPtr after, int x, int y, int cx, int cy, uint flags);
[DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr hwnd, int command);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr hwnd);
public static System.IntPtr Find(uint pid) {
    System.IntPtr found = System.IntPtr.Zero;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p != pid) return true;
        var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64);
        if (sb.ToString() == "UnityWndClass") { found = h; return false; } return true; }, System.IntPtr.Zero);
    return found;
}
'@
}

# A hidden Unity window neither renders nor runs OnGUI. Park it off-screen and show it without
# activating, so it draws normally and never takes focus. The player applies the hidden start
# state once more when it finishes booting, so keep re-showing it until the process exits.
function Wait-QaPlayer($Process, [int]$TimeoutSeconds, [int]$WindowX = -6000, [int]$WindowY = -6000, [switch]$Render) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while (!$Process.HasExited -and (Get-Date) -lt $deadline) {
        if ($Render) {
            $hwnd = [ElinLabQa.Win]::Find([uint32]$Process.Id)
            if ($hwnd -ne [IntPtr]::Zero -and ![ElinLabQa.Win]::IsWindowVisible($hwnd)) {
                [void][ElinLabQa.Win]::SetWindowPos($hwnd, [IntPtr]1, $WindowX, $WindowY, 0, 0, 0x0011)   # HWND_BOTTOM, NOSIZE|NOACTIVATE
                [void][ElinLabQa.Win]::ShowWindow($hwnd, 4)                                               # SW_SHOWNOACTIVATE
            }
        }
        Start-Sleep -Milliseconds 150
    }
    if (!$Process.HasExited) { $Process.Kill(); return $false }
    return $true
}
