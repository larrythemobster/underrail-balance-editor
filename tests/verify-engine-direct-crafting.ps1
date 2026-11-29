param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json;$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'crafting' -or $r.mechanics -ne 30 -or @($r.results).Count -ne 8){throw 'Invalid crafting report'}}
foreach($a in $v.results){
 $b=@($m.results|Where-Object {$_.model -ceq $a.model -and $_.quality -eq $a.quality});if($b.Count -ne 1){throw 'Missing crafting case'};$b=$b[0]
 for($i=0;$i -lt 4;$i++){
  $x=$a.samples[$i];$y=$b.samples[$i]
  $exact=$a.model -eq 'Hawker' -and $i -in 1,2
  $expected=if($exact){25}else{$x.requirements.Mechanics}
  $eligible=if($exact){$true}else{$x.eligible}
  if($x.damage -cne $y.damage -or $x.durability -ne $y.durability -or $y.requirements.Mechanics -ne $expected -or $y.eligible -ne $eligible){throw "Direct crafting mismatch $($a.model)/$($a.quality)/$i"}
 }
}
Write-Host 'PASS: absolute pistol Mechanics 25, Q20/Q60; native eligibility and unchanged unrelated recipes, null-actor generation and item stats.'
