param([Parameter(Mandatory=$true)][string]$ReportDirectory)
$ErrorActionPreference='Stop'
function Assert($ok,$message){if(!$ok){throw $message}}
function Read($name){
    $r=Get-Content (Join-Path $ReportDirectory $name) -Raw|ConvertFrom-Json
    Assert ($r.ok -and $r.difficulty -eq 'Dominating') "Invalid native report: $name"
    return $r
}
$v=Read 'vanilla-attribute-enhancements.json'
$m=Read 'modified-attribute-enhancements.json'
foreach($stage in @($v,$m)){
    $modified=$stage.slots.Count -eq 7
    Assert ($stage.rows.Count -eq 5 -and $stage.skillRows.Count -eq 120) 'Incomplete attribute test matrix'
    $hp=if($modified){@(170,200,220,280,360)}else{@(80,100,110,140,180)}
    $psi=if($modified){@(6,8,8,8,8)}else{@(3,4,5,7,8)}
    $ap=if($modified){@(13,13,12,9,5)}else{@(13,13,12,11,9)}
    $fortitude=if($modified){@(9,12,13,18,25)}else{@(7,8,9,12,15)}
    $skill=if($modified){@(103,152,174,262,373)}else{@(116,141,152,196,251)}
    for($i=0;$i -lt 5;$i++){
        $r=$stage.rows[$i];$n=@(3,5,6,10,15)[$i]
        $carry=if($modified){200+20*$n}else{100+10*$n}
        $movement=30+[Math]::Max(0,$n-5)*$(if($modified){6}else{3})
        Assert ($r.stat -eq $n -and $r.ap -eq $ap[$i] -and $r.fortitude -eq $fortitude[$i] -and $r.carry -eq $carry -and $r.movement -eq $movement) 'Attribute formula mismatch'
        Assert ($r.maximumHealth -eq $hp[$i] -and $r.psiSlots -eq $psi[$i]) 'Health or psi slot formula mismatch'
        $skills=@($stage.skillRows|Where-Object attribute -eq $n)
        Assert ($skills.Count -eq 24 -and @($skills|Where-Object effective -ne $skill[$i]).Count -eq 0) 'Skill attribute contribution mismatch'
    }
    Assert ($stage.controls.Count -eq 5) 'Missing crafting UI control checks'
    foreach($control in $stage.controls){
        $expected=if($modified){5}elseif($control.type -eq 'bdd'){3}else{2}
        $required=if($control.type -eq 'coo'){@('frame','barrel','scope')}elseif($control.type -eq 'bdd'){@('metalPlate','carrier')}else{@('frame','barrel')}
        Assert (($control.slots.required -join ',') -eq ($required -join ',') -and ($control.slots.optional -join ',') -eq ((1..$expected|ForEach-Object {"enhancement$_"}) -join ',')) "Native crafting control mismatch: $($control.type)"
    }
    foreach($row in $stage.otherRecipes){
        $base=if($row.type -eq 'coo'){3}else{2}
        Assert ($row.valid -and $row.stats.components -eq ($base+$row.count)) "Craft result or consumed component mismatch: $($row.type)"
        Assert ($row.stats.roundtrip.name -eq $row.stats.name -and $row.stats.roundtrip.components -eq $row.stats.components -and $row.stats.roundtrip.returned -eq $row.stats.components -and !$row.stats.roundtrip.error) "Native serialization or disassembly mismatch: $($row.type)"
        Assert ($row.inputs.provided.Count -eq $row.stats.components) "Component input count mismatch: $($row.type)"
        if($modified){Assert ($row.capacity -eq 5) 'Expanded slot count mismatch'}
    }
    Assert (@($stage.otherRecipes|Where-Object {$_.count -eq $_.capacity}).Count -eq 4) 'Missing full capacity recipe tests'
    foreach($row in $stage.cases){
        if($row.label -eq 'duplicate'){Assert (!$row.valid -and $row.error -like '*same type*') 'Duplicate enhancement accepted'}
        else{Assert $row.valid "Pistol recipe failed: $($row.label)";Assert ($row.details.roundtrip.name -eq $row.details.name -and $row.details.roundtrip.components -eq $row.details.components -and $row.details.roundtrip.returned -eq $row.details.components -and !$row.details.roundtrip.error) "Pistol serialization or disassembly mismatch: $($row.label)"}
    }
}
$five=$m.cases|Where-Object label -eq 'five'
Assert ($five.valid -and $five.details.components -eq 7 -and $five.inputs.provided.Count -eq 7 -and $five.details.componentNames -contains 'Silencer' -and $five.details.roundtrip.returned -eq 7) 'Five enhancement pistol regression failed'
Assert ($five.inputs.skills.Mechanics -eq 50 -and $five.inputs.skills.Electronics -eq 30) 'Native crafting skill requirements changed'
$p=$m.cases|Where-Object label -eq 'four'
Assert ($p.details.components -eq 6 -and $p.details.componentNames -contains 'Smart Module' -and $p.details.componentNames -contains 'Rapid Reloader') 'Missing pistol attachments'
$a=$m.otherRecipes|Where-Object {$_.type -eq 'bdd' -and $_.count -eq 5}
$def=$a.stats.defense|Where-Object type -eq 'Mechanical'
Assert ($a.stats.weight -eq 30 -and $def.threshold -eq 17 -and [Math]::Abs($def.resistance-.37) -lt .0001) 'Extra armor plates not reflected in native stats'
foreach($name in 'vanilla','modified'){
    $r=Get-Content (Join-Path $ReportDirectory "$name-save-root.json") -Raw|ConvertFrom-Json
    Assert ($r.ok -and !$r.steamManagerConnected -and $r.root -like '*BepInEx*test-game-data*Saves') 'Test save isolation failed'
}
'PASS: attribute formulas, 240 linked-skill cases, expanded pistol/SMG/rifle/metal armor recipes, duplicate rejection, saved component records and isolated save roots.'
