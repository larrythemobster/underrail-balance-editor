param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function Report($path){
    $j=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq 'armor-interactions' -and $j.difficulty -eq 'Dominating' -and $j.results.Count -eq 12) "Invalid report: $path"
    $j
}
$a=Report $Vanilla
$b=Report $Modified
$c=Report $Restored
Assert ((Get-FileHash $Vanilla).Hash -eq (Get-FileHash $Restored).Hash) 'Vanilla restoration failed.'
foreach($v in $a.results){
    $matches=@($b.results|Where-Object {$_.name -ceq $v.name -and $_.condition -eq $v.condition})
    Assert ($matches.Count -eq 1) "Missing $($v.name)/$($v.condition)"
    $m=$matches[0]
    Assert ($v.raw.threshold -eq $m.raw.threshold -and $v.raw.resistance -eq $m.raw.resistance -and $v.max -eq $m.max -and $v.actualCondition -eq $m.actualCondition) "Stored armor changed: $($v.name)"
    foreach($r in @($v,$m)){
        $t=$r.raw.threshold;$res=$r.raw.resistance
        if($r -eq $m){
            if($r.name -eq 'BlastSuit'){$t=50;$res=.65}else{$t*=2;$res*=2}
        }
        $factor=switch($r.condition){1{1.0}0.2{0.7}0{0.0}}
        $expectedThreshold=[Math]::Truncate($t*[double]$factor)
        Assert ($r.applied.threshold -eq $expectedThreshold -and [Math]::Abs($r.applied.resistance-$res*$factor) -lt .00001) "Condition mismatch: $($r.name)/$($r.condition)"
        if($r.condition -eq 1){
            Assert ($r.bonuses.Count -eq 4) "Missing special callback: $($r.name)"
            foreach($bonus in $r.bonuses){
                $expectedResistance=if($bonus.type -eq 'dwb'){$res}else{[Math]::Min(1.0,2*$res)}
                Assert ($bonus.applied.threshold -eq 2*$t -and [Math]::Abs($bonus.applied.resistance-$expectedResistance) -lt .00001) "Special armor callback mismatch: $($r.name)/$($bonus.type)"
            }
        }
    }
}
'PASS: 12 rows per report; full, worn and broken armor; all four special defense callbacks; raw stats and restoration.'
