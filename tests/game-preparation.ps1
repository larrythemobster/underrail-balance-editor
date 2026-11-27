$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$tool = Join-Path $PSScriptRoot '../tools/game/prepare.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ('underrail-preparation-test-' + [guid]::NewGuid().ToString('N'))
$game = Join-Path $work 'game'
[void][IO.Directory]::CreateDirectory($game)
[IO.File]::WriteAllText((Join-Path $game 'Underrail.exe'), 'synthetic executable')
$assembly = Join-Path $game 'Example.dll'
[IO.File]::WriteAllText($assembly, 'original synthetic assembly')
$originalHash = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
$exeHash = (Get-FileHash -LiteralPath (Join-Path $game 'Underrail.exe') -Algorithm SHA256).Hash
$exeEntry = @{ path = 'Underrail.exe'; sha256 = $exeHash }
$allowlist = Join-Path $work 'allowlist.json'
$backup = Join-Path $work 'backup'

function Expect-Error([scriptblock]$Block) {
    $failed = $false
    try { & $Block | Out-Null } catch { $failed = $true }
    if (-not $failed) { throw 'Expected the operation to fail.' }
}
function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}
function Set-Allowlist($Data) {
    $json = ConvertTo-Json -InputObject $Data -Depth 10
    [IO.File]::WriteAllText($allowlist, $json)
}

$found = & $tool -Action Discover -GamePath $game
Assert-That ($found.path -eq $game -and $found.dlc.expedition -eq 'unknown' -and $null -eq $found.steamBuild) 'Explicit discovery failed.'

$steam = Join-Path $work 'Steam'
$library = Join-Path $work 'Secondary Steam Library'
$steamGame = Join-Path $library 'steamapps/common/Underrail'
[void][IO.Directory]::CreateDirectory($steamGame)
[void][IO.Directory]::CreateDirectory((Join-Path $steam 'steamapps'))
[IO.File]::Copy((Join-Path $game 'Underrail.exe'), (Join-Path $steamGame 'Underrail.exe'))
[IO.File]::WriteAllText((Join-Path $steam 'steamapps/libraryfolders.vdf'), @"
"libraryfolders"
{
    "1"
    {
        "path" "$($library.Replace('\', '\\'))"
    }
}
"@)
[IO.File]::WriteAllText((Join-Path $library 'steamapps/appmanifest_250520.acf'), @'
"AppState"
{
    "appid" "250520"
    "installdir" "Underrail"
    "buildid" "12345"
    "InstalledDepots"
    {
        "250521"
        {
            "manifest" "54321"
        }
        "694330"
        {
            "manifest" "67890"
        }
    }
}
'@)
$found = @(& $tool -Action Discover -SteamPath $steam)
Assert-That ($found.Count -eq 1 -and $found[0].path -eq $steamGame -and $found[0].steamBuild -eq '12345' -and
    $found[0].dlc.expedition -eq 'installed depot 694330' -and $found[0].dlc.heavyDuty -eq 'unknown') 'Steam library or installed depot discovery failed.'

[IO.File]::WriteAllText((Join-Path $game 'Second.dll'), 'second synthetic assembly')
$secondHash = (Get-FileHash -LiteralPath (Join-Path $game 'Second.dll') -Algorithm SHA256).Hash
Set-Allowlist @{ schemaVersion = 1; files = @($exeEntry, @{ path = 'Example.dll'; sha256 = $originalHash }, @{ path = 'Second.dll'; sha256 = $secondHash }) }
$checked = @(& $tool -Action Check -GamePath $game -Allowlist $allowlist)
Assert-That ($checked.Count -eq 3 -and ($checked | Where-Object path -eq 'Example.dll').sha256 -eq $originalHash) 'Multiple-file allowlist failed.'
Set-Allowlist @{ schemaVersion = 1; files = @(@{ path = 'Example.dll'; sha256 = $originalHash }) }
Expect-Error { & $tool -Action Check -GamePath $game -Allowlist $allowlist }
Set-Allowlist @{ schemaVersion = 1; files = @() }
Expect-Error { & $tool -Action Check -GamePath $game -Allowlist $allowlist }
Set-Allowlist @{ schemaVersion = 1; files = @($exeEntry, @{ path = 'Example.dll'; sha256 = 'bad' }) }
Expect-Error { & $tool -Action Check -GamePath $game -Allowlist $allowlist }
Set-Allowlist @{ schemaVersion = 1; files = @($exeEntry, @{ path = 'Example.dll'; sha256 = '0' * 64 }) }
Expect-Error { & $tool -Action Check -GamePath $game -Allowlist $allowlist }
Set-Allowlist @{ schemaVersion = 1; files = @($exeEntry, @{ path = '../Example.dll'; sha256 = $originalHash }) }
Expect-Error { & $tool -Action Check -GamePath $game -Allowlist $allowlist }
Expect-Error { & $tool -Action Backup -GamePath $game -Assembly '*.dll' -BackupPath $backup }
if ($IsWindows) {
    $junction = Join-Path $work 'game-junction'
    New-Item -ItemType Junction -Path $junction -Target $game | Out-Null
    try {
        Expect-Error { & $tool -Action Backup -GamePath $game -Assembly 'Example.dll' -BackupPath (Join-Path $junction 'backup') -Confirm:$false }
        Assert-That (-not [IO.Directory]::Exists((Join-Path $game 'backup'))) 'Backup wrote through a junction into the game directory.'
    }
    finally {
        [IO.Directory]::Delete($junction)
    }
}
Expect-Error { & $tool -Action Backup -GamePath $game -Assembly 'Example.dll' -BackupPath (Join-Path $game 'backup') }
& $tool -Action Backup -GamePath $game -Assembly 'Example.dll' -BackupPath $backup -WhatIf | Out-Null
Assert-That (-not [IO.Directory]::Exists($backup)) 'WhatIf created a backup.'
& $tool -Action Backup -GamePath $game -Assembly 'Example.dll' -BackupPath $backup -Confirm:$false | Out-Null
Expect-Error { & $tool -Action Backup -GamePath $game -Assembly 'Example.dll' -BackupPath $backup -Confirm:$false }
$unchanged = & $tool -Action Restore -GamePath $game -BackupPath $backup
Assert-That ($unchanged.status -eq 'unchanged') 'Identical restore should be a no-op.'
[IO.File]::WriteAllText($assembly, 'modified synthetic assembly')
$modifiedHash = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
Expect-Error { & $tool -Action Restore -GamePath $game -BackupPath $backup -Confirm:$false }
Expect-Error { & $tool -Action Restore -GamePath $game -BackupPath $backup -ExpectedCurrentHash ('0' * 64) -Confirm:$false }
& $tool -Action Restore -GamePath $game -BackupPath $backup -ExpectedCurrentHash $modifiedHash -WhatIf | Out-Null
Assert-That ((Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash -eq $modifiedHash) 'WhatIf changed the assembly.'
$restored = & $tool -Action Restore -GamePath $game -BackupPath $backup -ExpectedCurrentHash $modifiedHash -Confirm:$false
Assert-That ($restored.status -eq 'restored' -and (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash -eq $originalHash) 'Restore failed.'
[IO.File]::WriteAllText((Join-Path $backup 'payload.bin'), 'tampered payload')
Expect-Error { & $tool -Action Restore -GamePath $game -BackupPath $backup -Confirm:$false }
Remove-Item -LiteralPath $work -Recurse -Force
Write-Host 'Game preparation smoke checks passed.'
