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

## Consumable material requirements (0.2.0)

Add optional consumableMaterialPercent=50 to the same schema-1 crafting
profile. Range 25..200; default 100. Applies to character-driven recipes
whose native category is Ammo or Medicine. Only original material
quantities greater than one are scaled, rounding upward with minimum
one; one-unit ingredients, batch size and null-actor generation remain
unchanged. This is not a general weapon or armor component multiplier.

The private native recipe method cwp.a (060097E0, IL
89a2db4183c189863c975248896cfe88044d81e9f1a1e30bcef8c01ed53a030d)
has three verified slot count reads: maximum possible batches, consumed
component copies and remaining quantities. All use the same scoped
adjustment. The crafting UI slot factory ahu.a (0600C465, IL
1f3ccc0100e578aae4414ae2fcf651ab80145c9d2862d1a023ac12c19be7407d)
receives a shallow clone with the adjusted count, leaving the shared
blueprint slot unchanged. Its existing tooltip, rendering and insufficient
material code read the clone. No global item stack or recipe data mutation.

Live detached test: Advanced Health Hypo and Chemical Ammo recipes,
five scenarios each per profile (20 total). At 50%, original multi-unit
costs 3 and 10 become 2 and 5; output stays 1 and 10 respectively.
A character with the reduced quantity can generate the output; one
unit less still fails. Native null-actor output and leftovers are
unchanged before and after character calls. The actual installed UI
slot prefix was invoked on a detached window, with native slot tooltip
and insufficient-material check. Displayed count and consumption match.
The complete UI constructor requires a world theme and was not exercised.
Actual inventory transaction/save-load and broader recipe coverage remain
outstanding. All three crafting fields together passed the 64-result
crafting regression and 594-sample firearm matrix.

## Direct recipe fields (0.3.0)

Schema 1 also accepts recipe.<exact recipe type>.ingredient.<slot key>
(1..50, Ammo/Medicine only) and recipe.<exact recipe type>.skill.<skill>
(0..200, existing native crafting skills only). Exact counts override
the older global multiplier for the selected slot; the same native
consumption and UI slot paths are used. Skill overrides replace only
an existing native entry. Characterless generation stays vanilla.
Actual tests used two recipes and 64 crafting results. Other materials,
output quantity and complete gameplay UI tests remain pending.

## Full recipe sample catalog and absolute output (0.4.0)

The catalog enumerates installed component assets plus relevant existing
items, uses native slot predicates and bounded compatible combinations,
and invokes the recipe with no actor for original reference samples.
118 of 119 blueprint types produced valid results. The sole missing
sample is Fusion Cannon, whose required component definitions are not
present in the installed assets. Samples show the actual named input
components and all output item names and quantities. A sample is not
a universal value for variable-quality recipes.

Exact output quantity is configured as
recipe.<type>.output.quantity (1..100). For a nonnull actor and a
single-output Ammo/Medicine/Grenades/Traps recipe, the native output
stack setter receives the configured per-batch quantity multiplied
by the actual number of batches. The underlying recipe, native
eligibility, ingredient consumption and null-actor output remain
unchanged. Multi-output and equipment/processing outputs are not
overridden. Direct material counts also support grenades/traps; the
older global material multiplier remains restricted to Ammo/Medicine.

The actor catalog comparison passed 183 native skill and 68 exact
output checks across 118 sampled recipes. The combined blood/vial
material and output test produced 3 Advanced Health Hypos with 2
blood, and 20 Chemical Ammo with 5 vials; native repeats and
insufficient-material checks behaved correctly. These are isolated
engine calculations, not full-world crafting UI integration.

## Equipment and device material costs (0.5.0)

Ten selected multi-unit costs can be reduced to at least one:
Minigun barrels, Throwing Net fabric scraps, Vehicle Repair Kit
metal/electronic scraps, Spying Endoscope optical fiber, Boots
and Tabi Boots soles, Repair Kit primary/additional scraps,
and TNT Charge ingredients. Reductions preserve the original
component filter and required/optional status. Single-piece
equipment slots remain fixed. Boots have additional exact-build
native generator checks that use the configured sole count for
a crafting actor only. The native UI slot and consumption
paths use the same quantity. No null-actor changes.

    ./tests/engine-test.ps1 equipment-costs -ReportPath equipment.json
    ./tests/verify-engine-equipment-costs.ps1 -Vanilla vanilla.json -Modified modified.json

All ten cases passed, comparing 100 calls across baseline and
modified profiles, including insufficient input and original
definition checks. These are detached native calculations, not
full-world gameplay.
