#Requires -Version 7.2
[CmdletBinding()]
param([switch]$LaunchGui)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/local-tools.ps1"

function Invoke-Checked {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File exited with code $LASTEXITCODE." }
}

function Test-GuiLaunch([string]$File, [string[]]$Arguments) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -PassThru
    try {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        do {
            $process.Refresh()
            if ($process.HasExited) { throw "$File exited before opening a window (code $($process.ExitCode))." }
            if ($process.MainWindowHandle -ne [IntPtr]::Zero -and $process.MainWindowTitle) {
                Write-Host "Opened window: $($process.MainWindowTitle)"
                return
            }
            Start-Sleep -Milliseconds 200
        } while ($clock.Elapsed.TotalSeconds -lt 15)
        throw "$File did not open a window within 15 seconds. Run -LaunchGui from an interactive desktop."
    }
    finally {
        if (-not $process.HasExited) { [void]$process.CloseMainWindow() }
        $process.Dispose()
    }
}

if (-not $IsWindows) { throw 'Run this check on Windows.' }
Write-Host "PowerShell $($PSVersionTable.PSVersion)"
Invoke-Checked git @('--version')
if (Get-Command gh -ErrorAction SilentlyContinue) { Invoke-Checked gh @('--version') }
else { Write-Host 'GitHub CLI not found (optional).' }
if (Get-Command py -ErrorAction SilentlyContinue) { Invoke-Checked py @('-3', '--version') }
else { Write-Host 'Python launcher not found (optional).' }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$msbuild = $null
if ([IO.File]::Exists($vswhere)) {
    $msbuild = & $vswhere -latest -products Microsoft.VisualStudio.Product.BuildTools -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\amd64\MSBuild.exe' | Select-Object -First 1
    if (-not $msbuild) {
        $msbuild = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\Current\Bin\amd64\MSBuild.exe' | Select-Object -First 1
    }
}
if ($msbuild) { Invoke-Checked $msbuild @('-nologo', '-version') }
else { Write-Host 'Visual Studio MSBuild not found (optional for the no-game tools).' }

$framework = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release
Write-Host ".NET Framework v4 Full registry Release: $($framework.Release)"
$referenceRoot = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies/Microsoft/Framework/.NETFramework'
if ([IO.Directory]::Exists($referenceRoot)) {
    $references = Get-ChildItem -LiteralPath $referenceRoot -Directory | Where-Object {
        [IO.File]::Exists((Join-Path $_.FullName 'mscorlib.dll'))
    } | Select-Object -ExpandProperty Name
    Write-Host "Framework reference sets with mscorlib.dll: $($references -join ', ')"
}

$dnSpyX86 = Join-Path (Split-Path $DnSpy) 'dnSpy-x86.exe'
foreach ($file in @($DotNet, $DnSpy, $dnSpyX86, $ILSpy)) {
    if (-not [IO.File]::Exists($file)) { throw "Missing $file. Run scripts/setup.ps1." }
}

Push-Location -LiteralPath $RepositoryRoot
try {
    Invoke-Checked $DotNet @('--version')
    Invoke-Checked $DotNet @('nuget', '--version')
    Invoke-Checked $DotNet @('tool', 'run', 'ilspycmd', '--', '--version')

    & tests/assembly-inspect-smoke.ps1 -DotNet $DotNet
    & tests/game-preparation.ps1

    Invoke-Checked $DotNet @('build', 'tests/fixtures/LegacyFrameworkFixture/LegacyFrameworkFixture.csproj', '--nologo')
    $fixture = Join-Path $RepositoryRoot 'tests/fixtures/LegacyFrameworkFixture/bin/Debug/net40/LegacyFrameworkFixture.exe'
    Invoke-Checked $fixture @()
    $inspector = Join-Path $RepositoryRoot 'tools/assembly-inspect/bin/Debug/net10.0/AssemblyInspect.dll'
    $legacy = Invoke-Checked $DotNet @($inspector, $fixture) | ConvertFrom-Json
    if ($legacy.metadata.targetFramework -ne '.NETFramework,Version=v4.0' -or -not $legacy.clr.requires32Bit) {
        throw 'Expected an x86 .NET Framework 4.0 executable.'
    }
    Write-Host 'Synthetic .NET Framework 4.0 x86 executable built and ran on CLR v4.'

    $decompiled = Invoke-Checked $DotNet @('tool', 'run', 'ilspycmd', '--', '-t', 'SyntheticFixture.LegacyProbe', $fixture) | Out-String
    if ($decompiled -notmatch '\bclass LegacyProbe\b' -or $decompiled -notmatch '\bMain\s*\(') { throw 'ILSpy did not decompile the fixture type.' }
    Write-Host 'ILSpy CLI decompiled the synthetic fixture.'

    if ($LaunchGui) {
        $guiSettings = Join-Path $LocalTools 'gui-settings'
        [void][IO.Directory]::CreateDirectory($guiSettings)
        $dnSettings = Join-Path $guiSettings 'dnSpy.xml'
        $ilSettings = Join-Path $guiSettings 'ILSpy.xml'
        Test-GuiLaunch $dnSpyX86 @('--multiple', '--settings-file', "`"$dnSettings`"", "`"$fixture`"")
        Test-GuiLaunch $ILSpy @('--newinstance', '--config', "`"$ilSettings`"", "`"$fixture`"")
    }
    else { Write-Host 'GUI executable paths checked; use -LaunchGui to start the two windows.' }
}
finally { Pop-Location }
Write-Host 'No-game environment checks passed.'
