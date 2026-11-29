param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Reset differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'psi-damage' -or $r.results.Count -ne 20){throw 'Invalid psi damage report'}}
$rules=@{
 'dzs:Electricity'=@(10,11,20,31,.2,.4)
 'dxh:Mechanical'=@(9,10,15,22,.4,.65)
 'h7:Cold'=@(8,9,12,18,.2,.38)
 'h7:Mechanical'=@(6,7,2,4,.15,.25)
 'c67:Heat'=@(20,21,30,41,.4,.85)
 'c5y:Heat'=@(5,6,10,16,.1,.2)
}
$count=0
foreach($a in $v.results){
 $match=@($m.results|Where-Object {$_.id -ceq $a.id -and $_.allocated -eq $a.allocated})
 if($match.Count -ne 1){throw 'Missing ability case'}
 $b=$match[0]
 if($a.effective -ne $b.effective -or $a.damage.Count -ne $b.damage.Count){throw 'Unexpected character or damage type change'}
 for($i=0;$i -lt $a.damage.Count;$i++){
  $x=$a.damage[$i];$y=$b.damage[$i];$key="$($a.id):$($x.type)";$rule=$rules[$key]
  if($x.type -cne $y.type -or $null -eq $rule){throw 'Damage type changed'}
  for($j=0;$j -lt 4;$j++){
   $n=$rule[$j]+$rule[4+($j%2)]*$a.effective
   $expected=if($a.id -in 'dzs','dxh'){[math]::Truncate($n)}else{[math]::Round($n)}
   $actual=@($x.min,$x.max,$y.min,$y.max)[$j]
   if($expected -ne $actual){throw "Damage mismatch $key at skill $($a.effective): $expected vs $actual"}
  }
  $count++
 }
}
if($count -ne 24){throw 'Incomplete damage comparison'}
Write-Host 'PASS: 24 damage ranges, 20 native ability calls per profile, preserved skill scaling and damage types, identical reset.'
