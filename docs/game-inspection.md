# Game inspection runbook

Use PowerShell 7 on Windows. Run setup and verification once before following this runbook. Run the normal storefront game once for its redistributables, then close it and any mod launcher. Store dirty files or unknown install state are not a valid clean baseline; use the storefront's repair/verification first.

## Discover and inspect

```powershell
. ./scripts/local-tools.ps1
$installs = @(./tools/game/prepare.ps1 -Action Discover)
$installs | ConvertTo-Json -Depth 5
```

If nothing is found, use `-GamePath` with the game root or `Underrail.exe`. If the Steam installation itself is unregistered, pass `-SteamPath` with the Steam root; the tool reads `libraryfolders.vdf` and looks for app `250520`. The Steam path reports build ID and installed-depot evidence for the two DLCs when found. A missing depot, an explicit game path or a registry-only GOG hit leaves the corresponding DLC unknown, not absent. Verify installed and enabled DLC in the store or game before using any DLC-dependent mapping.

Choose the intended candidate, for example `$gameRoot = $installs[0].path` after checking the list. Export the executable first, then repeat on any relevant managed DLL. The read-only inspector does not load or execute the target.

```powershell
$gameExe = Join-Path $gameRoot 'Underrail.exe'
$capture = Join-Path $env:LOCALAPPDATA 'UnderrailBalanceEditor/inspection'
New-Item -ItemType Directory -Force $capture | Out-Null
& $DotNet build tools/assembly-inspect/AssemblyInspect.csproj
$inspector = 'tools/assembly-inspect/bin/Debug/net10.0/AssemblyInspect.dll'
& $DotNet $inspector $gameExe --match '(?i)damage|weapon|feat|blueprint|actionpoint' > (Join-Path $capture 'underrail.json')
& $DotNet tool run ilspycmd -- -il $gameExe > (Join-Path $capture 'underrail.il')
```

Check each command's exit code before using its output. Regex matches names only; an empty candidate list says nothing about a mechanic's existence. Use a known text/feat ID, framework reference, named member or literal as an ILSpy starting point, and cross-check callers with dnSpyEx x86. Signatures in JSON are raw metadata blob hex; body hashes cover raw IL bytes, not exception regions or token identities across builds. Compare two locally captured, consistently filtered exports with `git diff --no-index`. Exit code `1` means differences were found. Don't export assets or put either dump in Git.

## Check or restore one known build

Write an allowlist using reviewed, independently identified baseline hashes. Never turn an unknown current file into an allowed build just by hashing it. Each schema version `1` file describes one exact set: `schemaVersion` is the integer `1`; `files` is a nonempty array of `{ "path": "Underrail.exe", "sha256": "<reviewed 64-hex-digit SHA-256>" }` entries. `Underrail.exe` is required. Add every relevant root-level DLL; all entries must match exactly. The separate [Jackknife plugin](weapon-mod.md) has one hardcoded build mapping.

```powershell
./tools/game/prepare.ps1 -Action Check -GamePath $gameRoot -Allowlist (Join-Path $capture 'allowed-build.json')
$backup = Join-Path $capture 'original-exe'
./tools/game/prepare.ps1 -Action Backup -GamePath $gameRoot -Assembly Underrail.exe -BackupPath $backup
```

Backups store one root-level `.exe` or `.dll` per new backup directory. The hash covers the copied bytes. A backup does not certify those bytes were vanilla. Keep the manifest, payload and proprietary inspection output outside the game, Git and cloud-synced folders. Record the store/build and baseline hash separately.

Restore is for a known modified assembly in a working copy. `$knownModifiedHash` must be the recorded post-modification hash, not a digest taken from a file that unexpectedly changed. The working-copy directory is `$workingCopy` below. Close the game and any launcher first.

```powershell
./tools/game/prepare.ps1 -Action Restore -GamePath $workingCopy -BackupPath $backup -ExpectedCurrentHash $knownModifiedHash -WhatIf
```

Remove `-WhatIf` only to apply. Restore checks the payload, then replaces just the recorded file; already identical bytes require no write. It refuses a missing or unexpectedly changed destination. It neither reverts saves nor cleans up a loader's added files. For a wholly vanilla launch use the untouched storefront install, or use the storefront's verify/repair function and account for any extra mod files separately.
