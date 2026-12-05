#Requires -Version 7.4
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('extended-ap-'+[guid]::NewGuid().ToString('N'))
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
 foreach($stage in 'vanilla','extended','custom'){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  if($stage -ne 'vanilla'){
   @('schemaVersion=1','dexterityExtendedWeapons=1')|Set-Content (Join-Path $cfg 'underrailbalance.progression.cfg') -Encoding ascii
   @('schemaVersion=1','gunslingerPistols=1','gunslingerSmgs=1','gunslingerRifles=1','gunslingerSnipers=1','gunslingerShotguns=1','gunslingerCrossbows=1','gunslingerEnergyPistols=1')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii
  }
  if($stage -eq 'custom'){
   @('schemaVersion=1','[category:pistol]','baseAttackAp=18','[category:smg]','baseAttackAp=18','[category:assaultRifle]','baseAttackAp=18','[category:sniper]','baseAttackAp=18','[category:shotgun]','baseAttackAp=18','[category:crossbow]','baseAttackAp=18','[category:energy]','baseAttackAp=18')|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=[guid]::NewGuid().ToString('N');UBE_EXTENDED_AP_TEST='1'} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){
   Start-Sleep -Seconds 2
   try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out "$stage-save-root.json") 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith((Join-Path $copy 'BepInEx/test-game-data'),[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}
  }
  if(!$ready){throw "Failed disposable save-root verification: $stage"}
  $r=& ./tests/engine-test.ps1 dominating-combined-feats -GamePid $game.Id -ReportPath (Join-Path $out "$stage.json")
  $j=$r|ConvertFrom-Json
  if(!$j.ok -or $j.difficulty -ne 'Dominating'){throw "Failed $stage : $r"}
  Write-Host "PASS engine invocation $stage ($($j.rows.Count) AP cases)"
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

# Compare the actual native attack-cost getter before/after applying feat effects.
$vanilla=(Get-Content (Join-Path $out 'vanilla.json') -Raw|ConvertFrom-Json).rows
$extended=(Get-Content (Join-Path $out 'extended.json') -Raw|ConvertFrom-Json).rows
$custom=(Get-Content (Join-Path $out 'custom.json') -Raw|ConvertFrom-Json).rows
if($vanilla.Count -ne 141 -or $extended.Count -ne 141 -or $custom.Count -ne 141){throw 'Incomplete AP matrix'}
$checked=0
for($i=0;$i -lt $vanilla.Count;$i++){
 $v=$vanilla[$i];$e=$extended[$i];$c=$custom[$i]
 $eligible=$v.subtype -match '^(Pistol_(5|762|9|44|Laser|Plasma|Electro)$|Smg_|AssaultRifle_|Sniper_|Shotgun_|Crossbow$)'
 $vanillaDex=$v.subtype -match '^(Pistol_|Smg_|Knife$)'
 $factor=1-($v.dex-5)*3/100.0
 $expectedV=if($vanillaDex){[int][Math]::Floor($v.stored*$factor)}else{$v.stored}
 $expectedE=if($eligible){[int][Math]::Floor($v.stored*$factor)}else{$expectedV}
 $base=if($v.name.EndsWith(' PneumaticReloader')){14}else{18}
 $expectedC=if($eligible){[int][Math]::Floor($base*$factor)}else{$expectedV}
 $vanillaReduction=if($v.name -eq 'beretta99'){3}else{0}
 $reduction=if($eligible){3}else{0}
 if($v.name -ne $e.name -or $v.name -ne $c.name -or $v.dex -ne $e.dex -or $v.dex -ne $c.dex -or $v.stored -ne $e.stored -or $v.stored -ne $c.stored){throw "Matrix identity mismatch: $i"}
 if($v.name.EndsWith(' PneumaticReloader')){
  $plain=$vanilla|Where-Object {$_.name -eq $v.name.Replace('PneumaticReloader','plain') -and $_.dex -eq $v.dex}
  if($plain.stored-$v.stored -ne 4){throw "Native pneumatic delta mismatch: $($v.name)"}
 }
 if($v.before -ne $expectedV -or $v.after -ne ($expectedV-$vanillaReduction) -or $e.before -ne $expectedE -or $e.after -ne ($expectedE-$reduction) -or $c.before -ne $expectedC -or $c.after -ne ($expectedC-$reduction)){
  throw "AP regression: $($v.name) DEX=$($v.dex) native $($v.before)/$($v.after) extended $($e.before)/$($e.after) custom $($c.before)/$($c.after) expected $expectedV/$($expectedV-$vanillaReduction), $expectedE/$($expectedE-$reduction), $expectedC/$($expectedC-$reduction)"
 }
 $checked+=3
}
Write-Host "PASS $checked native AP cases with numerical assertions"
