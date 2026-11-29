param(
    [Parameter(Mandatory=$true)][string]$Vanilla,
    [Parameter(Mandatory=$true)][string]$Modified
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$v = Get-Content -LiteralPath $Vanilla -Raw | ConvertFrom-Json
$m = Get-Content -LiteralPath $Modified -Raw | ConvertFrom-Json
if (!$v.ok -or !$m.ok -or $v.suite -ne 'combat' -or $m.suite -ne 'combat') { throw 'Expected successful combat reports.' }
$expected = @{
    Hawker = @(11,19,16,15,16,15)
    Jaguar = @(8,12,10,10,8,20)
    Marauder = @(12,29,13,20,10,41)
    Reaper = @(39,59,35,49,20,98)
}
foreach ($report in @($v,$m)) {
    if (@($report.results).Count -ne $expected.Count) { throw 'Unexpected result count.' }
    foreach ($model in $expected.Keys) {
        if (@($report.results | Where-Object model -eq $model).Count -ne 1) { throw "Missing or duplicate $model." }
    }
}
foreach ($model in @('Hawker','Jaguar','Marauder','Reaper')) {
    $a = $v.results | Where-Object model -eq $model
    $b = $m.results | Where-Object model -eq $model
    $e = $expected[$model]
    $range = "$($e[0])-$($e[1]) Mechanical"
    foreach ($r in @($a,$b)) {
        if ($r.storedDamage -ne $range -or $r.storedAp -ne $e[2] -or $r.combat.fixedRoll -ne 0.5 -or
            @($r.combat.damage).Count -ne 1 -or $r.combat.damage[0].type -ne 'Mechanical') { throw "Unexpected stored data or damage shape: $model" }
    }
    if ($a.combat.calculatedAp -ne $e[2] -or $a.combat.damage[0].amount -ne $e[3] -or
        $b.combat.calculatedAp -ne $e[4] -or $b.combat.damage[0].amount -ne $e[5]) { throw "Combat regression: $model" }
    $multiplier = if ($model -eq 'Hawker') { 1 } else { 2 }
    foreach ($pair in @(@($a,1,$e[2]),@($b,$multiplier,$e[4]))) {
        $min = $e[0]*$pair[1]; $max = $e[1]*$pair[1]
        if ($pair[0].tooltip -notmatch "Damage: $min-$max \(Mechanical\)" -or
            $pair[0].tooltip -notmatch "Base action points: $($pair[2]) AP\b") { throw "Tooltip regression: $model" }
    }
    Write-Host "PASS $model : damage $($e[3]) -> $($e[5]); AP $($e[2]) -> $($e[4])"
}
Write-Host 'Engine combat comparison passed (4/4).'
