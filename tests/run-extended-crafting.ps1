#Requires -Version 7.4
[CmdletBinding()]
param([ValidateSet('vanilla','custom','ap')][string[]]$Stages=@('vanilla','custom','ap'),[switch]$Live,[switch]$Tiles)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('extended-crafting-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $out|Out-Null
Write-Host "Reports: $out"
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
 foreach($stage in $Stages){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  if($stage -ne 'vanilla'){
   @('schemaVersion=1','sightCompatibilityExpanded=1')|Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii
   @('schemaVersion=1','energyPistolEnhancementSlots=5','shotgunEnhancementSlots=5','crossbowEnhancementSlots=5')|Set-Content (Join-Path $cfg 'underrailbalance.crafting.cfg') -Encoding ascii
  }
  if($stage -eq 'ap'){
   if($Tiles){
    @('schemaVersion=1','[category:energy]','baseAttackAp=18','maximumRangeTiles=20.25','optimalRangeTiles=12.5','[category:shotgun]','baseAttackAp=18','maximumRangeTiles=5.5','optimalRangeTiles=8.25','[category:crossbow]','baseAttackAp=18','maximumRangeTiles=24','optimalRangeTiles=16.75')|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
   }else{
   @('schemaVersion=1','[category:energy]','baseAttackAp=18','maximumRangePercent=150','optimalRangePercent=75','[category:shotgun]','baseAttackAp=18','maximumRangePercent=50','optimalRangePercent=150','[category:crossbow]','baseAttackAp=18','maximumRangePercent=150','optimalRangePercent=125')|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
   }
   @('schemaVersion=1','dexterityExtendedWeapons=1')|Set-Content (Join-Path $cfg 'underrailbalance.progression.cfg') -Encoding ascii
   @('schemaVersion=1','gunslingerShotguns=1','gunslingerEnergyPistols=1','gunslingerCrossbows=1')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii
  }
  $session=[guid]::NewGuid().ToString('N')
  if($Live){
   $seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
   if(!(Test-Path $seed)){throw 'Missing disposable seed'}
   $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
   New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
   Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_EXTENDED_CRAFTING_TEST='1';UBE_EXTENDED_CRAFTING_MODE=$stage;UBE_EXTENDED_CRAFTING_TILES=$(if($Tiles){'1'}else{'0'});UBE_EXTENDED_CRAFTING_LIVE=$(if($Live){'1'}else{'0'})} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith((Join-Path $copy 'BepInEx/test-game-data'),[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  if($Live){
   Start-Sleep -Seconds 12
   $load=& ./tests/engine-test.ps1 super-campaign-load-seed -GamePid $game.Id -ReportPath (Join-Path $out "$stage-campaign-load.json")
   if(!($load|ConvertFrom-Json).ok){throw 'Campaign load failed'}
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  }else{
   $r=& ./tests/engine-test.ps1 dominating-combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  }
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or $j.suite -ne 'extended-crafting' -or @($j.rows).Count -eq 0){throw "Failed $stage : $r"}
  Write-Host "PASS engine invocation $stage ($($j.rows.Count) crafting cases)"
  # Complete numeric results are retained in the JSON report.
  $game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()};$game=$null
 }
}finally{
 if($game){$game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()}}
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 foreach($f in $plugin,$runner,$marker){if(!($backup.ContainsKey($f)) -and (Test-Path $f)){Remove-Item -LiteralPath $f}}
 foreach($k in $backup.Keys){[IO.File]::WriteAllBytes($k,$backup[$k])}
 foreach($k in $backup.Keys){if([Convert]::ToBase64String([IO.File]::ReadAllBytes($k)) -cne [Convert]::ToBase64String($backup[$k])){throw 'Restoration verification failed'}}
 Write-Host 'Restored isolated game plugin, runner and profiles.'
}
