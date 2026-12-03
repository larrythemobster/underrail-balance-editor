param(
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$Modified
)
$ErrorActionPreference='Stop'
$a=Get-Content -LiteralPath $Baseline -Raw|ConvertFrom-Json
$b=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
function Check([bool]$ok,[string]$message){if(!$ok){throw $message}}
function Near([double]$a,[double]$b){[Math]::Abs($a-$b) -lt 0.00001}
Check ($a.ok -and $b.ok -and $a.mode -eq 'vanilla' -and $b.mode -eq 'tuned' -and $a.difficulty -eq 'Dominating' -and $b.difficulty -eq 'Dominating') 'Invalid reports'
foreach($q in 20,40,60){
    $old=@{};$new=@{}
    foreach($row in $a.results|Where-Object quality -eq $q){$old[$row.label]=$row}
    foreach($row in $b.results|Where-Object quality -eq $q){$new[$row.label]=$row}
    Check ($old.Count -eq 16 -and $new.Count -eq 16) 'Incomplete matrix'
    $base=$new['plain'];$vbase=$old['plain']
    foreach($label in 'plain','pistol plain'){
        foreach($key in 'capacity','ap','crit','critBonus','precision','focus','burst','rounds','reload','damage'){
            Check ($old[$label].$key -eq $new[$label].$key) "Plain weapon changed: $label/$key"
        }
    }
    foreach($label in 'scope','reflex'){
        foreach($key in 'precision','crit'){
            Check (Near ($new[$label].$key-$base.$key) (2*($old[$label].$key-$vbase.$key))) "$label $key contribution"
        }
    }
    Check (Near ($new['anatomical'].critBonus-$base.critBonus) (2*($old['anatomical'].critBonus-$vbase.critBonus))) 'Anatomical critical damage'
    Check (Near ($new['digital'].crit-$base.crit) (2*($old['digital'].crit-$vbase.crit))) 'Digital critical chance'
    Check (Near ($new['reflex'].focus-$base.focus) (2*($old['reflex'].focus-$vbase.focus))) 'Reflex move-and-shoot adjustment'
    Check (Near ($new['bipod'].precision-$base.precision) (2*($old['bipod'].precision-$vbase.precision))) 'Bipod precision'
    Check (Near ($new['bipod'].focus-$base.focus) (2*($old['bipod'].focus-$vbase.focus))) 'Bipod move-and-shoot adjustment'
    Check ($old['bipod'].ap -eq ($vbase.ap+1) -and $new['bipod'].ap -eq $base.ap) 'Bipod AP'
    Check (Near ($new['compensator'].burst-$base.burst) (2*($old['compensator'].burst-$vbase.burst))) 'Compensator burst precision'
    Check ($old['muzzle'].rounds -eq ($vbase.rounds+2) -and $new['muzzle'].rounds -eq ($base.rounds+4)) 'Muzzle burst rounds'
    Check ($new['magazine'].capacity -eq 2*$base.capacity) 'Rifle capacity'
    Check ($new['pistol magazine'].capacity -eq 2*$new['pistol plain'].capacity) 'Pistol capacity'
    Check (Near ($new['pistol laser'].precision-$new['pistol plain'].precision) (2*($old['pistol laser'].precision-$old['pistol plain'].precision))) 'Laser precision'
    foreach($label in 'rapid','five','pistol five'){
        Check ($old[$label].editedAp -eq 8 -and $new[$label].editedAp -eq 6) "Rapid reloader AP $label"
        Check ($old[$label].tooltip -match '25% chance to restore' -and $new[$label].tooltip -match '50% chance to restore') "Rapid proc tooltip $label"
    }
    foreach($label in $new.Keys){
        Check ($new[$label].damage -eq $old[$label].damage) "Damage changed: $label"
        Check (Near $new[$label].editedCrit ([Math]::Min(1.0,0.20+$new[$label].crit-$(if($label.StartsWith('pistol')){0.1}else{0.05})))) "Critical override $label"
        Check (Near $new[$label].editedPrecision (0.05+$new[$label].precision)) "Precision override $label"
    }
}
Write-Host 'PASS: 96 paired pistol/rifle crafting cases; native attachment contributions, AP, proc tooltips, damage, critical and precision overrides.'