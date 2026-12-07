#Requires -Version 7.4
[CmdletBinding()]
param([switch]$Live,[switch]$Tiles)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('named-matrix-'+[guid]::NewGuid().ToString('N'))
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
 foreach($stage in @("named")){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  $cat=Get-Content (Join-Path $cfg 'underrailbalance.weapon-catalog.json') -Raw|ConvertFrom-Json
  $rows=@($cat.results|Where-Object {$null -eq $_.model -and $_.id -and $_.subtype -match '^(Pistol_|Smg_|AssaultRifle_|Sniper_|Shotgun_|Crossbow$|LMG_|Minigun_|GrenadeLauncher_|RocketLauncher_|FusionCannon$)'}|Sort-Object id,visual)
  $lines=[System.Collections.Generic.List[string]]::new();$lines.Add('schemaVersion=1')
  $i=0
  foreach($w in $rows){
   $i++
   $lines.Add("[weapon:$($w.id)@$($w.visual)]")
   if($w.damage -match '^\d+-\d+ [^|]+$'){$lines.Add("damageMin=$(50+$i%20)");$lines.Add("damageMax=$(90+$i%20)")}
   else{$lines.Add('damagePercent=150')}
   $lines.Add("baseAttackAp=$(12+$i%17)");$lines.Add("precisionBonus=$(15+$i%20)");$lines.Add('criticalChance=33');$lines.Add('criticalDamageBonus=175');if($Tiles){$lines.Add('optimalRangeTiles=12.50');$lines.Add('maximumRangeTiles=20.25')}else{$lines.Add('optimalRangePercent=75');$lines.Add('maximumRangePercent=150')};$lines.Add('reloadCostPercent=80')
   if($w.subtype -match '^(Smg_|AssaultRifle_|Shotgun_Combat$|LMG_|Minigun_)'){$lines.Add('burstPrecision=25');$lines.Add('extraBurstRounds=2')}
  }
  $lines|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
  $session=[guid]::NewGuid().ToString('N')
  $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
  if($Live){
   $seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
   if(!(Test-Path $seed)){throw 'Missing disposable seed'}
   New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
   Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_NAMED_MATRIX_TEST='1';UBE_NAMED_MATRIX_LIVE=$(if($Live){'1'}else{'0'})} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith((Join-Path $copy 'BepInEx/test-game-data'),[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  if($Live){
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 super-campaign-load-seed -GamePid $game.Id -ReportPath (Join-Path $out 'campaign-load.json')
   if(!($r|ConvertFrom-Json).ok){throw 'Campaign load failed'}
   Start-Sleep -Seconds 12
   $r=& ./tests/engine-test.ps1 named-matrix -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  }else{
   $r=& ./tests/engine-test.ps1 dominating-combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  }
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or (!$Live -and $j.difficulty -ne 'Dominating')){throw "Failed $stage : $r"}
  if($Live -and @($j.rows|Where-Object {!$_.tooltipAvailable}).Count){throw 'Missing native live tooltip'}
  Write-Host "PASS engine invocation $stage ($($j.rows.Count) named selectors)"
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
