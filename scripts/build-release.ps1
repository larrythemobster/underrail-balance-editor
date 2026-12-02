#Requires -Version 7.2
[CmdletBinding()]
param([switch]$NoZip)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/local-tools.ps1"
. "$PSScriptRoot/weapon-mod-tools.ps1"
if(!$IsWindows){throw 'Release packaging requires Windows x64.'}
$artifacts=Join-Path $RepositoryRoot 'artifacts'
[void][IO.Directory]::CreateDirectory($artifacts)
$before=@(Get-ChildItem -LiteralPath $artifacts -Directory -Filter 'editor-preview-*'|ForEach-Object FullName)
& "$PSScriptRoot/build-editor.ps1"
$created=@(Get-ChildItem -LiteralPath $artifacts -Directory -Filter 'editor-preview-*'|Where-Object {$_.FullName -notin $before -and (Test-Path -LiteralPath (Join-Path $_.FullName 'self-test.txt'))})
if($created.Count -ne 1){throw 'Expected a single new verified editor build.'}
$artifact=$created[0].FullName
$loader=Get-WeaponModLoader
$build=Join-Path $LocalTools ('release-plugin-'+[guid]::NewGuid().ToString('N'))
& $DotNet build (Join-Path $RepositoryRoot 'src/plugin/UnderrailBalance.Plugin.csproj') -c Release -o $build "-p:BepInExCoreDir=$(Join-Path $loader 'BepInEx/core')" --nologo --configfile (Join-Path $RepositoryRoot 'NuGet.Config')
if($LASTEXITCODE -ne 0){throw 'Plugin build failed.'}
$payload=Join-Path $artifact 'payload'
[void][IO.Directory]::CreateDirectory($payload)
$plugin=Join-Path $payload 'UnderrailBalance.Plugin.dll'
Copy-Item -LiteralPath (Join-Path $build 'UnderrailBalance.Plugin.dll') -Destination $plugin
(Get-FileHash -LiteralPath $plugin -Algorithm SHA256).Hash|Set-Content -Encoding ascii -LiteralPath "$plugin.sha256"
Copy-Item -LiteralPath (Join-Path $RepositoryRoot 'docs/client-guide.txt') -Destination (Join-Path $artifact 'START HERE.txt')
Copy-Item -LiteralPath (Join-Path $RepositoryRoot 'LICENSE'),(Join-Path $RepositoryRoot 'NOTICE') -Destination $artifact
$archive=Join-Path $LocalTools 'downloads/BepInEx-NET.Framework-net40-win-x86-6.0.0-pre.2.zip'
$exe=Join-Path $artifact 'UnderrailBalanceEditor.exe'
$report=Join-Path $artifact 'setup-self-test.txt'
$proc=Start-Process -FilePath $exe -ArgumentList @('--verify-setup',('"'+$archive+'"'),('"'+$report+'"')) -WindowStyle Hidden -Wait -PassThru
Get-Content -LiteralPath $report
if($proc.ExitCode -ne 0){throw 'Setup self-test failed.'}
$forbidden=@(Get-ChildItem -LiteralPath $artifact -File -Recurse|Where-Object {$_.Name -match '^(underrail\.exe|EngineTestRunner\.dll|BepInEx\.NET\.Framework\.Launcher\.exe|underrailbalance\..*catalog\.json)$' -or $_.Extension -in '.item','.store'})
if($forbidden.Count){throw 'Release contains game data or test infrastructure.'}
$release=Join-Path $artifacts ('UnderrailBalanceEditor-0.32-preview-'+[guid]::NewGuid().ToString('N').Substring(0,8)+'.zip')
# Keep diagnostic reports in the local build directory, not the customer ZIP.
Move-Item -LiteralPath (Join-Path $artifact 'self-test.txt'),$report -Destination $build
if($NoZip){
 Write-Host "Verified unpacked release: $artifact"
 return
}
[IO.Compression.ZipFile]::CreateFromDirectory($artifact,$release,[IO.Compression.CompressionLevel]::Fastest,$false)
Write-Host "Package: $release"
Write-Host "SHA-256: $((Get-FileHash -LiteralPath $release -Algorithm SHA256).Hash)"
Write-Host 'Contains the editor, Microsoft desktop runtime, production plugin and setup guide. The loader is downloaded separately during setup.'
