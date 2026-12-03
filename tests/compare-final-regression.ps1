param(
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$Modified
)
$ErrorActionPreference='Stop'
$a=Get-Content -LiteralPath $Baseline -Raw|ConvertFrom-Json
$b=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
function Check([bool]$ok,[string]$message){if(!$ok){throw $message}}
function Near([double]$a,[double]$b,[double]$tolerance=0.00001){[Math]::Abs($a-$b) -le $tolerance}
foreach($report in $a,$b){Check ($report.ok -and $report.suite -eq 'final-regression' -and $report.difficulty -eq 'Dominating') 'Expected successful DOMINATING report'}
Check (($a.preset|ConvertTo-Json -Compress) -ceq ($b.preset|ConvertTo-Json -Compress)) 'Difficulty preset mutated'
Check ($a.health.Count -eq 9 -and $b.health.Count -eq 9) 'Health matrix incomplete'
foreach($row in $a.health){
    $actual=@($b.health|Where-Object {$_.kind -eq $row.kind -and $_.level -eq $row.level})
    Check ($actual.Count -eq 1 -and $row.maximum -gt 1) 'Missing or uninitialized health case'
    $ratio=switch($row.kind){'npc'{0.5};'boss'{0.375};'player'{1};default{throw 'Unknown actor'}}
    $expected=$row.maximum*$ratio
    # NPC maximum HP is rounded by the game to multiples of ten.
    $tolerance=if($row.kind -eq 'player'){0}else{10}
    Check (Near $actual[0].maximum $expected $tolerance) "Health regression: $($row.kind) level $($row.level)"
}
Check ($a.wear -gt 0 -and (Near $b.wear ($a.wear*0.25))) 'Armor degradation regression'
Check ($a.weaponWear -gt 0 -and (Near $b.weaponWear ($a.weaponWear*0.25))) 'Weapon degradation regression'
Check ([string]::IsNullOrEmpty($a.weaponWearError) -and [string]::IsNullOrEmpty($b.weaponWearError)) 'Native weapon wear callback failed'
foreach($kind in 'merchantQuality','lootQuality'){
    Check ($a.$kind.Count -eq 10 -and $b.$kind.Count -eq 10) "$kind sample count"
    foreach($q in $a.$kind){Check ($q -ge 156 -and $q -le 164) "$kind native range"}
    foreach($q in $b.$kind){Check ($q -ge 234 -and $q -le 246) "$kind modified range"}
}
foreach($q in 20,40,60){
    $old=@{};$new=@{}
    foreach($row in $a.attachments|Where-Object quality -eq $q){$old[$row.label]=$row}
    foreach($row in $b.attachments|Where-Object quality -eq $q){$new[$row.label]=$row}
    Check ($old.Count -eq 7 -and $new.Count -eq 7) 'Attachment matrix incomplete'
    foreach($family in 'smg','sniper'){
        Check ($new["$family magazine"].capacity -eq $new["$family plain"].capacity*2) "$family capacity regression"
        Check ($new["$family plain"].capacity -eq $old["$family plain"].capacity) "$family unextended capacity changed"
    }
    Check (Near $new['smg laser'].precision ($old['smg laser'].precision*2)) 'SMG laser modifier'
    Check (Near $new['sniper plain'].precision ($old['sniper plain'].precision*2)) 'Sniper scope precision'
    Check ($new['sniper bipod'].ap -eq $new['sniper plain'].ap) 'Sniper bipod AP penalty'
    Check (Near ($new['sniper bipod'].precision-$new['sniper plain'].precision) (($old['sniper bipod'].precision-$old['sniper plain'].precision)*2)) 'Sniper bipod precision'
    Check ($new['smart module'].smart.Count -eq 1 -and $old['smart module'].smart.Count -eq 1) 'Smart effect missing'
    Check (Near $new['smart module'].smart[0] ($old['smart module'].smart[0]*2)) 'Smart quality scaling'
    Check (Near $new['smart module'].smart[0] (2*(0.15+0.003*$q))) 'Smart bonus formula'
}
Write-Host 'PASS: DOMINATING health and preset isolation, armor wear, generated merchant and loot quality, and SMG/sniper/smart attachment comparisons.'