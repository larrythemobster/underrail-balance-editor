param(
    [Parameter(Mandatory=$true)][ValidateScript({$_ -cmatch '^random-encounter-(scan-\d+|roll-[A-Za-z0-9_.-]+)$' -or $_ -cin @('rapid-setup','rapid-crime','rapid-resume','rapid-shot','rapid-open','rapid-state','zone-check','zone-main','zone-prison','zone-elevator','zone-current','ping','save-root','weapons','combat','matrix','stats','range','actions','economy','restock','stock','loot','crafting','materials','melee','feats','feat-effects','catalog','item-catalog','item-weight','item-value','named','expanded','crafted-check','weapon-attributes','knife-energy-attributes','energy-power','combat-attributes','combined-feats','bullet-time','world-fragments','random-encounters','random-encounter-roll','client-feedback','final-regression','quality-regression','combined-attachment-ap','attachment-regression','super-string','sight-power','enemy-defense','enemy-defense-attack','retrofit-transaction','existing-weapon-survey','named-matrix','existing-weapon-retrofit','existing-weapon-inventory','snipe-delay','live-stealth-setup','live-stealth-shot','live-stealth-followup','live-stealth-state','live-knife-energy-setup','live-knife-energy-attack','live-knife-energy-state','retrofit-ui','retrofit-visual-demo','retrofit-visual-current','retrofit-visual-classic','retrofit-visual-small','retrofit-visual-large','retrofit-visual-huge','retrofit-inventory','super-campaign-load-seed','super-campaign-load-result','super-campaign-save','super-campaign-seed','super-campaign-inventory','attribute-enhancements','live-craft-seed','live-craft-inventory','balance-catalog','recipe-actor-catalog','equipment-costs','progression','fishing','psi-catalog','psi-damage','merchant-direct','armor','armor-scaling','armor-scaling-core','armor-interactions','dominating-ping','dominating-save-root','dominating-weapons','dominating-combat','dominating-matrix','dominating-stats','dominating-range','dominating-actions','dominating-economy','dominating-restock','dominating-stock','dominating-loot','dominating-crafting','dominating-materials','dominating-melee','dominating-feats','dominating-feat-effects','dominating-catalog','dominating-item-catalog','dominating-item-weight','dominating-item-value','dominating-named','dominating-expanded','dominating-crafted-check','dominating-weapon-attributes','dominating-combat-attributes','dominating-combined-feats','dominating-bullet-time','dominating-client-feedback','dominating-final-regression','dominating-quality-regression','dominating-combined-attachment-ap','dominating-attachment-regression','dominating-super-string','dominating-sight-power','dominating-attribute-enhancements','dominating-balance-catalog','dominating-recipe-actor-catalog','dominating-equipment-costs','dominating-progression','dominating-fishing','dominating-psi-catalog','dominating-psi-damage','dominating-merchant-direct','dominating-armor','dominating-armor-scaling','dominating-armor-scaling-core','dominating-armor-interactions')})][string]$Suite,
    [int]$GamePid,
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
if (!$GamePid) {
    $base = Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor'
    $copy = Get-Content (Join-Path $base 'active-gameplay-test.txt')
    $launcher = Join-Path $copy 'BepInEx.NET.Framework.Launcher.exe'
    $matches = @(Get-Process -Name BepInEx.NET.Framework.Launcher -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $launcher })
    if ($matches.Count -ne 1) { throw 'Expected one isolated test game. Specify -GamePid if needed.' }
    $GamePid = $matches[0].Id
}
$pipe = [IO.Pipes.NamedPipeClientStream]::new('.', "UnderrailBalanceTest-$GamePid", [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)
try {
    $pipe.Connect(5000)
    $bytes = [Text.Encoding]::UTF8.GetBytes("$Suite" + [char]10)
    $pipe.Write($bytes, 0, $bytes.Length)
    $reader = [IO.StreamReader]::new($pipe)
    $task = $reader.ReadLineAsync()
    if (!$task.Wait(22000)) { throw 'Test response timed out.' }
    if (!$task.Result) { throw 'No test response.' }
    $result = $task.Result | ConvertFrom-Json
    if ($ReportPath) { $task.Result | Set-Content -LiteralPath $ReportPath -Encoding utf8 }
    $result | ConvertTo-Json -Depth 12
    if (!$result.ok) { exit 1 }
} finally { $pipe.Dispose() }
