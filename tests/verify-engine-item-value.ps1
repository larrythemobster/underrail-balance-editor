param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Restored report differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'item-value' -or $r.results.Count -ne 16){throw 'Invalid report'}}
$expected=@{ammo=500;hypo=180;knife=500;damagedKnife=287;crowbar=100;rapid=600;pneumatic=400;frame0=500;frame40=500;frame100=500;calculated=400;zeroBase=200}
foreach($a in $v.results){
 $b=@($m.results|Where-Object name -ceq $a.name)
 if($b.Count -ne 1){throw "Missing $($a.name)"};$b=$b[0]
 foreach($key in 'raw','baseValue','condition','count','accepted'){if($a.$key -ne $b.$key){throw "Changed native property $($a.name) $key"}}
 if($expected.ContainsKey($a.name)){
  $price=$expected[$a.name]
  if($a.name -like 'frame*'){$price+=$a.raw-($v.results|Where-Object name -ceq 'frame0').raw}
  if($b.buy -ne [math]::Ceiling(1.25*$price) -or $b.sell -ne [math]::Ceiling(.5*$price) -or $b.tooltip -notmatch ('Value: '+$price+'(?:\s|$)')){throw "Quote mismatch $($a.name)"}
 }elseif($a.buy -ne $b.buy -or $a.sell -ne $b.sell -or $a.tooltip -cne $b.tooltip){throw "Changed excluded item $($a.name)"}
 Write-Host "PASS $($a.name): buy $($a.buy) -> $($b.buy), sell $($a.sell) -> $($b.sell)"
}
Write-Host 'PASS: native buy/sell quotes, tooltip values, condition, fixed prices, currency and restored report.'
