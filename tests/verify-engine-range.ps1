param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw | ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw | ConvertFrom-Json
$expected=@{
 Hawker=@(7,10,10,0.65,0.815,0.65,0.82)
 Jaguar=@(6,9,3,0.642,0.456,0.64,0.46)
 Marauder=@(10,14,12.5,0.25,0.25,0.2,0.2)
 Reaper=@(14,20,10.5,0.28,0.25,0.1,0.1)
}
foreach($report in @($v,$m)){if(!$report.ok -or $report.suite -ne 'range' -or @($report.results).Count -ne 4){throw 'Invalid range report'}}
function Near($actual,$want,[string]$label){if([Math]::Abs([double]$actual-[double]$want) -gt 0.000001){throw "$label expected $want; got $actual"}}
foreach($name in $expected.Keys){
 $a=@($v.results|Where-Object model -eq $name);$b=@($m.results|Where-Object model -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate model $name"}
 $a=$a[0];$b=$b[0];$e=$expected[$name]
 foreach($row in @($a,$b)){
  Near $row.combat.rawOptimal $e[0] "$name raw optimal"; Near $row.combat.rawMaximum $e[1] "$name raw maximum"
  if(@($row.combat.samples).Count -ne 3){throw "$name missing samples"}
  Near $row.combat.samples[0].distance 3 "$name close distance";Near $row.combat.samples[1].distance $e[0] "$name midpoint distance";Near $row.combat.samples[2].distance $e[1] "$name maximum distance"
  Near $row.combat.samples[0].rangeFactor 1 "$name close range factor"
 }
 if($a.storedDamage -ne $b.storedDamage -or $a.storedAp -ne $b.storedAp){throw "$name stored values changed"}
 $opt=[string]$e[2];$max=[string]$e[1]
 if($e[2] -eq $e[1]){if($b.tooltip -notmatch "Range: $max(?: |$)" -or $b.tooltip -match 'Range: .*\(optimal:'){throw "$name clamp tooltip mismatch"}}
 elseif(!$b.tooltip.Contains("Range: $max (optimal: $opt)")){throw "$name optimal tooltip mismatch"}
 Near $a.combat.samples[2].rangeFactor $e[3] "$name baseline far factor"; Near $b.combat.samples[2].rangeFactor $e[4] "$name modified far factor"
 Near $a.combat.samples[2].hitChance $e[5] "$name baseline far chance"; Near $b.combat.samples[2].hitChance $e[6] "$name modified far chance"
 Write-Host "PASS $name optimal $($e[0])-> $($e[2]), max $max; far hit chance $($e[5])-> $($e[6])"
}
Write-Host 'PASS: four firearm range cases; actual accuracy factors, tooltips and stored values.'
