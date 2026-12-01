param(
    [Parameter(Mandatory=$true)][string]$Vanilla,
    [Parameter(Mandatory=$true)][string]$Modified,
    [Parameter(Mandatory=$true)][string]$Restored,
    [string]$Customer
)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function Read-Report($path){
    $j=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq 'weapon-attributes' -and $j.difficulty -eq 'Dominating' -and $j.results.Count -eq 48) "Invalid report: $path"
    $j
}
function Index($j){
    $h=@{}
    foreach($row in $j.results){$key="$($row.name)/$($row.quality)/$($row.dexterity)";Assert (!$h.ContainsKey($key)) "Duplicate $key";$h[$key]=$row}
    $h
}
function Damage($row){
    if($row.tooltip -notmatch 'Damage: (\d+)-(\d+) \(Mechanical\)'){throw "Missing tooltip range: $($row.name)"}
    @([int]$Matches[1],[int]$Matches[2])
}
$a=Index (Read-Report $Vanilla)
$b=Index (Read-Report $Modified)
$c=Index (Read-Report $Restored)
$d=if($Customer){Index (Read-Report $Customer)}
$light=@('Hawker','Jaguar','Jackknife','BoxingGloves','beretta99')
foreach($key in $a.Keys){
    $v=$a[$key];$m=$b[$key];$r=$c[$key]
    Assert ($null -ne $m -and $null -ne $r) "Missing $key"
    Assert (($v|ConvertTo-Json -Compress) -ceq ($r|ConvertTo-Json -Compress)) "Restoration failed: $key"
    Assert ($v.storedDamage -ceq $m.storedDamage -and $v.storedAp -eq $m.storedAp) "Raw item changed: $key"
    $expected=if($v.name -in $light){switch($v.dexterity){5{20}10{17}15{14}}}else{20}
    Assert ($m.calculatedAp -eq $expected -and $m.tooltip -match 'Base action points: 20 AP') "AP mismatch: $key"
    if($v.quality -gt 0){
        $reference=Damage $a["$($v.name)/40/$($v.dexterity)"]; $native=Damage $v; $actual=Damage $m
        for($i=0;$i -lt 2;$i++){
            $target=@(60,100)[$i]
            $want=[Math]::Round($native[$i]*[double]$target/$reference[$i],0,[MidpointRounding]::AwayFromZero)
            Assert ($actual[$i] -eq $want) "Quality scaling mismatch: $key bound $i"
        }
    }
    if($d){
        $p=$d[$key];Assert ($p.storedDamage -ceq $v.storedDamage -and $p.storedAp -eq $v.storedAp) "Customer raw item changed: $key"
        $base=$d["$($v.name)/$($v.quality)/5"].calculatedAp
        $expected=if($v.name -in $light){[Math]::Max(4,[Math]::Truncate($base*(1-0.03*($v.dexterity-5))))}else{$base}
        Assert ($p.calculatedAp -eq $expected) "Customer AP mismatch: $key"
        if($v.quality -gt 0){
            $ref=Damage $d["$($v.name)/40/$($v.dexterity)"]; $vanRef=Damage $a["$($v.name)/40/$($v.dexterity)"]; $native=Damage $v; $actual=Damage $p
            for($i=0;$i -lt 2;$i++){
                $want=[Math]::Round($native[$i]*[double]$ref[$i]/$vanRef[$i],0,[MidpointRounding]::AwayFromZero)
                Assert ($actual[$i] -eq $want) "Customer quality scaling mismatch: $key bound $i"
            }
        }
    }
}
"PASS: 48 rows per report; native AP eligibility, Q40 baseline scaling, stored definitions and restoration."
