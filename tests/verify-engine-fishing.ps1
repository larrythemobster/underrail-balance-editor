param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
foreach($file in @($Vanilla,$Modified,$Restored)){
 $r=Get-Content -LiteralPath $file -Raw|ConvertFrom-Json
 if(!$r.ok -or $r.suite -ne 'fishing' -or $r.results.Count -ne 2){throw 'Invalid fishing report'}
 $custom=$file -eq $Modified
 $wait=if($custom){2000}else{5000};$reel=if($custom){12000}else{4000}
 foreach($a in $r.results){
  if($a.name -eq 'h'){$target=$wait;$low=.75;$high=1.25}
  elseif($a.name -eq 'g'){$target=$reel;$low=.8;$high=1.2}
  else{throw 'Unknown timer'}
  if($a.count -ne 128 -or $a.min -lt ($target*$low) -or $a.max -gt ($target*$high) -or [math]::Abs($a.mean-$target) -gt ($target*.1) -or $a.min -ge $a.max){throw "Timer mismatch: $file $($a.name)"}
  Write-Host "PASS $($a.name) $($a.count) samples, target $target ms"
 }
}
Write-Host 'PASS: 768 native fishing timer evaluations across baseline, custom and reset.'
