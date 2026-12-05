#Requires -Version 7.4
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('scope-precision-'+[guid]::NewGuid().ToString('N'))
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
   @('schemaVersion=1','attachmentAnatomicalPrecisionBonus=25','attachmentDigitalPrecisionBonus=30')|Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=[guid]::NewGuid().ToString('N');UBE_SCOPE_PRECISION_TEST='1'} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith((Join-Path $copy 'BepInEx/test-game-data'),[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  $r=& ./tests/engine-test.ps1 dominating-combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or $j.difficulty -ne 'Dominating'){throw "Failed $stage : $r"}
  Write-Host "PASS engine invocation $stage ($($j.rows.Count) scope cases)"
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



$vanilla=(Get-Content (Join-Path $out 'vanilla.json') -Raw|ConvertFrom-Json).rows
$custom=(Get-Content (Join-Path $out 'custom.json') -Raw|ConvertFrom-Json).rows
if($vanilla.Count -ne 9 -or $custom.Count -ne 9){throw 'Incomplete scope matrix'}
for($i=0;$i -lt 9;$i++){
 $v=$vanilla[$i];$c=$custom[$i]
 if($v.scope -ne $c.scope -or $v.quality -ne $c.quality -or $v.crit -ne $c.crit -or $v.critBonus -ne $c.critBonus){throw 'Native scope identity or critical stat changed'}
 $precision=switch($v.scope){'Scope'{0.07};'AnatomicallyAwareScope'{0.175};'HighResolutionDigitalScope'{0.21}}
 $chance=switch($v.scope){'Scope'{0.54};'AnatomicallyAwareScope'{0.61};'HighResolutionDigitalScope'{0.63}}
 if([Math]::Abs($c.precision-$precision) -gt 0.00001 -or [Math]::Abs($c.appliedPrecision-$precision) -gt 0.00001 -or [Math]::Abs($c.chance-$chance) -gt 0.00001){throw "Native scope accuracy mismatch: $($v.scope)"}
}
Write-Host 'PASS 18 scope cases with actual combat accuracy assertions'

