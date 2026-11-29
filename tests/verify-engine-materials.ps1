param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$expected=@{'Advanced Health Hypo'=@(3,2,5,1,'Blood');'Chemical Ammo'=@(10,5,12,10,'Vial')}
foreach($report in @($v,$m)){if(!$report.ok -or $report.suite -ne 'materials' -or @($report.results).Count -ne 2){throw 'Invalid materials report'}}
foreach($name in $expected.Keys){
 $a=@($v.results|Where-Object name -eq $name);$b=@($m.results|Where-Object name -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing/duplicate $name"}
 $a=$a[0];$b=$b[0];$e=$expected[$name]
 if($a.patchEnabled -or !$b.patchEnabled -or $a.stored -ne $e[0] -or $b.stored -ne $e[0] -or $a.displayed -ne $e[0] -or $b.displayed -ne $e[1] -or $a.tooltip -cne "$($e[4]) (x$($e[0]))" -or $b.tooltip -cne "$($e[4]) (x$($e[1]))"){throw "Slot/tooltip regression $name"}
 foreach($row in @($a,$b)){
  if(@($row.results).Count -ne 5){throw "Sample count $name"}
  $cost=if([object]::ReferenceEquals($row,$b)){$e[1]}else{$e[0]}
  foreach($id in 'native','full','reduced','insufficient','nativeRepeat'){
   $sample=@($row.results|Where-Object name -eq $id);if($sample.Count -ne 1){throw "Missing/duplicate $name $id"};$s=$sample[0]
   $qty=switch($id){'reduced'{$e[1]};'insufficient'{$e[1]-1};default{$e[2]}}
   $required=if($id -in 'native','nativeRepeat'){$e[0]}else{$cost}
   $valid=$qty -ge $required
   if($s.quantity -ne $qty -or $s.valid -ne $valid -or $s.uiInsufficient -ne ($qty -lt $cost)){throw "Eligibility mismatch $name $id"}
   if($valid){if($s.leftover -ne ($qty-$required) -or $s.output -ne $e[3]){throw "Consumption mismatch $name $id"}}
   elseif($null -ne $s.leftover -or $s.output -ne 0){throw "Insufficient material produced output $name $id"}
  }
 }
 Write-Host "PASS $name : cost $($e[0])-> $($e[1]); tooltip, eligibility, leftovers, native repeat and output agree."
}
Write-Host 'PASS: two material recipes, twenty outputs/eligibility cases across both profiles.'
