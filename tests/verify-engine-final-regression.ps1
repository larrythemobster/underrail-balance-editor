param([Parameter(Mandatory=$true)][string]$ReportDirectory,[Parameter(Mandatory=$true)][string]$PreviousArmor,[Parameter(Mandatory=$true)][string]$PreviousWeapons,[Parameter(Mandatory=$true)][string]$PreviousCombat)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function Report($file,$suite,$count){
    $j=Get-Content -LiteralPath $file -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq $suite -and $j.difficulty -eq 'Dominating' -and $j.results.Count -eq $count) "Invalid report $file"
    return $j
}
function Near($a,$b){return [Math]::Abs([double]$a-[double]$b) -lt .00001}
function Same($a,$b){return ($a|ConvertTo-Json -Depth 8 -Compress) -ceq ($b|ConvertTo-Json -Depth 8 -Compress)}
foreach($file in 'modified-save-root.json','armor-core-save-root.json'){
    $s=Get-Content (Join-Path $ReportDirectory $file) -Raw|ConvertFrom-Json
    Assert ($s.ok -and $s.steamManagerConnected -eq $false -and $s.root -like '*BepInEx*test-game-data*Saves') 'Test isolation failed'
}
$b=Report (Join-Path $ReportDirectory 'bullet-time.json') 'bullet-time' 24
Assert ((Near $b.reduction .4) -and $b.cooldown -eq 20000 -and $b.blitzAp -eq 30 -and $b.blitzCooldown -eq 30000 -and (Near $b.healing .4)) 'Feat numeric mismatch'
foreach($r in $b.results){
    $factor=if($r.category -in 'b','c','d','e','f'){.6}else{1.0}
    Assert ((Near $r.factor $factor) -and $r.after -eq [Math]::Truncate($r.before*$factor)) "Bullet Time AP mismatch $($r.path)/$($r.dex)"
}
$a=Report $PreviousArmor 'armor-scaling' 31
$m=Report (Join-Path $ReportDirectory 'armor-scaling-core.json') 'armor-scaling-core' 31
foreach($v in $a.results){
    $rows=@($m.results|Where-Object {$_.path -ceq $v.path -and $_.quality -eq $v.quality})
    Assert ($rows.Count -eq 1) "Missing $($v.path)/$($v.quality)"
    $r=$rows[0]
    Assert ((Same $v.raw $r.raw) -and $r.rawPenalty -eq $v.rawPenalty -and $r.provider -ceq $v.provider -and $r.visual -ceq $v.visual) "Stored armor changed $($v.path)"
    $penalty=if($v.quality -eq 0){if($v.path -ceq 'Armor\BlastSuit'){.25}else{$v.penalty}}elseif($v.path -eq 'Leather armor'){.05}else{[Math]::Truncate([double]$v.rawPenalty*50)/100}
    Assert (Near $r.penalty $penalty) "Penalty mismatch $($v.path)/$($v.quality): $($r.penalty) != $penalty"
    Assert ($r.applied.Count -eq $v.applied.Count) "Damage type count changed $($v.path)"
    foreach($raw in $v.applied){
        $target=@($r.applied|Where-Object type -ceq $raw.type)
        Assert ($target.Count -eq 1) "Missing damage type $($v.path)/$($raw.type)"
        $t=$raw.threshold;$res=$raw.resistance
        if($v.quality -gt 0){
            $rf=if($v.definitionType -eq 'c43'){1.5}else{1.25}
            $tf=if($v.definitionType -eq 'bqu'){2}else{1}
            switch($v.path){
                'Leather armor' {if($raw.type -eq 'Mechanical'){$rf=1.5;$tf=2}else{$rf=2}}
                'Metal armor' {$rf=1;if($raw.type -eq 'Mechanical'){$tf=1.5}}
                'Tactical vest' {if($raw.type -eq 'Mechanical'){$tf=2}}
                'Riot gear' {if($raw.type -eq 'Mechanical'){$tf=2}}
                'Boots' {if($raw.type -eq 'Mechanical'){$rf=2}}
            }
            $t=[Math]::Round($t*$tf,0,[MidpointRounding]::AwayFromZero)
            $res=[Math]::Min(1.0,$res*$rf)
        }elseif($v.path -ceq 'Armor\BlastSuit' -and $raw.type -eq 'Mechanical'){$t=50;$res=.65}
        Assert ($target[0].threshold -eq $t -and (Near $target[0].resistance $res)) "Armor target mismatch $($v.path)/$($v.quality)/$($raw.type)"
    }
}
$wa=Report $PreviousWeapons 'weapon-attributes' 48
$wm=Report (Join-Path $ReportDirectory 'weapon-attributes.json') 'weapon-attributes' 48
foreach($v in $wa.results){
    $r=@($wm.results|Where-Object {$_.name -ceq $v.name -and $_.quality -eq $v.quality -and $_.dexterity -eq $v.dexterity})
    Assert ($r.Count -eq 1) 'Missing weapon row'
    $r=$r[0]
    Assert ($r.storedDamage -ceq $v.storedDamage -and $r.storedAp -eq $v.storedAp) "Stored weapon changed $($v.name)"
    if($v.name -in 'Hawker','Jaguar','Marauder','Jackknife','beretta99'){
        $want=if($v.name -eq 'Marauder'){20}else{switch($v.dexterity){5{20}10{17}15{14}}}
        Assert ($r.calculatedAp -eq $want) "Weapon AP mismatch $($v.name)/$($v.dexterity)"
    }else{
        Assert ($r.calculatedAp -eq $v.calculatedAp) "Unconfigured weapon AP changed $($v.name)"
    }
}
$c=Report $PreviousCombat 'combat-attributes' 45
$n=Report (Join-Path $ReportDirectory 'combat-attributes.json') 'combat-attributes' 45
Assert (Same $c.results $n.results) 'Combat damage/accuracy changed under AP-only settings'
$f=Get-Content (Join-Path $ReportDirectory 'combined-feats.json') -Raw|ConvertFrom-Json
Assert ($f.ok -and $f.difficulty -eq 'Dominating' -and $f.weapons.Count -eq 12 -and $f.armor.Count -eq 9) 'Combined feat report incomplete'
foreach($r in $f.weapons){
    $want=if($r.name -eq 'Jackknife'){0}else{5}
    Assert ($r.after -eq $r.before-$want) "Gunslinger interaction mismatch $($r.name)/$($r.dex)"
}
foreach($r in $f.armor){
    $before=switch($r.name){'Leather armor'{.05}'Metal armor'{.32}'BlastSuit'{.25}}
    $bonus=if($before -le .2){140}else{100}
    Assert ((Near $r.before $before) -and (Near $r.after ($before-.2)) -and $r.dodge -eq $bonus -and $r.evasion -eq $bonus) "Nimble mismatch $($r.name)"
}
$i=Report (Join-Path $ReportDirectory 'armor-interactions.json') 'armor-interactions' 12
foreach($r in $i.results){
    $t=switch($r.name){'BlastSuit'{50}'Leather armor'{10}'Tactical vest'{10}'Riot gear'{14}default{throw "Unexpected $($r.name)"}}
    $res=switch($r.name){'BlastSuit'{.65}'Leather armor'{.3}default{.27}}
    $f=switch($r.condition){1{1.0}0.2{.7}0{0.0}}
    Assert ($r.applied.threshold -eq [Math]::Truncate($t*$f) -and (Near $r.applied.resistance ($res*$f))) "Worn armor mismatch $($r.name)/$($r.condition)"
    if($r.condition -eq 1){
        Assert ($r.bonuses.Count -eq 4) 'Missing attack-specific callbacks'
        foreach($bonus in $r.bonuses){
            $want=if($bonus.type -eq 'dwb'){$res}else{[Math]::Min(1.0,2*$res)}
            Assert ($bonus.applied.threshold -eq 2*$t -and (Near $bonus.applied.resistance $want)) "Attack-specific defense mismatch $($r.name)/$($bonus.type)"
        }
    }
}
'PASS: 181 rows across six suites, two isolated save-root checks; baseline armor, weapon and combat comparisons.'
