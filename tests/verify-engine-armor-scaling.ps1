param(
    [Parameter(Mandatory=$true)][string]$Vanilla,
    [Parameter(Mandatory=$true)][string]$Modified,
    [Parameter(Mandatory=$true)][string]$Restored
)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
function Report($path){
    $j=Get-Content -LiteralPath $path -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq 'armor-scaling' -and $j.difficulty -eq 'Dominating' -and $j.results.Count -eq 31) "Invalid report $path"
    $j
}
$a=Report $Vanilla
$b=Report $Modified
$c=Report $Restored
Assert ((Get-FileHash $Vanilla).Hash -eq (Get-FileHash $Restored).Hash) 'Vanilla restoration failed.'
foreach($v in $a.results){
    $matches=@($b.results|Where-Object {$_.path -ceq $v.path -and $_.quality -eq $v.quality})
    Assert ($matches.Count -eq 1) "Missing or duplicate $($v.path)/$($v.quality)"
    $m=$matches[0]
    Assert (($v.raw|ConvertTo-Json -Depth 5 -Compress) -ceq ($m.raw|ConvertTo-Json -Depth 5 -Compress) -and $v.rawPenalty -eq $m.rawPenalty -and $v.visual -ceq $m.visual -and $v.provider -ceq $m.provider) "Stored armor changed: $($v.path)"
    if($v.quality -eq 0 -and $v.path -cne 'Armor\BlastSuit'){
        Assert (($v|ConvertTo-Json -Depth 8 -Compress) -ceq ($m|ConvertTo-Json -Depth 8 -Compress)) "Predefined control changed: $($v.path)"
        continue
    }
    $penalty=if($v.quality -eq 0){.25}elseif($v.definitionType -eq 'c5s'){$v.penalty}else{[Math]::Round($v.rawPenalty*.5,2)}
    Assert ([Math]::Abs($m.penalty-$penalty) -lt .00001) "Penalty mismatch: $($v.path)/$($v.quality) expected $penalty actual $($m.penalty)"
    Assert ($m.applied.Count -eq $v.applied.Count) "Unexpected damage types: $($v.path)"
    foreach($raw in $v.applied){
        $targets=@($m.applied|Where-Object type -ceq $raw.type)
        Assert ($targets.Count -eq 1) "Missing damage type: $($v.path) $($raw.type)"
        $target=$targets[0]
        $threshold=$raw.threshold;$resistance=$raw.resistance
        if($v.quality -gt 0){
            $threshold *= if($v.definitionType -eq 'bqu'){3}else{2}
            $resistance=[Math]::Min(1.0,$resistance*$(if($v.definitionType -eq 'c43'){2}else{1.5}))
        }elseif($raw.type -ceq 'Mechanical'){$threshold=50;$resistance=.65}
        Assert ($target.threshold -eq $threshold -and [Math]::Abs($target.resistance-$resistance) -lt .00001) "Defense mismatch: $($v.path)/$($v.quality) $($raw.type)"
        if($resistance -gt 0){
            $pattern=[regex]::Escape($raw.type)+': (\d+)%'+$(if($threshold -gt 0){' / '+$threshold+'\b'}else{''})
            Assert ($m.tooltip -match $pattern) "Missing tooltip defense: $($v.path) $($raw.type)"
            Assert ([Math]::Abs([int]$Matches[1]-$resistance*100) -le .51) "Tooltip resistance mismatch: $($v.path) $($raw.type)"
        }elseif($threshold -gt 0){Assert ($m.tooltip -match ([regex]::Escape($raw.type)+': '+$threshold+'\b')) "Tooltip threshold mismatch: $($v.path) $($raw.type)"}
    }
    if($penalty -gt 0){Assert ($m.tooltip -match 'Armor Penalty: (\d+)%') "Missing penalty tooltip: $($v.path)";Assert ([Math]::Abs([int]$Matches[1]-$penalty*100) -le .51) "Penalty tooltip mismatch: $($v.path)"}
    foreach($feature in @('Mechanical damage threshold increased by 200% against bullets and shotgun shells.','Mechanical damage threshold increased by 100% against bullets and shotgun shells.','Mechanical damage resistance and threshold increased by 100% against melee attacks.')){
        Assert ($v.tooltip.Contains($feature) -eq $m.tooltip.Contains($feature)) "Native armor modifier changed: $($v.path)"
    }
}
'PASS: 31 rows per report; generated armor multipliers, inherited slot settings, native damage types, tooltip, raw definitions and restored vanilla.'
