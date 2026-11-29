param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'equipment-costs' -or $r.results.Count -ne 10){throw 'Invalid report'}}
foreach($a in $v.results){
 $match=@($m.results|Where-Object {$_.recipe -ceq $a.recipe -and $_.key -ceq $a.key})
 if($match.Count -ne 1){throw 'Missing case'}
 $b=$match[0]
 if($a.stored -ne $b.stored -or $a.displayed -ne $a.stored -or $b.displayed -ne $a.reduced){throw "Cost mismatch $($a.recipe) $($a.key)"}
 if(!$a.samples[0].valid -or !$a.samples[1].valid -or $a.samples[2].valid -or $a.samples[3].valid -or !$a.samples[4].valid){throw 'Vanilla mismatch'}
 foreach($i in 0,1,2,4){if(!$b.samples[$i].valid -or $b.samples[$i].output -ne $a.samples[0].output){throw "Modified generation failed $($a.recipe) $($a.key)"}}
 if($b.samples[0].leftover -ne $a.samples[0].leftover -or $b.samples[4].leftover -ne $a.samples[4].leftover -or $b.samples[1].leftover -ne ($a.stored-$a.reduced) -or $b.samples[2].leftover -ne 0 -or $b.samples[3].valid -or $b.samples[2].uiInsufficient -or !$b.samples[3].uiInsufficient){throw "Consumption mismatch $($a.recipe) $($a.key)"}
 Write-Host "PASS $($a.recipe) $($a.key): $($a.stored) -> $($a.reduced)"
}
Write-Host 'PASS: ten equipment/device costs, 100 native recipe calls and slot UI checks.'
