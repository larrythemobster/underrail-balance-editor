param([Parameter(Mandatory=$true)][string]$LogPath)
$ErrorActionPreference = 'Stop'
# This verifies the specific catalog-test profile documented in docs/firearm-rules.md.
$rows = @(Select-String -LiteralPath $LogPath -Pattern 'CATALOG .* stored=' | ForEach-Object { $_.Line })
if ($rows.Count -ne 33) { throw "Expected 33 recipe outputs; got $($rows.Count)." }
$models = @{}
$subtypes = @{}
foreach ($line in $rows) {
    if ($line -notmatch 'subtype=(\S+) model=(\S+) stored=(\d+)-(\d+) Mechanical AP=(\d+) tooltip=Damage: (\d+)-(\d+) \(Mechanical\).*?Base action points: (\d+) AP') {
        throw "Unparsed catalog row: $line"
    }
    $type = $Matches[1]
    $model = $Matches[2]
    $min = [int]$Matches[3]
    $max = [int]$Matches[4]
    $ap = [int]$Matches[5]
    $shownMin = [int]$Matches[6]
    $shownMax = [int]$Matches[7]
    $shownAp = [int]$Matches[8]
    $percent = 125
    if ($type -eq 'Pistol_5') { $percent = 175; $ap = 10 }
    elseif ($type -like 'Pistol_*') { $ap = 14 }
    if ($shownMin -ne [Math]::Round($min*$percent/100,0,[MidpointRounding]::AwayFromZero) -or
        $shownMax -ne [Math]::Round($max*$percent/100,0,[MidpointRounding]::AwayFromZero) -or
        $shownAp -ne $ap) { throw "Unexpected stats: $model" }
    if ($models.ContainsKey($model)) { throw "Duplicate recipe model key: $model" }
    $models[$model] = $true
    $subtypes[$type] = $true
}
$expected = 'Pistol_5','Pistol_762','Pistol_9','Pistol_44','Smg_5','Smg_762','Smg_86','AssaultRifle_762','AssaultRifle_86','AssaultRifle_9','Sniper_762','Sniper_86','Sniper_127'
if ($subtypes.Count -ne $expected.Count -or @($expected | Where-Object { !$subtypes.ContainsKey($_) }).Count -ne 0) {
    throw 'Unexpected subtype coverage.'
}
Write-Host "Verified $($rows.Count) unique recipe outputs across $($subtypes.Count) subtypes."
