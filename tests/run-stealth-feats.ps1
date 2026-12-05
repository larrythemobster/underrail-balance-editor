#Requires -Version 7.4
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('stealth-feats-'+[guid]::NewGuid().ToString('N'))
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
 foreach($stage in 'vanilla','custom'){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  if($stage -eq 'custom'){
   @('schemaVersion=1','interloperStealthPenalty=0','interloperRetainedMovement=40')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii
   @('schemaVersion=1','[category:crossbow]','precisionBonus=10')|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=[guid]::NewGuid().ToString('N');UBE_STEALTH_FEATS_TEST='1'} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith((Join-Path $copy 'BepInEx/test-game-data'),[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  $r=& ./tests/engine-test.ps1 dominating-combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or $j.difficulty -ne 'Dominating'){throw "Failed $stage : $r"}
  Write-Host "PASS engine invocation $stage ($($j.rows.Count) crossbow cases)"
  $j.rows|Format-Table -AutoSize|Out-Host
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
$vanilla=Get-Content (Join-Path $out 'vanilla.json') -Raw|ConvertFrom-Json
$custom=Get-Content (Join-Path $out 'custom.json') -Raw|ConvertFrom-Json
function Near($a,$b){[math]::Abs([double]$a-[double]$b) -lt 0.00001}
foreach($report in $vanilla,$custom){
 if($report.rows.Count -ne 120 -or $report.detection.Count -ne 18 -or $report.movement.Count -ne 4){throw 'Incomplete feat matrix'}
 foreach($group in $report.detection|Group-Object perception,level){
  $off=$group.Group|Where-Object {!$_.has};$on=$group.Group|Where-Object {$_.has}
  if($on.value -ne ($off.value+[math]::Floor($off.value*0.2))){throw "Incorrect Paranoia detection: $($group.Name)"}
 }
 foreach($group in $report.rows|Group-Object model,quality,reflex){
  $stationary=$group.Group|Where-Object {!$_.moved -and !$_.has}
  $moving=$group.Group|Where-Object {$_.moved -and !$_.has}
  $strafe=$group.Group|Where-Object {$_.moved -and $_.has}
  $stationaryFeat=$group.Group|Where-Object {!$_.moved -and $_.has}
  if(!(Near $strafe.movePenalty ([math]::Max(0,$moving.movePenalty-0.15))) -or !(Near $strafe.chance $stationary.chance) -or !(Near $stationaryFeat.chance $stationary.chance) -or $strafe.chance -le $moving.chance){throw "Strafe mismatch: $($group.Name)"}
 }
}
foreach($v in $vanilla.movement){
 $c=$custom.movement|Where-Object {$_.has -eq $v.has -and $_.speed -eq $v.speed}
 if($v.has){
  if(!(Near $v.penalty 0.3) -or $v.retained -ne 15 -or !(Near $c.penalty 0) -or $c.retained -ne 40 -or !(Near $c.after $c.speed)){throw 'Interloper override mismatch'}
 }else{
  if(!(Near $c.penalty 0.45) -or $c.retained -ne 0 -or !(Near $c.after $v.after)){throw 'Non-Interloper behavior changed'}
 }
}
foreach($v in $vanilla.rows|Where-Object {!$_.moved}){
 $c=$custom.rows|Where-Object {$_.model -eq $v.model -and $_.quality -eq $v.quality -and $_.reflex -eq $v.reflex -and $_.has -eq $v.has -and !$_.moved}
 $target=0.1+$(if($v.reflex){0.05}else{0})
 if(!(Near $c.precision $target) -or $c.chance -le $v.chance){throw 'Custom precision was not applied'}
}
Write-Host 'PASS 284 numerical feat cases: detection, movement and native ranged accuracy'
