param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$expected=@{
 beretta99=@('26-33',9);beretta99_rf=@('23-30',13);balorshammer=@('150-300',15)
 supersteelcrowbar=@('30-50',8);tichromecrowbar=@('10-18',16);tungstencrowbar=@('8-20',19)
 hawker5=@('22-38',7);hawker762=@('14-35',12);neoluger5=@('16-23',16)
}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'named' -or @($r.results).Count -ne $expected.Count){throw 'Invalid report'}}
foreach($key in $expected.Keys){
 $a=@($v.results|Where-Object name -ceq $key);$b=@($m.results|Where-Object name -ceq $key)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing/duplicate $key"}
 $a=$a[0];$b=$b[0];$e=$expected[$key]
 if($a.storedDamage -cne $b.storedDamage -or $a.storedAp -ne $b.storedAp -or $a.calculatedAp -ne $a.storedAp -or $b.calculatedAp -ne $e[1] -or !$b.tooltip.Contains("Damage: $($e[0]) (Mechanical)") -or !$b.tooltip.Contains("Base action points: $($e[1]) AP")){throw "Named/variant mismatch $key"}
 if($key -eq 'beretta99' -and !$b.tooltip.Contains('Critical chance: 25%')){throw 'Named critical override missing'}
 Write-Host "PASS $key : $($e[0]), $($e[1]) AP"
}
Write-Host 'PASS: nine exact named/variant cases, raw definitions unchanged.'
