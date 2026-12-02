param([Parameter(Mandatory=$true)][string]$ReportDirectory)
$ErrorActionPreference='Stop'
function Read($name){$r=Get-Content (Join-Path $ReportDirectory $name) -Raw|ConvertFrom-Json;if(!$r.ok){throw "Invalid report $name"};return $r}
$b=Read 'before.json'
$a=Read 'after.json'
$r=Read 'reload.json'
$gone=@($b.rows|Where-Object id -notin $a.rows.id)
$added=@($a.rows|Where-Object id -notin $b.rows.id)
$parts=@('Pistol Frame: Hawker','5mm Firearm Barrel','Laser Sight','Extended Magazine','Rapid Reloader','Smart Module','Silencer')
if($gone.Count -ne 7 -or $added.Count -ne 1 -or $added[0].components.Count -ne 7 -or (Compare-Object $gone.name $parts) -or (Compare-Object $added[0].components $parts)){throw 'Live craft inventory delta incorrect'}
if(Compare-Object ($a.rows|ConvertTo-Json -Depth 6) ($r.rows|ConvertTo-Json -Depth 6)){throw 'Campaign reload inventory mismatch'}
$s=Read 'modified-save-root.json'
if($s.steamManagerConnected -ne $false -or $s.root -notlike '*BepInEx*test-game-data*Saves'){throw 'Disposable save isolation failed'}
'PASS: live inventory consumption (7 inputs -> 1 item), all 5 enhancements, campaign reload inventory unchanged, isolated save root.'
