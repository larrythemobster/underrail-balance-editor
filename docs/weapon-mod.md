# Predefined weapon profiles

This plugin can override base mechanical damage and base attack AP for the Jackknife and Boning Knife. Each weapon and each setting is opt-in. It does not change difficulty, enemies, or character progression. The mapping is for Steam 1.3.1.2 executable SHA-256 `c76248ff1082ce852fbcec25349cd2e15a80696bcee3f1b7e1d74bb19daa8a7c`; a version label alone is not enough.

The x86 smoke tests pass with the synthetic fixture and the exact game assembly. In a separate local copy of 1.3.1.2, the Jackknife tooltip changed from 6–9 to 30–45 while the Boning Knife stayed at 5–10. A quicksave made with the mod active loaded through `underrail.exe` without the loader, and the Jackknife returned to 6–9.

In combat on Beginner difficulty, the same level-one character started from the same quicksave with the Jackknife equipped. Against ordinary Rathounds, the vanilla combat log recorded non-critical hits of 8, 9, and 8 mechanical damage. With the mod enabled it recorded 49, 48, and 41 against fresh Rathounds. Misses are excluded. This confirms that the change reaches combat damage; the sample does not establish the full damage range. A clean Steam installation still needs its own launch test.

The version 2 profile was also run against the same local game build. For the Boning Knife, the AP-only setting changed the base tooltip from 12 to 20 AP while leaving base damage at 5–10. A normal attack with that profile spent 18 AP, taking the test character from 50 to 32. The Jackknife damage override was active in the same launch.

To repeat the headless check after setup, without opening the game window:

```powershell
. ./scripts/local-tools.ps1
. ./scripts/weapon-mod-tools.ps1
./tests/weapon-mod-smoke.ps1 -DotNet $DotNet -LoaderRoot (Get-WeaponModLoader)
```

On a machine with the mapped executable, add `-GameAssembly <absolute-path-to-underrail.exe>` to the smoke command to run the second probe. The script hash-checks the executable and copies only that file to a temporary directory. It does not copy the installation's DLLs or assets.

The build outputs `src/plugin/bin/Release/net40/UnderrailBalance.Plugin.dll`.

Use a clean Windows Steam installation. Ask Steam to verify the game files first. The staging script checks local Steam metadata and the executable hash; it cannot certify the contents of every DLL or asset. Do not point it at a repack or use any DLLs from one.

## Stage without changes first

Close Underrail. Use a dedicated Windows test profile with a local Documents folder and no real saves. Disable Steam Cloud for this test. The game uses the Windows Documents known folder for `My Games\Underrail\Saves`, so a separate game directory by itself does not isolate saves. Do not move or delete a real save folder to make the test pass.

```powershell
pwsh -NoProfile -File scripts/setup.ps1
pwsh -NoProfile -File scripts/stage-weapon-mod.ps1 `
    -SteamGamePath 'D:\SteamLibrary\steamapps\common\Underrail' `
    -WorkingCopy 'D:\UnderrailBalanceTest'
```

Use a new destination outside the Steam library, repository, and synced folders. Staging leaves the original install untouched. It builds our plugin and downloads the [upstream BepInEx x86 .NET Framework launcher](https://github.com/BepInEx/BepInEx/releases/tag/v6.0.0-pre.2) if needed. It checks the archived bytes against the pinned SHA-256. It does not launch the game.

The game executable is large-address-aware. The stock x86 BepInEx launcher is not, and the first no-change run ran out of address space while entering South Gate Station. Staging sets `LARGEADDRESSAWARE` on the extracted launcher only. It does not change the downloaded archive or `underrail.exe`.

From the working copy, run `BepInEx.NET.Framework.Launcher.exe`. Check `BepInEx\LogOutput.log` for `Steam build verified. Weapon changes are disabled`. Confirm that the game reaches the main menu and opens a new disposable game. Check the actual save location under the test profile before continuing. If the log reports a gate failure, the loader exits, or Steam starts the original executable instead, stop. Do not copy a launcher or replacement binary into the Steam install to work around it.

## Test the change

Record the Jackknife's vanilla tooltip for the same character and equipment, then close the game. Create `BepInEx\config\underrailbalance.weapon.cfg` in the working copy:

```ini
schemaVersion=2
[jackknife]
minimumDamage=30
maximumDamage=45

[boningknife]
baseAttackAp=20
```

Damage bounds must be set together, with `1 <= minimumDamage <= maximumDamage <= 100`. Base attack AP may be set on its own, from `1` through `50`. The game still applies its own modifiers to the final attack cost. Leave a field or section out to preserve its vanilla behavior. Remove the config or use only `schemaVersion=2` to disable all overrides. Replace the old flat version 1 config with the format above. `-EnableJackknife` stages only the example Jackknife damage override.

1. Relaunch the working copy. Check the log for `Weapon patch installed` and the per-weapon `applied` lines. The install message alone doesn't prove an item was loaded.
2. Compare the tooltip, non-critical attacks and the AP the game deducts under the same conditions. Final damage and AP can differ from the base settings. Check that AP-only and damage-only rules leave the omitted field alone.
3. Save and reload the disposable slot. Disable the mod and reload through a vanilla launch under the test profile. Confirm the Jackknife returns to the baseline and the original install still has the same executable hash.

Send only `UnderrailBalance.Plugin.dll`, the optional config, and these instructions. The recipient obtains the official loader separately and uses their own Steam files. Do not share a staged game directory, a Steam DLL, or a modified game executable.
