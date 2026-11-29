param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$expected=@{
'Hawker/20'=@('10-17 Mechanical','10-17 Mechanical',15,8)
'Hawker/60'=@('13-21 Mechanical','14-24 Mechanical',49,25)
'Jaguar/20'=@('7-10 Mechanical','7-11 Mechanical',15,8)
'Jaguar/60'=@('9-14 Mechanical','11-16 Mechanical',49,25)
'Marauder/20'=@('11-25 Mechanical','11-26 Mechanical',16,8)
'Marauder/60'=@('14-33 Mechanical','16-38 Mechanical',52,26)
'Reaper/20'=@('31-47 Mechanical','33-50 Mechanical',30,15)
'Reaper/60'=@('47-70 Mechanical','56-85 Mechanical',52,26)
}
foreach($report in @($v,$m)){if(!$report.ok -or $report.suite -ne 'crafting' -or $report.mechanics -ne 30 -or @($report.results).Count -ne 8){throw 'Invalid crafting report'}}
foreach($id in $expected.Keys){
 $a=@($v.results|Where-Object {"$($_.model)/$($_.quality)" -eq $id});$b=@($m.results|Where-Object {"$($_.model)/$($_.quality)" -eq $id})
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate $id"}
 $e=$expected[$id];$a=$a[0];$b=$b[0]
 if(@($a.samples).Count -ne 4 -or @($b.samples).Count -ne 4){throw "Sample count $id"}
 $vanDur=if($a.quality -eq 20){240}else{870};$modDur=if($a.quality -eq 20){300}else{1320}
 foreach($r in @($a,$b)){
  foreach($i in 0,3){$s=$r.samples[$i];if($s.damage -cne $e[0] -or $s.durability -ne $vanDur -or $s.requirements.Mechanics -ne $e[2] -or $null -ne $s.eligible){throw "Generated recipe regression $id"}}
 }
 foreach($i in 1,2){
  $x=$a.samples[$i];$y=$b.samples[$i]
  if($x.damage -cne $e[0] -or $x.durability -ne $vanDur -or $x.requirements.Mechanics -ne $e[2] -or $x.eligible -ne ($e[2] -le 30) -or $y.damage -cne $e[1] -or $y.durability -ne $modDur -or $y.requirements.Mechanics -ne $e[3] -or !$y.eligible){throw "Crafting regression $id"}
 }
 Write-Host "PASS $id : Mechanics $($e[2])-> $($e[3]); $($e[0])-> $($e[1])"
}
Write-Host 'PASS: eight crafting configurations, 64 recipe results across both profiles, eligibility, repeated crafting and null-actor isolation.'
