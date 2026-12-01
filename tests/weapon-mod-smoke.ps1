param(
    [Parameter(Mandatory = $true)][string]$DotNet,
    [Parameter(Mandatory = $true)][string]$LoaderRoot,
    [string]$GameAssembly,
    [string]$Preset,
    [string]$WeaponCatalog,
    [string]$Matrix
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if (-not [IO.Path]::IsPathRooted($LoaderRoot)) { throw 'LoaderRoot must be an absolute path.' }
$LoaderRoot = [IO.Path]::GetFullPath($LoaderRoot)
$core = Join-Path $LoaderRoot 'BepInEx/core'
$launcher = Join-Path $LoaderRoot 'BepInEx.NET.Framework.Launcher.exe'
if (-not (Test-Path -LiteralPath $launcher -PathType Leaf) -or
    -not (Test-Path -LiteralPath (Join-Path $core '0Harmony.dll') -PathType Leaf)) {
    throw "LoaderRoot does not contain the extracted official loader: $LoaderRoot"
}
if ($GameAssembly) {
    $GameAssembly = (Get-Item -LiteralPath $GameAssembly).FullName
    $steamHash = 'c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c'
    if ((Get-FileHash -LiteralPath $GameAssembly -Algorithm SHA256).Hash -ine $steamHash) {
        throw 'The optional probe accepts only the mapped Steam executable.'
    }
}
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'tests/fixtures/WeaponModFixture/WeaponModFixture.csproj'
$temp = Join-Path ([IO.Path]::GetTempPath()) ('underrail-weapon-smoke-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($temp)
try {
    $build = Join-Path (Split-Path -Parent $project) 'bin/Release/net40'
    & $DotNet build $project --nologo -c Release "-p:BepInExCoreDir=$core"
    if ($LASTEXITCODE -ne 0) { throw "Fixture build failed with exit code $LASTEXITCODE." }

    $run = Join-Path $temp 'run'
    [void][IO.Directory]::CreateDirectory($run)
    Copy-Item -Path (Join-Path $LoaderRoot '*') -Destination $run -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $build 'WeaponModFixture.exe') -Destination $run
    $pluginDir = Join-Path $run 'BepInEx/plugins'
    $configDir = Join-Path $run 'BepInEx/config'
    [void][IO.Directory]::CreateDirectory($pluginDir)
    [void][IO.Directory]::CreateDirectory($configDir)
    Copy-Item -LiteralPath (Join-Path $build 'UnderrailBalance.Plugin.dll') -Destination $pluginDir
    [IO.File]::WriteAllText((Join-Path $configDir 'BepInEx.cfg'), "[Preloader.Entrypoint]`nAssembly = WeaponModFixture.exe`n`n[Logging.Disk]`nEnabled = true`n")
    [IO.File]::WriteAllText((Join-Path $configDir 'underrailbalance.weapon.cfg'),
        "schemaVersion=2`n[jackknife]`nminimumDamage=30`nmaximumDamage=45`n[boningknife]`nbaseAttackAp=20`n")

    function Invoke-LauncherSmoke([string]$Expected, [string]$Argument) {
        $stdout = Join-Path $temp 'stdout.txt'
        $stderr = Join-Path $temp 'stderr.txt'
        $start = @{ FilePath = (Join-Path $run 'BepInEx.NET.Framework.Launcher.exe'); WorkingDirectory = $run
                    PassThru = $true; NoNewWindow = $true; RedirectStandardOutput = $stdout; RedirectStandardError = $stderr }
        if ($Argument) { $start.ArgumentList = $Argument }
        $process = Start-Process @start
        try {
            $timedOut = -not $process.WaitForExit(30000)
            if ($timedOut) { $process.Kill(); $process.WaitForExit() }
            $log = Join-Path $run 'BepInEx/LogOutput.log'
            $output = (Get-Content -LiteralPath $stdout -Raw -ErrorAction SilentlyContinue) + "`n" +
                (Get-Content -LiteralPath $stderr -Raw -ErrorAction SilentlyContinue) + "`n" +
                (Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue)
            if ($timedOut) { throw "Official launcher timed out after 30 seconds.`n$output" }
            if ($process.ExitCode -ne 0) { throw "Official launcher exited with code $($process.ExitCode).`n$output" }
            if ($output -notmatch 'Unsupported executable SHA-256') { throw "Plugin did not report the unsupported executable gate.`n$output" }
            if ($output -notmatch $Expected) { throw "Fixture did not report '$Expected'.`n$output" }
        }
        finally { $process.Dispose() }
    }

    Invoke-LauncherSmoke 'WeaponModFixture passed'
    Write-Host 'Weapon mod launcher and synthetic patch smoke checks passed.'
    if ($GameAssembly) {
        $isolatedExe = Join-Path $run 'underrail.exe'
        Copy-Item -LiteralPath $GameAssembly -Destination $isolatedExe
        if ((Get-FileHash -LiteralPath $isolatedExe -Algorithm SHA256).Hash -ine $steamHash) {
            throw 'The game executable changed during the copy.'
        }
        Invoke-LauncherSmoke 'GameAssemblyProbe passed' '--probe-game-assembly'
        Invoke-LauncherSmoke 'FirearmGameProbe passed' '--probe-firearm-assembly'
        Invoke-LauncherSmoke 'FeatAssemblyProbe passed' '--probe-feat-assembly'
        Invoke-LauncherSmoke 'TaserAssemblyProbe passed' '--probe-taser-assembly'
        Invoke-LauncherSmoke 'ArmorAssemblyProbe passed' '--probe-armor-assembly'
        Invoke-LauncherSmoke 'WorldAssemblyProbe passed' '--probe-world-assembly'
        if($Preset){
            if(!$WeaponCatalog -or !$Matrix){throw 'Preset probe requires original catalog and native baseline matrix.'}
            Copy-Item -LiteralPath $Preset -Destination (Join-Path $run 'preset.json')
            Copy-Item -LiteralPath $WeaponCatalog -Destination (Join-Path $run 'weapon-catalog.json')
            Copy-Item -LiteralPath $Matrix -Destination (Join-Path $run 'matrix.json')
            Invoke-LauncherSmoke 'PresetAssemblyProbe passed' '--probe-preset-assembly'
            Write-Host 'Actual preset: all selected weapon fields resolved and native read hooks checked.'
        }
        Write-Host 'Production weapon, armor, feat and taser patches passed controlled probes using the exact game assembly; neither the game entry point nor game assets were loaded.'
    }
}
finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
