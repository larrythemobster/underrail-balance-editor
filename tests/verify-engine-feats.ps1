param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){
 if(!$r.ok -or $r.suite -ne 'feats' -or $r.storedCap -ne 20 -or @($r.cases).Count -ne 7 -or @($r.bonuses).Count -ne 8){throw 'Invalid feat report'}
}
if(($v.ripperRequirements -join '|') -cne 'Dexterity 10|Will 5|Melee or Throwing 50' -or ($m.ripperRequirements -join '|') -cne 'Dexterity 7|Will 4|Melee or Throwing 30' -or ($v.shieldRequirements -join '|') -cne 'Strength 8' -or ($m.shieldRequirements -join '|') -cne 'Strength 6' -or $v.ripperMinLevel -ne 8 -or $m.ripperMinLevel -ne 4 -or $v.shieldMinLevel -ne 1 -or $m.shieldMinLevel -ne 1 -or $v.expertiseDescription[0] -ne 20 -or $m.expertiseDescription[0] -ne 8){throw 'Feat text or level mismatch'}
$expected=@{vanilla=@($true,$true);reduced=@($true,$true);throwingAlternative=@($true,$true);dexBelow=@($false,$true);willBelow=@($false,$true);skillBelow=@($false,$true);strengthBelow=@($true,$false)}
foreach($name in $expected.Keys){
 $a=@($v.cases|Where-Object name -eq $name);$b=@($m.cases|Where-Object name -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing case $name"}
 $original=$name -eq 'vanilla'
 if($a[0].ripper -ne $original -or $a[0].shieldArm -ne $original -or $b[0].ripper -ne $expected[$name][0] -or $b[0].shieldArm -ne $expected[$name][1]){throw "Eligibility mismatch $name"}
}
foreach($level in 1,5,15,30){
 foreach($ranged in $false,$true){
  $a=@($v.bonuses|Where-Object {$_.level -eq $level -and $_.ranged -eq $ranged});$b=@($m.bonuses|Where-Object {$_.level -eq $level -and $_.ranged -eq $ranged})
  if($a.Count -ne 1 -or $b.Count -ne 1){throw 'Missing attack case'}
  foreach($pair in @(@($a[0],20),@($b[0],8))){
   $row=$pair[0];$cap=$pair[1]
   if($row.bonus -ne [Math]::Min($level,$cap) -or $row.withFeat-$row.withoutFeat -ne $row.bonus){throw "Expertise mismatch $level/$ranged"}
  }
 }
 Write-Host "PASS Expertise level $level : $([Math]::Min($level,20)) -> $([Math]::Min($level,8))"
}
Write-Host 'PASS: Ripper and Shield Arm requirements, all seven eligibility cases, level metadata, Expertise description and sixteen level/attack comparisons.'
