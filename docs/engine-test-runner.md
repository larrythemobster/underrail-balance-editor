# Command-driven engine tests

The separate development-only EngineTestRunner plugin runs allowlisted test
commands from a local named pipe on the actual game thread. No saved game,
inventory, mouse input or keyboard input is needed. It is not shipped with
the balance editor.

## Setup

Close the isolated test process before copying DLLs. The runner accepts only
the exact mapped x86 executable, inside the existing local
UnderrailBalanceEditor/gameplay-test-* working copy, and requires the enable
marker. Remove the old PistolGameplayFixture DLL and its enable marker.

From the repository root in PowerShell:

```powershell
. ./scripts/local-tools.ps1
$p = Get-Content "$env:LOCALAPPDATA\UnderrailBalanceEditor\active-gameplay-test.txt"
& $DotNet build tests/fixtures/EngineTestRunner/EngineTestRunner.csproj -c Release "-p:BepInExCoreDir=$p\BepInEx\core"
Copy-Item tests/fixtures/EngineTestRunner/bin/Release/net40/EngineTestRunner.dll "$p\BepInEx\plugins"
Set-Content "$p\BepInEx\config\underrailbalance.testing.engine.enable" 'local test'
```

Launch the isolated BepInEx launcher interactively via Anode as before.
Wait until the main menu finishes initializing. No save needs loading.
From the repository root (PowerShell 7):

```powershell
./tests/engine-test.ps1 ping
./tests/engine-test.ps1 weapons
./tests/engine-test.ps1 combat -ReportPath "$env:TEMP\underrail-combat.json"
```

An explicit -GamePid may be supplied; otherwise the CLI selects the single
isolated launcher. JSON is printed and can be saved with -ReportPath.
Failed engine requests return ok=false and a nonzero CLI exit code.
A successful ping only proves the update hook is alive: during startup,
tooltip services may not yet exist. Retry after reaching the main menu.

### Disposable save directory for gameplay tests

Close Steam and the game. After installing the new test runner and
its enable marker as above, start the isolated launcher with a new
session ID. This requires PowerShell 7.4 or newer:

```powershell
$id = [guid]::NewGuid().ToString('N')
$game = Start-Process "$p\BepInEx.NET.Framework.Launcher.exe" -WorkingDirectory $p `
    -Environment @{ UBE_DISPOSABLE_SESSION = $id } -PassThru
# Wait for the main menu.
./tests/engine-test.ps1 save-root -GamePid $game.Id
```

Do not enter a campaign unless `save-root` confirms the game's save
paths point to `BepInEx/test-game-data/<id>/Saves` inside this copy.
Use the same ID to reload those saves in another test launch. Use a
new ID to start with an empty folder. Launching without the variable
leaves the game's original path in effect. This is a test-only mode,
not an isolation guarantee for the standalone editor or production plugin.

The validated runner checks the build and marker before overriding the
game's Documents path. A malformed session ID, a running Steam process,
or a failed setup exits before the game starts. The `save-root` check
confirms the game resolves its save list, named slots and previous slots
to the same disposable folder.

## Implementation

Named pipe UnderrailBalanceTest-PID, current Windows user ACL, one connection
at a time, bounded request and response waits. Only the test commands
listed by `engine-test.ps1` are accepted. A background thread handles
IPC; the verified `tb.Update`
postfix executes jobs on the game thread. Exact executable hash/MVID gate
and method fingerprints protect mapped entry points. Removing the marker
disables execution; close the test game and remove the DLL to uninstall.

Recipes use actual game assets and generate detached Q40 Hawker, Jaguar,
Marauder and Reaper items. Combat constructs fresh detached efk actors,
assigns the generated weapon to the attacker's default weapon slots and
invokes the real ranged combat method with a forced hit, noncritical
modifier and fixed midpoint damage roll. It also invokes the actual
dcu.av AP calculation and the production-patched tooltip. No attack
action is queued, no target HP or AP pool is deducted, and no saved
character or inventory is used. These are real engine calculation tests,
not full world/action integration tests.

## Verified baseline comparison

For vanilla control use a schema-only modern firearm profile (which
supersedes the legacy profile); restart the game. For modified run use:

```ini
schemaVersion=1
[category:smg]
damagePercent=200
baseAttackAp=8
[category:assaultRifle]
damagePercent=200
baseAttackAp=10
[category:sniper]
damagePercent=200
baseAttackAp=20
```

Run combat with -ReportPath for both launches, then compare:

```powershell
./tests/verify-engine-combat.ps1 -Vanilla vanilla.json -Modified modified.json
```

| Model | Vanilla damage | Modified damage | Vanilla AP | Modified AP |
| --- | ---: | ---: | ---: | ---: |
| Hawker (control) | 15 | 15 | 16 | 16 |
| Jaguar | 10 | 20 | 10 | 8 |
| Marauder | 20 | 41 | 13 | 10 |
| Reaper | 49 | 98 | 35 | 20 |

All four exact assertions, tooltip comparisons and stored-value checks
passed. Marauder rounds 20.5 to 20 in vanilla, versus 41 after scaling.
Repeated modified execution after restart matched the first report.
No save loaded or written. Local JSON evidence is retained outside Git.

## Next

Expand the recipe matrix, add model/attachment/quality parameters, move
critical/range/accuracy tests into this runner, then add merchant and loot
suites. Investigate deterministic full action execution and serialization
round trips separately. Fully headless asset loading and automatic
vanilla/modified launch orchestration are not yet implemented. Continue
running the existing no-game assembly smoke suite on each change.

## Full firearm regression matrix (runner 0.2.0)

The new matrix suite exercises the 33 known compatible frame/caliber
combinations across quality 20, 40 and 60. Each of the 99 cases generates
a detached weapon from actual game assets, captures the production
tooltip and stored damage/AP, and invokes the engine combat calculation
for fixed rolls 0, 0.5 and 1. No player or world state is involved.

```powershell
./tests/engine-test.ps1 matrix -ReportPath vanilla-matrix.json
# Restart with the modified profile documented above, after the menu is ready.
./tests/engine-test.ps1 matrix -ReportPath modified-matrix.json
./tests/verify-engine-matrix.ps1 -Vanilla vanilla-matrix.json -Modified modified-matrix.json
```

The verifier requires exactly 99 distinct expected model/caliber/quality
keys per report, identical stored damage and AP, correct subtype, correct
tooltip ranges and AP, and three ordered single-mechanical-damage samples
per case. It compares all 594 samples across both reports against the
specific test profile above, with pistols as an unchanged control.
The expected damage is the interpolated tooltip range with midpoint-to-even
rounding; unexpected actor/weapon-specific modifiers must be investigated,
not silently treated as passing.

Validation status: runner built with zero warnings/errors; the existing
synthetic and exact-game assembly regression suite passed. The matrix
verifier accepted synthetic reports with all 594 correct samples and
rejected an intentionally corrupted sample. Actual live matrix execution
is pending: Anode seat startup failed with Windows disconnect reason 2055
(seat host not ready), after the previous isolated launcher was closed.
The new runner DLL is staged in the isolated copy, but no game was launched
successfully for this revision. The production DLL/configuration is unchanged.

### Live matrix verification (main desktop session)

With the user's approval, the isolated gameplay-test copy was launched
directly in Windows session 1 with Start-Process, using the isolated
launcher and working directory. Anode is no longer required. Both
production profile runs completed at the main menu without loading a save.
The real engine returned 99 rows per run, and the matrix verifier passed
all 594 deterministic damage/AP samples, tooltip and stored-value checks.
The original four save slots matched their backup hashes. The test game
was closed and the previous modified test profile restored. A pre-existing
SteamHelper_IsOnSteamDeck entry point warning appeared during initialization
but did not prevent the tests. Local JSON reports are not committed.

## Extra-stat suite

```powershell
./tests/engine-test.ps1 stats -ReportPath stats.json
./tests/verify-engine-stats.ps1 -Vanilla vanilla-stats.json -Modified modified-stats.json
```

Use schema-only modern profile for vanilla and the specific extreme test
profile documented in firearm-rules.md for modified. The suite tests
direct/cached critical damage, natural critical outcomes at 0/100 base
chance, raw fields, cached values and precision/accuracy breakdowns.
All four comparison cases passed. The full original 594-sample matrix
also passed with the previous damage/AP-only profile on plugin 0.4.0.

## Optimal-range regression suite

Run the schema-only vanilla profile, then the range-only profile described
in firearm-rules.md:

```powershell
./tests/engine-test.ps1 range -ReportPath range.json
./tests/verify-engine-range.ps1 -Vanilla vanilla-range.json -Modified modified-range.json
```

The suite measures the real engine's accuracy and range factors at
distance 3, original optimal range, and original maximum range, for
four representative firearms. Raw optimal and maximum range remain
unchanged. The comparator checks the documented test profile, including
maximum-range clamping, the original range-factor floor, and tooltip
consistency. All four cases passed. The full damage/AP matrix and
critical calculations also passed with all six fields combined.

## Burst/reload regression suite

Run the schema-only modern profile for baseline and the action-only
profile described in firearm-rules.md for modified:

```powershell
./tests/engine-test.ps1 actions -ReportPath actions.json
./tests/verify-engine-actions.ps1 -Vanilla vanilla-actions.json -Modified modified-actions.json
```

All four models passed both reload paths, three burst cases, tooltip
and stored-field comparison. The combined profile also passed the
matrix and critical calculations. The action suite requires the main
menu to be fully initialized (early requests can fail in the tooltip
font subsystem; retry once UI initialization is complete).

## Economy and restock commands

With the game at its initialized main menu, use the schema-only economy
profile for vanilla and the three-property profile in merchant-economy.md
for modified, restarting between profiles:

```powershell
./tests/engine-test.ps1 economy -ReportPath economy.json
./tests/engine-test.ps1 restock -ReportPath restock.json
./tests/verify-engine-economy.ps1 -Vanilla vanilla-economy.json -Modified modified-economy.json
./tests/verify-engine-restock.ps1 -Vanilla vanilla-restock.json -Modified modified-restock.json
```

Economy tests call real merchant and player trade factor methods and
native basket valuation on detached Q40 Hawker and actual currency
objects. Mercantile 50 is set on a disposable detached character.
The player factor method uses a detached uninitialized window object
because its verified body does not read instance fields. No world,
trade UI or save is loaded. Restock tests exercise six controlled
store objects and three actual store assets. All comparisons passed.

## Stock regression

```powershell
./tests/engine-test.ps1 stock -ReportPath stock.json
./tests/verify-engine-stock.ps1 -Vanilla vanilla-stock.json -Modified modified-stock.json
```

Run schema-only economy baseline versus merchantCurrencyPercent=200 and
merchantDemandPercent=150. Test uses actual item assets, actual native
shipment and demand generation, two repeats and unchanged backing
templates. Both stock and previous economy/restock comparators passed
with all five economy settings. No saved world loaded.

## Container loot regression

```powershell
./tests/engine-test.ps1 loot -ReportPath loot.json
./tests/verify-engine-loot.ps1 -Vanilla vanilla-loot.json -Modified modified-loot.json
```

Use schema-only loot profile versus the three-property profile in
loot-generation.md. Ten actual item generation cases, five contexts
per case, native inventory insertion, flags and template preservation.
The modified report must identify the installed production transpiler
by its patch method declaring type (not an assumed Harmony owner ID).
All ten cases passed, including combined economy and firearm checks.

## Crafting regression

```powershell
./tests/engine-test.ps1 crafting -ReportPath crafting.json
./tests/verify-engine-crafting.ps1 -Vanilla vanilla-crafting.json -Modified modified-crafting.json
```

Use schema-only crafting profile versus 50% skill / 150% firearm quality
effect. Four real firearm recipes at Q20/Q60; 64 recipe results across
the profiles including null-actor calls before and after character
crafting, native eligibility and component remainder checks. All eight
configurations and the original 594-sample matrix passed.

## Consumable material regression

```powershell
./tests/engine-test.ps1 materials -ReportPath materials.json
./tests/verify-engine-materials.ps1 -Vanilla vanilla-materials.json -Modified modified-materials.json
```

Schema-only baseline versus consumableMaterialPercent=50 (can combine
with the existing skill/quality test settings). Two actual recipes,
five cases each per profile. Checks native generation/leftovers,
eligibility at the exact threshold, one-unit ingredient preservation,
original slot fields, installed UI slot prefix, native tooltip and
insufficient-material state. Full world UI is not constructed. All
twenty comparisons and prior crafting/firearm regression passed.

## Melee regression

```powershell
./tests/engine-test.ps1 melee -ReportPath melee.json
./tests/verify-engine-melee.ps1 -Vanilla vanilla-melee.json -Modified modified-melee.json
```

Schema-only melee baseline versus five-category profile in
melee-rules.md. All twelve subtypes represented, 15 instances and
90 seeded native attack calculations across both reports. Checks
stored fields, tooltip damage/AP, calculated AP, actual damage
calculation, dagger damage override and unarmed isolation.
All cases and the combined firearm matrix passed.

## Feat regression

```powershell
./tests/engine-test.ps1 feats -ReportPath feats.json
./tests/verify-engine-feats.ps1 -Vanilla vanilla-feats.json -Modified modified-feats.json
```

Schema-only baseline versus five-setting profile in feat-rules.md.
Seven detached eligibility cases per profile; native requirement text
and minimum-level calculation. Expertise with/without feat across
four levels and both attack types (32 attack calculations total).
Combined melee and firearm regression passed. No loaded world used.

## Exact named/variant weapon regression

    ./tests/engine-test.ps1 catalog -ReportPath local-weapon-catalog.json
    ./tests/engine-test.ps1 named -ReportPath named.json
    ./tests/verify-engine-named.ps1 -Vanilla vanilla-named.json -Modified modified-named.json

Catalog uses actual assets and null-actor Q40 recipes, reports raw
definition stats (not patched tooltip values). Named test uses six
actual named weapons and three crafted variants; profile in
firearm-rules.md documents example selectors. Test profile uses
pistol damage 125%, Hawker AP 12, 5mm Hawker damage 200%/AP7,
Bieretta 99 damage 150%/AP9/crit25%, Balor's Hammer damage 150%/AP15,
Super Steel Crowbar damage 200%/AP8. All nine comparisons passed.

## Expanded weapon regression

    ./tests/engine-test.ps1 expanded -ReportPath expanded.json
    ./tests/verify-engine-expanded.ps1 -Vanilla vanilla-expanded.json -Modified modified-expanded.json

Use schema-only baseline against 150% damage / AP17 for shotgun,
crossbow, energy, chemical, machineGun and launcher categories, with
the exact disposable launcher selector weapon:@xphw_Weapons.240 at
200% damage / AP13. 37 actual assets, 74 shared ranged calculations
using a controlled ammo argument, exact tooltip and per-type midpoint
damage comparisons, unchanged stored data. All passed. Special weapon
action execution and newly crafted model enumeration remain pending.

## Additional crafted model test

    ./tests/engine-test.ps1 catalog -ReportPath local-weapon-catalog.json
    ./tests/engine-test.ps1 crafted-check -ReportPath crafted.json
    ./tests/verify-engine-crafted-check.ps1 -Vanilla vanilla-crafted.json -Modified modified-crafted.json

The catalog adds actual Q40 recipe outputs from nine recipe classes.
The test uses group rules at 150% / AP17 for shotgun, crossbow,
energy, chemical, machineGun, launcher and blunt, with exact
crafted selectors at 200% / AP13:

    crafted:Crossbow@crossbow.1
    crafted:Shotgun_Regular@shotgun.1.1
    crafted:Pistol_Plasma@energyPistol.1.2
    crafted:Pistol_Cryo_Blob@chemicalPistol.1.2
    crafted:LMG_9@lmg.tango.9
    crafted:Minigun_44@minigun.barbarian
    crafted:GrenadeLauncher_40@grenadeLauncher.mangonel.short
    crafted:RocketLauncher_84@rocketLauncher.sting
    crafted:Sledgehammer@sledgehammer.1

All 59 cases passed; 11 exact and 48 inherited. This tests native
tooltips and base attack AP calculation, not full attack execution.

## Direct recipe/feat regression

    ./tests/engine-test.ps1 balance-catalog -ReportPath catalog.json
    ./tests/verify-engine-feat-catalog.ps1 -Vanilla vanilla.json -Modified modified.json -Profile feat-test.cfg
    ./tests/verify-engine-direct-crafting.ps1 -Vanilla vanilla-crafting.json -Modified modified-crafting.json

The vanilla catalog has 239 visible feats, 119 recipes and no errors.
The modified catalog contains 273 changed numeric prerequisites across
164 feats; all unselected and nonnumeric requirements remain identical.
The existing feats verifier also passed with direct Ripper/Shield Arm
rules and Expertise cap 8. Exact crafting profile: blood=2 for drk,
vial=5 for c8n, Mechanics=25 for ezh, all broad modifiers 100.
Existing materials verifier and new direct crafting verifier passed.
Native recipe samples for six blueprint families are included in the
local catalog; the full catalog is not committed.

## Expanded recipe and absolute damage regression

    ./tests/engine-test.ps1 balance-catalog -ReportPath local-catalog.json
    ./tests/engine-test.ps1 recipe-actor-catalog -ReportPath actor.json
    ./tests/verify-engine-recipe-catalog.ps1 -Vanilla actor-vanilla.json -Modified actor-modified.json -Profile recipe-test.cfg
    ./tests/verify-engine-absolute-damage.ps1 -ReportRoot report-folder

The recipe test configured each of the 175 sampled crafting skill
keys at 27 and 68 single-output consumable recipe quantities at 7.
It checked 183 skill comparisons, 68 output comparisons, original
slot definitions, exact sample identity and unchanged other outputs.
All passed. Absolute damage verifier reads named, expanded, melee,
and combat report pairs with prefix absolute- and suffix -vanilla
or -modified; test values were Bieretta 99 23-33, 5mm Hawker 21-31,
Phase Gun 45-60, XAL-001 32-44, Balor's Hammer 120-180, Super Steel
Crowbar 17-27, with pistol group damage 125%. All checks passed.

## DOMINATING final regression (0.19)

The development-only runner accepts the dominating- prefix for an
existing suite, e.g. dominating-matrix. A disposable session is
mandatory. The native main-menu difficulty getter is verified by
fingerprint, and the actual native DOMINATING preset temporarily
replaces the normal fallback only while a suite executes. The
original array entry is restored in a finally block. The runner
refuses this path when the native getter is not using its normal
fallback. This does not modify the production plugin or a campaign.

26 suites completed under this native difficulty context for vanilla,
combined custom and restored profiles (78 successful suite executions).
24 reset reports matched byte for byte; the two exceptions were
randomized critical outcomes and fishing timers. Fishing passed the
768-sample statistical verifier; the differing critical outcome
retained the same native probability and deterministic values.

The combined profile exercised weapon/melee damage and AP, armor,
progression, crafting, merchants, loot, feats, item values/weight,
fishing and psionics. The 99-variant firearm matrix (594 calculations),
melee, armor, progression, merchant, economy, loot, crafting materials,
equipment ingredients, item value, feat effects and psionic assertions
passed. Combined item weight, exact recipe requirement and merchant
restock precedence were checked against the actual combined settings,
rather than single-feature fixture expectations. Expanded weapon
families executed as an unchanged control, not as configured overrides.
The first tooltip tests failed before native UI initialization; repeating
after 18 seconds completed all eleven affected suites in all profiles.

These are detached native-engine tests, not a loaded DOMINATING world.
NPC encounters, actual actions, save/reload of a campaign and a full
campaign playthrough remain unverified. The test game was stopped and
its original configuration restored. Reports are local only.
