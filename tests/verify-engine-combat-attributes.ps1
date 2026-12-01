param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function Index($path){
    $j=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq 'combat-attributes' -and $j.difficulty -eq 'Dominating' -and $j.results.Count -eq 45) "Invalid report: $path"
    $h=@{}
    foreach($r in $j.results){$k="$($r.name)/$($r.strength)/$($r.skill)";Assert (!$h.ContainsKey($k)) "Duplicate $k";$h[$k]=$r}
    $h
}
$a=Index $Vanilla
$b=Index $Modified
$c=Index $Restored
Assert ((Get-FileHash $Vanilla).Hash -eq (Get-FileHash $Restored).Hash) 'Restored combat report differs.'
foreach($key in $a.Keys){
    $v=$a[$key];$m=$b[$key]
    Assert ($m.raw -ceq $v.raw -and $m.damage.Count -eq 1 -and $m.damage[0].type -ceq $v.damage[0].type) "Raw weapon changed: $key"
    Assert ([Math]::Abs($m.damage[0].amount-2*$v.damage[0].amount) -le 1) "Unexpected damage scaling: $key"
    Assert ($m.hitChance -eq $v.hitChance -and $m.skillPenalty -eq $v.skillPenalty) "Native accuracy changed: $key"
}
foreach($h in @($a,$b)){
    foreach($name in 'Jackknife','SteelCrowbar','BoxingGloves','Hawker','Marauder'){
        foreach($strength in 5,10,15){
            Assert ($h["$name/$strength/100"].damage[0].amount -gt $h["$name/$strength/0"].damage[0].amount) "Skill scaling absent: $name"
        }
    }
    foreach($name in 'Jackknife','SteelCrowbar','BoxingGloves'){
        foreach($skill in 0,50,100){
            Assert ($h["$name/15/$skill"].damage[0].amount -gt $h["$name/5/$skill"].damage[0].amount) "Strength scaling absent: $name"
        }
    }
    Assert ($h['Marauder/5/100'].hitChance -lt $h['Marauder/15/100'].hitChance -and $h['Marauder/15/0'].hitChance -lt $h['Marauder/15/100'].hitChance) 'Rifle accuracy penalties absent.'
}
'PASS: 45 cases per report; damage, Strength, weapon skill, accuracy and restoration.'
