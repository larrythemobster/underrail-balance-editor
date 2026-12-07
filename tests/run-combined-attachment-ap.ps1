#Requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('vanilla','tuned')][string]$Mode)
# Development-only. Requires already built production and test runner DLLs
# and the prepared disposable test copy with its original weapon catalog.
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('0.33-combined-'+$Mode+'-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Force $out|Out-Null; Write-Host ('Reports: '+$out)
$cfg=Join-Path $copy 'BepInEx/config'
$plugins=Join-Path $copy 'BepInEx/plugins'
$plugin=Join-Path $plugins 'UnderrailBalance.Plugin.dll'
$runner=Join-Path $plugins 'EngineTestRunner.dll'
$marker=Join-Path $cfg 'underrailbalance.testing.engine.enable'
$backup=@{}
foreach($f in @(Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg')+@(Get-Item $plugin,$runner,$marker -ErrorAction SilentlyContinue)){$backup[$f.FullName]=[IO.File]::ReadAllBytes($f.FullName)}
$game=$null
try{
 Copy-Item src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll $plugin -Force
 Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll $runner -Force
 Set-Content $marker 'local test'
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 @"
schemaVersion=1
[category:pistol]
maximumRangePercent=150
optimalRangePercent=125
[category:smg]
maximumRangePercent=150
optimalRangePercent=125
[category:assaultRifle]
maximumRangePercent=150
optimalRangePercent=125
[category:sniper]
maximumRangePercent=150
optimalRangePercent=125
[variant:Marauder@AssaultRifle_762]
baseAttackAp=5
maximumRangePercent=50
[variant:Marauder@AssaultRifle_86]
baseAttackAp=10
[subtype:AssaultRifle_9]
baseAttackAp=15
[variant:Corsair@Sniper_762]
baseAttackAp=25
[variant:Spearhead@Sniper_762]
baseAttackAp=20
[variant:Jaguar@Smg_5]
baseAttackAp=8
[variant:Hammerer@Pistol_44]
baseAttackAp=24
"@ | Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
 @"
schemaVersion=1
pistolEnhancementSlots=5
rifleEnhancementSlots=5
metalArmorEnhancementSlots=5
"@ | Set-Content (Join-Path $cfg 'underrailbalance.crafting.cfg') -Encoding ascii
 @"
schemaVersion=1
difficultyNpcHealthPercent=100
difficultyBossHealthPercent=150
difficultyDegradationPercent=25
attachmentLaserPrecisionPercent=200
attachmentPistolMagazinePercent=200
attachmentRifleMagazinePercent=200
attachmentRapidApPercent=50
attachmentRapidChancePercent=50
attachmentSmartPercent=200
attachmentCompensatorPercent=200
attachmentMuzzleRounds=4
attachmentBipodPrecisionPercent=200
attachmentBipodApPercent=300
attachmentScopePrecisionPercent=200
attachmentScopeCritPercent=200
attachmentAnatomicalCritDamagePercent=200
attachmentDigitalCritPercent=200
attachmentReflexPrecisionPercent=200
attachmentReflexCritPercent=200
attachmentReflexFocusPercent=200
"@ | Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii
 if($Mode -eq 'vanilla'){
   $gameplay=Join-Path $cfg 'underrailbalance.gameplay.cfg'
   $lines=Get-Content -LiteralPath $gameplay | Where-Object {$_ -notmatch '^attachment'}
   $lines | Set-Content -LiteralPath $gameplay -Encoding ascii
 }
 $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=[guid]::NewGuid().ToString('N');UBE_COMBINED_AP_TEST_MODE=$Mode} -WindowStyle Minimized -PassThru
 $ready=$false
 for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out 'save-root.json') 2>$null;if(($r|ConvertFrom-Json).ok -and ($r|ConvertFrom-Json).steamManagerConnected -eq $false){$ready=$true;break}}catch{}}
 if(!$ready){throw 'Failed disposable save-root verification'}
 Write-Host 'Disposable save-root verified'
 Start-Sleep -Seconds 12
 foreach($suite in 'combined-attachment-ap'){
  $r=& ./tests/engine-test.ps1 "dominating-$suite" -GamePid $game.Id -ReportPath (Join-Path $out "$suite.json")
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or $j.difficulty -ne 'Dominating'){throw "Failed $suite"}
  Write-Host "PASS $suite"
 }
}finally{
 if($game){$game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()}}
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 foreach($f in $plugin,$runner,$marker){if(!($backup.ContainsKey($f)) -and (Test-Path $f)){Remove-Item -LiteralPath $f}}
 foreach($k in $backup.Keys){[IO.File]::WriteAllBytes($k,$backup[$k])}
 foreach($k in $backup.Keys){if([Convert]::ToBase64String([IO.File]::ReadAllBytes($k)) -cne [Convert]::ToBase64String($backup[$k])){throw 'Restoration verification failed'}}
 Write-Host 'Restored isolated game plugin, runner and profiles.'
}