# Development progress

## Current milestone: crafted/generated pistol runtime reads

Last completed: mapped and implemented an opt-in 5mm pistol read-site experiment.

- Existing predefined Jackknife damage and Boning Knife AP behavior remains
  documented in docs/weapon-mod.md.
- Existing plugin and fixture build: zero warnings/errors.
- Synthetic Harmony fixture: passed, including 150% damage, AP overrides,
  two quality baselines, other subtype exclusion, repeated reads, unchanged
  stored definitions, non-mechanical damage and malformed profile rejection.
- Existing exact-game assembly controlled definition probe: passed.
- Actual isolated local game launch through Anode: BepInEx loaded both plugins;
  experimental patch reported successful installation at 150%/12 AP.
- Anode screenshot displayed the desktop; window inspection was unavailable.
  No new gameplay tooltip, combat, crafting or persistence test has passed yet.
- Local installation matches the mapped executable hash but is not a verified
  clean Steam installation. Startup logs included audio/SteamHelper warnings.
- Save folder is shared with the Windows Documents profile; do not use real
  saves until isolation is verified.

## Next action

Establish a disposable save environment and a visible game window in Anode.
Follow docs/pistol-mod.md's validation plan. Do not expand to more calibers or
the editor until the current proof has real gameplay evidence. Investigate
special attack, AI and DPS read paths as needed.

Repeat headless checks with PowerShell 7:

```powershell
. ./scripts/local-tools.ps1
. ./scripts/weapon-mod-tools.ps1
./tests/weapon-mod-smoke.ps1 -DotNet $DotNet -LoaderRoot (Get-WeaponModLoader) -GameAssembly C:\Games\Underrail\underrail.exe
```

Important source: src/plugin/PistolPlugin.cs, PistolReadPatch.cs,
PistolSettings.cs, tests/fixtures/WeaponModFixture/PistolFixture.cs.
