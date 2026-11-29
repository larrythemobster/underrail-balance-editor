param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[switch]$Individual)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
$expected=@{charons=@(37,74);credits=@(13,26);standardAmmo=@(20,30);specialAmmo=@(20,20);hypo=@(5,10);bandageCap=@(800,999);food=@(3,6);notLootable=@(37,37);autoEquip=@(37,37);plot=@(1,1)}
if($Individual){
 $expected.charons=@(37,50);$expected.standardAmmo=@(20,18);$expected.bandageCap=@(800,999);$expected.food=@(3,3)
}
if(!$v.ok -or !$m.ok -or $v.suite -ne 'loot' -or $m.suite -ne 'loot' -or $v.patchEnabled -or !$m.patchEnabled){throw 'Invalid loot report or missing production patch'}
foreach($report in @($v,$m)){if(@($report.results).Count -ne $expected.Count){throw 'Unexpected loot case count'}}
foreach($name in $expected.Keys){
 $a=@($v.results|Where-Object name -eq $name);$b=@($m.results|Where-Object name -eq $name)
 if($a.Count -ne 1 -or $b.Count -ne 1){throw "Missing or duplicate $name"}
 $a=$a[0];$b=$b[0];$original=$expected[$name][0];$modified=$expected[$name][1]
 foreach($row in @($a,$b)){
  foreach($key in 'original','native','character','noContainer'){if($row.$key -ne $original){throw "Scope or template mismatch: $name $key"}}
 }
 if($a.container -ne $original -or $a.repeat -ne $original -or $b.container -ne $modified -or $b.repeat -ne $modified){throw "Quantity or repeat mismatch: $name"}
 Write-Host "PASS $name : $original -> $modified"
}
Write-Host 'PASS: ten native-generation cases, unchanged non-container contexts, repeated generation and stack caps.'
