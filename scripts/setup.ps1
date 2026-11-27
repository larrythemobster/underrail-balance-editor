#Requires -Version 7.2
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/local-tools.ps1"

if (-not $IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'These portable tool pins are for Windows x64.'
}

function Install-PortableZip {
    param([string]$Url, [string]$Algorithm, [string]$Digest, [string]$Destination, [string]$EntryPoint)

    if ([IO.File]::Exists((Join-Path $Destination $EntryPoint))) { return }
    if (Test-Path -LiteralPath $Destination) {
        throw "Incomplete tool directory: $Destination. Move it aside before running setup again."
    }

    $downloads = Join-Path $LocalTools 'downloads'
    [void][IO.Directory]::CreateDirectory($downloads)
    $archive = Join-Path $downloads ([Uri]::new($Url).Segments[-1])
    $part = "$archive.$([guid]::NewGuid()).part"
    $staging = "$Destination.$([guid]::NewGuid()).tmp"
    try {
        $zip = $archive
        if (-not [IO.File]::Exists($archive)) {
            Write-Host "Downloading $Url"
            Invoke-WebRequest -Uri $Url -OutFile $part -TimeoutSec 180
            $zip = $part
        }
        if ((Get-FileHash -LiteralPath $zip -Algorithm $Algorithm).Hash -ine $Digest) {
            throw "$Algorithm mismatch for $zip. If it is a cached ZIP, move it aside and retry."
        }
        if ($zip -eq $part) { [IO.File]::Move($part, $archive) }

        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $staging)
        if (-not [IO.File]::Exists((Join-Path $staging $EntryPoint))) {
            throw "Missing $EntryPoint in $archive."
        }
        [IO.Directory]::Move($staging, $Destination)
    }
    finally {
        if ([IO.File]::Exists($part)) { [IO.File]::Delete($part) }
        if ([IO.Directory]::Exists($staging)) { [IO.Directory]::Delete($staging, $true) }
    }
}

# SHA-512 from Microsoft's .NET 10 release metadata. SHA-256 from GitHub release asset digests.
Install-PortableZip 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip' `
    SHA512 '330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee' `
    (Split-Path $DotNet) 'dotnet.exe'
Install-PortableZip 'https://github.com/dnSpyEx/dnSpy/releases/download/v6.6.0/dnSpy-netframework.zip' `
    SHA256 '2eadb7f4931ad1882d10477cf57185d288cacc6e3abf9958e7ae73c0a0f31dd1' `
    (Split-Path $DnSpy) 'dnSpy.exe'
Install-PortableZip 'https://github.com/icsharpcode/ILSpy/releases/download/v11.2/ILSpy_windows_selfcontained_11.2.0.10050-x64.zip' `
    SHA256 'c30cda0e5a22435df5013eeffa515594abf144e2d06c9bb5ddcc9fccdefd69c8' `
    (Split-Path $ILSpy) 'ILSpy.exe'

Push-Location -LiteralPath $RepositoryRoot
try {
    & $DotNet tool restore --tool-manifest .config/dotnet-tools.json --configfile NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'Could not restore the pinned ILSpy command-line tool.' }
    & $DotNet restore tests/fixtures/LegacyFrameworkFixture/LegacyFrameworkFixture.csproj --configfile NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'Could not restore the pinned .NET Framework 4.0 reference assemblies.' }
}
finally { Pop-Location }
Write-Host 'Portable tools ready. Run scripts/verify-environment.ps1 to check them.'
