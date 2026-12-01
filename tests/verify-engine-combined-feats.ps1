param([Parameter(Mandatory=$true)][string]$ReportDirectory)
$ErrorActionPreference='Stop'
function Assert($condition,$message){if(!$condition){throw $message}}
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
foreach($stage in 'vanilla','modified','restored'){
    $save=Get-Content (Join-Path $ReportDirectory "$stage-save-root.json") -Raw|ConvertFrom-Json
    $prefix=Join-Path $copy 'BepInEx/test-game-data'
    Assert ($save.ok -and $save.steamManagerConnected -eq $false -and $save.root.StartsWith($prefix+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) "Isolation check failed: $stage"
    $j=Get-Content (Join-Path $ReportDirectory "$stage-feats.json") -Raw|ConvertFrom-Json
    Assert ($j.ok -and $j.suite -eq 'combined-feats' -and $j.difficulty -eq 'Dominating' -and $j.weapons.Count -eq 12 -and $j.armor.Count -eq 9) "Invalid report: $stage"
    foreach($r in $j.weapons){
        if($stage -eq 'modified'){
            $baseAp=if($r.name -eq 'ak'){20}else{20-3*(($r.dex-5)/5)}
            $reduction=if($r.name -eq 'Jackknife'){0}else{5}
        }else{
            $baseAp=switch($r.name){
                beretta99 {switch($r.dex){5{13}10{11}15{9}}}
                mp5 {switch($r.dex){5{14}10{11}15{9}}}
                ak {13}
                Jackknife {switch($r.dex){5{8}10{6}15{5}}}
            }
            $reduction=if($r.name -eq 'beretta99'){3}else{0}
        }
        $effects=if($reduction -gt 0){2}else{0}
        Assert ($r.before -eq $baseAp -and $r.after -eq ($baseAp-$reduction) -and $r.effects -eq $effects) "AP or feat mismatch: $stage/$($r.name)/$($r.dex)"
    }
    foreach($r in $j.armor){
        $before=if($stage -eq 'modified'){switch($r.name){'Leather armor'{.05}'Metal armor'{.32}'BlastSuit'{.25}}}else{switch($r.name){'Leather armor'{.1}'Metal armor'{.65}'BlastSuit'{.95}}}
        $reduction=if($stage -eq 'modified'){.2}else{.15}
        $after=$before-$reduction
        $defense=if($after -le 0){if($stage -eq 'modified'){140}else{115}}else{100}
        Assert ([Math]::Abs($r.before-$before) -lt .00001 -and [Math]::Abs($r.after-$after) -lt .00001 -and $r.dodge -eq $defense -and $r.evasion -eq $defense) "Nimble mismatch: $stage/$($r.name)/$($r.condition)"
    }
}
Assert ((Get-FileHash (Join-Path $ReportDirectory 'vanilla-feats.json')).Hash -eq (Get-FileHash (Join-Path $ReportDirectory 'restored-feats.json')).Hash) 'Restoration mismatch'
'PASS: 63 combined feat cases and three isolated save/Steam manager checks.'
