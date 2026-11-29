param([Parameter(Mandatory=$true)][string]$ReportRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
foreach($suite in 'named','expanded','melee','combat'){
 $v=Get-Content -LiteralPath (Join-Path $ReportRoot "absolute-$suite-vanilla.json") -Raw|ConvertFrom-Json
 $m=Get-Content -LiteralPath (Join-Path $ReportRoot "absolute-$suite-modified.json") -Raw|ConvertFrom-Json
 if(!$v.ok -or !$m.ok -or $v.suite -ne $suite -or $m.suite -ne $suite -or $v.results.Count -ne $m.results.Count){throw 'Invalid report'}
 $key=switch($suite){'expanded'{'path'}'combat'{'model'}default{'name'}}
 foreach($a in $v.results){
  $b=@($m.results|Where-Object {$_.$key -ceq $a.$key})
  if($b.Count -ne 1 -or $a.storedDamage -cne $b[0].storedDamage -or $a.storedAp -ne $b[0].storedAp){throw "Raw definition changed: $($a.$key)"}
 }
 switch($suite){
  'named'{
   $expected=@{beretta99='23-33';beretta99_rf='23-30';balorshammer='120-180';supersteelcrowbar='17-27';tichromecrowbar='10-18';tungstencrowbar='8-20';hawker5='21-31';hawker762='14-35';neoluger5='16-23'}
   foreach($b in $m.results){if(!$b.tooltip.Contains("Damage: $($expected[$b.name]) (Mechanical)")){throw "Named range mismatch $($b.name)"}}
  }
  'expanded'{
   foreach($b in $m.results){
    $a=$v.results|Where-Object path -ceq $b.path
    if($b.path -ceq 'weapons\phasegun'){if(!$b.tooltip.Contains('Damage: 45-60 (Energy)') -or $b.hits[0].type -ne 'Energy' -or $b.hits[0].amount -ne 52){throw 'Energy bound mismatch'}}
    elseif($b.path -ceq 'weapons\xal-001'){if(!$b.tooltip.Contains('Damage: 32-44 (Acid)') -or $b.hits[0].type -ne 'Acid' -or $b.hits[0].amount -ne 38){throw 'Acid bound mismatch'}}
    elseif($b.tooltip -cne $a.tooltip -or (ConvertTo-Json -InputObject $b.hits -Compress -Depth 5) -cne (ConvertTo-Json -InputObject $a.hits -Compress -Depth 5)){throw "Unrelated ranged weapon changed $($b.path)"}
   }
  }
  'melee'{
   $b=$m.results|Where-Object name -ceq 'BalorsHammer'
   if(!$b.tooltip.Contains('Damage: 120-180 (Mechanical)') -or ($b.hits|ForEach-Object {$_.amount}) -join ',' -ne '127,137,152'){throw 'Melee damage mismatch'}
   foreach($b in $m.results|Where-Object name -cne 'BalorsHammer'){
    $a=$v.results|Where-Object name -ceq $b.name
    if($a.tooltip -cne $b.tooltip -or (ConvertTo-Json -InputObject $b.hits -Compress -Depth 5) -cne (ConvertTo-Json -InputObject $a.hits -Compress -Depth 5)){throw "Unrelated melee weapon changed $($b.name)"}
   }
  }
  'combat'{
   $b=$m.results|Where-Object model -ceq 'Hawker'
   if(!$b.tooltip.Contains('Damage: 21-31 (Mechanical)') -or $b.combat.damage[0].amount -ne 26 -or $b.combat.critical){throw 'Hawker damage mismatch'}
  }
 }
}
Write-Host 'PASS: exact named and crafted damage bounds, native energy/acid/melee and ranged calculations, unchanged raw definitions.'
