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
$maxLevel = if ($baseline.expedition) { 30 } else { 25 }
foreach ($report in $baseline,$custom,$reset) {
    if (!$report.ok -or $report.suite -ne 'progression' -or $report.expedition -ne $baseline.expedition -or $report.results.Count -ne $maxLevel) {
        throw 'Incomplete progression report or mismatched game editions.'
    }
}
for ($level = 1; $level -le $maxLevel; $level++) {
    $normal = $baseline.results[$level - 1]
    $changed = $custom.results[$level - 1]
    $resetRow = $reset.results[$level - 1]
    if ($normal.level -ne $level -or $changed.level -ne $level -or $resetRow.level -ne $level) { throw "Missing level $level." }
    if ($level -eq 1) {
        $vanillaPoints = 5,120,2,0
        $customPoints = 8,144,3,0
    } else {
        $vanillaPoints = @([int]($level -lt 25 -and $level % 4 -eq 0),40,[int]($level % 2 -eq 0),0)
        $customPoints = @((2 * [int]($level -lt 25 -and $level % 3 -eq 0)),55,(2 * [int]($level % 4 -eq 0)),0)
        if ($baseline.expedition -and $level -ge 16) {
            $vanillaPoints[3] = if ($level -eq 17) { 2 } else { 1 }
            $customPoints[3] = 2 * [int]($level % 2 -eq 0)
        }
    }
    if (($normal.points -join ',') -ne ($vanillaPoints -join ',') -or ($changed.points -join ',') -ne ($customPoints -join ',')) {
        throw "Wrong awards at level ${level}: $($normal.points) / $($changed.points)"
    }
    if ($level -le 4) {
        if ($normal.skillCap -ne 15 + ($level - 1) * 5 -or $changed.skillCap -ne 18 + ($level - 1) * 7) { throw "Wrong skill cap at level $level." }
        if ($level -eq 1 -and ($normal.attributeCap -ne 10 -or $changed.attributeCap -ne 11)) { throw 'Wrong starting attribute cap.' }
        if (($level -eq 4 -and $normal.attributeCap -ne 99) -or ($level -eq 3 -and $changed.attributeCap -ne 99)) { throw 'Changed attribute cap after creation.' }
    }
    if ($normal.xp -ne $changed.xp) { throw "Changed XP at level $level." }
    if (($normal | ConvertTo-Json -Compress) -ne ($resetRow | ConvertTo-Json -Compress)) { throw "Reset did not restore level $level." }
}
"PASS: $maxLevel levels, native allocation limits, unchanged XP and exact vanilla restoration. Expedition: $($baseline.expedition)."
