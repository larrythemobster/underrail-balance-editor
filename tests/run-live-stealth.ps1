#Requires -Version 7.4
[CmdletBinding()]
param([ValidateSet('vanilla','tuned')][string]$Mode="tuned",[switch]$NoFeat,
      [switch]$Rapid,[switch]$Attached,[switch]$Reload,[switch]$Crime,[switch]$Transitions,[string]$PluginPath='src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll')
# Development-only. Requires already built production and test runner DLLs
# and the prepared disposable test copy with its original weapon catalog.
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$base=Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
$copy=Get-Content (Join-Path $base 'active-gameplay-test.txt')
if(!(Split-Path $copy -Leaf).StartsWith('gameplay-test-') -or !(Split-Path $copy -Parent).Equals($base,[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected isolated copy'}
if(Get-Process underrail,BepInEx.NET.Framework.Launcher,UnderrailBalanceEditor -ErrorAction SilentlyContinue){throw 'Game or editor running'}
$out=Join-Path $base ('live-stealth-'+$Mode+'-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Force $out|Out-Null; Write-Host ('Reports: '+$out)
$cfg=Join-Path $copy 'BepInEx/config'
$plugins=Join-Path $copy 'BepInEx/plugins'
$plugin=Join-Path $plugins 'UnderrailBalance.Plugin.dll'
$runner=Join-Path $plugins 'EngineTestRunner.dll'
$marker=Join-Path $cfg 'underrailbalance.testing.engine.enable'
$backup=@{}
foreach($f in @(Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg')+@(Get-Item $plugin,$runner,$marker -ErrorAction SilentlyContinue)){$backup[$f.FullName]=[IO.File]::ReadAllBytes($f.FullName)}
$game=$null
try{
 Copy-Item $PluginPath $plugin -Force
 Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll $runner -Force
 Set-Content $marker 'local test'
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 if($Rapid -and $Mode -eq 'tuned'){
   $rules=@('schemaVersion=1','[category:pistol]','maximumRangeTiles=16')
   if($Attached){
     $rules+='baseAttackAp=15'
     $rules+='damagePercent=125'
     # Separate the deterministic AP charge from the random rapid-reloader refund.
     @('schemaVersion=1','attachmentRapidChancePercent=0')|Set-Content (Join-Path $cfg 'underrailbalance.gameplay.cfg') -Encoding ascii
     @('schemaVersion=1','dexterityApThreshold=0','dexterityApReduction=4')|Set-Content (Join-Path $cfg 'underrailbalance.progression.cfg') -Encoding ascii
     @('schemaVersion=1','rapidFireApPercent=125','rapidFireCooldown=1','gunslingerApReduction=2')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii
   }
   $rules|Set-Content (Join-Path $cfg 'underrailbalance.firearms.cfg') -Encoding ascii
   $zonesCfg=@('schemaVersion=1','zone.jye1=1','zone.jye2=2','zone.jye3=1','zone.jy1=0')
   if($Crime -or $Reload){$zonesCfg+='zone.stationalpha-level5=0'}
   $zonesCfg|Set-Content (Join-Path $cfg 'underrailbalance.zones.cfg') -Encoding ascii
 }elseif($Mode -eq 'tuned'){@('schemaVersion=1','interloperStealthPenalty=0','interloperRetainedMovement=40','snipeFiringDelayMs=0')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii}
 $session=[guid]::NewGuid().ToString('N')
 $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
 $seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
 if(!(Test-Path $seed)){throw 'Missing disposable seed'}
 New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
 Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
 function Start-IsolatedGame {
 $script:game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_RAPID_ATTACHED=$(if($Attached){'1'}else{'0'});UBE_STEALTH_HAS_FEAT=$(if($NoFeat){'0'}else{'1'});UBE_SNIPE_DELAY=$(if($Mode -eq 'tuned'){'0'}else{'4000'})} -WindowStyle Minimized -PassThru
 $ready=$false
 for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out 'save-root.json') 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith($sessionRoot,[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}}
 if(!$ready){throw 'Failed disposable save-root verification'}
 }
 Start-IsolatedGame
 function TestSuite($name,$label=$name){
   $r=& ./tests/engine-test.ps1 $name -GamePid $game.Id -ReportPath (Join-Path $out "$label.json")
   $j=$r|ConvertFrom-Json
   if(!$j.ok){throw "$name failed: $r"}
   return $j
 }
 if(!$Rapid){$null=TestSuite 'snipe-delay'}
 Start-Sleep -Seconds 12
 if($Rapid){
   $zones=TestSuite 'zone-check'
   $zones.results|Format-Table|Out-Host
   $expected=if($Mode -eq 'vanilla'){'2,0,0,1,2,2'}else{'1,2,1,0,2,1'}
   if(($zones.results.before -join ',') -ne '2,0,0,1,2,2' -or ($zones.results.effective -join ',') -ne $expected -or ($zones.results.level -join ',') -ne $expected -or $zones.results[0].other -ne 0){throw 'Zone control mismatch'}
 }
 $null=TestSuite 'super-campaign-load-seed'
 Start-Sleep -Seconds 12
 if($Rapid){
   if($Transitions){
     $step=0
     foreach($dest in 'main','prison','main','elevator'){
       $step++
       $move=TestSuite "zone-$dest" "move-$step"
       for($tick=0;$tick -lt 12;$tick++){
         Start-Sleep -Seconds 2
         $here=TestSuite 'zone-current' "arrival-$step-$tick"
         if($here.arrived -and $here.id -eq $move.id){break}
       }
       $here|ConvertTo-Json -Compress|Write-Host
       $expectedLevel=if($Mode -eq 'vanilla'){@{main=2;prison=0;elevator=0}[$dest]}else{@{main=1;prison=2;elevator=1}[$dest]}
       if(!$here.arrived -or $here.id -ne $move.id -or $here.level -ne $expectedLevel){throw "Transition failed: $dest"}
     }
     return
   }
   $setup=TestSuite 'rapid-setup'
   $setup|ConvertTo-Json -Compress|Write-Host
   if(($Reload -or $Crime) -and $Mode -eq 'tuned' -and $setup.control -ne 0){throw 'Loaded campaign zone override missing'}
   if($Reload){
     $null=TestSuite 'super-campaign-save'
     $save=Join-Path $sessionRoot 'Saves/super-string-campaign/info.dat'
     for($i=0;$i -lt 30 -and !(Test-Path $save);$i++){Start-Sleep -Seconds 1}
     if(!(Test-Path $save)){throw 'Save did not finish'}
     Start-Sleep -Seconds 3
     Stop-Process -Id $game.Id;$game.WaitForExit()
     Start-IsolatedGame
     Start-Sleep -Seconds 12
     $null=TestSuite 'super-campaign-load-result'
     Start-Sleep -Seconds 12
     $after=TestSuite 'rapid-resume' 'reloaded'
     $after|ConvertTo-Json -Compress|Write-Host
     if($after.combat -or $after.attackAp -ne $setup.attackAp -or $after.ammo -ne $setup.ammo -or $after.control -ne $setup.control -or $after.target -ne $setup.target){throw 'Campaign reload mismatch'}
     # After reload, the native positioning step cancels Rapid Fire against the
     # relocated test target with or without range overrides. Check restored state only.
     return
   }
   if($Crime){
     $reaction=TestSuite 'rapid-crime'
     $reaction|ConvertTo-Json -Compress|Write-Host
     if($reaction.before -eq 'a' -or ($reaction.after -eq 'a') -ne ($reaction.level -gt 0)){throw 'Indirect faction attribution mismatch'}
     # The planted device changes pathing near the target. Keep combat runs separate.
     return
   }
   $null=TestSuite 'rapid-open'
   for($i=0;$i -lt 15;$i++){
     Start-Sleep -Milliseconds 400
     $opening=TestSuite 'rapid-state' "opening-$i"
     if($opening.playerTurn -and $opening.action -eq 'c'){break}
   }
   if(!$opening.playerTurn -or $opening.ammo -ne ($setup.ammo-1) -or $opening.standing -ne 'a'){throw 'Opening shot or direct retaliation failed'}
   $initial=$opening
   foreach($attempt in 1,2){
   $shot=TestSuite 'rapid-shot' "rapid-shot-$attempt"
   $shot|ConvertTo-Json -Compress|Write-Host
   if($shot.ready -ne $true){throw 'Rapid Fire not available'}
   for($i=0;$i -lt 16;$i++){
     Start-Sleep -Milliseconds 400
     $state=TestSuite 'rapid-state' "rapid-$attempt-$i"
     if($state.action -eq 'c' -and $state.ammo -eq ($opening.ammo-3)){break}
   }
   $state|ConvertTo-Json -Compress|Write-Host
   $factor=if($Attached -and $Mode -eq 'tuned'){1.25}else{1.5}
   if(!$state.combat -or !$state.playerTurn -or $state.action -ne 'c' -or $state.ammo -ne ($opening.ammo-3) -or $state.ap -ne ($opening.ap-$shot.cost) -or $shot.cost -ne [Math]::Round($setup.attackAp*$factor)){throw 'Rapid Fire action, AP or ammunition mismatch'}
   if($Mode -eq 'tuned' -and ($shot.range -ne 16 -or [Math]::Abs($shot.accuracy-0.835) -gt .00001)){throw 'Modified range or accuracy mismatch'}
   if(($opening.health-$state.health) -ne $state.rapidDamage){throw 'HP loss differs from native defense results'}
   if($Mode -eq 'vanilla' -and !$Attached -and ($shot.range -ne 10 -or [Math]::Abs($shot.accuracy-0.736) -gt .00001)){throw 'Native range or accuracy mismatch'}
   $opening=$state
   }
   Write-Host "Rapid Fire net HP loss: $($initial.health-$state.health)"
   return
 }
 $setup=TestSuite 'live-stealth-setup'
 $setup|ConvertTo-Json -Compress|Write-Host
 Start-Sleep -Seconds 1
 $null=TestSuite 'live-stealth-shot'
 for($i=0;$i -lt 15;$i++){
    Start-Sleep -Milliseconds 500
    $state=TestSuite 'live-stealth-state' "state-$i"
    $state|ConvertTo-Json -Compress|Write-Host
    if($state.combat -and $state.playerTurn -and !$state.stealth -and $state.ammo -lt $setup.ammo){break}
 }
 if(!$state.combat -or !$state.playerTurn -or $state.stealth -or $state.ammo -ne ($setup.ammo-1) -or $state.action -ne 'c'){throw 'Did not observe completed opening shot'}
 $expectedMp=if($NoFeat){0}elseif($Mode -eq 'vanilla'){[Math]::Min(15,$state.maxMp)}else{[Math]::Min(40,$state.maxMp)}
 if($state.mp -ne $expectedMp -or $state.ap -ne ($state.maxAp-$setup.attackAp)){throw "Opening-shot point mismatch: AP $($state.ap), MP $($state.mp), expected MP $expectedMp"}
 Write-Host "PASS native ranged opening shot: MP $($state.mp); AP $($state.ap); ammunition consumed"
 $opening=$state
 $null=TestSuite 'live-stealth-followup'
 for($i=0;$i -lt 15;$i++){
    Start-Sleep -Milliseconds 500
    $state=TestSuite 'live-stealth-state' "followup-$i"
    if($state.action -eq 'c' -and $state.ammo -eq ($opening.ammo-1)){break}
 }
 $state|ConvertTo-Json -Compress|Write-Host
 if(!$state.combat -or !$state.playerTurn -or $state.stealth -or $state.ammo -ne ($opening.ammo-1) -or $state.ap -ne ($opening.ap-$setup.attackAp) -or $state.mp -ne [Math]::Max(0,$opening.mp-5)){throw 'Follow-up attack restored or lost points unexpectedly'}
 Write-Host 'PASS follow-up attack does not restore spent movement points'
}finally{
 if($game){$game.Refresh();if(!$game.HasExited){Stop-Process -Id $game.Id;$game.WaitForExit()}}
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 foreach($f in $plugin,$runner,$marker){if(!($backup.ContainsKey($f)) -and (Test-Path $f)){Remove-Item -LiteralPath $f}}
 foreach($k in $backup.Keys){[IO.File]::WriteAllBytes($k,$backup[$k])}
 foreach($k in $backup.Keys){if([Convert]::ToBase64String([IO.File]::ReadAllBytes($k)) -cne [Convert]::ToBase64String($backup[$k])){throw 'Restoration verification failed'}}
 Write-Host 'Restored isolated game plugin, runner and profiles.'
}