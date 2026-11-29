param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'expanded' -or @($r.results).Count -ne 37){throw 'Invalid expanded weapon report'}}
foreach($a in $v.results){
 $matches=@($m.results|Where-Object path -ceq $a.path);if($matches.Count -ne 1){throw "Missing weapon $($a.path)"}
 $b=$matches[0]
 $percent=if($a.path -ceq 'weapons\xphw\drl'){200}else{150}
 $ap=if($percent -eq 200){13}else{17}
 if($a.subtype -cne $b.subtype -or $a.storedDamage -cne $b.storedDamage -or $a.storedAp -ne $b.storedAp -or $a.calculatedAp -ne $a.storedAp -or $b.calculatedAp -ne $ap -or $a.calculationError -or $b.calculationError){throw "AP or raw definition regression $($a.path)"}
 $ranges=$a.storedDamage -split ' \| '
 if(@($a.hits).Count -ne $ranges.Count -or @($b.hits).Count -ne $ranges.Count){throw "Damage count $($a.path)"}
 for($i=0;$i -lt $ranges.Count;$i++){
  if($ranges[$i] -notmatch '^(\d+)-(\d+) (.+)$'){throw 'Invalid raw range'}
  $lo=[int]$Matches[1];$hi=[int]$Matches[2];$type=$Matches[3]
  $ml=[Math]::Round($lo*$percent/100.0,[MidpointRounding]::AwayFromZero);$mh=[Math]::Round($hi*$percent/100.0,[MidpointRounding]::AwayFromZero)
  if($a.hits[$i].type -cne $type -or $b.hits[$i].type -cne $type -or $a.hits[$i].amount -ne [Math]::Round(($lo+$hi)/2.0) -or $b.hits[$i].amount -ne [Math]::Round(($ml+$mh)/2.0)){throw "Midpoint damage regression $($a.path)"}
  if($ranges.Count -eq 1){$expected="Damage: $ml-$mh ($type)"}else{$expected="${type}: $ml-$mh"}
  if(!$b.tooltip.Contains($expected)){throw "Tooltip mismatch $($a.path)"}
 }
 if(!$b.tooltip.Contains("Base action points: $ap AP")){throw "AP tooltip mismatch $($a.path)"}
 Write-Host "PASS $($a.path)"
}
Write-Host 'PASS: 37 weapon definitions, 74 shared ranged calculations, damage types and AP, exact disposable launcher override.'
