param(
    [Parameter(Mandatory=$true)][string]$ReportDirectory,
    [Parameter(Mandatory=$true)][string]$CoreArmor,
    [Parameter(Mandatory=$true)][string]$PreviousCustomerWeapons
)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function ReadReport($file,$suite,$count){
    $j=Get-Content -LiteralPath $file -Raw|ConvertFrom-Json
    $actual=if($suite -eq 'combined-feats'){$j.weapons.Count+$j.armor.Count}else{$j.results.Count}
    Assert ($j.ok -and $j.suite -eq $suite -and $j.difficulty -eq 'Dominating' -and $actual -eq $count) "Invalid report $file"
    return $j
}
function Same($a,$b){return ($a|ConvertTo-Json -Depth 8 -Compress) -ceq ($b|ConvertTo-Json -Depth 8 -Compress)}
$suites=@{'armor-scaling'=31;'weapon-attributes'=48;'combat-attributes'=45;'bullet-time'=24;'combined-feats'=21;'armor-interactions'=12}
foreach($suite in $suites.Keys){
    $a=Join-Path $ReportDirectory "vanilla-$suite.json"
    $b=Join-Path $ReportDirectory "restored-$suite.json"
    foreach($stage in 'vanilla','customer','restored'){
        $null=ReadReport (Join-Path $ReportDirectory "$stage-$suite.json") $suite $suites[$suite]
    }
    Assert ((Get-FileHash $a).Hash -eq (Get-FileHash $b).Hash) "Restore mismatch: $suite"
}
foreach($stage in 'vanilla','modified','customer','restored','reload'){
    $s=Get-Content (Join-Path $ReportDirectory "$stage-save-root.json") -Raw|ConvertFrom-Json
    Assert ($s.ok -and $s.steamManagerConnected -eq $false -and $s.root -like '*BepInEx*test-game-data*Saves') "Isolation failed: $stage"
}
$modifiedSave=Get-Content (Join-Path $ReportDirectory 'modified-save-root.json') -Raw|ConvertFrom-Json
$reloadSave=Get-Content (Join-Path $ReportDirectory 'reload-save-root.json') -Raw|ConvertFrom-Json
Assert ($modifiedSave.root -ceq $reloadSave.root) 'Reload did not use the same disposable session'
$v=ReadReport (Join-Path $ReportDirectory 'vanilla-armor-scaling.json') 'armor-scaling' 31
$m=ReadReport (Join-Path $ReportDirectory 'modified-armor.json') 'armor-scaling' 31
$core=ReadReport $CoreArmor 'armor-scaling-core' 31
foreach($r in $m.results){
    $q=@($core.results|Where-Object {$_.path -ceq $r.path -and $_.quality -eq $r.quality})
    $van=@($v.results|Where-Object {$_.path -ceq $r.path -and $_.quality -eq $r.quality})
    Assert ($q.Count -eq 1 -and $van.Count -eq 1) "Missing armor reference: $($r.path)"
    Assert ((Same $q[0].applied $r.applied) -and $q[0].penalty -eq $r.penalty -and (Same $van[0].raw $r.raw)) "Core or raw mismatch: $($r.path)"
    foreach($feature in @('Mechanical damage threshold increased by 200% against bullets and shotgun shells.','Mechanical damage threshold increased by 100% against bullets and shotgun shells.','Mechanical damage resistance and threshold increased by 100% against melee attacks.')){
        Assert ($van[0].tooltip.Contains($feature) -eq $r.tooltip.Contains($feature)) "Native protection description changed: $($r.path)"
    }
    foreach($dmg in $r.applied){
        $pattern=[regex]::Escape($dmg.type)+': '
        if($dmg.resistance -gt 0){
            $pattern+='(\d+)%'
            if($dmg.threshold -gt 0){$pattern+=' / '+$dmg.threshold+'\b'}
            Assert ($r.tooltip -match $pattern) "Resistance tooltip missing: $($r.path) $($dmg.type)"
            Assert ([Math]::Abs([int]$Matches[1]-100*$dmg.resistance) -le .51) "Resistance tooltip mismatch: $($r.path)"
        }elseif($dmg.threshold -gt 0){
            Assert ($r.tooltip -match ($pattern+$dmg.threshold+'\b')) "Threshold tooltip mismatch: $($r.path)"
        }
    }
    if($r.penalty -gt 0){
        Assert ($r.tooltip -match 'Armor Penalty: (\d+)%') "Penalty tooltip missing: $($r.path)"
        Assert ([Math]::Abs([int]$Matches[1]-100*$r.penalty) -le .51) "Penalty tooltip mismatch: $($r.path)"
    }
}
$old=ReadReport $PreviousCustomerWeapons 'weapon-attributes' 48
$new=ReadReport (Join-Path $ReportDirectory 'customer-weapon-attributes.json') 'weapon-attributes' 48
Assert (Same $old.results $new.results) 'Customer weapon profile no longer matches the previous verified result'
'PASS: 574 report rows; six byte-identical resets, 31 modified armor tooltips and 48 previous customer weapon comparisons; five isolated save-root checks.'
