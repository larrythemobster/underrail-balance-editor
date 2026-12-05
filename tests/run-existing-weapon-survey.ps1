#Requires -Version 7.4
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('vanilla','tuned')][string]$Mode,[ValidateRange(0,4000)][int]$Delay=4000,[switch]$Retrofit,[switch]$NamedOverrides)
# Development-only. Requires already built production and test runner DLLs
# and the prepared disposable test copy with its original weapon catalog.
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('existing-weapon-survey-'+$Mode+'-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Force $out|Out-Null; Write-Host ('Reports: '+$out)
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
[variant:Marauder@AssaultRifle_762]
baseAttackAp=5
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
crossbowEnhancementSlots=5
shotgunEnhancementSlots=5
energyPistolEnhancementSlots=5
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
 if($NamedOverrides){
   $cat=Get-Content (Join-Path $cfg 'underrailbalance.weapon-catalog.json') -Raw|ConvertFrom-Json
   $lines=[System.Collections.Generic.List[string]]::new()
   foreach($w in $cat.results|Where-Object {$null -eq $_.model -and $_.id -and $_.subtype -match '^(Pistol_|Smg_|AssaultRifle_|Sniper_|Shotgun_|Crossbow$)'}){
     $lines.Add("[weapon:$($w.id)@$($w.visual)]")
     if($w.damage -match '^\d+-\d+ [^|]+$'){$lines.Add('damageMin=40');$lines.Add('damageMax=60')}else{$lines.Add('damagePercent=150')}
     $lines.Add('baseAttackAp=18');$lines.Add('precisionBonus=20')
   }
   $lines|Add-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
 }
 if($Mode -eq 'vanilla'){
   $gameplay=Join-Path $cfg 'underrailbalance.gameplay.cfg'
   $lines=Get-Content -LiteralPath $gameplay | Where-Object {$_ -notmatch '^attachment'}
   $lines | Set-Content -LiteralPath $gameplay -Encoding ascii
 }
 $session=[guid]::NewGuid().ToString('N')
 $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
 if($Retrofit){
    $seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
    if(!(Test-Path $seed)){throw 'Missing disposable campaign seed'}
    New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
    Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
    Add-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') @('weaponRetrofitEnabled=1','sightCompatibilityExpanded=1')
 }
 if($Delay -ne 4000){ @('schemaVersion=1',('snipeFiringDelayMs='+$Delay))|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii }
 $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_COMBINED_AP_TEST_MODE=$Mode;UBE_SNIPE_DELAY=[string]$Delay;UBE_NAMED_RETROFIT_TEST=$(if($NamedOverrides){'1'}else{'0'})} -WindowStyle Minimized -PassThru
 $ready=$false
 for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out 'save-root.json') 2>$null;if(($r|ConvertFrom-Json).ok -and ($r|ConvertFrom-Json).steamManagerConnected -eq $false -and ($r|ConvertFrom-Json).root.StartsWith($sessionRoot,[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}}
 if(!$ready){throw 'Failed disposable save-root verification'}
 Write-Host 'Disposable save-root verified'
 Start-Sleep -Seconds 12
 foreach($suite in 'snipe-delay'){
  $r=& ./tests/engine-test.ps1 "$suite" -GamePid $game.Id -ReportPath (Join-Path $out "$suite.json")
  $j=$r|ConvertFrom-Json
  if(!$j.ok){throw "Failed $suite"}
  Write-Host "PASS $suite"
 }
 if($Retrofit){
   $r=& ./tests/engine-test.ps1 super-campaign-load-seed -GamePid $game.Id -ReportPath (Join-Path $out 'campaign-load.json')
   if(!($r|ConvertFrom-Json).ok){throw 'Campaign load failed'}
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 existing-weapon-retrofit -GamePid $game.Id -ReportPath (Join-Path $out 'existing-weapon-retrofit.json')
   $j=$r|ConvertFrom-Json
   if(!$j.ok){$j.errors|ForEach-Object {Write-Host $_};throw 'Retrofit failed'}
   Write-Host "PASS predefined weapon retrofit ($($j.results.Count))"
   $r=& ./tests/engine-test.ps1 existing-weapon-inventory -GamePid $game.Id -ReportPath (Join-Path $out 'inventory-before.json')
   $before=$r|ConvertFrom-Json
   if(!$before.ok){throw 'Inventory snapshot failed'}
   $r=& ./tests/engine-test.ps1 super-campaign-save -GamePid $game.Id -ReportPath (Join-Path $out 'campaign-save.json')
   if(!($r|ConvertFrom-Json).ok){throw 'Native campaign save failed'}
   $path=Join-Path $sessionRoot 'Saves/super-string-campaign'
   $saved=$false
   for($i=0;$i -lt 30;$i++){Start-Sleep -Seconds 1;if((Test-Path (Join-Path $path 'global.dat')) -and (Test-Path (Join-Path $path 'info.dat'))){$saved=$true;break}}
   if(!$saved){throw 'Native save did not appear'}
   Start-Sleep -Seconds 3
   Stop-Process -Id $game.Id;$game.WaitForExit()
   $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_COMBINED_AP_TEST_MODE=$Mode;UBE_SNIPE_DELAY=[string]$Delay;UBE_NAMED_RETROFIT_TEST=$(if($NamedOverrides){'1'}else{'0'})} -WindowStyle Minimized -PassThru
   $ready=$false
   for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out 'restart-save-root.json') 2>$null;if(($r|ConvertFrom-Json).ok -and ($r|ConvertFrom-Json).steamManagerConnected -eq $false -and ($r|ConvertFrom-Json).root.StartsWith($sessionRoot,[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}}
   if(!$ready){throw 'Restart isolation check failed'}
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 super-campaign-load-result -GamePid $game.Id -ReportPath (Join-Path $out 'campaign-reload.json')
   if(!($r|ConvertFrom-Json).ok){throw 'Native reload failed'}
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 existing-weapon-inventory -GamePid $game.Id -ReportPath (Join-Path $out 'inventory-after.json')
   $after=$r|ConvertFrom-Json
   if(!$after.ok -or ($before.results|Sort-Object id|ConvertTo-Json -Depth 12 -Compress) -cne ($after.results|Sort-Object id|ConvertTo-Json -Depth 12 -Compress)){throw 'Named weapons differ after full reload'}
   Write-Host "PASS full campaign persistence ($($after.results.Count) named weapons)"
 }
}finally{
 if($game){$game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()}}
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 foreach($f in $plugin,$runner,$marker){if(!($backup.ContainsKey($f)) -and (Test-Path $f)){Remove-Item -LiteralPath $f}}
 foreach($k in $backup.Keys){[IO.File]::WriteAllBytes($k,$backup[$k])}
 foreach($k in $backup.Keys){if([Convert]::ToBase64String([IO.File]::ReadAllBytes($k)) -cne [Convert]::ToBase64String($backup[$k])){throw 'Restoration verification failed'}}
 Write-Host 'Restored isolated game plugin, runner and profiles.'
}