# Melee weapon rules (shared read plugin 0.7.0)

Independent opt-in BepInEx/config/underrailbalance.melee.cfg:

```ini
schemaVersion=1
[category:knife]
damagePercent=150
baseAttackAp=9
[subtype:Dagger]
damagePercent=100
[category:blunt]
damagePercent=125
baseAttackAp=20
[category:glove]
damagePercent=150
baseAttackAp=8
[category:spear]
damagePercent=150
baseAttackAp=15
[category:sword]
damagePercent=125
baseAttackAp=12
```

These are regression test values, not recommended balance. Damage is
25..300% of the single mechanical range (nearest integer, midpoint away
from zero). Attack AP is an absolute base value 1..50, before the
engine's native modifiers. Fields inherit category values unless a
subtype overrides the field. Missing settings leave vanilla behavior.

| Category | Exact subtypes |
|---|---|
| knife | Knife, Dagger, SerratedKnife |
| blunt | Crowbar, Sledgehammer |
| glove | Glove_Leather, Glove_Metal, Glove_Boxing |
| spear | Spear |
| sword | Sword, Machete_Straight, Machete_Curved |

Uses the existing fingerprinted weapon read transpilers for tooltip,
normal melee/ranged damage and AP. Same scoped read logic as firearm
rules; both profiles can coexist in one patch. No stored definition
writes. Applies to matching player and NPC weapons, crafted and
predefined, including uniques with a supported subtype. Does not
change unarmed, natural attacks without these subtypes, nonmechanical
damage ranges, special action AP, strength requirements or status
effects. More than one mechanical range is left unchanged.

Presence of the melee config supersedes the old schema-2 two-knife
config, even if empty or invalid, to avoid stacking absolute legacy
changes with category rules. Remove the melee config to use legacy
rules again. Modern firearm profile still supersedes legacy pistol
profile as before. Invalid shared read profiles fail closed.

## Verified engine comparison

15 weapon instances (all 12 subtypes plus the unaffected unarmed
control), eight crafted weapons and seven predefined assets. Each
called the actual melee attack calculator three times with a seeded
detached euf damage RNG, forced hit and suppressed critical chance.
Original RNG restored afterward. Both profiles: 90 calculated attacks.
No actual attack execution/armor mitigation or full-world effects
asserted. The raw damage ranges and AP remained unchanged.

| Weapon | Tooltip damage vanilla -> modified | Calculated AP |
|---|---|---|
| Jackknife | 6-9 -> 9-14 | 8 -> 9 |
| Steel Crowbar | 5-13 -> 6-16 | 18 -> 20 |
| Balor's Hammer | 100-200 -> 125-250 | 30 -> 20 |
| Crafted dagger | 5-14 -> 5-14 | 12 -> 9 |
| Metal gloves | 9-15 -> 14-23 | 16 -> 8 |
| Crafted spear | 17-32 -> 26-48 | 20 -> 15 |
| Straight machete | 14-21 -> 18-26 | 16 -> 12 |
| Unarmed | 2-5 -> 2-5 | 10 -> 10 |

All 15 comparisons and previous 594-sample firearm matrix passed
with both firearm and melee profiles enabled. Synthetic parser
checks and exact assembly smoke passed. Remaining: actual AP
deduction, special attacks, mixed damage effects, NPC combat and
save/reload. Unarmed is deliberately outside current controls.
