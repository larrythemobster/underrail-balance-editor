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
