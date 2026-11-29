param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Restored report differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'psi-catalog' -or $r.results.Count -ne 39 -or @($r.errors).Count -ne 0){throw 'Invalid psi report'}}
$ap=0;$cost=0;$cooldown=0;$final=0
foreach($a in $v.results){
 $matches=@($m.results|Where-Object id -ceq $a.id);if($matches.Count -ne 1){throw 'Missing ability'};$b=$matches[0]
 if($a.name -cne $b.name -or $a.school -cne $b.school -or $a.aura -ne $b.aura -or ($a.codes -join '|') -cne ($b.codes -join '|')){throw "Ability changed $($a.name)"}
 if(!$a.aura){
  if($b.ap -ne 12 -or $b.psi -ne 22 -or $b.finalPsi -ne 22){throw "Base cost mismatch $($a.name)"}
  $ap++;$cost++
  if($null -ne $a.finalAp){if($b.finalAp -ne 12){throw "Effective AP mismatch $($a.name)"};$final++}elseif($null -ne $b.finalAp){throw 'Unexpected context change'}
 }elseif($a.ap -ne $b.ap -or $a.finalAp -ne $b.finalAp -or $a.psi -ne $b.psi -or $a.finalPsi -ne $b.finalPsi){throw "Sustained cost changed $($a.name)"}
 if(@($a.cd).Count -ne @($b.cd).Count){throw "Cooldown list changed $($a.name)"}
 if(@($a.cd).Count -eq 1){
  if($a.cd[0].key -cne $b.cd[0].key -or $b.cd[0].ms -ne 15000){throw "Cooldown mismatch $($a.name)"}
  $cooldown++
 }
}
if($ap -ne 37 -or $cost -ne 37 -or $cooldown -ne 32){throw "Coverage mismatch $ap/$cost/$cooldown"}
Write-Host "PASS: $ap base AP costs, $cost psi costs, $cooldown individual cooldowns; $final null-context effective AP calculations; byte-identical reset."
