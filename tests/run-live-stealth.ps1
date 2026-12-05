#Requires -Version 7.4
[CmdletBinding()]
param([ValidateSet('vanilla','tuned')][string]$Mode="tuned",[switch]$NoFeat)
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
 Copy-Item src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll $plugin -Force
 Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll $runner -Force
 Set-Content $marker 'local test'
 foreach($f in Get-ChildItem $cfg -Filter 'underrailbalance.*.cfg'){Remove-Item -LiteralPath $f.FullName}
 if($Mode -eq 'tuned'){@('schemaVersion=1','interloperStealthPenalty=0','interloperRetainedMovement=40','snipeFiringDelayMs=0')|Set-Content (Join-Path $cfg 'underrailbalance.feats.cfg') -Encoding ascii}
 $session=[guid]::NewGuid().ToString('N')
 $sessionRoot=Join-Path $copy ('BepInEx/test-game-data/'+$session)
 $seed=Join-Path $copy 'BepInEx/test-game-data/8fbcbc0e0d71476292ed1863c32eb0e5/Saves/quicksave'
 if(!(Test-Path $seed)){throw 'Missing disposable seed'}
 New-Item -ItemType Directory -Force (Join-Path $sessionRoot 'Saves')|Out-Null
 Copy-Item -LiteralPath $seed -Destination (Join-Path $sessionRoot 'Saves/super-seed') -Recurse
 $game=Start-Process (Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe') -WorkingDirectory $copy -Environment @{UBE_DISPOSABLE_SESSION=$session;UBE_STEALTH_HAS_FEAT=$(if($NoFeat){'0'}else{'1'});UBE_SNIPE_DELAY=$(if($Mode -eq 'tuned'){'0'}else{'4000'})} -WindowStyle Minimized -PassThru
 $ready=$false
 for($i=0;$i -lt 18;$i++){Start-Sleep -Seconds 2;try{$r=& ./tests/engine-test.ps1 save-root -GamePid $game.Id -ReportPath (Join-Path $out 'save-root.json') 2>$null;$j=$r|ConvertFrom-Json;if($j.ok -and $j.steamManagerConnected -eq $false -and $j.root.StartsWith($sessionRoot,[StringComparison]::OrdinalIgnoreCase)){$ready=$true;break}}catch{}}
 if(!$ready){throw 'Failed disposable save-root verification'}
 function TestSuite($name,$label=$name){
   $r=& ./tests/engine-test.ps1 $name -GamePid $game.Id -ReportPath (Join-Path $out "$label.json")
   $j=$r|ConvertFrom-Json
   if(!$j.ok){throw "$name failed: $r"}
   return $j
 }
 $null=TestSuite 'snipe-delay'
 Start-Sleep -Seconds 12
 $null=TestSuite 'super-campaign-load-seed'
 Start-Sleep -Seconds 12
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