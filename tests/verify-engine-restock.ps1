param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$expected=@($null,0,1,90,91,180)
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'restock' -or @($r.results).Count -ne 6 -or @($r.stores).Count -ne 3){throw 'Invalid restock report'}}
for($i=0;$i -lt 6;$i++){
 $raw=$expected[$i];$a=$v.results[$i];$b=$m.results[$i]
 if(![object]::Equals($a.stored,$raw) -and $null -eq $raw){throw 'Null original interval changed'}
 $effective=if($null -eq $raw){$null}elseif($raw -le 0){$raw}else{[int][Math]::Ceiling($raw*.5)}
 if($raw -ne $a.stored -or $raw -ne $b.stored -or $raw -ne $a.effective -or $effective -ne $b.effective){throw "Interval mismatch at index $i"}
}
foreach($name in 'bigbret','blaine','cc_derica'){
 $a=@($v.stores|Where-Object name -eq $name);$b=@($m.stores|Where-Object name -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1 -or $a[0].stored -ne 90 -or $b[0].stored -ne 90 -or $a[0].effective -ne 90 -or $b[0].effective -ne 45){throw "Store interval mismatch: $name"}
 Write-Host "PASS $name : 90 -> 45 minutes"
}
Write-Host 'PASS: six detached interval cases and three real store assets, stored values unchanged.'
