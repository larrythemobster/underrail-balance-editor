param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
foreach($r in @($v,$m)){
 if(!$r.ok -or $r.suite -ne 'stock' -or $r.acceptedId -cne 'currency.sc' -or $r.unacceptedId -cne 'currency.sgs' -or @($r.shipments).Count -ne 2 -or $r.storedAccepted -ne 37 -or $r.storedUnaccepted -ne 13 -or $r.remaining -ne 1){throw 'Stock identity or backing-value regression'}
}
foreach($pair in @(@($v,37,4),@($m,74,6))){
 $r=$pair[0];$coins=$pair[1];$finite=$pair[2]
 foreach($shipment in $r.shipments){
  if($shipment.'currency.sc' -ne $coins -or $shipment.'currency.sgs' -ne 13 -or $shipment.weapon -ne 1){throw 'Shipment quantity regression'}
 }
 $expected=@($finite,-1,0,$finite)
 foreach($table in @($r.demand,$r.rebuild)){
  if(@($table).Count -ne 4){throw 'Unexpected demand count'}
  for($i=0;$i -lt 4;$i++){if($table[$i] -ne $expected[$i]){throw "Demand mismatch at $i"}}
 }
}
Write-Host 'PASS: accepted currency 37 -> 74; unaccepted currency 13 and weapon 1 unchanged; two identical generations.'
Write-Host 'PASS: finite demand 4 -> 6; unlimited/zero preserved; depleted demand not rescaled on read; rebuild does not compound.'
