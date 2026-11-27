# Dot-source from PowerShell for the current process only.
$RepositoryRoot = Split-Path -Parent $PSScriptRoot
$LocalTools = Join-Path $RepositoryRoot '.local'
$env:DOTNET_ROOT = Join-Path $LocalTools 'dotnet-10.0.404'
$env:DOTNET_CLI_HOME = Join-Path $LocalTools 'cli-home'
$env:NUGET_PACKAGES = Join-Path $LocalTools 'nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:DOTNET_NOLOGO = '1'
$DotNet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
$DnSpy = Join-Path $LocalTools 'dnspyex-6.6.0/dnSpy.exe'
$ILSpy = Join-Path $LocalTools 'ilspy-11.2/ILSpy.exe'
