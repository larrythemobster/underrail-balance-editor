#Requires -Version 7.2
# Dot-source after local-tools.ps1.
function Get-WeaponModLoader {
    $url = 'https://github.com/BepInEx/BepInEx/releases/download/v6.0.0-pre.2/BepInEx-NET.Framework-net40-win-x86-6.0.0-pre.2.zip'
    $digest = '6e9645c5b45d3f88770361ad0b23ad198730ee8b280d6cba5f779ff951be023a'
    $downloads = Join-Path $LocalTools 'downloads'
    $loaders = Join-Path $LocalTools 'weapon-mod-loaders'
    [void][IO.Directory]::CreateDirectory($downloads)
    [void][IO.Directory]::CreateDirectory($loaders)
    $archive = Join-Path $downloads ([IO.Path]::GetFileName(([uri]$url).AbsolutePath))
    $part = "$archive.$([guid]::NewGuid().ToString('N')).part"
    $id = [guid]::NewGuid().ToString('N')
    $staging = Join-Path $loaders "$id.tmp"
    $destination = Join-Path $loaders $id
    try {
        $zip = $archive
        if (-not [IO.File]::Exists($archive)) {
            Write-Host "Downloading $url"
            Invoke-WebRequest -Uri $url -OutFile $part -TimeoutSec 180
            $zip = $part
        }
        if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ine $digest) {
            throw "SHA-256 mismatch for $zip. Move the cached archive aside before retrying."
        }
        if ($zip -eq $part) { [IO.File]::Move($part, $archive) }
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $staging)
        $launcher = Join-Path $staging 'BepInEx.NET.Framework.Launcher.exe'
        if (-not [IO.File]::Exists($launcher) -or
            -not [IO.Directory]::Exists((Join-Path $staging 'BepInEx/core'))) {
            throw 'The verified loader archive has an unexpected layout.'
        }

        # Windows uses the launcher's PE flags for the process running Underrail.
        $image = [IO.File]::ReadAllBytes($launcher)
        if ($image.Length -lt 64 -or [BitConverter]::ToUInt16($image, 0) -ne 0x5a4d) {
            throw 'Expected a Windows PE launcher.'
        }
        $pe = [BitConverter]::ToInt32($image, 0x3c)
        if ($pe -lt 64 -or $pe -gt ($image.Length - 26) -or
            [BitConverter]::ToUInt32($image, $pe) -ne 0x4550 -or
            [BitConverter]::ToUInt16($image, $pe + 4) -ne 0x014c -or
            [BitConverter]::ToUInt16($image, $pe + 24) -ne 0x010b) {
            throw 'Expected the pinned x86 PE32 launcher.'
        }
        $characteristics = $pe + 22
        if (($image[$characteristics] -band 0x20) -eq 0) {
            $image[$characteristics] = $image[$characteristics] -bor 0x20
            [IO.File]::WriteAllBytes($launcher, $image)
        }
        [IO.Directory]::Move($staging, $destination)
        return $destination
    }
    finally {
        if ([IO.File]::Exists($part)) { [IO.File]::Delete($part) }
        if ([IO.Directory]::Exists($staging)) { [IO.Directory]::Delete($staging, $true) }
    }
}
