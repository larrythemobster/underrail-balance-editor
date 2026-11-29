param(
    [Parameter(Mandatory)][string]$Vanilla,
    [Parameter(Mandatory)][string]$Modified,
    [Parameter(Mandatory)][string]$Restored
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$baseline = Get-Content -Raw -LiteralPath $Vanilla | ConvertFrom-Json
$custom = Get-Content -Raw -LiteralPath $Modified | ConvertFrom-Json
$reset = Get-Content -Raw -LiteralPath $Restored | ConvertFrom-Json
foreach ($report in $baseline,$custom,$reset) {
    if (!$report.ok -or $report.suite -ne 'item-weight' -or $report.results.Count -ne 6) { throw 'Incomplete item weight report.' }
}
if ($baseline.carried -ne 0 -or $custom.carried -ne 21 -or $reset.carried -ne $baseline.carried) {
    throw "Unexpected carried weight: $($baseline.carried) / $($custom.carried) / $($reset.carried)"
}
$changedCases = @{
    ammo = @{ vanilla = 0.4; custom = 7; tooltip = 'Weight: 7.00 (0.35)' }
    medicine = @{ vanilla = 0.3; custom = 8.25; tooltip = 'Weight: 8.25 (2.75)' }
    equipped = @{ vanilla = 0.2; custom = 6; tooltip = 'Weight: 6.00' }
}
foreach ($row in $baseline.results) {
    $mod = $custom.results | Where-Object name -CEQ $row.name
    $again = $reset.results | Where-Object name -CEQ $row.name
    if (($row | ConvertTo-Json -Compress) -cne ($again | ConvertTo-Json -Compress)) { throw "Original weight not restored: $($row.name)" }
    if ($row.single -ne $mod.single -or $row.total -ne $mod.total -or $row.value -ne $mod.value -or $row.inventory -ne $mod.inventory) { throw "Underlying item changed: $($row.name)" }
    if ($changedCases.ContainsKey($row.name)) {
        $expected = $changedCases[$row.name]
        if ([Math]::Abs($row.inventory - $expected.vanilla) -gt 0.000001 -or $mod.carried -ne [Math]::Floor($expected.custom) -or
            $null -eq $mod.tooltip -or !$mod.tooltip.StartsWith($expected.tooltip+'  Value:',[StringComparison]::Ordinal)) {
            throw "Wrong carried or tooltip weight: $($row.name), $($mod.carried), $($mod.tooltip)"
        }
    } elseif (($row | ConvertTo-Json -Compress) -cne ($mod | ConvertTo-Json -Compress)) { throw "Unconfigured item changed: $($row.name)" }
}
'PASS: native item tooltip, inventory and equipped weight, untouched control items and exact vanilla restoration.'
