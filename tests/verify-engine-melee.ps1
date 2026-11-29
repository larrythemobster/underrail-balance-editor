param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$rules=@{Knife=@(150,9);Dagger=@(100,9);SerratedKnife=@(150,9);Crowbar=@(125,20);Sledgehammer=@(125,20);Glove_Leather=@(150,8);Glove_Metal=@(150,8);Glove_Boxing=@(150,8);Spear=@(150,15);Sword=@(125,12);Machete_Straight=@(125,12);Machete_Curved=@(125,12)}
$hits=@{
 'Jackknife'=@(10,10,12);'BoningKnife'=@(9,10,12);'SteelCrowbar'=@(7,9,11);'BalorsHammer'=@(140,160,192);
 'BoxingGloves'=@(10,11,12);'xpbl\SormirBarenSkerderSword'=@(19,27,40);'DefaultUnarmed'=@(2,3,4);
 'Crafted knife'=@(15,17,19);'Crafted dagger'=@(6,8,10);'Crafted serrated knife'=@(12,14,16);
 'Leather gloves'=@(10,11,13);'Metal gloves'=@(15,17,19);'Crafted spear'=@(29,32,38);
 'Straight machete'=@(19,20,22);'Curved machete'=@(15,17,21)
}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'melee' -or @($r.results).Count -ne $hits.Count){throw 'Invalid melee report'}}
$seen=@{}
foreach($name in $hits.Keys){
 $a=@($v.results|Where-Object name -ceq $name);$b=@($m.results|Where-Object name -ceq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate $name"}
 $a=$a[0];$b=$b[0]
 if($a.subtype -cne $b.subtype -or $a.storedDamage -cne $b.storedDamage -or $a.storedAp -ne $b.storedAp){throw "Stored definition regression $name"}
 if($a.storedDamage -notmatch '^(\d+)-(\d+) Mechanical$'){throw "Unexpected damage range $name"}
 $lo=[int]$Matches[1];$hi=[int]$Matches[2]
 $r=if($name -eq 'DefaultUnarmed'){@(100,$a.storedAp)}else{$rules[$a.subtype]}
 if($null -eq $r){throw "Unknown subtype $($a.subtype)"}
 $seen[$a.subtype]=1
 $low=[Math]::Round($lo*$r[0]/100.0,[MidpointRounding]::AwayFromZero);$high=[Math]::Round($hi*$r[0]/100.0,[MidpointRounding]::AwayFromZero)
 if($a.calculatedAp -ne $a.storedAp -or $b.calculatedAp -ne $r[1] -or !$a.tooltip.Contains("Damage: $lo-$hi (Mechanical)") -or !$b.tooltip.Contains("Damage: $low-$high (Mechanical)") -or !$a.tooltip.Contains("Base action points: $($a.storedAp) AP") -or !$b.tooltip.Contains("Base action points: $($r[1]) AP")){throw "AP/tooltip mismatch $name"}
 if(@($a.hits).Count -ne 3 -or @($b.hits).Count -ne 3){throw "Hit count $name"}
 for($i=0;$i -lt 3;$i++){
  if(@($a.hits[$i]).Count -ne 1 -or @($b.hits[$i]).Count -ne 1 -or $a.hits[$i][0].type -ne 'Mechanical' -or $b.hits[$i][0].type -ne 'Mechanical' -or $b.hits[$i][0].amount -ne $hits[$name][$i]){throw "Hit mismatch $name/$i"}
  if($r[0] -eq 100 -and $a.hits[$i][0].amount -ne $b.hits[$i][0].amount){throw "Neutral override mismatch $name/$i"}
  if($r[0] -gt 100 -and $b.hits[$i][0].amount -le $a.hits[$i][0].amount){throw "No damage increase $name/$i"}
 }
 Write-Host "PASS $name : $lo-$hi -> $low-$high ; AP $($a.storedAp) -> $($b.calculatedAp)"
}
foreach($type in $rules.Keys){if(!$seen.ContainsKey($type)){throw "Missing subtype $type"}}
Write-Host 'PASS: 12 melee subtypes plus unarmed, 15 weapon instances, 90 seeded native attack calculations across both profiles.'
