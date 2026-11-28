#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SteamGamePath,
    [Parameter(Mandatory = $true)][string]$WorkingCopy,
    [switch]$EnableJackknife
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/local-tools.ps1"
. "$PSScriptRoot/weapon-mod-tools.ps1"

if (-not $IsWindows) { throw 'Staging requires Windows.' }

function Get-SafePath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path) -or -not [IO.Path]::IsPathFullyQualified($Path) -or
        $Path -match '[*?]' -or $Path -match '^\\\\[.?]\\' -or
        ($Path -replace '^[a-zA-Z]:', '') -match ':' -or
        @($Path -split '[\\/]' | Where-Object { $_ -eq '..' -or ($_ -ne '.' -and $_ -match '[ .]$') }).Count -gt 0) {
        throw "Use an absolute, ordinary path without traversal or wildcards: $Path"
    }
    $full = [IO.Path]::GetFullPath($Path).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    $part = $full
    while ($part) {
        if ([IO.File]::Exists($part) -or [IO.Directory]::Exists($part)) {
            if (([IO.File]::GetAttributes($part) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Reparse points are not allowed: $part"
            }
        }
        $parent = [IO.Path]::GetDirectoryName($part)
        if (-not $parent -or $parent -eq $part) { break }
        $part = $parent
    }
    return $full
}

function Test-Within([string]$Path, [string]$Root) {
    return $Path.Equals($Root, [StringComparison]::OrdinalIgnoreCase) -or
        $Path.StartsWith($Root.TrimEnd('\', '/') + '\', [StringComparison]::OrdinalIgnoreCase)
}

$source = Get-SafePath $SteamGamePath
$destination = Get-SafePath $WorkingCopy
$repo = Get-SafePath $RepositoryRoot
if (-not [IO.Directory]::Exists($source)) { throw "Steam game directory not found: $source" }
if ([IO.File]::Exists($destination) -or [IO.Directory]::Exists($destination)) { throw "WorkingCopy must not already exist: $destination" }
if (-not [IO.Directory]::Exists([IO.Path]::GetDirectoryName($destination))) { throw 'The WorkingCopy parent directory must already exist.' }
if ((Test-Within $destination $source) -or (Test-Within $source $destination) -or
    (Test-Within $destination $repo) -or (Test-Within $repo $destination)) {
    throw 'The working copy, game directory and repository must not overlap.'
}

$common = [IO.Path]::GetDirectoryName($source)
$steamapps = [IO.Path]::GetDirectoryName($common)
if ([IO.Path]::GetFileName($common) -ine 'common' -or [IO.Path]::GetFileName($steamapps) -ine 'steamapps') {
    throw 'SteamGamePath must be the installed game directory under steamapps/common.'
}
$manifest = Get-SafePath (Join-Path $steamapps 'appmanifest_250520.acf')
if (-not [IO.File]::Exists($manifest)) { throw "Steam app manifest not found: $manifest" }
$text = [IO.File]::ReadAllText($manifest)
if ($text -notmatch '(?is)^\s*"AppState"\s*\{') { throw 'The Steam manifest has no AppState root.' }
function Get-ManifestValue([string]$Name) {
    $matches = [regex]::Matches($text, '(?im)^\s*"' + [regex]::Escape($Name) + '"\s+"([^"\r\n]*)"\s*$')
    if ($matches.Count -ne 1) { throw "Steam manifest must contain exactly one $Name field." }
    return $matches[0].Groups[1].Value
}
if ((Get-ManifestValue 'appid') -ne '250520' -or
    (Get-ManifestValue 'installdir') -ine [IO.Path]::GetFileName($source)) {
    throw 'Steam app ID or install directory does not match the game path.'
}
$build = Get-ManifestValue 'buildid'
if ($build -notmatch '^\d+$') { throw 'Steam manifest has an invalid build ID.' }
$exe = Get-SafePath (Join-Path $source 'underrail.exe')
if (-not [IO.File]::Exists($exe) -or (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ine 'c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c') {
    throw 'The game executable does not match the supported SHA-256.'
}
if ($build -ne '21973456') { Write-Warning "Steam build $build differs from 21973456; the executable matches the supported SHA-256." }

# Reject links before copying and reject known non-Steam distribution and loader markers.
$items = @(Get-ChildItem -LiteralPath $source -Force -Recurse)
foreach ($item in $items) {
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Reparse point in game directory: $($item.FullName)" }
    if ($item.Name -match '(?i)(fitgirl|tenoke|codex|plaza|goldberg|steam_emu|repack)' -or
        $item.Name -ieq 'BepInEx' -or $item.Name -ieq 'BepInEx.NET.Framework.Launcher.exe' -or
        $item.Name -ieq 'winhttp.dll' -or $item.Name -ieq 'doorstop_config.ini') {
        throw "Repack or existing loader marker found: $($item.FullName)"
    }
}

if (-not [IO.File]::Exists($DotNet)) { throw 'Pinned .NET SDK is missing. Run scripts/setup.ps1 first.' }
$loader = Get-WeaponModLoader
$output = Join-Path $LocalTools ('weapon-mod-build-' + [guid]::NewGuid().ToString('N'))
& $DotNet build (Join-Path $RepositoryRoot 'src/plugin/UnderrailBalance.Plugin.csproj') -c Release -o $output "-p:BepInExCoreDir=$(Join-Path $loader 'BepInEx/core')" --configfile (Join-Path $RepositoryRoot 'NuGet.Config')
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }
$plugin = Join-Path $output 'UnderrailBalance.Plugin.dll'
if (-not [IO.File]::Exists($plugin)) { throw 'Plugin build did not produce UnderrailBalance.Plugin.dll.' }

# A new destination avoids overwriting or deleting any existing user files.
[void][IO.Directory]::CreateDirectory($destination)
Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $destination -Recurse -Force -ErrorAction Stop
if ((Get-FileHash -LiteralPath (Join-Path $destination 'underrail.exe') -Algorithm SHA256).Hash -ine
    'c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c') {
    throw 'Executable changed during copy. No mod files were staged.'
}
Get-ChildItem -LiteralPath $loader -Force | Copy-Item -Destination $destination -Recurse -ErrorAction Stop
$plugins = Join-Path $destination 'BepInEx/plugins'
$config = Join-Path $destination 'BepInEx/config'
[void][IO.Directory]::CreateDirectory($plugins)
[void][IO.Directory]::CreateDirectory($config)
[IO.File]::Copy($plugin, (Join-Path $plugins 'UnderrailBalance.Plugin.dll'))
[IO.File]::WriteAllText((Join-Path $config 'BepInEx.cfg'), "[Preloader.Entrypoint]`r`nAssembly = underrail.exe`r`n")
if ($EnableJackknife) {
    [IO.File]::WriteAllText((Join-Path $config 'underrailbalance.weapon.cfg'), "schemaVersion=2`r`n[jackknife]`r`nminimumDamage=30`r`nmaximumDamage=45`r`n")
}
Write-Host "Staged at $destination. The game was not launched. Use disposable saves."
