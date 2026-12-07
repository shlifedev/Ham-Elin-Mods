param([Parameter(Mandatory = $true)][string]$Script,
      [string]$SourceSlot, [string]$GameRoot, [string]$Dll, [string[]]$ExtraMod = @(),
      [int]$Width = 1600, [int]$Height = 900, [int]$TimeoutSeconds = 420, [switch]$Keep,
      [switch]$OnlyRepoMods, [string[]]$KeepMod = @('elin_language_korean'), [ValidateRange(1, 3)][int]$Speed = 1)
# Captures the editor interface in an isolated player, one PNG per `shot|name` step.
# -ExtraMod <Name> also loads the built DLL of another mod in mods/, driven with `call|Type|Method|argument` steps.
# -OnlyRepoMods switches off every Workshop mod and every other local mod, so only Elin Kit and the -ExtraMod mods run.
# -KeepMod lists Workshop package ids that stay on with -OnlyRepoMods (default: the Korean language mod).
# -Speed sets the game's own speed level after every load: 2 is double speed, 3 is five times. Jobs and turns run
# faster, so a scenario needs fewer frames; a check of a state that lasts only a moment can miss it.
# Script is a step file (see scripts/qa/scenarios and scripts/docs/qa.md). The window is shown off-screen so it
# renders without taking focus. The source save is copied, never opened in place.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/QaCommon.ps1"
$game = Get-ElinRoot $GameRoot
$source = Resolve-SaveSlot $SourceSlot
$qa = New-QaPlayer $game $source $Dll 'ui' $ExtraMod $OnlyRepoMods.IsPresent
if ($OnlyRepoMods) { Set-QaModFilter $game $qa.Player $KeepMod }
Copy-Item -LiteralPath (Resolve-Path -LiteralPath $Script).Path -Destination "$($qa.Root)/script.txt"
Add-QaFixture $game $qa.Player "$PSScriptRoot/UiFixture.cs" 'ElinLab.UiShots'
$env:ELIN_LAB_UISHOTS = $qa.Root
$env:ELIN_LAB_SPEED = "$Speed"
$env:SteamAppId = '2135150'
$env:SteamGameId = '2135150'
$proc = Start-Process -FilePath "$($qa.Player)/ElinLabPlayer.exe" -WorkingDirectory $qa.Player -WindowStyle Hidden -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width $Width -screen-height $Height -logFile `"$($qa.Root)/player.log`""
Write-Output "QA directory  $($qa.Root)"
Write-Output "QA DLL   $($qa.Dll)"
$finished = Wait-QaPlayer $proc $TimeoutSeconds -Render
Remove-QaLinks $qa.Player
$env:ELIN_LAB_UISHOTS = $null; $env:ELIN_LAB_SPEED = $null
$log = "$($qa.Root)/ui.log"
if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log }
$passed = $finished -and (Test-Path -LiteralPath $log) -and (Select-String -Quiet -LiteralPath $log -Pattern '  PASS$')
$errors = if (Test-Path -LiteralPath $log) { @(Select-String -LiteralPath $log -Pattern '=>  ERROR|=>  FAILED').Count } else { 0 }
if (!$Keep) { Clear-QaRun $qa.Root }
if (!$finished) { throw "QA player timed out. See $($qa.Root)/player.log." }
if (!$passed) { throw 'QA failed' }
Write-Output "Step errors: $errors | Screenshots: $(@(Get-ChildItem -LiteralPath $qa.Root -Filter *.png).Count) · $($qa.Root)"
if ($errors -gt 0) { exit 1 }
