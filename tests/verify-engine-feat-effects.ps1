param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored,[switch]$WeaponSelection)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Restored report differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'feat-effects' -or $r.actions.Count -ne 3 -or ($r.sharpshooter.Count -notin 10,16) -or [math]::Abs($r.originalSharpshooter-.3) -gt .0001){throw 'Invalid report'}}
$expected=@{avk=@(15000,10000,$null,$null);elo=@(10000,20000,1.5,1.25);cld=@(5000,15000,.5,.75)}
foreach($a in $v.actions){
 $b=@($m.actions|Where-Object feat -ceq $a.feat)
 if($b.Count -ne 1){throw 'Missing action'};$b=$b[0];$e=$expected[$a.feat]
 if($a.duration -ne $e[0] -or $b.duration -ne $e[1] -or $a.cost -ne $e[2] -or $b.cost -ne $e[3]){throw "Action mismatch $($a.feat)"}
 Write-Host "PASS $($a.feat): cooldown $($a.duration) -> $($b.duration)"
}
if(($m.actions|Where-Object feat -eq avk).description[0] -ne '2 turns' -or (($m.actions|Where-Object feat -eq elo).description -join ',') -ne '3,125,4 turns' -or (($m.actions|Where-Object feat -eq cld).description -join ',') -ne '75,3 turns'){throw 'Description mismatch'}
foreach($a in $v.sharpshooter){
 $b=@($m.sharpshooter|Where-Object {$_.path -ceq $a.path -and $_.focused -eq $a.focused})
 if($b.Count -ne 1){throw 'Missing weapon case'};$b=$b[0]
 $native=($a.category -eq 'a' -and ($a.focused -or $a.subtype -in 'Pistol_5','Pistol_762','Pistol_9','Pistol_44')) -or ($a.category -in 'd','f' -and $a.focused)
 $eligible=$native -or ($a.subtype -like 'AssaultRifle_*' -and $a.focused)
 if($WeaponSelection){$eligible=$a.focused -and ($a.category -in 'b','c','e','f')}
 $originalBonus=if($native){.3}else{0};$modifiedBonus=if($eligible){.45}else{0}
 if($a.category -cne $b.category -or $a.subtype -cne $b.subtype -or [math]::Abs($a.bonus-$originalBonus) -gt .0001 -or [math]::Abs($b.bonus-$modifiedBonus) -gt .0001){throw "Sharpshooter eligibility mismatch $($a.path)"}
}
if(($v.sharpshooterDescription -join ',') -ne '30' -or ($m.sharpshooterDescription -join ',') -ne '45' -or ($v.recklessnessDescription -join ',') -ne '7,3' -or ($m.recklessnessDescription -join ',') -ne '12,5' -or $m.recklessnessEffects[0] -notmatch '12%' -or $m.recklessnessEffects[1] -notmatch '5\.00%' -or $m.recklessnessEffects[2] -notmatch '5\.00%'){throw 'Feat effect mismatch'}
Write-Host 'PASS: nine feat settings, cooldown construction, AP factors, native effect objects, weapon/focus cases and byte-identical reset.'
