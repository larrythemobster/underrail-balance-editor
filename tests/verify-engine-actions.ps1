param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw | ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw | ConvertFrom-Json
$expected=@{Hawker=@(8,3,5,.30,32,20,2,50);Jaguar=@(22,5,8,.65,30,-15,3,150);Marauder=@(12,5,6,.20,39,30,1,80);Reaper=@(30,0,0,0,0,0,0,200)}
foreach($report in @($v,$m)){if(!$report.ok -or $report.suite -ne 'actions' -or @($report.results).Count -ne 4){throw 'Invalid actions report'}}
foreach($name in $expected.Keys){
 $a=@($v.results|Where-Object model -eq $name);$b=@($m.results|Where-Object model -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing/duplicate model $name"}
 $a=$a[0];$b=$b[0];$e=$expected[$name]
 foreach($key in 'storedDamage','storedAp'){if($a.$key -ne $b.$key){throw "$name stored $key changed"}}
 foreach($key in 'rawPrecision','rawRounds','rawReload'){if($a.combat.$key -ne $b.combat.$key){throw "$name stored $key changed"}}
 foreach($key in 'reloadAp','currentReloadAp'){if($a.combat.$key -ne 15 -or $b.combat.$key -ne $e[0]){throw "$name $key mismatch"}}
 if(!$b.tooltip.Contains("Reloading cost: $($e[7])%")){throw "$name reload tooltip mismatch"}
 if($name -eq 'Reaper'){if($null -ne $a.combat.burst -or $null -ne $b.combat.burst){throw 'Unexpected sniper burst'}}
 else {
  $x=$a.combat.burst;$y=$b.combat.burst
  if($x.rounds -ne $e[1] -or $y.rounds -ne $e[2] -or [Math]::Abs($x.penalty-.5) -gt .000001 -or [Math]::Abs($y.penalty-$e[3]) -gt .000001 -or $x.ap -ne $e[4] -or $y.ap -ne $e[4] -or $x.distance -ne $y.distance){throw "$name burst mismatch"}
  if($y.scaledActionCost*$x.rounds -ne $x.scaledActionCost*$y.rounds){throw "$name scaled resource mismatch"}
  $sign=if($e[5] -gt 0){'+'}else{''}
  if(!$b.tooltip.Contains("Burst precision: $sign$($e[5])%") -or !$b.tooltip.Contains("Burst shots: +$($e[6])")){throw "$name burst tooltip mismatch"}
 }
 Write-Host "PASS $name reload 15 -> $($e[0]) AP; burst $($e[1]) -> $($e[2])"
}
Write-Host 'PASS: four models, both reload paths, three burst cases, backing values and tooltips.'
