#Requires -Version 7.2
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory)][ValidateSet('Discover', 'Check', 'Backup', 'Restore')][string]$Action,
    [string]$GamePath,
    [string]$Allowlist,
    [string]$Assembly,
    [string]$BackupPath,
    [string]$ExpectedCurrentHash,
    [string]$SteamPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Assert-NoReparse([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path) -or $Path -match '[*?]' -or
        $Path -match '^\\\\[.?]\\' -or ($Path -replace '^[a-zA-Z]:', '') -match ':' -or
        @($Path -split '[\\/]' | Where-Object { $_ -ne '.' -and $_ -match '[ .]$' }).Count -gt 0) {
        throw 'Device paths, streams, traversal, trailing dots/spaces, and wildcards are not allowed.'
    }
    $full = [IO.Path]::GetFullPath($Path)
    $part = $full
    while ($part) {
        if ([IO.File]::Exists($part) -or [IO.Directory]::Exists($part)) {
            if (([IO.File]::GetAttributes($part) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Reparse points are not allowed: $part"
            }
        }
        $parent = [IO.Path]::GetDirectoryName($part.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar))
        if (-not $parent -or $parent -eq $part) { break }
        $part = $parent
    }
    return $full
}

function Get-GameRoot([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'GamePath is required.' }
    $full = Assert-NoReparse $Path
    if ([IO.File]::Exists($full)) {
        if ([IO.Path]::GetFileName($full) -ine 'Underrail.exe') { throw 'GamePath must be a directory or Underrail.exe.' }
        $full = [IO.Path]::GetDirectoryName($full)
    }
    if (-not [IO.Directory]::Exists($full)) { throw "Game directory does not exist: $full" }
    $exe = Join-Path $full 'Underrail.exe'
    [void](Assert-NoReparse $exe)
    if (-not [IO.File]::Exists($exe)) { throw "Underrail.exe not found in $full" }
    return $full
}

function Get-AssemblyPath([string]$Root, [string]$Name) {
    if ([string]::IsNullOrWhiteSpace($Name) -or $Name -notmatch '^[a-zA-Z0-9_][a-zA-Z0-9_. -]*\.(dll|exe)$' -or $Name -match '\.\.' -or $Name -match '[ .]$') {
        throw 'Assembly must be a root-level .dll or .exe filename without traversal or wildcards.'
    }
    if ($Name -match '^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)') { throw 'Reserved Windows filenames are not allowed.' }
    $path = Assert-NoReparse (Join-Path $Root $Name)
    if (-not [IO.File]::Exists($path)) { throw "Assembly does not exist: $Name" }
    return $path
}

function Assert-Hash([string]$Hash) {
    if ($Hash -notmatch '^[0-9a-fA-F]{64}$') { throw 'SHA-256 must contain exactly 64 hexadecimal characters.' }
}

function Get-Hash([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Read-JsonFile([string]$Path) {
    $full = Assert-NoReparse $Path
    if (-not [IO.File]::Exists($full)) { throw "File not found: $full" }
    return Get-Content -LiteralPath $full -Raw | ConvertFrom-Json -AsHashtable
}

function Assert-Keys($Value, [string[]]$Keys) {
    if ($Value -isnot [System.Collections.IDictionary] -or $Value.Count -ne $Keys.Count) { throw 'Invalid JSON schema.' }
    foreach ($key in $Keys) { if (-not $Value.Contains($key)) { throw "Missing JSON field: $key" } }
}

function Test-SchemaVersion($Value) {
    return ($Value -is [long] -or $Value -is [int]) -and $Value -eq 1
}

function Assert-NotRunning {
    if (Get-Process -Name 'Underrail' -ErrorAction SilentlyContinue) { throw 'Close Underrail before restoring an assembly.' }
}

function Get-Discovery {
    $candidates = [System.Collections.Generic.List[object]]::new()
    if ($GamePath) {
        if ($SteamPath) { throw 'Specify GamePath or SteamPath, not both.' }
        $candidates.Add(@{ path = $GamePath; source = 'explicit'; build = $null; dlc = @{} })
    } elseif ($SteamPath -or $IsWindows) {
        $steamRoots = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        if ($SteamPath) {
            $steamRoot = Assert-NoReparse $SteamPath
            if (-not [IO.Directory]::Exists($steamRoot)) { throw "Steam directory does not exist: $steamRoot" }
            [void]$steamRoots.Add($steamRoot)
        }
        foreach ($reg in @('HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam')) {
            if ($SteamPath) { break }
            $v = Get-ItemProperty -LiteralPath $reg -ErrorAction SilentlyContinue
            if ($v) {
                foreach ($name in @('SteamPath', 'InstallPath')) {
                    $prop = $v.PSObject.Properties[$name]
                    if ($prop -and $prop.Value) { [void]$steamRoots.Add([string]$prop.Value) }
                }
            }
        }
        foreach ($steam in $steamRoots) {
            $libraries = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
            [void]$libraries.Add($steam)
            $vdf = Join-Path $steam 'steamapps/libraryfolders.vdf'
            if (Test-Path -LiteralPath $vdf -PathType Leaf) {
                $text = Get-Content -LiteralPath $vdf -Raw
                foreach ($match in [regex]::Matches($text, '(?im)^\s*"(?:path|\d+)"\s+"((?:\\\\|\\"|[^"\r\n])*)"')) {
                    $library = $match.Groups[1].Value.Replace('\\', '\').Replace('\"', '"')
                    if ([IO.Path]::IsPathRooted($library)) { [void]$libraries.Add($library) }
                }
            }
            foreach ($library in $libraries) {
                $manifest = Join-Path $library 'steamapps/appmanifest_250520.acf'
                if (-not (Test-Path -LiteralPath $manifest -PathType Leaf)) { continue }
                $text = Get-Content -LiteralPath $manifest -Raw
                $app = [regex]::Match($text, '(?im)^\s*"appid"\s+"(\d+)"')
                $dir = [regex]::Match($text, '(?im)^\s*"installdir"\s+"([^"\\/]+)"')
                $build = [regex]::Match($text, '(?im)^\s*"buildid"\s+"(\d+)"')
                if ($app.Groups[1].Value -eq '250520' -and $dir.Success -and $dir.Groups[1].Value -notin @('.', '..')) {
                    $dlc = @{}
                    $depots = [regex]::Match($text, '(?s)"InstalledDepots"\s*\{(?<body>(?>[^{}]+|\{(?<depth>)|\}(?<-depth>))*(?(depth)(?!)))\}')
                    if ($depots.Success) {
                        if ($depots.Groups['body'].Value -match '(?m)^\s*"694330"\s*\{') { $dlc['expedition'] = 'installed depot 694330' }
                        if ($depots.Groups['body'].Value -match '(?m)^\s*"2604510"\s*\{') { $dlc['heavyDuty'] = 'installed depot 2604510' }
                    }
                    $candidates.Add(@{ path = (Join-Path $library ('steamapps/common/' + $dir.Groups[1].Value)); source = 'Steam'; build = $(if ($build.Success) { $build.Groups[1].Value } else { $null }); dlc = $dlc })
                }
            }
        }
        if (-not $SteamPath) {
            foreach ($reg in @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\*', 'HKLM:\SOFTWARE\GOG.com\Games\*')) {
                foreach ($item in @(Get-ItemProperty -Path $reg -ErrorAction SilentlyContinue)) {
                    $display = $item.PSObject.Properties['DisplayName']
                    $gameName = $item.PSObject.Properties['gameName']
                    if (($display -and $display.Value -match '(?i)^underrail\b') -or ($gameName -and $gameName.Value -match '(?i)^underrail\b')) {
                        foreach ($field in @('InstallLocation', 'path')) {
                            $prop = $item.PSObject.Properties[$field]
                            if ($prop -and $prop.Value) { $candidates.Add(@{ path = [string]$prop.Value; source = 'registry'; build = $null; dlc = @{} }) }
                        }
                    }
                }
            }
        }
    }
    $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($candidate in $candidates) {
        try { $root = Get-GameRoot $candidate.path } catch { if ($GamePath) { throw }; continue }
        if (-not $seen.Add($root)) { continue }
        $version = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $root 'Underrail.exe'))
        [pscustomobject]@{ path = $root; source = $candidate.source; fileVersion = $version.FileVersion; productVersion = $version.ProductVersion; steamBuild = $candidate.build; dlc = [pscustomobject]@{ expedition = $(if ($candidate.dlc.ContainsKey('expedition')) { $candidate.dlc.expedition } else { 'unknown' }); heavyDuty = $(if ($candidate.dlc.ContainsKey('heavyDuty')) { $candidate.dlc.heavyDuty } else { 'unknown' }) } }
    }
}

switch ($Action) {
    'Discover' { Get-Discovery }
    'Check' {
        $root = Get-GameRoot $GamePath
        if (-not $Allowlist) { throw 'Allowlist is required.' }
        $data = Read-JsonFile $Allowlist
        Assert-Keys $data @('schemaVersion', 'files')
        if (-not (Test-SchemaVersion $data.schemaVersion) -or $data.files -isnot [array] -or $data.files.Count -eq 0) { throw 'Invalid or empty allowlist.' }
        $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        $results = @()
        foreach ($entry in $data.files) {
            Assert-Keys $entry @('path', 'sha256')
            if ($entry.path -isnot [string] -or $entry.sha256 -isnot [string] -or -not $seen.Add($entry.path)) { throw 'Invalid or duplicate allowlist entry.' }
            $path = Get-AssemblyPath $root $entry.path
            Assert-Hash $entry.sha256
            $actual = Get-Hash $path
            if ($actual -ine $entry.sha256) { throw "Unrecognized SHA-256 for $($entry.path): $actual" }
            $results += [pscustomobject]@{ path = $entry.path; sha256 = $actual }
        }
        if (-not $seen.Contains('Underrail.exe')) { throw 'Allowlist must include Underrail.exe.' }
        $results
    }
    'Backup' {
        $root = Get-GameRoot $GamePath
        $source = Get-AssemblyPath $root $Assembly
        if (-not $BackupPath) { throw 'BackupPath is required.' }
        $backup = Assert-NoReparse $BackupPath
        $prefix = $root.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if ($backup.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or $backup.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backup must be outside the game directory.' }
        if ([IO.Directory]::Exists($backup) -or [IO.File]::Exists($backup)) { throw 'BackupPath must not already exist.' }
        $parent = [IO.Path]::GetDirectoryName($backup)
        if (-not [IO.Directory]::Exists($parent)) { throw 'Backup parent directory must exist.' }
        if ($PSCmdlet.ShouldProcess($backup, "Back up $Assembly")) {
            [void][IO.Directory]::CreateDirectory($backup)
            $payload = Join-Path $backup 'payload.bin'
            [IO.File]::Copy($source, $payload, $false)
            $digest = Get-Hash $payload
            $manifest = [ordered]@{ schemaVersion = 1; path = $Assembly; sha256 = $digest }
            $json = $manifest | ConvertTo-Json
            [IO.File]::WriteAllText((Join-Path $backup 'manifest.json'), $json, [Text.UTF8Encoding]::new($false))
            [pscustomobject]@{ backupPath = $backup; path = $Assembly; sha256 = $digest }
        }
    }
    'Restore' {
        $root = Get-GameRoot $GamePath
        if (-not $BackupPath) { throw 'BackupPath is required.' }
        $backup = Assert-NoReparse $BackupPath
        $prefix = $root.TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        if ($backup.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or $backup.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backup must be outside the game directory.' }
        $manifest = Read-JsonFile (Join-Path $backup 'manifest.json')
        Assert-Keys $manifest @('schemaVersion', 'path', 'sha256')
        if (-not (Test-SchemaVersion $manifest.schemaVersion) -or $manifest.path -isnot [string] -or $manifest.sha256 -isnot [string]) { throw 'Invalid backup manifest.' }
        Assert-Hash $manifest.sha256
        $target = Get-AssemblyPath $root $manifest.path
        $payload = Assert-NoReparse (Join-Path $backup 'payload.bin')
        if (-not [IO.File]::Exists($payload) -or (Get-Hash $payload) -ine $manifest.sha256) { throw 'Backup payload hash mismatch.' }
        $current = Get-Hash $target
        if ($current -ieq $manifest.sha256) { [pscustomobject]@{ path = $manifest.path; status = 'unchanged'; sha256 = $current }; break }
        Assert-Hash $ExpectedCurrentHash
        if ($current -ine $ExpectedCurrentHash) { throw "Current SHA-256 does not match expected hash: $current" }
        Assert-NotRunning
        if ($PSCmdlet.ShouldProcess($target, 'Restore assembly from backup')) {
            $temp = Join-Path $root ('.underrail-restore-' + [guid]::NewGuid().ToString('N') + '.tmp')
            [IO.File]::Copy($payload, $temp, $false)
            if ((Get-Hash $temp) -ine $manifest.sha256) { throw 'Copied backup hash mismatch; temporary file retained.' }
            Assert-NotRunning
            if ((Get-Hash $target) -ine $ExpectedCurrentHash) { throw 'Current assembly changed during restore; temporary file retained.' }
            [IO.File]::Move($temp, $target, $true)
            [pscustomobject]@{ path = $manifest.path; status = 'restored'; sha256 = $manifest.sha256 }
        }
    }
}
