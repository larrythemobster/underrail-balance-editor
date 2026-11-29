# Crafting balance (0.1.0)

Independent opt-in BepInEx/config/underrailbalance.crafting.cfg:

```ini
schemaVersion=1
skillRequirementPercent=50
firearmQualityEffectPercent=150
```

Both settings accept 25..200 and default to 100. Example values are
test settings, not recommended defaults. Restart to change profiles.

- skillRequirementPercent scales the final recipe requirement dictionary
  for Mechanics, Electronics, Chemistry, Biology and Tailoring only.
  Positive requirements round upward, minimum one. Null-actor recipe
  generation remains vanilla. The native cfe eligibility check uses
  this same dictionary; component-specific tooltips still report
  original component requirements.
- firearmQualityEffectPercent scales the native normalized component
  quality contribution (not final damage and not stored quality),
  with the native minimum of 0.2. Applies only inside character-driven
  pistol, SMG, assault rifle and sniper recipe calls. Other recipe
  families and null-actor generators remain vanilla. Uses a thread-
  local scope restored by a Harmony finalizer, including exceptions.
  This can affect damage, durability and other derived recipe stats.
  Crafted item definitions retain their creation-time stats after
  disabling the setting; existing items are not rewritten.
- Neither control changes ingredient counts, the component's actual
  quality, or feat/blueprint requirements. No player identity check is
  claimed; scope is based on a nonnull actor and, for quality, recipe
  type. Null-actor generation was verified; remaining nonnull callers
  require world integration validation.

Exact mappings for the pinned executable:
cwp.a(efk,Dictionary<string,coh>) 060097D2,
0232b5bdb256d2366484995aa3803ceb4452f85a26c0813065a98b2e588d6164;
cwp.a(fv) 060097D6,
91a1a4ea21b9b2d9ac9386d240a6e60e367c4af2a2d749daee50c863ae2ed492.
Also verifies native requirement aggregation 060097DF, quality
curve 060097D7 and eligibility 060097B2. Crafting screen ahu.h
uses the cfe result for displayed requirements and preview.

## Verified engine regression

Four firearms, qualities 20 and 60, repeated null-actor and detached
30-Mechanics actor recipe calls. 64 total recipe results across both
profiles. Input frame/barrel stacks (2) and remaining stacks (1) and
frame quality are verified unchanged. Native eligibility is checked.

| Weapon Q60 | Vanilla damage | Modified damage | Mechanics |
|---|---|---|---|
| Hawker | 13-21 | 14-24 | 49 -> 25 |
| Jaguar | 9-14 | 11-16 | 49 -> 25 |
| Marauder | 14-33 | 16-38 | 52 -> 26 |
| Reaper | 47-70 | 56-85 | 52 -> 26 |

Durability 240 -> 300 at Q20, 870 -> 1320 at Q60. All eight
configurations passed; the null-actor firearm matrix also passed all
594 deterministic damage/AP samples with crafting enabled.

Outstanding: actual UI preview/create/disassembly and save/reload,
other crafting skills/recipes, material requirements and batch sizes.
The output item is generated through the actual recipe; a full player
inventory transaction is not yet tested for this profile.
