param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
$v=Get-Content -LiteralPath $Vanilla -Raw | ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw | ConvertFrom-Json
$expected=@{Hawker=@(30,38,0,150,-20,0.8);Jaguar=@(20,30,100,200,25,0.95);Marauder=@(41,62,100,200,25,0.9);Reaper=@(110,147,100,200,25,0.65)}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'stats' -or $r.results.Count -ne 4){throw 'Invalid stats report'}}
foreach($name in $expected.Keys){
    $a=@($v.results|Where-Object model -eq $name);$b=@($m.results|Where-Object model -eq $name)
    if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate model $name"}
    $a=$a[0];$b=$b[0];$e=$expected[$name]
    foreach($key in 'storedDamage','storedAp'){if($a.$key -ne $b.$key){throw "Stored $key changed: $name"}}
    foreach($key in 'rawChance','rawBonus','rawPrecision'){if($a.combat.$key -ne $b.combat.$key){throw "Stored $key changed: $name"}}
    foreach($row in @($a,$b)){
        foreach($key in 'direct','cached','naturalDirect','naturalCached'){
            $c=$row.combat.$key
            if($c.cachedChance -ne $row.combat.rawChance -or $c.cachedBonus -ne $row.combat.rawBonus){throw "Serialized cache changed: $name"}
        }
    }
    if(!$a.combat.direct.critical -or !$a.combat.cached.critical -or !$b.combat.direct.critical -or !$b.combat.cached.critical -or
       $a.combat.direct.damage[0].amount -ne $e[0] -or $a.combat.cached.damage[0].amount -ne $e[0] -or
       $b.combat.direct.damage[0].amount -ne $e[1] -or $b.combat.cached.damage[0].amount -ne $e[1]){throw "Critical damage mismatch $name"}
    $natural=$e[2] -eq 100
    if($b.combat.naturalDirect.critical -ne $natural -or $b.combat.naturalCached.critical -ne $natural){throw "Critical chance mismatch $name"}
    $precision=$e[4]/100.0
    if($precision -gt 0 -and ($b.combat.movementPenalty -ne 0 -or $b.combat.skillPenalty -ne 0 -or $b.combat.closePenalty -ne 0)){$precision=0}
    if([Math]::Abs($b.combat.enginePrecision-$precision) -gt 0.000001 -or [Math]::Abs($b.combat.hitChance-$e[5]) -gt 0.000001){throw "Precision mismatch $name"}
    $shown=if($e[4] -gt 0){"+$($e[4])"}else{"$($e[4])"}
    if(!$b.tooltip.Contains("Critical chance: $($e[2])%") -or !$b.tooltip.Contains("Critical damage bonus: $($e[3])%") -or !$b.tooltip.Contains("Precision: $shown%")){throw "Tooltip mismatch $name"}
    Write-Host "PASS $name critical $($e[0])-> $($e[1]); base chance $($e[2])%; engine precision $precision"
}
Write-Host 'PASS: four firearm critical/precision cases, direct and cached combat, stored values and tooltips.'
