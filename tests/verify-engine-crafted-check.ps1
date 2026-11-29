param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'crafted-check' -or @($r.results).Count -ne 59){throw 'Invalid crafted report'}}
$exact=0
foreach($a in $v.results){
 $matches=@($m.results|Where-Object key -ceq $a.key);if($matches.Count -ne 1){throw "Missing $($a.key)"}
 $b=$matches[0]
 $isExact=$a.visual -cmatch '^(crossbow\.1$|shotgun\.1\.1$|energyPistol\.1\.2\.|chemicalPistol\.1\.2\.|lmg\.tango\.\d+\.9$|minigun\.barbarian\.|grenadeLauncher\.mangonel\.\d+\.short$|rocketLauncher\.sting\.|sledgehammer\.1$)'
 $percent=if($isExact){$exact++;200}else{150}
 $ap=if($isExact){13}else{17}
 if($a.subtype -cne $b.subtype -or $a.visual -cne $b.visual -or $a.storedDamage -cne $b.storedDamage -or $a.storedAp -ne $b.storedAp -or $a.calculatedAp -ne $a.storedAp -or $b.calculatedAp -ne $ap){throw "AP or raw mismatch $($a.key)"}
 $ranges=$a.storedDamage -split ' \| '
 foreach($range in $ranges){
  if($range -notmatch '^(\d+)-(\d+) (.+)$'){throw "Bad raw damage $range"}
  $lo=[int]$Matches[1];$hi=[int]$Matches[2];$type=$Matches[3]
  $ml=[Math]::Round($lo*$percent/100.0,[MidpointRounding]::AwayFromZero);$mh=[Math]::Round($hi*$percent/100.0,[MidpointRounding]::AwayFromZero)
  $expected=if($ranges.Count -eq 1){"Damage: $ml-$mh ($type)"}else{"${type}: $ml-$mh"}
  if(!$b.tooltip.Contains($expected)){throw "Damage mismatch $($a.key): $expected"}
 }
 if(!$b.tooltip.Contains("Base action points: $ap AP")){throw "Tooltip AP mismatch $($a.key)"}
}
if($exact -ne 11){throw 'Wrong exact case count'}
Write-Host 'PASS: 59 crafted configurations; 11 exact override and 48 inherited cases; tooltip, native base AP and original definitions.'
