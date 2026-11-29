param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Profile)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'recipe-actor-catalog' -or @($r.recipes).Count -ne 119 -or @($r.errors).Count -ne 0){throw 'Invalid recipe catalog'}}
$rules=@{};foreach($line in Get-Content -LiteralPath $Profile){if($line -match '^(recipe\..+?)=(\d+)$'){$rules[$Matches[1]]=[int]$Matches[2]}}
$seen=@{};$sk=0;$out=0;$recipes=0
foreach($a in $v.recipes){
 $matches=@($m.recipes|Where-Object id -ceq $a.id);if($matches.Count -ne 1){throw 'Missing recipe'};$b=$matches[0]
 if($a.samples.Count -ne $b.samples.Count -or (ConvertTo-Json -InputObject $a.ingredients -Depth 5 -Compress) -cne (ConvertTo-Json -InputObject $b.ingredients -Depth 5 -Compress)){throw "Recipe definition changed: $($a.name)"}
 if($a.samples.Count){$recipes++}
 for($i=0;$i -lt $a.samples.Count;$i++){
  $x=$a.samples[$i];$y=$b.samples[$i]
  if($x.quality -ne $y.quality -or ($x.components -join '|') -cne ($y.components -join '|')){throw "Sample changed $($a.name)"}
  foreach($q in $x.requirements.PSObject.Properties){
   $key="recipe.$($a.id).skill.$($q.Name)";$target=if($rules.ContainsKey($key)){$seen[$key]=1;$sk++;$rules[$key]}else{$q.Value}
   if($y.requirements.($q.Name) -ne $target){throw "Skill mismatch $key"}
  }
  $key="recipe.$($a.id).output.quantity"
  if($x.outputs.Count -ne $y.outputs.Count){throw 'Output count changed'}
  for($j=0;$j -lt $x.outputs.Count;$j++){
   $target=$x.outputs[$j].count
   if($rules.ContainsKey($key) -and $x.outputs.Count -eq 1){$target=$rules[$key];$seen[$key]=1;$out++}
   if($x.outputs[$j].name -cne $y.outputs[$j].name -or $y.outputs[$j].count -ne $target){throw "Output mismatch $key"}
  }
 }
}
if($recipes -ne 118 -or $seen.Count -ne $rules.Count -or $sk -ne 183 -or $out -ne 68){throw "Unexpected coverage: $recipes recipes, $sk skills, $out outputs, $($seen.Count) rules"}
Write-Host "PASS: $recipes sampled recipes; $sk skill comparisons and $out exact output comparisons."
