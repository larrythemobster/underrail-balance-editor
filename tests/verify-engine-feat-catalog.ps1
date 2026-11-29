param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Profile)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'balance-catalog' -or @($r.errors).Count -ne 0 -or @($r.feats).Count -ne 239 -or @($r.recipes).Count -ne 119){throw 'Incomplete catalog'}}
$rules=@{};foreach($line in Get-Content -LiteralPath $Profile){if($line -match '^(feat\..+?)=(\d+)$'){$rules[$Matches[1]]=[int]$Matches[2]}}
$count=0;$feats=0
foreach($a in $v.feats){
 $b=@($m.feats|Where-Object id -ceq $a.id);if($b.Count -ne 1){throw "Missing $($a.name)"};$b=$b[0]
 if($a.name -cne $b.name -or $a.enabled -ne $b.enabled -or $a.purchasable -ne $b.purchasable -or $a.veteran -ne $b.veteran -or $a.dlc -cne $b.dlc -or @($a.requirements).Count -ne @($b.requirements).Count){throw "Feat metadata changed $($a.name)"}
 $matched=0
 for($i=0;$i -lt @($a.requirements).Count;$i++){
  $x=$a.requirements[$i];$y=$b.requirements[$i];$key="feat.$($a.id).$($x.kind).$($x.index)"
  if($x.index -ne $y.index -or $x.kind -cne $y.kind){throw "Requirement identity changed $($a.name)"}
  if($rules.ContainsKey($key)){
   if($y.value -ne $rules[$key] -or ($x.text -replace '\d+$','') -cne ($y.text -replace '\d+$','')){throw "Numeric override failed $key"}
   $count++;$matched++
  }elseif($x.text -cne $y.text -or $x.value -ne $y.value){throw "Unselected requirement changed $key"}
 }
 if($matched){$feats++}
}
if($count -ne $rules.Count -or $count -ne 273 -or $feats -ne 164){throw "Unexpected coverage $count / $feats"}
Write-Host "PASS: $count numerical prerequisites across $feats feats; nonnumeric prerequisites and all other feat requirements preserved."
