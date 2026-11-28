# Development progress

## Current milestone: crafted/generated pistol runtime reads

- Existing predefined Jackknife damage and Boning Knife AP behavior remains
  documented in docs/weapon-mod.md.
- Existing plugin and fixtures build: zero warnings/errors.
- Synthetic Harmony fixture and exact-game assembly probes: passed.
- Exact-game pistol probe: all four production transpilers installed; expected
  scaled mechanical ranges and AP returned by real weapon-type read helpers,
  while backing values, unrelated caliber and repeated reads remained correct.
- Anode interactive game launch and Modtest load: passed.
- Real game recipe outputs for two Hawkers: passed.
- Live inventory and tooltip verification: Q20 15–26 / 12 AP and Q60
  20–32 / 12 AP; stored vanilla values 10–17 / 16 and 13–21 / 16.
  Unmodified Boning Knife remained 5–10 / 12 AP.
- Test-only fixture inserted two recipe outputs into Modtest's in-memory
  inventory. It is separate from the production DLL, opt-in, exact-build
  gated and name-gated. Remove its enable marker before creating a disposable save.
- Local backup of the four Modtest slots exists in UnderrailBalanceEditor.
  Original installation is unchanged. The game copy is not a verified
  clean Steam installation.
- Live equipped Q60 Hawker normal attack cost: 11 AP (12 base); actual shot not yet observed.
- Save/reload and rollback passed: named disposable slot ubetest created after removing fixture marker. Both pistols restored vanilla damage and 16 AP in direct unmodded launch, then reapplied 150%/12 AP with production plugin alone.
- Original four save slots were compared by SHA-256 with backup and were unchanged.
- Still unverified: normal crafting screen preview, actual firearm damage
  and AP deduction, generated vendor/loot items, existing weapon save/reload,
  and vanilla reload with the profile disabled.

## Next action

Load ubetest (two fully loaded Hawkers, production plugin only). Compare actual firearm attacks and AP consumption with vanilla from the same disposable save. Confirm the normal crafting screen separately. Do not generalize to other calibers before these checks.

Anode: use interactive launch (anode run) for game visibility and screenshot
inspection. The game cursor is vertically scaled in the current windowed
configuration; verify hover positions. Audio is not needed.

Repeat headless checks with PowerShell 7:

```powershell
. ./scripts/local-tools.ps1
. ./scripts/weapon-mod-tools.ps1
./tests/weapon-mod-smoke.ps1 -DotNet $DotNet -LoaderRoot (Get-WeaponModLoader) -GameAssembly C:\Games\Underrail\underrail.exe
```

Important source: src/plugin/PistolPlugin.cs, PistolReadPatch.cs,
PistolSettings.cs, tests/fixtures/WeaponModFixture/PistolGameProbe.cs,
tests/fixtures/PistolGameplayFixture/Fixture.cs and docs/pistol-mod.md.
