# Experimental firearm balancing rules

The existing reversible 5mm pistol read hooks now accept a versioned
multi-rule profile. Only the shared, mapped normal attack damage and base AP
reads are in scope. The new profile is opt-in, and all unspecified properties
stay vanilla. The code is still experimental; live validation of other
weapon families is pending.

Create BepInEx/config/underrailbalance.firearms.cfg in the isolated working copy:

```ini
schemaVersion=1

[category:pistol]
damagePercent=125
baseAttackAp=14

[subtype:Pistol_5]
damagePercent=150
baseAttackAp=12

[category:smg]
damagePercent=110

[subtype:AssaultRifle_762]
baseAttackAp=20
```

These are examples, not recommended default balance values. No profile is
enabled by default. All names are case-sensitive. The exact subtype overrides
only fields it specifies; absent fields inherit the category. Damage percent
100 cancels inherited damage scaling. AP is absolute base AP (not final AP).
Damage percent accepts 25-300 and base AP accepts 1-50. Duplicate, unknown,
empty or out-of-range sections reject the entire profile. Only a single
mechanical damage range is scaled; ambiguous ranges remain unchanged.

| Category | Selectable subtypes |
| --- | --- |
| pistol | Pistol_5, Pistol_762, Pistol_9, Pistol_44 |
| smg | Smg_5, Smg_762, Smg_86 |
| assaultRifle | AssaultRifle_762, AssaultRifle_86, AssaultRifle_9 |
| sniper | Sniper_762, Sniper_86, Sniper_127 |

These are caliber/subtype selectors, not individual model selectors. Energy,
chemical, melee, shotgun, heavy and special weapons are deliberately excluded
until mapped and tested. The original predefined Jackknife/Boning Knife
schema-2 profile stays independent. If the modern firearm file exists, it
supersedes the old pistol file (including an empty modern profile); they never
stack. Remove the modern file to restore legacy profile behavior. Restart the
game after edits. No saved definition is modified by these read hooks.

## Validation

The existing executable SHA-256/MVID and verified method IL mappings remain
unchanged. The new parser tests category inheritance, field overrides, missing
fields and invalid profiles. Separate exact-assembly probe processes exercise
legacy and modern profiles, install all four mapped transpilers and test actual
game definition types for all 13 included subtypes plus unaffected Knife and
Pistol_Laser. These probes verify mechanical bounds, AP and unchanged original
values; they do not run attacks or load game assets.

Live startup in Anode confirmed the new production plugin installed all
13 configured subtypes and logged the legacy-profile precedence warning. The
game reached its main menu. The subsequent connector input call was blocked;
no new live tooltip/combat results are claimed for this revision. Prior 5mm
combat, crafting and rollback evidence is in pistol-mod.md.

Next: load ubetest with the modern profile and verify Hawker override,
then generate and inspect representative SMG, assault rifle and sniper items,
including normal shots, burst/special attacks where applicable, NPC use,
merchant/loot generation and save rollback. Add individual model matching,
critical chance/damage, range and accuracy only after tracing their read
paths. Do not ship this as fully validated support.

## Live recipe catalog verification

The modern production profile was loaded in Anode. The existing saved Q60
Hawker displayed 23-37 mechanical damage and 10 base AP (175%, absolute AP
10). The test-only fixture now accepts the marker value "catalog", which
constructs each frame/barrel combination at quality 40 using the real game's
recipes and logs the actual weapon tooltip. Snipers use the ordinary scope.
It does not insert items into the inventory or modify any saves.

Use this specific temporary test profile to reproduce the catalog check:

```ini
schemaVersion=1
[category:pistol]
damagePercent=125
baseAttackAp=14
[subtype:Pistol_5]
damagePercent=175
baseAttackAp=10
[category:smg]
damagePercent=125
[category:assaultRifle]
damagePercent=125
[category:sniper]
damagePercent=125
```

Build and install the separate PistolGameplayFixture in the isolated game
copy, write "catalog" into its enable marker, launch via Anode, load Modtest,
and hover a weapon. Verify the fresh BepInEx log with:

```powershell
./tests/verify-firearm-catalog.ps1 -LogPath <fresh LogOutput.log>
```

All 33 valid recipe outputs were checked against the stored mechanical damage
bounds and AP using the exact configured rules. Every one matched, covering
all 13 firearm subtypes. Invalid frame/barrel pairings did not produce an
item. This establishes actual asset-backed recipe and tooltip behavior;
normal shots, burst attacks, NPC behavior, and AP overrides for non-pistols
are not yet verified in live combat.

| Family | Recipe outputs | Observed model family keys |
| --- | ---: | --- |
| Pistol | 9 | pistol.1 Hawker; pistol.2 Hammerer; pistol.3 Neo Luger; pistol.4 Falchion |
| SMG | 7 | smg.1 Jaguar; smg.2 Steel Cat; smg.3 Jackrabbit; smg.4 Impala |
| Assault rifle | 9 | rifle.1 Marauder; rifle.2 Huszar; rifle.3 Hornet; rifle.4 Chimera |
| Sniper rifle | 8 | sniper.1 Corsair; sniper.2 Harbinger; sniper.3 Reaper; sniper.4 Spearhead |

The serialized visual-model getter bk3.a3 (token 060089DE, IL SHA-256
f2c628b39c5cbf77aac3565ff7a6980da3f8bf421b1b1fbb49bcd7c91ecee85f)
returns the model key; the next numeric segment identifies caliber and
sniper keys also carry a scope segment. These are candidates for stable
model selectors, not yet implemented. Confirm enhancement suffix handling
and whether unique/predefined weapons share keys before enabling such rules.

Fixture removed after the test; all four original save slots were verified
unchanged against their backup. Full raw catalog evidence is local only.
