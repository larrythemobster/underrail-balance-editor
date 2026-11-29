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

## Implementation

Named pipe UnderrailBalanceTest-PID, current Windows user ACL, one connection
at a time, bounded request and response waits. Only ping, weapons, combat
are accepted; no arbitrary reflection, code execution or world commands
are exposed. A background thread handles IPC; the verified tb.Update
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
