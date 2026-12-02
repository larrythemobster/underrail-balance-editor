param([Parameter(Mandatory=$true)][string]$ReportDirectory)
$ErrorActionPreference='Stop'
function Assert($ok,$message){if(!$ok){throw $message}}
function Read($name){
    $j=Get-Content -LiteralPath (Join-Path $ReportDirectory $name) -Raw|ConvertFrom-Json
    Assert $j.ok "Failed report: $name"
    return $j
}
$v=Read 'vanilla-client-feedback.json'
$m=Read 'modified-client-feedback.json'
foreach($stage in @($v,$m)){
    Assert ($stage.difficulty -eq 'Dominating' -and $stage.rows.Count -eq 3) 'Wrong AP test matrix'
    $expected=if($stage.respawnPatched){@(20,17,14)}else{@(13,11,9)}
    for($i=0;$i -lt 3;$i++){
        $r=$stage.rows[$i];$want=$expected[$i]
        Assert ($r.actual -eq $want -and $r.effective -eq $want -and $r.selected.Contains("Effective action points (selected weapon): $want AP")) 'Effective AP mismatch'
        Assert ($null -eq $r.otherEffective -and $null -eq $r.noActorEffective -and !$r.other.Contains('Effective action points') -and !$r.noActor.Contains('Effective action points')) 'Incorrect AP shown for another weapon or missing actor'
    }
}
Assert ($v.outside -and !$v.inside -and $m.outside -and $m.inside -and $v.cooldown -eq $m.cooldown -and $m.cooldown -eq 30000) 'Special Tactics gate or cooldown changed unexpectedly'
Assert (!$v.respawnPatched -and $m.respawnPatched -and $m.respawn.Count -eq 3) 'Respawn hook state mismatch'
Assert (!$m.respawn[0].due -and $m.respawn[1].due -and $m.respawn[2].due -and @($m.respawn|Where-Object notDue).Count -eq 0) 'Respawn filtering mismatch'
foreach($name in 'vanilla-stock.json','modified-stock.json'){
    $r=Read $name;$factor=if($name -eq 'modified-stock.json'){10}else{1}
    Assert ($r.shipments.Count -eq 2 -and $r.storedAccepted -eq 37 -and $r.storedUnaccepted -eq 13) 'Stock template changed'
    foreach($s in $r.shipments){Assert ($s.'currency.sc' -eq 37*$factor -and $s.'currency.sgs' -eq 13 -and $s.weapon -eq 1) 'Shipment mismatch'}
    foreach($d in @($r.demand,$r.rebuild)){Assert ($d[0] -eq 4*$factor -and $d[1] -eq -1 -and $d[2] -eq 0 -and $d[3] -eq 4*$factor) 'Demand mismatch'}
    Assert ($r.remaining -eq 1) 'Remaining demand changed'
}
foreach($stage in 'vanilla','modified'){
    $s=Read "$stage-save-root.json";Assert ($s.steamManagerConnected -eq $false -and $s.root -like '*BepInEx*test-game-data*Saves') 'Isolation failed'
}
'PASS: native AP tooltips, Special Tactics validity and cooldown, timed respawn gate filtering, 1000% merchant shipment and demand, save isolation.'
