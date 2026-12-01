param(
    [Parameter(Mandatory)][string]$Vanilla,
    [Parameter(Mandatory)][string]$Modified,
    [Parameter(Mandatory)][string]$Restored
)
$ErrorActionPreference = 'Stop'
function Assert($Condition, $Message) { if (-not $Condition) { throw $Message } }
function Read-Report($Path) { Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json }
$a = Read-Report $Vanilla
$b = Read-Report $Modified
Assert ((Get-FileHash $Vanilla).Hash -eq (Get-FileHash $Restored).Hash) 'Restored report differs from vanilla.'
foreach ($r in @($a,$b)) {
    Assert ($r.ok -and $r.suite -eq 'feat-effects' -and $r.difficulty -eq 'Dominating') 'Wrong report suite or difficulty.'
    Assert ($r.gunslinger.Count -eq 8) 'Expected eight Gunslinger weapon cases.'
}
Assert ($a.sprint.movement -eq 30 -and $a.sprint.duration -eq 7000 -and $a.sprint.cooldown -eq 50000) 'Vanilla Sprint mismatch.'
Assert ($b.sprint.movement -eq 55 -and $b.sprint.duration -eq 12000 -and $b.sprint.cooldown -eq 20000) 'Modified Sprint mismatch.'
Assert (($b.sprint.description -join ',') -eq '55,3 turns,4 turns') 'Sprint description mismatch.'
Assert ($a.packRathound.capacity -eq 50 -and $b.packRathound.capacity -eq 90 -and $b.packRathound.description[0] -eq 90) 'Pack Rathound mismatch.'
Assert ($a.nimble.penalty -eq -0.15 -and $a.nimble.dodge -eq 0.15 -and $a.nimble.evasion -eq 0.15) 'Vanilla Nimble mismatch.'
Assert ($b.nimble.penalty -eq -0.25 -and $b.nimble.dodge -eq 0.4 -and $b.nimble.evasion -eq 0.4 -and ($b.nimble.description -join ',') -eq '25,40') 'Modified Nimble mismatch.'
foreach ($v in $a.gunslinger) {
    $m = @($b.gunslinger | Where-Object path -eq $v.path)
    Assert ($m.Count -eq 1) "Missing or duplicate weapon: $($v.path)"
    $m = $m[0]
    $original = $v.subtype -eq 'Pistol_5'
    $enabled = $v.category -in @('b','c','d','e','f')
    $oldAp = if ($original) { 3 } else { 0 }
    $newAp = if ($enabled) { 5 } else { 0 }
    $oldInit = if ($original) { 7 } else { 0 }
    $newInit = if ($enabled) { 12 } else { 0 }
    Assert ($v.beforeAp -eq $m.beforeAp -and $v.beforeInitiative -eq $m.beforeInitiative) "Unrelated base value changed: $($v.path)"
    Assert (($v.beforeAp - $v.afterAp) -eq $oldAp -and ($v.afterInitiative - $v.beforeInitiative) -eq $oldInit) "Vanilla Gunslinger mismatch: $($v.path)"
    Assert (($m.beforeAp - $m.afterAp) -eq $newAp -and ($m.afterInitiative - $m.beforeInitiative) -eq $newInit) "Modified Gunslinger mismatch: $($v.path)"
    if ($enabled) {
        Assert ($m.effectCount -eq 2 -and ($m.apCategories -join ',') -eq $m.category) "Wrong effect filter: $($m.path)"
    } else { Assert ($m.effectCount -eq 0 -and $m.apCategories.Count -eq 0) "Unexpected effect: $($m.path)" }
}
foreach ($key in @('actions','sharpshooter','sharpshooterDescription','recklessnessDescription','recklessnessEffects','originalSharpshooter')) {
    Assert ((ConvertTo-Json -InputObject $a.$key -Depth 10 -Compress) -ceq (ConvertTo-Json -InputObject $b.$key -Depth 10 -Compress)) "Unrelated feat changed: $key"
}
Write-Host 'PASS: Sprint, Pack Rathound, Nimble, eight Gunslinger cases, unrelated feats and byte-identical restoration.'
