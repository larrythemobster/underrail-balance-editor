param(
    [Parameter(Mandatory=$true)][string]$Vanilla,
    [Parameter(Mandatory=$true)][string]$Modified
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$v = Get-Content -LiteralPath $Vanilla -Raw | ConvertFrom-Json
$m = Get-Content -LiteralPath $Modified -Raw | ConvertFrom-Json
$families = [ordered]@{
    pistol = @('12','234','13','23')
    smg = @('12','23','1','12')
    rifle = @('12','23','123','23')
    sniper = @('123','23','12','1')
}
$calibers = @{
    pistol = @('Pistol_5','Pistol_762','Pistol_9','Pistol_44')
    smg = @('Smg_5','Smg_762','Smg_86')
    rifle = @('AssaultRifle_762','AssaultRifle_86','AssaultRifle_9')
    sniper = @('Sniper_762','Sniper_86','Sniper_127')
}
$expected = @{}
foreach ($family in $families.Keys) {
    for ($i=0; $i -lt 4; $i++) {
        foreach ($c in $families[$family][$i].ToCharArray()) {
            $key = "$family.$($i+1).$c"
            if ($family -eq 'sniper') { $key += '.1' }
            foreach ($quality in 20,40,60) { $expected["$key/$quality"] = $calibers[$family][([int]::Parse([string]$c))-1] }
        }
    }
}
function Get-Rows($report) {
    if (!$report.ok -or $report.suite -ne 'matrix' -or @($report.results).Count -ne 99) { throw 'Expected successful 99-row matrix.' }
    $map = @{}
    foreach ($r in $report.results) {
        $id = "$($r.key)/$($r.quality)"
        if (!$expected.ContainsKey($id) -or $map.ContainsKey($id) -or $r.subtype -cne $expected[$id]) { throw "Unexpected, duplicate or mismatched variant: $id" }
        $map[$id] = $r
    }
    return $map
}
$a = Get-Rows $v; $b = Get-Rows $m
$checks=0
foreach ($id in $expected.Keys) {
    $old=$a[$id]; $new=$b[$id]
    if ($old.storedDamage -cne $new.storedDamage -or $old.storedAp -ne $new.storedAp -or
        $old.storedDamage -notmatch '^(\d+)-(\d+) Mechanical$') { throw "Stored definition mismatch: $id" }
    $lo=[int]$Matches[1]; $hi=[int]$Matches[2]
    $percent=2; $ap=0
    switch -Wildcard ($old.subtype) {
        'Pistol_*' { $percent=1; $ap=$old.storedAp }
        'Smg_*' { $ap=8 }
        'AssaultRifle_*' { $ap=10 }
        'Sniper_*' { $ap=20 }
        default { throw "Unknown subtype: $id" }
    }
    foreach ($row in @($old,$new)) {
        $factor=1; $cost=$old.storedAp
        if ([object]::ReferenceEquals($row,$new)) { $factor=$percent; $cost=$ap }
        $min=$lo*$factor; $max=$hi*$factor
        if ($row.tooltip -notmatch "Damage: $min-$max \(Mechanical\)" -or $row.tooltip -notmatch "Base action points: $cost AP\b") { throw "Tooltip mismatch: $id" }
        if (@($row.samples).Count -ne 3) { throw "Missing samples: $id" }
        for ($i=0;$i -lt 3;$i++) {
            $sample=$row.samples[$i]; $roll=$i/2.0
            $damage=[int][Math]::Round($min+$roll*($max-$min))
            if ($sample.fixedRoll -ne $roll -or $sample.calculatedAp -ne $cost -or
                @($sample.damage).Count -ne 1 -or $sample.damage[0].type -cne 'Mechanical' -or
                $sample.damage[0].amount -ne $damage) { throw "Combat mismatch: $id roll $roll (expected $damage damage, $cost AP)" }
            $checks++
        }
    }
}
Write-Host "PASS: 99 variants; $checks deterministic damage/AP samples across vanilla and modified reports."
