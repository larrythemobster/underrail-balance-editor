param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'economy' -or @($r.results).Count -ne 2){throw 'Invalid economy report'}}
if($v.rawWeapon -ne $m.rawWeapon -or $v.rawCurrency -ne $m.rawCurrency -or $v.currencyId -cne $m.currencyId -or $v.rawWeapon -le 0 -or $v.rawCurrency -le 0){throw 'Raw value regression'}
if($v.mercantile -ne 50 -or $m.mercantile -ne 50 -or [Math]::Abs($v.skilledBuyFactor-2) -gt .000001 -or [Math]::Abs($m.skilledBuyFactor-1.2) -gt .000001){throw 'Mercantile adjustment regression'}
foreach($side in 'buy','sell'){
 $a=@($v.results|Where-Object side -eq $side);$b=@($m.results|Where-Object side -eq $side)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate $side"}
 $a=$a[0];$b=$b[0];$expected=if($side -eq 'buy'){2.5}else{1.0};$ratio=if($side -eq 'buy'){.6}else{1.4}
 if([Math]::Abs($a.factor-$expected) -gt .000001 -or [Math]::Abs($b.factor-$a.factor*$ratio) -gt .000001){throw "$side factor mismatch"}
 foreach($r in @($a,$b)){
  if($r.weapon -ne [Math]::Ceiling([single]($v.rawWeapon*[single]$r.factor)) -or $r.currency -ne $v.rawCurrency -or $r.mixed -ne $r.weapon+$r.currency){throw "$side basket mismatch"}
 }
 Write-Host "PASS $side weapon $($a.weapon) -> $($b.weapon); currency unchanged $($b.currency); mixed $($a.mixed) -> $($b.mixed)"
}
Write-Host 'PASS: both trade factors, ordinary/accepted currency/mixed baskets, raw value preservation.'
