# Experimental 5mm pistol runtime balancing

Status: experimental, disabled unless explicitly configured. Tested in a synthetic
x86 Harmony fixture and installed successfully in the mapped local game process.
Actual recipe construction and inventory tooltips are now verified (see below). Normal crafting-screen preview, live firearm damage, actual AP deduction and save/reload are verified below.

## Profile

In an isolated working copy, create BepInEx/config/underrailbalance.pistol.cfg:

```ini
schemaVersion=1
damagePercent=150
baseAttackAp=12
```

Damage is a percentage of vanilla mechanical bounds (25–300, 100 is vanilla).
Base attack AP is an optional absolute value (1–50); final AP still depends on
game modifiers. Both fields are independently optional. Delete the file or
leave only schemaVersion=1 to disable. The existing predefined weapon profile
(schema 2) is independent and unchanged.

Scope is the exact game WeaponSubtype.Pistol_5, not exclusively Hawker.
Other calibers and non-mechanical damage are not targeted. Both player and NPC
reads at the mapped sites use the same settings. Feat-specific and AI
calculation paths outside these sites remain unmodified.

## Why read-site patches

The recipe and generator use the weapon's live range list to construct items.
Independent item definitions serialize their own damage list and AP directly.
Patching recipe output would persist changes into saves; globally replacing the
range getter would also interfere with construction. Instead, the plugin replaces
only selected getter call sites in tooltip, combat and AP calculation methods.
Mechanical damage reads return a new list; other entries remain unchanged.
AP reads return an override without assigning the original field. No serialization
methods or recipe methods are patched. The design is intended to be reversible,
but a real save/reload and vanilla reload must still demonstrate this.

## Validation plan

Use the same character and identical components for quality-20 and quality-60
5mm Hawkers. Previous vanilla damage was 10–17 and 13–21, both 16 base AP.
At 150%, expected tooltip ranges are 15–26 and 20–32 (round halves away
from zero); base AP should be 12. Actual damage and AP may differ because
the game applies other modifiers.

1. Confirm vanilla and modded tooltip for existing and newly crafted items.
2. Compare crafting preview and inventory for both qualities.
3. Record normal non-critical shots and actual AP before/after attack.
4. Verify another caliber is unaffected.
5. Save, reload with the profile, then launch without the profile and confirm
   vanilla stats for both old and newly crafted weapons.
6. Check AI, special attacks and other read sites before generalizing.

Do not open or overwrite a real save. Use a verified isolated save environment.

## Live recipe and tooltip verification (2026-11-28)

Anode interactive launch ("anode run", not "anode exec") reached the main
menu and loaded the backed-up level-one Modtest character. Input was verified.
The windowed game cursor has a nonconstant vertical offset; use fresh
screenshots to confirm the actual pointer position.

A separate test-only BepInEx fixture (tests/fixtures/PistolGameplayFixture)
invoked the real pistol recipe with 5 mm barrels and frame qualities 20 and
60, then inserted only the two resulting weapons into the disposable Modtest
inventory. It requires an explicit enable marker and checks the mapped
executable hash, MVID and character name. It must never be distributed with
the production plugin or enabled for a real character.

| Quality | Stored mechanical damage | Stored base AP | Live inventory damage | Live inventory base AP |
| --- | --- | --- | --- | --- |
| 20 | 10–17 | 16 | 15–26 | 12 |
| 60 | 13–21 | 16 | 20–32 | 12 |

The production tooltip implementation generated the same values logged by
the fixture and displayed them in the actual inventory. The unmodified
Boning Knife still showed 5–10 damage and 12 AP. Screenshot evidence:
fixture-q20.png, fixture-q60.png and fixture-inventory.png under the local
UnderrailBalanceEditor directory. These captures stay outside Git.

The optional exact-assembly smoke probe now checks installation of all four
production transpilers and their real weapon-type read helpers for both
quality baselines, unaffected 9 mm subtype, repeated reads and original
backing values. This is not a substitute for the live combat test.

Build the separate test fixture using the verified loader core directory
and the same .NET SDK as the production plugin:

```powershell
& $DotNet build tests/fixtures/PistolGameplayFixture/PistolGameplayFixture.csproj -c Release "-p:BepInExCoreDir=$core"
```

Copy the fixture DLL only into an isolated test copy's BepInEx/plugins.
Create an empty or text enable marker named
underrailbalance.testing.pistol.enable in BepInEx/config. Start the game
with Anode's interactive launcher, load Modtest and hover an existing
weapon. Inspect the two Hawkers. Remove the marker and fixture DLL after
closing the game. Do not save while the fixture is enabled. Remove the marker first and use a new disposable named slot only; never overwrite real saves.

## Equipped weapon calculation and save rollback

The test fixture now supplies 20 standard 5mm rounds per Hawker. In the
loaded Modtest session, the Q60 Hawker was equipped and selected with X.
The actual normal attack AP method (dcu.av) returned 11 with base AP 12
after character modifiers. This establishes live calculation, not AP
deduction from a fired shot.

Created a new disposable slot named ubetest after removing the fixture's
enable marker. The fixture was still loaded but its one-shot item generation
had completed. The subsequent release of the fixture also checks marker
presence on every callback, preventing further instrumentation when removed.
Closed the modded process, removed the test fixture DLL, and launched the
working copy's underrail.exe directly. Both Hawkers loaded with ammunition
and original damage/AP intact. Then launched the production BepInEx plugin
without the test fixture and loaded the same slot.

| Item | Modded before save | Direct vanilla reload | Modded reload |
| --- | --- | --- | --- |
| Q20 Hawker | 15–26 / 12 AP | 10–17 / 16 AP | 15–26 / 12 AP |
| Q60 Hawker | 20–32 / 12 AP | 13–21 / 16 AP | 20–32 / 12 AP |

Anode screenshots in local UnderrailBalanceEditor: rollback-q20.png,
rollback-q60.png, reenable-q20.png, reenable-q60.png,
combat-loaded-equipped.png. SHA-256 comparison of all files in the four
previous save slots against the backup confirmed they were unchanged.
The fixture was not loaded during either reload. No actual shot or AP
deduction was verified yet.

## Live crafting screen and firearm combat validation

The opt-in test fixture marker can contain "craft" to supply the Pistol
blueprint, Hawker frames of quality 20 and 60, and two 5mm barrels, in addition
to the two loaded fixture pistols. This does not alter the production mod.
Using the normal UI, downloaded the blueprint, opened Crafting and selected
both frame qualities with a 5mm barrel. Q20 showed 15-26 mechanical damage
and 12 base AP; Q60 showed 20-32 and 12 base AP. The Q20 preview had
Mechanics 15 and was craftable; clicked Create and inspected the resulting
weapon, which matched the preview exactly. Q60 preview was verified but its
49 Mechanics requirement exceeded the character's skill, so Q60 creation
through the UI was not attempted. Recipe generation for Q60 was previously
verified by the fixture.

In the same disposable session, spawned an ordinary Rathound through the
game's built-in console (spawnentity creatures\rathound, select tile).
With the equipped Q60 Hawker, standard 5mm ammo and the 150% / 12 AP profile,
two actual Attack actions fired and consumed one round each:

| Run | Starting AP | AP after first shot | AP after second shot | Combat log |
| --- | --- | --- | --- | --- |
| Modded | 50 | 39 | 28 | 53 critical mechanical; 25 non-critical mechanical |
| Vanilla | 50 | 35 | 20 | First shot missed; 20 non-critical mechanical |

The second modded target was freshly spawned. Vanilla was launched directly
from the same working copy and loaded ubetest with the fixture removed.
Both runs used Modtest on Beginner, the Q60 Hawker and ordinary Rathounds.
AP deductions were 11 and 15 respectively, matching the actual combat HUD.
The damage samples are random and not matched RNG rolls; they establish
live combat behavior, not an empirical measurement of the exact multiplier.
No new save was written during these combat/crafting experiments.
The four original save slots still match the backup by SHA-256.

Screenshot evidence (local UnderrailBalanceEditor directory, not committed):
- craft-q20-preview.png (actually Q60 preview; durability 870)
- craft-preview-other.png (Q20 preview; durability 240)
- craft-created-tooltip.png (Q20 item and creation log)
- pistol-first-shot.png and pistol-second-shot.png (modded damage/AP)
- vanilla-pistol-shot.png and vanilla-pistol-hit.png (vanilla damage/AP)

Remaining scope: other weapon subtypes, normal vendor/loot generation,
DOMINATING playthroughs and clean Steam installation compatibility.
