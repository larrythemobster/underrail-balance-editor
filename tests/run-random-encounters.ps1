#Requires -Version 7.4
[CmdletBinding()]
param([string]$PluginPath='src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll')
# Development-only. Requires built production and test runner DLLs, the prepared
# disposable test copy and its disposable seed save. Stages: vanilla, 25% and 100% minimum chance.
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('random-encounters-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $out|Out-Null
Write-Host "Reports: $out"
$cfg=Join-Path $copy 'BepInEx/config'
$plugins=Join-Path $copy 'BepInEx/plugins'
$plugin=Join-Path $plugins 'UnderrailBalance.Plugin.dll'
$runner=Join-Path $plugins 'EngineTestRunner.dll'
$marker=Join-Path $cfg 'underrailbalance.testing.engine.enable'
$seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
if(!(Test-Path $seed)){throw 'Missing disposable seed'}
$stages=[ordered]@{vanilla=$null;minimum25=25;minimum100=100}
$zones=$null
$backup=@{}
foreach($f in @(Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg')+@(Get-Item $plugin,$runner,$marker -ErrorAction SilentlyContinue)){$backup[$f.FullName]=[IO.File]::ReadAllBytes($f.FullName)}
$game=$null
function Suite($name,$label){
 $r=& ./tests/engine-test.ps1 $name -GamePid $game.Id -ReportPath (Join-Path $out "$label.json")
 $j=$r|ConvertFrom-Json
 if(!$j.ok){throw "$label failed: $r"}
 return $j
}
try{
 Copy-Item $PluginPath $plugin -Force
 Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll $runner -Force
 Set-Content $marker 'local test'
 foreach($stage in $stages.Keys){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  if($null -ne $stages[$stage]){@('schemaVersion=1',"randomEncounterMinimumChancePercent=$($stages[$stage])")|Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii}
  $session=[guid]::NewGuid().ToString('N')
  $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
  New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
  Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith($sessionRoot,[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  $null=Suite 'random-encounters' "$stage-library"
  # Match the live-stealth flow: let the main menu settle before loading the seed.
  Start-Sleep -Seconds 12
  $null=Suite 'super-campaign-load-seed' "$stage-load"
  Start-Sleep -Seconds 12
  $roll=$null
  for($i=0;$i -lt 15 -and !$roll;$i++){Start-Sleep -Seconds 2;try{$roll=Suite 'random-encounter-roll' "$stage-roll"}catch{if($i -eq 14){throw}}}
  $roll|ConvertTo-Json -Compress|Write-Host
  # The seed zone has no encounter spots. Find zones that do once, then roll the
  # same detached zone copies in every stage.
  if(!$zones){
   $zones=@();$next=0;$page=0
   while($zones.Count -lt 6){
    $scan=Suite "random-encounter-scan-$next" "scan-$page";$page++
    $zones+=@($scan.found|ForEach-Object id)
    if($scan.next -ge $scan.total){break};$next=$scan.next
   }
   $zones=@($zones|Select-Object -First 6)
   if(!$zones.Count){throw 'No zone with encounter spots found'}
   Write-Host ('Encounter zones: '+($zones -join ', '))
  }
  foreach($z in $zones){
   $r=Suite "random-encounter-roll-$z" "$stage-roll-$z"
   $r|ConvertTo-Json -Compress|Write-Host
  }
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
function Read($name){Get-Content (Join-Path $out "$name.json") -Raw|ConvertFrom-Json}
$native=$null
foreach($stage in $stages.Keys){
 $lib=Read "$stage-library";$roll=Read "$stage-roll"
 $percent=if($null -eq $stages[$stage]){0}else{$stages[$stage]}
 if($lib.patched -ne ($percent -ne 0) -or $lib.reads -ne 1 -or $lib.adjacent -ne $lib.patched -or $lib.scaled -ne [int]$lib.patched){throw "Roll patch state mismatch: $stage"}
 if($lib.events.Count -lt 140){throw "Incomplete encounter library: $stage"}
 if($native){if(($lib.events|ForEach-Object{"$($_.id)=$($_.native)"}) -join ';' -ne $native){throw 'Native chances changed between stages'}}else{$native=($lib.events|ForEach-Object{"$($_.id)=$($_.native)"}) -join ';'}
 foreach($e in $lib.events){
  $want=if($e.native -le 0){$e.native}else{[Math]::Max($e.native,$percent/100.0)}
  if([Math]::Abs($e.effective-$want) -gt 1e-12){throw "Wrong effective chance $stage $($e.id): $($e.effective) vs $want"}
 }
 $certain=@($lib.events|Where-Object{$_.effective -ge 1}).Count
 Write-Host ("{0}: {1} events, {2} certain" -f $stage,$lib.events.Count,$certain)
 foreach($roll in @($roll)+@($zones|ForEach-Object{Read "$stage-roll-$_"})){
  if(!$roll.cooldownSet -or @($roll.triggered|Where-Object{$_ -notin $roll.candidates}).Count){throw "Roll produced a non-candidate or skipped the cooldown: $stage $($roll.zone)"}
  if($percent -eq 100 -and $roll.candidates.Count -and !$roll.triggered.Count){throw "Guaranteed roll did not spawn an encounter: $($roll.zone)"}
  Write-Host ("  {0}: {1} triggers, {2} candidates, spawned [{3}]" -f $roll.zone,$roll.triggers,$roll.candidates.Count,($roll.triggered -join ','))
 }
}
if(!@($zones|Where-Object{(Read "minimum100-roll-$_").candidates.Count}).Count){throw 'No eligible encounter in tested zones; live roll not exercised'}
'PASS: native roll patch, per-event effective chances and live disposable roll.'
