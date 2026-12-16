#Requires -Version 7.2
param([switch]$SkipSelfTest)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/local-tools.ps1"
if(!$IsWindows){throw 'The editor requires Windows x64.'}
if(!(Test-Path -LiteralPath $DotNet)){throw 'Run scripts/setup.ps1 first.'}
$artifact=Join-Path $RepositoryRoot ('artifacts/editor-preview-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$project=Join-Path $RepositoryRoot 'src/editor/UnderrailBalanceEditor.csproj'
& $DotNet publish $project "-p:OutputPath=$artifact-build/" -c Release --no-self-contained --nologo -o $artifact --configfile (Join-Path $RepositoryRoot 'NuGet.Config') '-p:AppHostDotNetSearch=AppRelative' '-p:AppHostRelativeDotNet=runtime' '-p:DebugType=None'
if($LASTEXITCODE -ne 0){throw 'Editor publish failed.'}
$runtime=Join-Path $artifact 'runtime'
[void][IO.Directory]::CreateDirectory($runtime)
Copy-Item -LiteralPath $DotNet -Destination $runtime
Copy-Item -LiteralPath (Join-Path $env:DOTNET_ROOT 'host') -Destination $runtime -Recurse
$shared=Join-Path $runtime 'shared'
[void][IO.Directory]::CreateDirectory($shared)
foreach($name in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){
 Copy-Item -LiteralPath (Join-Path $env:DOTNET_ROOT "shared/$name") -Destination $shared -Recurse
}
foreach($name in 'LICENSE.txt','ThirdPartyNotices.txt'){
 $notice=Join-Path $env:DOTNET_ROOT $name
 if(Test-Path -LiteralPath $notice){Copy-Item -LiteralPath $notice -Destination $runtime}
}
$exe=Join-Path $artifact 'UnderrailBalanceEditor.exe'
if(!$SkipSelfTest){
 $report=Join-Path $artifact 'self-test.txt'
 $old=$env:DOTNET_ROOT;$old64=$env:DOTNET_ROOT_X64
 try{
  Remove-Item Env:DOTNET_ROOT,Env:DOTNET_ROOT_X64 -ErrorAction SilentlyContinue
  $proc=Start-Process -FilePath $exe -ArgumentList @('--self-test',('"'+$report+'"')) -WindowStyle Hidden -Wait -PassThru
  if($proc.ExitCode -ne 0){throw "Portable self-test failed with exit code $($proc.ExitCode)."}
  Get-Content -LiteralPath $report
 }finally{$env:DOTNET_ROOT=$old;$env:DOTNET_ROOT_X64=$old64}
}
Write-Host "Portable editor: $exe"
Write-Host 'Contains the editor and Microsoft desktop runtime only; no game or loader files.'
