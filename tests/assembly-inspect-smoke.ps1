param([string]$DotNet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$toolProject = Join-Path $root 'tools/assembly-inspect/AssemblyInspect.csproj'
$fixtureProject = Join-Path $root 'tests/fixtures/AssemblyInspectFixture/AssemblyInspectFixture.csproj'
& $DotNet build $toolProject --nologo
if ($LASTEXITCODE -ne 0) { throw 'Exporter build failed' }
& $DotNet build $fixtureProject --nologo
if ($LASTEXITCODE -ne 0) { throw 'Fixture build failed' }
$tool = Join-Path $root 'tools/assembly-inspect/bin/Debug/net10.0/AssemblyInspect.dll'
$fixture = Join-Path $root 'tests/fixtures/AssemblyInspectFixture/bin/Debug/net10.0/AssemblyInspectFixture.dll'
$temp = Join-Path ([System.IO.Path]::GetTempPath()) ([System.Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $json = & $DotNet $tool $fixture --match 'SyntheticFixture\.Sample'
    if ($LASTEXITCODE -ne 0) { throw 'Managed inspection failed' }
    $result = $json | ConvertFrom-Json
    if (-not $result.managed -or $result.metadata.assembly.name -ne 'AssemblyInspectFixture') { throw 'Incorrect managed identity' }
    if ($result.metadata.targetFramework -ne '.NETCoreApp,Version=v10.0') { throw 'Incorrect target framework' }
    if ($result.sha256 -ne (Get-FileHash $fixture -Algorithm SHA256).Hash.ToLowerInvariant()) { throw 'Incorrect file hash' }
    if ($result.size -ne (Get-Item $fixture).Length) { throw 'Incorrect file size' }
    $type = @($result.metadata.candidates | Where-Object name -eq 'SyntheticFixture.Sample')
    if ($type.Count -ne 1) { throw 'Missing fixture type' }
    $methods = @($type[0].methods | Where-Object name -eq 'Compute')
    if ($methods.Count -ne 2 -or $methods[0].signature -eq $methods[1].signature -or !$methods[0].ilSha256 -or !$methods[1].ilSha256) { throw 'Incorrect overload metadata' }
    if (@($result.metadata.candidates | Where-Object name -eq 'SyntheticFixture.Sample+Nested').Count -ne 1) { throw 'Missing nested type' }
    $plain = (& $DotNet $tool $fixture) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $null -ne $plain.metadata.candidates) { throw 'Unexpected unfiltered candidates' }

    # Remove the CLR data-directory entry from a synthetic PE; no game files are used.
    $bytes = [System.IO.File]::ReadAllBytes($fixture)
    $peOffset = [BitConverter]::ToInt32($bytes, 0x3c)
    $optional = $peOffset + 24
    $magic = [BitConverter]::ToUInt16($bytes, $optional)
    if ($magic -eq 0x10b) { $directories = $optional + 96 }
    elseif ($magic -eq 0x20b) { $directories = $optional + 112 }
    else { throw 'Unexpected fixture PE magic' }
    $managedOffset = $directories + 14 * 8
    $clrRva = [BitConverter]::ToUInt32($bytes, $managedOffset)
    $sectionTable = $optional + [BitConverter]::ToUInt16($bytes, $peOffset + 20)
    $sectionCount = [BitConverter]::ToUInt16($bytes, $peOffset + 6)
    $flagsOffset = $null
    for ($i = 0; $i -lt $sectionCount; $i++) {
        $section = $sectionTable + 40 * $i
        $sectionRva = [BitConverter]::ToUInt32($bytes, $section + 12)
        $rawSize = [BitConverter]::ToUInt32($bytes, $section + 16)
        if ($clrRva -ge $sectionRva -and $clrRva -lt ($sectionRva + $rawSize)) {
            $flagsOffset = [BitConverter]::ToUInt32($bytes, $section + 20) + $clrRva - $sectionRva + 16
            break
        }
    }
    if ($null -eq $flagsOffset) { throw 'Fixture CLR header not found' }
    foreach ($case in @(
        @{ bits = 0x00003; required = $true; preferred = $false },
        @{ bits = 0x20003; required = $false; preferred = $true }
    )) {
        [BitConverter]::GetBytes([uint32]$case.bits).CopyTo($bytes, $flagsOffset)
        $flagFixture = Join-Path $temp 'flags.bin'
        [IO.File]::WriteAllBytes($flagFixture, $bytes)
        $flagResult = (& $DotNet $tool $flagFixture) | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or $flagResult.clr.requires32Bit -ne $case.required -or $flagResult.clr.prefers32Bit -ne $case.preferred) {
            throw 'Incorrect CLR 32-bit flag interpretation'
        }
    }
    [Array]::Clear($bytes, $directories + 14 * 8, 8)
    $native = Join-Path $temp 'native-pe.bin'
    [System.IO.File]::WriteAllBytes($native, $bytes)
    $nativeResult = (& $DotNet $tool $native) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $nativeResult.managed -or $null -ne $nativeResult.metadata) { throw 'Native PE inspection failed' }

    $bad = Join-Path $temp 'truncated.bin'
    [System.IO.File]::WriteAllBytes($bad, [byte[]](0, 1, 2, 3))
    $stderr = Join-Path $temp 'error.txt'
    $stdout = & $DotNet $tool $bad 2> $stderr
    if ($LASTEXITCODE -eq 0 -or $stdout -or !(Get-Content $stderr -Raw)) { throw 'Corrupt file was not rejected' }
    $stdout = & $DotNet $tool $fixture --match '[' 2> $stderr
    if ($LASTEXITCODE -eq 0 -or $stdout -or !(Get-Content $stderr -Raw)) { throw 'Invalid regex was not rejected' }
    Write-Host 'Assembly inspection smoke checks passed.'
}
finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}
