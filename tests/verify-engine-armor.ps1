param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Reset differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'armor' -or $r.results.Count -ne 4){throw 'Invalid armor report'}}
$expected=@{
 'Armor\BiohazardSuit'=@{type='Acid';threshold=12;resistance=.35;penalty=.85;tooltip='Acid: 35% / 12'}
 'Armor\BlastSuit'=@{type='Mechanical';threshold=50;resistance=.65;penalty=.25;tooltip='Mechanical: 65% / 50'}
 'Armor\BiohazardBoots'=@{type='Bio';threshold=20;resistance=.4;penalty=.1;tooltip='Bio: 40% / 20'}
}
foreach($a in $v.results){
 $matches=@($m.results|Where-Object path -ceq $a.path)
 if($matches.Count -ne 1){throw 'Missing armor item'}
 $b=$matches[0]
 if(($a.raw|ConvertTo-Json -Depth 5 -Compress) -cne ($b.raw|ConvertTo-Json -Depth 5 -Compress) -or $a.rawPenalty -ne $b.rawPenalty){throw 'Raw armor definition modified'}
 if(!$expected.ContainsKey($a.path)){
  if(($a|ConvertTo-Json -Depth 8 -Compress) -cne ($b|ConvertTo-Json -Depth 8 -Compress)){throw 'Unselected armor changed'}
  continue
 }
 $e=$expected[$a.path]
 if($b.applied.Count -ne $a.applied.Count -or [math]::Abs($b.penalty-$e.penalty) -gt .00001 -or !$b.tooltip.Contains($e.tooltip) -or !$b.tooltip.Contains("Armor Penalty: $([int]($e.penalty*100))%")){throw "Armor penalty or tooltip mismatch $($a.path)"}
 foreach($raw in $a.applied){
  $target=@($b.applied|Where-Object type -ceq $raw.type)
  if($target.Count -ne 1){throw 'Damage type changed'}
  $t=$target[0];$threshold=$raw.threshold;$resistance=$raw.resistance
  if($raw.type -ceq $e.type){$threshold=$e.threshold;$resistance=$e.resistance}
  if($t.threshold -ne $threshold -or [math]::Abs($t.resistance-$resistance) -gt .00001){throw "Armor defense mismatch $($a.path) $($raw.type)"}
 }
 Write-Host "PASS $($a.path)"
}
Write-Host 'PASS: seven direct rules, four native defense contexts and tooltips, unchanged raw definitions and byte-identical reset.'
