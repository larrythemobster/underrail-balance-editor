#Requires -Version 7.4
# Crafts energy pistols in the isolated test copy, first without profiles, then with energy
# capacity and attachment cost settings. Checks tooltip, one-shot battery deduction and capacity.
param([string]$Plugin='src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll')
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Assert($condition,$message){if(!$condition){throw $message}}
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher -ErrorAction SilentlyContinue){throw 'Game running'}
$out=Join-Path $base ('energy-power-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory $out|Out-Null
Write-Host "Reports: $out"
$cfg=Join-Path $copy 'BepInEx/config';$plugins=Join-Path $copy 'BepInEx/plugins'
$pluginPath=Join-Path $plugins 'UnderrailBalance.Plugin.dll';$runner=Join-Path $plugins 'EngineTestRunner.dll';$marker=Join-Path $cfg 'underrailbalance.testing.engine.enable'
$log=Join-Path $copy 'BepInEx/LogOutput.log'
$backup=@{};foreach($f in @(Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg')+@(Get-Item $pluginPath,$runner,$marker -ErrorAction SilentlyContinue)){$backup[$f.FullName]=[IO.File]::ReadAllBytes($f.FullName)}
$game=$null;$reports=@{}
try{
 Copy-Item $Plugin $pluginPath -Force
 Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll $runner -Force
 Set-Content $marker 'local test'
 foreach($stage in 'vanilla','modified'){
  foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
  if($stage -eq 'modified'){
   @('schemaVersion=1','deviceEnergyWeaponPercent=50','deviceEnergyCoreCapacityPercent=200','attachmentEnergySmartPercent=50','attachmentEnergyAmplifierPercent=50','attachmentEnergyPolarizerPercent=0','attachmentEnergyConverterPercent=150')|Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii
   # Damage and critical settings install the Combat Stats window patches; their count checks run at startup.
   @('schemaVersion=1','[category:energy]','batteryCapacityPercent=150','damagePercent=150','criticalChance=15','criticalDamageBonus=130')|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
  }
  $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=[guid]::NewGuid().ToString('N')} -WindowStyle Minimized -PassThru
  $ready=$false
  for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false){$ready=$true;break}}catch{}}
  Assert $ready "Disposable save root not ready: $stage"
  Start-Sleep -Seconds 8
  $errors=@(Select-String -Path $log -Pattern 'not enabled|unavailable|mismatch|Unexpected')
  Assert ($errors.Count -eq 0) ("Plugin errors in ${stage}: "+($errors.Line -join ' | '))
  if($stage -eq 'modified'){Assert (Select-String -Path $log -Pattern 'Weapon read patch installed' -Quiet) 'Weapon read patch missing'}
  $path=Join-Path $out "$stage.json"
  $r=& ./tests/engine-test.ps1 energy-power -GamePid $game.Id -ReportPath $path
  $reports[$stage]=(Get-Content -LiteralPath $path -Raw|ConvertFrom-Json)
  Assert ($reports[$stage].ok) "Suite failed: $stage"
  $game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()};$game=$null
 }
}finally{
 if($game){$game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()}}
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 foreach($f in $pluginPath,$runner,$marker){if(!$backup.ContainsKey($f) -and (Test-Path $f)){Remove-Item -LiteralPath $f}}
 foreach($k in $backup.Keys){[IO.File]::WriteAllBytes($k,$backup[$k])}
 Write-Host 'Restored isolated game plugin, runner and profiles.'
}
function Key($row){"$($row.emitter)/$($row.quality)/$($row.parts -join '+')"}
function Close($a,$b){[Math]::Abs($a-$b) -le 1e-9*[Math]::Max(1,[Math]::Abs($b))}
function Scale([int]$v,[int]$p){[int][Math]::Round($v*[double]$p/100.0,[MidpointRounding]::AwayFromZero)}
$vanilla=@{};foreach($row in $reports.vanilla.rows){$vanilla[(Key $row)]=$row}
Assert ($vanilla.Count -eq 42) "Expected 42 vanilla rows, got $($vanilla.Count)"
foreach($v in $vanilla.Values){
 Assert ($v.fired -and (Close $v.tooltip $v.stored) -and [Math]::Abs($v.used-$v.stored) -le 1e-9*$v.storedMax -and $v.max -eq $v.storedMax) "Vanilla mismatch: $(Key $v)"
}
$percent=@{smart=50;amp=50;polarizer=0;converter=150}
foreach($m in $reports.modified.rows){
 $key=Key $m;$v=$vanilla[$key]
 Assert ($null -ne $v -and (Close $m.stored $v.stored) -and $m.storedMax -eq $v.storedMax -and $m.visual -ceq $v.visual) "Stored weapon changed: $key"
 $b=$vanilla["$($m.emitter)/$($m.quality)/"].stored
 $native=$b;$tuned=$b
 foreach($op in ($m.visual -split '\.' | Select-Object -Skip 4)){
  $step={param($e) switch($op){'smart'{$e+(1.0+$e*0.1)}'amp'{$e+(1.0+$e*0.1)}'converter'{$e*[Math]::Max(0.2,0.9-0.4*(40/100.0))}default{$e*1.2}}}
  # The native setter rounds to one decimal after every step.
  $native=[Math]::Round((& $step $native),1)
  $tuned=[Math]::Round([Math]::Max(0.0,$tuned+((& $step $tuned)-$tuned)*$percent[$op]/100.0),1)
 }
 Assert (Close $native $m.stored) "Native replay differs: $key"
 $expected=$tuned*0.5
 # Battery subtraction from a full charge carries floating-point error of the charge magnitude.
 Assert ($m.fired -and (Close $m.tooltip $expected) -and [Math]::Abs($m.used-$expected) -le 1e-9*$m.max) "Energy per shot mismatch: $key expected $expected tooltip $($m.tooltip) used $($m.used)"
 $capacity=@((Scale (Scale $v.storedMax 150) 200),(Scale (Scale $v.storedMax 200) 150))
 Assert ($m.max -in $capacity) "Capacity mismatch: $key $($m.max) not in $($capacity -join '/')"
}
"PASS: 42 crafted energy pistols per stage; vanilla tooltip, deduction and capacity; attachment costs, global multiplier and capacity multipliers with stored definitions unchanged."
