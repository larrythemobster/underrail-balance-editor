param([Parameter(Mandatory=$true)][string]$Vanilla,[Parameter(Mandatory=$true)][string]$Modified,[Parameter(Mandatory=$true)][string]$Restored)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$v=Get-Content -LiteralPath $Vanilla -Raw|ConvertFrom-Json
$m=Get-Content -LiteralPath $Modified -Raw|ConvertFrom-Json
if((Get-FileHash -LiteralPath $Vanilla).Hash -ne (Get-FileHash -LiteralPath $Restored).Hash){throw 'Reset differs'}
foreach($r in @($v,$m)){if(!$r.ok -or $r.suite -ne 'merchant-direct' -or $r.results.Count -ne 5){throw 'Invalid merchant report'}}
foreach($a in $v.results){
 $rows=@($m.results|Where-Object id -ceq $a.id);if($rows.Count -ne 1){throw 'Missing merchant'};$b=$rows[0]
 $buy=.6;$sell=1.4;$restock=45;$currency=74;$demand=6
 if($a.id -eq 'bigbret'){$buy=.8;$sell=1.2;$restock=30;$currency=56;$demand=8}
 if($a.id -like '*travelingmerchants*'){$buy=1;$restock=15}
 if($a.original -ne $b.original -or $b.restock -ne $restock){throw "Restock mismatch $($a.id)"}
 if([math]::Abs($b.economy.results[0].factor-$a.economy.results[0].factor*$buy) -gt .0001 -or [math]::Abs($b.economy.results[1].factor-$a.economy.results[1].factor*$sell) -gt .0001 -or [math]::Abs($b.economy.skilledBuyFactor-$a.economy.skilledBuyFactor*$buy) -gt .0001){throw "Price mismatch $($a.id)"}
 foreach($i in 0,1){if($b.economy.results[$i].currency -ne $a.economy.results[$i].currency -or $b.economy.results[$i].mixed -ne ($b.economy.results[$i].weapon+$b.economy.results[$i].currency)){throw 'Currency valuation mismatch'}}
 foreach($shipment in $b.stock.shipments){if($shipment.'currency.sc' -ne $currency -or $shipment.'currency.sgs' -ne 13 -or $shipment.weapon -ne 1){throw "Shipment mismatch $($a.id)"}}
 if($b.stock.storedAccepted -ne 37 -or $b.stock.storedUnaccepted -ne 13 -or $b.stock.remaining -ne 1 -or ($b.stock.demand -join ',') -ne "$demand,-1,0,$demand" -or ($b.stock.rebuild -join ',') -ne "$demand,-1,0,$demand"){throw "Demand mismatch $($a.id)"}
 Write-Host "PASS $($a.id): prices, restock, accepted currency, demand, preserved templates"
}
Write-Host 'PASS: 5 merchant contexts, global fallback, store overrides and byte-identical reset.'
